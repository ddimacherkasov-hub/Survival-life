using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Предупреждение на земле перед ударом босса: красный круг, внутри которого растёт заливка.
    /// Когда заливка дошла до края — удар. Создаётся через <see cref="Spawn"/>.
    /// </summary>
    public class TelegraphMarker : MonoBehaviour
    {
        private Transform outer;
        private Transform inner;
        private float radius;
        private float startTime;
        private float duration;
        private Transform follow;
        private bool isLine;
        private float lineLength;
        private float lineWidth;

        /// <param name="followTarget">Если задан — круг едет за этим объектом (например, топот вокруг босса).</param>
        public static TelegraphMarker Spawn(Vector3 position, float radius, float duration, Material material,
            Transform followTarget = null)
        {
            var go = new GameObject("Telegraph");
            go.transform.position = new Vector3(position.x, 0.03f, position.z);
            var marker = go.AddComponent<TelegraphMarker>();
            marker.Init(radius, duration, material, followTarget);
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
            var go = new GameObject("TelegraphLine");
            go.transform.position = new Vector3(start.x, 0.03f, start.z);
            go.transform.rotation = Quaternion.LookRotation(direction.normalized);
            var marker = go.AddComponent<TelegraphMarker>();
            marker.isLine = true;
            marker.lineLength = Mathf.Max(0.5f, length);
            marker.lineWidth = width;
            marker.duration = Mathf.Max(0.05f, duration);
            marker.startTime = Time.time;
            marker.outer = marker.CreateStrip("Outer", 0f, material, new Color(0.9f, 0.1f, 0.1f));
            marker.outer.localPosition = new Vector3(0f, 0f, marker.lineLength * 0.5f);
            marker.outer.localScale = new Vector3(width, 0.01f, marker.lineLength);
            marker.inner = marker.CreateStrip("Inner", 0.01f, material, new Color(1f, 0.35f, 0.2f));
            marker.inner.localScale = new Vector3(width * 0.85f, 0.01f, 0.01f);
            return marker;
        }

        private Transform CreateStrip(string stripName, float height, Material material, Color color)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = stripName;
            Destroy(strip.GetComponent<Collider>());
            strip.transform.SetParent(transform, false);
            strip.transform.localPosition = new Vector3(0f, height, 0f);
            var rend = strip.GetComponent<Renderer>();
            if (material != null)
            {
                rend.sharedMaterial = material;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            rend.SetPropertyBlock(block);
            return strip.transform;
        }

        private void Init(float markerRadius, float markerDuration, Material material, Transform followTarget)
        {
            radius = markerRadius;
            duration = Mathf.Max(0.05f, markerDuration);
            startTime = Time.time;
            follow = followTarget;

            outer = CreateDisc("Outer", 0f, material, new Color(0.9f, 0.1f, 0.1f));
            outer.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            inner = CreateDisc("Inner", 0.01f, material, new Color(1f, 0.35f, 0.2f));
            inner.localScale = new Vector3(0.01f, 0.01f, 0.01f);
        }

        private Transform CreateDisc(string discName, float height, Material material, Color color)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = discName;
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(transform, false);
            disc.transform.localPosition = new Vector3(0f, height, 0f);
            var rend = disc.GetComponent<Renderer>();
            if (material != null)
            {
                rend.sharedMaterial = material;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            rend.SetPropertyBlock(block);
            return disc.transform;
        }

        private void Update()
        {
            if (follow != null)
            {
                transform.position = new Vector3(follow.position.x, 0.03f, follow.position.z);
            }

            float t = (Time.time - startTime) / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            if (isLine)
            {
                float len = lineLength * t;
                inner.localPosition = new Vector3(0f, 0.01f, len * 0.5f);
                inner.localScale = new Vector3(lineWidth * 0.85f, 0.01f, len);
                return;
            }

            float size = radius * 2f * t;
            inner.localScale = new Vector3(size, 0.01f, size);
        }
    }
}
