using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Участок на базе: место под одну постройку. Плита-подложка + (если построено) коробка-заглушка.
    /// Участки расставляет генератор сцены базы (BaseSceneBuilder), id участка идёт в сохранение — не менять.
    /// Постройка ставится только на участок своего типа (<see cref="BuildingData.lotSize"/>).
    /// </summary>
    public class BuildingLot : MonoBehaviour
    {
        [Tooltip("Уникальный id участка латиницей (lot_large_1...). Используется в сохранениях — не менять!")]
        [SerializeField] private string id = "lot";
        [SerializeField] private LotSize size = LotSize.Small;
        [Tooltip("Размер участка по X и Z в метрах")]
        [SerializeField] private Vector2 footprint = new Vector2(4f, 4f);

        [Header("Старт (пока нет сохранения построек)")]
        [Tooltip("Что стоит на участке с начала игры (дом, склад). Пусто — участок свободен")]
        [SerializeField] private BuildingData startBuilding;

        [Header("Вид")]
        [SerializeField] private Renderer plate;
        [Tooltip("Материал коробок-заглушек построек (цвет берётся из BuildingData.prototypeColor)")]
        [SerializeField] private Material buildingMaterial;
        [SerializeField] private Color freeColor = new Color(0.78f, 0.72f, 0.55f);
        [SerializeField] private Color builtColor = new Color(0.45f, 0.42f, 0.36f);
        [SerializeField] private Color selectedColor = new Color(1f, 0.85f, 0.25f);

        private MaterialPropertyBlock block;
        private GameObject visual;
        private bool selected;

        public string Id => id;
        public LotSize Size => size;
        public Vector2 Footprint => footprint;
        public BuildingData Building { get; private set; }
        public int Level { get; private set; }
        public bool IsEmpty => Building == null;

        /// <summary>Центр участка на земле — сюда наводится камера.</summary>
        public Vector3 Center => transform.position;

        private void Start()
        {
            if (startBuilding != null && IsEmpty)
            {
                SetBuilding(startBuilding, 1);
            }
            RefreshPlate();
        }

        public bool CanHost(BuildingData data)
        {
            return data != null && data.lotSize == size;
        }

        /// <summary>Ставит постройку указанного уровня (null — очистить участок).</summary>
        public void SetBuilding(BuildingData data, int level)
        {
            if (data != null && !CanHost(data))
            {
                Debug.LogWarning($"[BuildingLot] {data.id} нельзя ставить на участок {id} ({size})", this);
                return;
            }

            Building = data;
            Level = data != null ? Mathf.Clamp(level, 1, Mathf.Max(1, data.MaxLevel)) : 0;
            RebuildVisual();
            RefreshPlate();
        }

        public void SetSelected(bool value)
        {
            selected = value;
            RefreshPlate();
        }

        private void RebuildVisual()
        {
            if (visual != null)
            {
                Destroy(visual);
                visual = null;
            }
            if (Building == null)
            {
                return;
            }

            // Заглушка: коробка чуть меньше участка, растёт с уровнем. Позже — модель из meshy.ai.
            visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Building_" + Building.id;
            visual.transform.SetParent(transform, false);
            float height = Mathf.Max(0.2f, Building.prototypeHeight) * (1f + 0.15f * (Level - 1));
            visual.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            visual.transform.localScale = new Vector3(footprint.x * 0.8f, height, footprint.y * 0.8f);

            var renderer = visual.GetComponent<Renderer>();
            if (buildingMaterial != null)
            {
                renderer.sharedMaterial = buildingMaterial;
            }
            SetColor(renderer, Building.prototypeColor);
        }

        private void RefreshPlate()
        {
            if (plate == null)
            {
                return;
            }
            Color color = selected ? selectedColor : IsEmpty ? freeColor : builtColor;
            SetColor(plate, color);
        }

        private void SetColor(Renderer target, Color color)
        {
            block ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color); // URP/Lit
            block.SetColor("_Color", color);     // запасной Standard
            target.SetPropertyBlock(block);
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(string lotId, LotSize lotSize, Vector2 lotFootprint, Renderer plateRenderer,
            Material material, BuildingData start)
        {
            id = lotId;
            size = lotSize;
            footprint = lotFootprint;
            plate = plateRenderer;
            buildingMaterial = material;
            startBuilding = start;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = size == LotSize.Large ? new Color(1f, 0.6f, 0.2f)
                : size == LotSize.Perimeter ? new Color(0.9f, 0.3f, 0.3f) : new Color(0.3f, 0.8f, 1f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.05f, new Vector3(footprint.x, 0.1f, footprint.y));
        }
#endif
    }
}
