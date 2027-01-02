using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Где оружие ближнего боя лежит на спине. Место по ширине и высоте и наклон вбок — из данных оружия, в осях спины;
    /// глубину и наклон вперёд-назад даёт сама спина: вещь ложится на ткань (жилет или куртку) и прижата к ней, как бы
    /// герой ни гнулся. Точки ткани выбираются один раз на одежду, дальше каждый кадр считаются только они.
    /// </summary>
    internal sealed class BackRest
    {
        private const float Gap = .005f;      // чтобы ткань не протыкала вещь между точками
        private const float Cell = .025f;     // из каждой клетки ткани берётся одна, самая выпуклая точка
        private const float Grid = .012f;     // клетка нижней стороны вещи
        private const float Reach = .14f;     // ткань дальше этого под вещь не заедет, как бы герой ни крутился
        private const float MaxTilt = .3f;    // тангенс наклона вещи вперёд-назад
        private const float TiltSpeed = 14f;
        private const float ChestShare = .6f; // остальное — поясница: с винтовкой плечи стоят боком к тазу, вещь между ними

        private struct Corner
        {
            public Vector3 at;
            public int a, b, c, d;
            public Vector4 weight;
        }

        private struct Point
        {
            public int a, b, c;       // вершины треугольника ткани
            public Vector3 share;     // доля каждой
        }

        /// <summary>Ткань одной сетки: точки на её поверхности со стороны спины.</summary>
        private sealed class Cloth
        {
            public Transform[] bones;
            public Matrix4x4[] bind, now;
            public bool[] used;
            public Corner[] all; // только пока собираем
            public readonly List<Corner> corners = new List<Corner>();
            public Vector3[] places;
            public readonly List<Point> points = new List<Point>();
        }

        private readonly Animator animator;
        private readonly Transform chest, spine, hips;
        private readonly HeroWear wear;
        private readonly HashSet<Transform> trunk = new HashSet<Transform>(), legs = new HashSet<Transform>();
        private readonly List<Cloth> cloths = new List<Cloth>();
        private readonly List<Vector2> heights = new List<Vector2>(); // высота на спине и насколько ткань подпирает
        private readonly Dictionary<Vector2Int, float> under = new Dictionary<Vector2Int, float>(); // нижняя сторона вещи
        private MeleeWeaponData weapon;
        private int version = -1, frame = -1;
        private Pose last;
        private Quaternion chestToBack, spineToBack; // оси спины в осях костей
        private float tilt, middle;
        private bool settled;

        public BackRest(Animator animator, Transform chest, HeroWear wear)
        {
            this.animator = animator;
            this.chest = chest;
            this.wear = wear;
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Know(trunk, HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck,
                HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder);
            Know(legs, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg);
        }

        private void Know(HashSet<Transform> set, params HumanBodyBones[] bones)
        {
            foreach (HumanBodyBones bone in bones)
            {
                Transform found = animator.GetBoneTransform(bone);
                if (found) set.Add(found);
            }
        }

        /// <summary>Оси спины сейчас: x — вправо, y — вверх, z — к груди.</summary>
        public Quaternion Axes => Quaternion.Slerp(spine.rotation * spineToBack, chest.rotation * chestToBack, ChestShare);

        /// <summary>Где сейчас лежит оружие.</summary>
        public Pose Place(MeleeWeaponData data)
        {
            if (frame == Time.frameCount && data == weapon && wear.Version == version) return last; // ножны и клинок лежат вместе
            frame = Time.frameCount;
            if (wear.Version != version || data != weapon)
            {
                Lay(data);
                Dress(data);
            }
            Quaternion back = Axes, inverse = Quaternion.Inverse(back);
            Vector3 origin = chest.position, place = data.backPosition;
            Quaternion turn = Quaternion.Euler(data.backRotation);

            heights.Clear();
            foreach (Cloth cloth in cloths)
            {
                for (int i = 0; i < cloth.now.Length; i++)
                {
                    if (cloth.used[i]) cloth.now[i] = cloth.bones[i].localToWorldMatrix * cloth.bind[i];
                }
                for (int i = 0; i < cloth.places.Length; i++)
                {
                    Corner corner = cloth.corners[i];
                    Vector3 world = cloth.now[corner.a].MultiplyPoint3x4(corner.at) * corner.weight.x;
                    if (corner.weight.y > 0f) world += cloth.now[corner.b].MultiplyPoint3x4(corner.at) * corner.weight.y;
                    if (corner.weight.z > 0f) world += cloth.now[corner.c].MultiplyPoint3x4(corner.at) * corner.weight.z;
                    if (corner.weight.w > 0f) world += cloth.now[corner.d].MultiplyPoint3x4(corner.at) * corner.weight.w;
                    cloth.places[i] = inverse * (world - origin);
                }
                foreach (Point point in cloth.points)
                {
                    Vector3 p = cloth.places[point.a] * point.share.x + cloth.places[point.b] * point.share.y + cloth.places[point.c] * point.share.z;
                    if (under.TryGetValue(At(p), out float low)) heights.Add(new Vector2(p.y, low - p.z + Gap));
                }
            }
            if (heights.Count == 0) return last = new Pose(origin + back * place, back * turn);

            // Прямая, которая опирается на ткань и лежит к ней ближе всего под серединой вещи
            float from = -MaxTilt, to = MaxTilt;
            for (int i = 0; i < 14; i++)
            {
                float a = Mathf.Lerp(from, to, 1f / 3f), b = Mathf.Lerp(from, to, 2f / 3f);
                if (Lift(a) + a * middle < Lift(b) + b * middle) to = b;
                else from = a;
            }
            float want = (from + to) * .5f;
            tilt = settled ? Mathf.Lerp(tilt, want, 1f - Mathf.Exp(-TiltSpeed * Time.deltaTime)) : want;
            settled = true;
            Quaternion lean = Quaternion.AngleAxis(-Mathf.Atan(tilt) * Mathf.Rad2Deg, Vector3.right);
            return last = new Pose(origin + back * (lean * place + Vector3.back * Lift(tilt)), back * (lean * turn));
        }

        private static Vector2Int At(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / Grid), Mathf.FloorToInt(p.y / Grid));

        // На сколько отодвинуть вещь с таким наклоном, чтобы она только касалась ткани
        private float Lift(float slope)
        {
            float lift = float.NegativeInfinity;
            foreach (Vector2 h in heights) lift = Mathf.Max(lift, h.y - slope * h.x);
            return lift;
        }

        /// <summary>Взяли другое оружие: его нижняя сторона по клеткам, с запасом в клетку вокруг.</summary>
        private void Lay(MeleeWeaponData data)
        {
            weapon = data;
            under.Clear();
            Quaternion turn = Quaternion.Euler(data.backRotation);
            float top = float.NegativeInfinity, bottom = float.PositiveInfinity;
            foreach (Vector3 point in data.backPoints)
            {
                Vector3 p = data.backPosition + turn * point;
                top = Mathf.Max(top, p.y);
                bottom = Mathf.Min(bottom, p.y);
                Vector2Int cell = At(p);
                for (int x = -1; x <= 1; x++)
                {
                    for (int y = -1; y <= 1; y++)
                    {
                        var key = new Vector2Int(cell.x + x, cell.y + y);
                        if (!under.TryGetValue(key, out float known) || p.z > known) under[key] = p.z;
                    }
                }
            }
            middle = (Mathf.Min(top, .2f) + Mathf.Max(bottom, -.3f)) * .5f; // середина той части, под которой есть спина
        }

        /// <summary>Переоделись или сменили оружие: собрать точки ткани под вещью и рядом с ней.</summary>
        private void Dress(MeleeWeaponData data)
        {
            version = wear.Version;
            settled = false;
            cloths.Clear();
            var best = new Dictionary<(Vector2Int, Transform), (float depth, Cloth cloth, Point point)>();
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin == wear.Body) Collect(wear.Whole, skin, best);
            }
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (wear.Wears(skin)) Collect(skin.sharedMesh, skin, best);
            }
            var known = new Dictionary<(Cloth, int), int>();
            Quaternion turn = Quaternion.Euler(data.backRotation);
            foreach (var pair in best)
            {
                Vector2 at = ((Vector2)pair.Key.Item1 + Vector2.one * .5f) * Cell;
                if (!System.Array.Exists(data.backPoints, p => ((Vector2)(data.backPosition + turn * p) - at).sqrMagnitude < Reach * Reach)) continue;
                var found = pair.Value;
                Cloth cloth = found.cloth;
                if (!cloths.Contains(cloth)) cloths.Add(cloth);
                int Corner(int vertex)
                {
                    if (known.TryGetValue((cloth, vertex), out int index)) return index;
                    Corner corner = cloth.all[vertex];
                    cloth.used[corner.a] = true;
                    if (corner.weight.y > 0f) cloth.used[corner.b] = true;
                    if (corner.weight.z > 0f) cloth.used[corner.c] = true;
                    if (corner.weight.w > 0f) cloth.used[corner.d] = true;
                    cloth.corners.Add(corner);
                    return known[(cloth, vertex)] = cloth.corners.Count - 1;
                }
                Point p = found.point;
                cloth.points.Add(new Point { a = Corner(p.a), b = Corner(p.b), c = Corner(p.c), share = p.share });
            }
            foreach (Cloth cloth in cloths)
            {
                cloth.places = new Vector3[cloth.corners.Count];
                cloth.all = null;
            }
        }

        private Quaternion restBack; // спина в позе, в которой сшита сетка
        private Vector3 restChest;
        private float restHips, size;

        private void Collect(Mesh mesh, SkinnedMeshRenderer skin, Dictionary<(Vector2Int, Transform), (float, Cloth, Point)> best)
        {
            Transform[] bones = skin.bones;
            Matrix4x4[] bind = mesh.bindposes;
            if (skin == wear.Body)
            {
                Matrix4x4 Rest(Transform bone) => bind[System.Array.IndexOf(bones, bone)].inverse;
                Vector3 Where(HumanBodyBones bone) => Rest(animator.GetBoneTransform(bone)).GetColumn(3);
                restChest = Rest(chest).GetColumn(3);
                Vector3 up = restChest - (Vector3)Rest(hips).GetColumn(3);
                Vector3 across = Where(HumanBodyBones.RightUpperArm) - Where(HumanBodyBones.LeftUpperArm);
                restBack = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.Cross(across, up), up), up);
                chestToBack = Quaternion.Inverse(Rest(chest).rotation) * restBack;
                spineToBack = Quaternion.Inverse(Rest(spine).rotation) * restBack;
                size = chest.lossyScale.x / Rest(chest).lossyScale.x;
                restHips = -up.magnitude * size;
            }
            Quaternion inverse = Quaternion.Inverse(restBack);
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            var cloth = new Cloth { bones = bones, bind = bind, now = new Matrix4x4[bind.Length], used = new bool[bind.Length], all = new Corner[vertices.Length] };
            var places = new Vector3[vertices.Length];
            var fits = new bool[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight w = weights[i];
                Vector3 p = places[i] = inverse * (vertices[i] - restChest) * size;
                fits[i] = p.z < 0f && (trunk.Contains(bones[w.boneIndex0]) || legs.Contains(bones[w.boneIndex0]) && p.y > restHips - .2f);
                cloth.all[i] = new Corner
                {
                    at = vertices[i], a = w.boneIndex0, b = w.boneIndex1, c = w.boneIndex2, d = w.boneIndex3,
                    weight = new Vector4(w.weight0, w.weight1, w.weight2, w.weight3),
                };
            }
            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (!fits[a] || !fits[b] || !fits[c]) continue;
                float longest = Mathf.Max((places[a] - places[b]).magnitude, (places[b] - places[c]).magnitude, (places[c] - places[a]).magnitude);
                int steps = Mathf.Clamp(Mathf.CeilToInt(longest / (Cell * .6f)), 1, 20);
                for (int x = 0; x <= steps; x++)
                {
                    for (int y = 0; y <= steps - x; y++)
                    {
                        var share = new Vector3(steps - x - y, x, y) / steps;
                        Vector3 p = places[a] * share.x + places[b] * share.y + places[c] * share.z;
                        // Своя точка у каждой кости: на бегу штаны и куртка ходят врозь
                        var cell = (new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), bones[weights[a].boneIndex0]);
                        if (best.TryGetValue(cell, out var known) && known.Item1 <= p.z) continue;
                        best[cell] = (p.z, cloth, new Point { a = a, b = b, c = c, share = share });
                    }
                }
            }
        }
    }
}
