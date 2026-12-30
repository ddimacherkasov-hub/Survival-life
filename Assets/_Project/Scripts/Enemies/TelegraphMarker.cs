using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Предупреждение на земле перед ударом: полупрозрачная зона с ярким краем, внутри растёт заливка.
    /// Когда заливка дошла до края — удар. Край зоны — ровно радиус удара. Вид — шейдер SurvivalLife/AttackZone
    /// (материал M_Proto_Telegraph, меню Survival Life → Effects → Create Attack Zones).
    /// Создаётся через <see cref="Spawn"/>, <see cref="SpawnLine"/>, <see cref="SpawnCracks"/>.
    /// </summary>
    public class TelegraphMarker : MonoBehaviour
    {
        private const float Height = 0.04f;

        private static readonly int ZoneId = Shader.PropertyToID("_Zone");
        private static readonly int KindId = Shader.PropertyToID("_Kind");
        private static readonly int InnerId = Shader.PropertyToID("_Inner");
        private static readonly int CracksId = Shader.PropertyToID("_Cracks");

        private enum Kind
        {
            Circle = 0,
            Line = 1,
            Cracks = 3, // 2 — метка цели, UI/AimTargetMarker
            Ring = 4,   // круг с безопасной серединой
        }

        private Kind kind;
        private Vector2 half; // половина ширины и длины, м
        private float startTime;
        private float duration;
        private Transform follow;
        private Renderer zone;
        private MaterialPropertyBlock block;

        /// <param name="followTarget">Если задан — круг едет за этим объектом (например, топот вокруг босса).</param>
        /// <param name="cracks">Под заливкой расходятся трещины (удар по земле).</param>
        public static TelegraphMarker Spawn(Vector3 position, float radius, float duration, Material material,
            Transform followTarget = null, bool cracks = false)
        {
            TelegraphMarker marker = Create("Telegraph", position, Kind.Circle, new Vector2(radius, radius), duration,
                material, cracks);
            marker.follow = followTarget;
            return marker;
        }

        /// <summary>Кольцо: опасно между inner и outer, вплотную к боссу и дальше круга — нет.</summary>
        public static TelegraphMarker SpawnRing(Vector3 position, float inner, float outer, float duration, Material material)
        {
            TelegraphMarker marker = Create("TelegraphRing", position, Kind.Ring, new Vector2(outer, outer), duration, material, false);
            marker.block.SetFloat(InnerId, inner);
            marker.Show(0f);
            return marker;
        }

        /// <summary>
        /// Линия-предупреждение (рывок, крюк): от start в направлении dir, заливка растёт от начала к концу.
        /// </summary>
        public static TelegraphMarker SpawnLine(Vector3 start, Vector3 direction, float length, float width,
            float duration, Material material)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = Vector3.forward;
            }
            direction.Normalize();
            length = Mathf.Max(0.5f, length);
            TelegraphMarker marker = Create("TelegraphLine", start + direction * (length * 0.5f), Kind.Line,
                new Vector2(width * 0.5f, length * 0.5f), duration, material, false);
            marker.transform.rotation = Quaternion.LookRotation(direction);
            return marker;
        }

        /// <summary>Трещины на земле после удара: лежат и тают. Только вид, урона нет.</summary>
        public static TelegraphMarker SpawnCracks(Vector3 position, float radius, float duration, Material material) =>
            Create("GroundCracks", position, Kind.Cracks, new Vector2(radius, radius), duration, material, true);

        private static TelegraphMarker Create(string markerName, Vector3 position, Kind kind, Vector2 half,
            float duration, Material material, bool cracks)
        {
            // Видна только верхняя грань куба (остальные прячет шейдер)
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = markerName;
            Destroy(go.GetComponent<Collider>());
            go.transform.position = new Vector3(position.x, Height, position.z);
            go.transform.localScale = new Vector3(half.x * 2f, 0.01f, half.y * 2f);

            var marker = go.AddComponent<TelegraphMarker>();
            marker.kind = kind;
            marker.half = half;
            marker.duration = Mathf.Max(0.05f, duration);
            marker.startTime = Time.time;
            marker.zone = go.GetComponent<Renderer>();
            if (material != null)
            {
                marker.zone.sharedMaterial = material;
            }
            marker.zone.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marker.zone.receiveShadows = false;
            marker.block = new MaterialPropertyBlock();
            marker.block.SetFloat(KindId, (float)kind);
            marker.block.SetFloat(CracksId, cracks ? 1f : 0f);
            marker.Show(0f);
            return marker;
        }

        private void Show(float t)
        {
            float visible = kind == Kind.Cracks
                ? 1f - Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.6f)
                : Mathf.Clamp01((Time.time - startTime) / 0.08f + 0.35f);
            block.SetVector(ZoneId, new Vector4(half.x, half.y, t, visible));
            zone.SetPropertyBlock(block);
        }

        private void Update()
        {
            if (follow != null)
            {
                transform.position = new Vector3(follow.position.x, Height, follow.position.z);
            }

            float t = (Time.time - startTime) / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            Show(t);
        }
    }
}
