using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Выбор места во дворе: призрак постройки тащат пальцем или мышью (или нажимают, куда ему встать), на земле видны сетка
    /// и занятые зоны вместе с проходом. Зелёный — встанет, красный — нет, причину пишет PlacementBar. Правило места —
    /// <see cref="CampController.CheckPlace"/>. Ставит себя сам (<see cref="CampController.BeginPlacement"/>).
    /// </summary>
    public class YardPlacer : MonoBehaviour
    {
        private const float OverlayHeight = 0.03f; // плитка участка рисуется на 0.02
        private const float ZoneCell = 0.25f;
        private const float WideZoom = 15f; // видно место вокруг постройки, но палец ещё попадает
        private const float GrabReach = 0.6f;
        private const float RoomAround = 1.5f; // сам призрак встаёт попросторнее, чтобы не под дверью Дома

        private static Color32 ZoneColor => new Color32(255, 70, 50, 80);
        private static Color32 LineColor => new Color32(255, 246, 220, 46);
        private static Color32 EdgeColor => new Color32(255, 226, 150, 170);

        private CampController camp;
        private BaseCameraController cameraController;
        private BuildingLot ghost;
        private BuildingLot moving;
        private BuildingData data;
        private GameObject overlay;
        private Mesh gridMesh;
        private Mesh padMesh;
        private Vector2 grabOffset;
        private float zoomBefore;
        private InputAction nudge;
        private float nextNudge;

        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();

        public bool IsActive { get; private set; }
        /// <summary>Середина призрака на земле (X, Z).</summary>
        public Vector2 Point { get; private set; }
        public PlaceResult Result { get; private set; }

        /// <summary>Призрак передвинули или поменялось, встанет ли он.</summary>
        public event Action Changed;

        public void Begin(CampController controller, BaseCameraController view)
        {
            End();
            camp = controller;
            cameraController = view;
            data = camp.Placing;
            moving = camp.Moving;
            IsActive = true;
            camp.PlacementChanged += OnPlacementChanged;

            int level = 1;
            string branch = null;
            if (moving != null)
            {
                level = Mathf.Max(1, moving.Level);
                branch = moving.Branch;
                Point = new Vector2(moving.Center.x, moving.Center.z);
                moving.SetLifted(true);
            }
            else
            {
                Vector3 near = view != null ? view.Focus : Vector3.zero;
                var from = new Vector2(near.x, near.z);
                if (!camp.FindPlace(data.lotSize, from, out Vector2 free, RoomAround))
                {
                    camp.FindPlace(data.lotSize, from, out free);
                }
                Point = free;
            }

            ghost = Instantiate(camp.YardLotTemplate);
            ghost.SetupYard("yard_ghost", data.lotSize, camp.Yard.SizeOf(data.lotSize));
            ghost.gameObject.SetActive(true);
            BuildOverlay();
            ghostLevel = level;
            ghostBranch = branch;
            Result = camp.CheckPlace(data.lotSize, Point, moving);
            ghost.ShowGhost(data, ghostLevel, ghostBranch, Result.Fits);
            Refresh();

            if (cameraController != null)
            {
                zoomBefore = cameraController.Zoom;
                cameraController.Zoom = Mathf.Max(zoomBefore, WideZoom);
                cameraController.MoveTo(new Vector3(Point.x, 0f, Point.y));
                cameraController.GrabAt = Grab;
                cameraController.Grabbed += OnGrabbed;
                cameraController.Tapped += OnTapped;
            }
            nudge = new InputAction("NudgeBuilding", InputActionType.Value, "<Gamepad>/dpad");
            nudge.Enable();
        }

        private int ghostLevel;
        private string ghostBranch;

        private void OnPlacementChanged(BuildingData placing)
        {
            if (IsActive && (placing == null || placing != data))
            {
                End();
            }
        }

        private void OnDestroy() => End();

        private void End()
        {
            if (!IsActive)
            {
                return;
            }
            IsActive = false;
            camp.PlacementChanged -= OnPlacementChanged;
            if (moving != null)
            {
                moving.SetLifted(false);
            }
            moving = null;
            if (cameraController != null)
            {
                cameraController.GrabAt = null;
                cameraController.Grabbed -= OnGrabbed;
                cameraController.Tapped -= OnTapped;
                cameraController.Zoom = zoomBefore;
            }
            nudge?.Dispose();
            nudge = null;
            if (ghost != null)
            {
                Destroy(ghost.gameObject);
            }
            Destroy(overlay);
            Destroy(gridMesh);
            Destroy(padMesh);
        }

        /// <summary>«Поставить»: построить или перенести сюда. Нельзя — false, всё остаётся как есть.</summary>
        public bool Confirm()
        {
            if (!IsActive || !Result.Fits)
            {
                return false;
            }
            return moving != null ? camp.TryMoveAt(moving, Point) : camp.TryBuildAt(data, Point);
        }

        /// <summary>Подвинуть призрак: встаёт на ближайший шаг сетки, за край двора не уходит.</summary>
        public void MoveTo(Vector2 point)
        {
            Vector2 half = camp.Yard.SizeOf(data.lotSize) * 0.5f;
            Rect area = YardPlan.Grow(camp.Yard.area, 2f); // чуть за край можно: там призрак красный и видно, почему
            point.x = Mathf.Clamp(point.x, area.xMin + half.x, area.xMax - half.x);
            point.y = Mathf.Clamp(point.y, area.yMin + half.y, area.yMax - half.y);
            point = camp.Yard.Snap(point);
            if (point != Point)
            {
                Point = point;
                Refresh();
            }
        }

        private void Refresh()
        {
            bool fitted = Result.Fits;
            Result = camp.CheckPlace(data.lotSize, Point, moving);
            ghost.transform.position = new Vector3(Point.x, 0f, Point.y);
            if (Result.Fits != fitted)
            {
                ghost.ShowGhost(data, ghostLevel, ghostBranch, Result.Fits); // цвет другой
            }
            BuildPad();
            Changed?.Invoke();
        }

        private void Update()
        {
            if (!IsActive || nudge == null)
            {
                return;
            }
            Vector2 push = nudge.ReadValue<Vector2>();
            if (push.sqrMagnitude < 0.25f)
            {
                nextNudge = 0f;
                return;
            }
            if (Time.unscaledTime < nextNudge)
            {
                return;
            }
            nextNudge = Time.unscaledTime + (nextNudge > 0f ? 0.09f : 0.3f);
            // Камера повёрнута на 45°: «вверх» на крестовине — вдоль стороны двора, что уходит вверх-вправо
            Vector2 step = Mathf.Abs(push.x) > Mathf.Abs(push.y) ? new Vector2(Mathf.Sign(push.x), 0f) : new Vector2(0f, Mathf.Sign(push.y));
            MoveTo(Point + step * camp.Yard.step);
        }

        // ---------- Палец и мышь ----------

        /// <summary>Нажали на призрак (на модель или на землю под ней) — дальше тащим его, а не камеру.</summary>
        private bool Grab(Vector2 screen)
        {
            if (!Ground(screen, out Vector2 at))
            {
                return false;
            }
            Vector2 half = camp.Yard.SizeOf(data.lotSize) * 0.5f;
            Rect pad = YardPlan.Grow(new Rect(Point - half, half * 2f), GrabReach);
            var body = new Bounds(new Vector3(Point.x, ghost.RoofTop * 0.5f, Point.y), new Vector3(half.x * 1.8f, ghost.RoofTop, half.y * 1.8f));
            if (!pad.Contains(at) && !body.IntersectRay(cameraController.Camera.ScreenPointToRay(screen)))
            {
                return false;
            }
            grabOffset = Point - at;
            return true;
        }

        private void OnGrabbed(Vector2 screen)
        {
            if (Ground(screen, out Vector2 at))
            {
                MoveTo(at + grabOffset);
            }
        }

        private void OnTapped(Vector2 screen)
        {
            if (Ground(screen, out Vector2 at))
            {
                MoveTo(at);
            }
        }

        private bool Ground(Vector2 screen, out Vector2 point)
        {
            Ray ray = cameraController.Camera.ScreenPointToRay(screen);
            bool hit = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter);
            Vector3 at = hit ? ray.GetPoint(enter) : Vector3.zero;
            point = new Vector2(at.x, at.z);
            return hit;
        }

        // ---------- Сетка на земле ----------

        private void BuildOverlay()
        {
            overlay = new GameObject("YardOverlay");
            gridMesh = Layer("Grid", 0);
            padMesh = Layer("Pad", 1);

            Clear();
            YardPlan plan = camp.Yard;
            Rect area = plan.area;
            // Занятое место: постройки вместе с проходом и углы, где строить нельзя
            var taken = new List<Rect>();
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != moving && CampController.IsYardLot(lot))
                {
                    taken.Add(YardPlan.Grow(CampController.RectOf(lot), plan.passage));
                }
            }
            foreach (YardPlan.Block block in plan.blocks)
            {
                taken.Add(block.rect);
            }
            int rows = Mathf.CeilToInt(area.height / ZoneCell), columns = Mathf.CeilToInt(area.width / ZoneCell);
            for (int row = 0; row < rows; row++)
            {
                float z = area.yMin + row * ZoneCell;
                int from = -1;
                for (int column = 0; column <= columns; column++)
                {
                    var cell = new Vector2(area.xMin + (column + 0.5f) * ZoneCell, z + ZoneCell * 0.5f);
                    bool red = column < columns && taken.Exists(r => r.Contains(cell));
                    if (red && from < 0)
                    {
                        from = column;
                    }
                    else if (!red && from >= 0)
                    {
                        Quad(area.xMin + from * ZoneCell, z, area.xMin + column * ZoneCell, z + ZoneCell, ZoneColor);
                        from = -1;
                    }
                }
            }
            for (float x = area.xMin + 1f; x < area.xMax - 0.5f; x += 1f)
            {
                Quad(x - 0.025f, area.yMin, x + 0.025f, area.yMax, LineColor);
            }
            for (float z = area.yMin + 1f; z < area.yMax - 0.5f; z += 1f)
            {
                Quad(area.xMin, z - 0.025f, area.xMax, z + 0.025f, LineColor);
            }
            Frame(area, 0.12f, EdgeColor);
            Fill(gridMesh);
        }

        /// <summary>Площадка под призраком: яркая рамка и заливка.</summary>
        private void BuildPad()
        {
            Clear();
            Rect rect = camp.Yard.RectAt(data.lotSize, Point);
            Color tone = Result.Code == PlaceCheck.Swap ? new Color(0.3f, 0.65f, 1f)
                : Result.Fits ? new Color(0.3f, 1f, 0.4f) : new Color(1f, 0.32f, 0.2f);
            Color fill = tone;
            fill.a = 0.45f;
            Quad(rect.xMin, rect.yMin, rect.xMax, rect.yMax, fill);
            Frame(rect, 0.2f, tone);
            Fill(padMesh);
        }

        private Mesh Layer(string layerName, int order)
        {
            var go = new GameObject(layerName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(overlay.transform, false);
            go.transform.localPosition = Vector3.up * (OverlayHeight + order * 0.01f);
            var mesh = new Mesh { name = "Yard" + layerName, indexFormat = IndexFormat.UInt32 };
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var shown = go.GetComponent<MeshRenderer>();
            shown.sharedMaterial = camp.Yard.overlay;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.receiveShadows = false;
            shown.sortingOrder = order;
            return mesh;
        }

        private void Clear()
        {
            points.Clear();
            colors.Clear();
            triangles.Clear();
        }

        private void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        private void Frame(Rect rect, float width, Color32 color)
        {
            Quad(rect.xMin, rect.yMin, rect.xMax, rect.yMin + width, color);
            Quad(rect.xMin, rect.yMax - width, rect.xMax, rect.yMax, color);
            Quad(rect.xMin, rect.yMin + width, rect.xMin + width, rect.yMax - width, color);
            Quad(rect.xMax - width, rect.yMin + width, rect.xMax, rect.yMax - width, color);
        }

        private void Quad(float x0, float z0, float x1, float z1, Color32 color)
        {
            int start = points.Count;
            points.Add(new Vector3(x0, 0f, z0));
            points.Add(new Vector3(x0, 0f, z1));
            points.Add(new Vector3(x1, 0f, z1));
            points.Add(new Vector3(x1, 0f, z0));
            for (int i = 0; i < 4; i++)
            {
                colors.Add(color);
            }
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }
}
