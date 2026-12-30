using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Докуда долетает капля: вид сверху на место вокруг героя, где в каждой точке записана высота верхней поверхности — крыши,
    /// стены, мешков, машины. Читает её шейдер дождя. Рисуется при начале рейда и потом, только когда герой отошёл на
    /// <see cref="Step"/> метров, поэтому телефону почти ничего не стоит. Живые в карту не попадают.
    /// </summary>
    public sealed class RainTop
    {
        private const float Size = 64f;   // сторона карты, м: дождь идёт в 17 м от героя, плюс запас на Step
        private const int Pixels = 512;
        private const float Step = 11f;
        private const int OpaqueQueue = 2600; // наш реквизит стоит в 2501, прозрачное — от 3000
        private static readonly int MapId = Shader.PropertyToID("_RainTop");
        private static readonly int AreaId = Shader.PropertyToID("_RainTopArea");

        private readonly List<(MeshRenderer part, Rect area)> solid = new List<(MeshRenderer, Rect)>();
        private readonly List<Material> materials = new List<Material>();
        private readonly RenderTexture map;
        private readonly Material draw;
        private readonly CommandBuffer commands;
        private Vector2 center = new Vector2(float.MaxValue, 0f);

        /// <summary>Сколько предметов попало на карту в последний раз. Для проверок.</summary>
        public int LastDrawn { get; private set; }
        public RenderTexture Map => map;

        public RainTop()
        {
            var shader = Resources.Load<Shader>("Shaders/RainTop");
            if (shader == null || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf))
            {
                return; // дождь падает до земли, как раньше
            }
            draw = new Material(shader) { name = "RainTop" };
            map = new RenderTexture(Pixels, Pixels, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear) { name = "RainTop", filterMode = FilterMode.Point };
            commands = new CommandBuffer { name = "RainTop" };
            Collect();
        }

        /// <summary>Всё неподвижное и непрозрачное. У предметов с упрощёнными видами — второй по подробности.</summary>
        private void Collect()
        {
            var spare = new HashSet<Renderer>();
            foreach (LODGroup group in Object.FindObjectsByType<LODGroup>())
            {
                LOD[] lods = group.GetLODs();
                int use = Mathf.Min(1, lods.Length - 1);
                for (int i = 0; i < lods.Length; i++)
                {
                    if (i != use)
                    {
                        spare.UnionWith(lods[i].renderers);
                    }
                }
                if (use >= 0)
                {
                    spare.ExceptWith(lods[use].renderers);
                }
            }
            foreach (MeshRenderer part in Object.FindObjectsByType<MeshRenderer>())
            {
                if (spare.Contains(part) || part.sharedMaterial == null || part.sharedMaterial.renderQueue > OpaqueQueue ||
                    part.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() != null || part.GetComponentInParent<CharacterController>() != null)
                {
                    continue;
                }
                Bounds box = part.bounds;
                solid.Add((part, new Rect(box.min.x, box.min.z, box.size.x, box.size.z)));
            }
        }

        /// <summary>Звать каждый кадр: перерисует карту, только если герой ушёл далеко.</summary>
        public void Follow(Vector3 hero, Material rain)
        {
            var at = new Vector2(hero.x, hero.z);
            if (map == null || map.IsCreated() && (at - center).sqrMagnitude < Step * Step)
            {
                return;
            }
            center = at;
            var area = new Rect(at.x - Size * 0.5f, at.y - Size * 0.5f, Size, Size);
            var place = new Vector4(area.x, area.y, 1f / Size, 1f);
            draw.SetVector(AreaId, place);
            commands.Clear();
            commands.SetRenderTarget(map);
            commands.ClearRenderTarget(false, true, new Color(-100f, 0f, 0f, 0f));
            LastDrawn = 0;
            foreach ((MeshRenderer part, Rect box) in solid)
            {
                if (part == null || !box.Overlaps(area) || !part.enabled || !part.gameObject.activeInHierarchy)
                {
                    continue;
                }
                part.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                {
                    commands.DrawRenderer(part, draw, i, 0);
                }
                LastDrawn++;
            }
            Graphics.ExecuteCommandBuffer(commands);
            rain.SetTexture(MapId, map);
            rain.SetVector(AreaId, place);
        }

        public void Release()
        {
            commands?.Release();
            if (map != null)
            {
                map.Release();
                Object.Destroy(map);
            }
            if (draw != null)
            {
                Object.Destroy(draw);
            }
        }
    }
}
