using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Цепь с крюком Мясника: вылетает из руки, цепляет и возвращается (или идёт за пойманным героем). Только вид: урон и рывок
    /// уже посчитал <see cref="BossButcher"/>. Модель — Props/boss_chain.fbx: Chain — метр цепи вперёд, Hook — крюк, Star — звезда оглушения.
    /// </summary>
    public class HookChain : MonoBehaviour
    {
        private const float Life = 0.35f;
        private const float FlyPart = 0.25f; // доля времени на вылет, остальное — назад
        private const float ModelLength = 1.02f;

        private Transform[] links;
        private Transform hook;
        private Transform hand;
        private Vector3 start;
        private Vector3 end;
        private Transform caught;
        private float started;

        public static HookChain Create(GameObject parts, Material material, float maxLength)
        {
            MeshFilter link = FindPart(parts, "Chain");
            MeshFilter hookPart = FindPart(parts, "Hook");
            if (link == null || hookPart == null)
            {
                return null;
            }
            var chain = new GameObject("HookChain").AddComponent<HookChain>();
            chain.links = new Transform[Mathf.CeilToInt(maxLength) + 1];
            for (int i = 0; i < chain.links.Length; i++)
            {
                chain.links[i] = Part("Links", link, material, chain.transform);
            }
            chain.hook = Part("Hook", hookPart, material, chain.transform);
            chain.gameObject.SetActive(false);
            return chain;
        }

        public static MeshFilter FindPart(GameObject parts, string partName)
        {
            if (parts != null)
            {
                foreach (MeshFilter filter in parts.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.name == partName)
                    {
                        return filter;
                    }
                }
            }
            return null;
        }

        /// <summary>from — рука (null — точка start), to — докуда долетел крюк, target — кого поймал (null — промах).</summary>
        public void Throw(Transform from, Vector3 startPoint, Vector3 to, Transform target)
        {
            hand = from;
            start = startPoint;
            end = to;
            caught = target;
            started = Time.time;
            gameObject.SetActive(true);
            Layout(0f);
        }

        private void LateUpdate()
        {
            float t = (Time.time - started) / Life;
            if (t >= 1f)
            {
                gameObject.SetActive(false);
                return;
            }
            Layout(t);
        }

        private void Layout(float t)
        {
            Vector3 origin = hand != null ? hand.position : start;
            Vector3 tip;
            if (t < FlyPart)
            {
                tip = Vector3.Lerp(origin, end, Mathf.Clamp01(t / FlyPart + 0.15f));
            }
            else if (caught != null)
            {
                tip = caught.position + Vector3.up * 0.25f; // герой уже летит к Мяснику — крюк держит его
            }
            else
            {
                float back = (t - FlyPart) / (1f - FlyPart);
                tip = Vector3.Lerp(end, origin, back * back);
            }

            Vector3 line = tip - origin;
            float length = Mathf.Max(0.05f, line.magnitude);
            Quaternion look = Quaternion.LookRotation(line / length);
            int count = Mathf.Clamp(Mathf.RoundToInt(length), 1, links.Length);
            float step = length / count;
            for (int i = 0; i < links.Length; i++)
            {
                bool used = i < count;
                links[i].gameObject.SetActive(used);
                if (used)
                {
                    links[i].SetPositionAndRotation(origin + look * new Vector3(0f, 0f, step * i), look);
                    links[i].localScale = new Vector3(1f, 1f, step / ModelLength);
                }
            }
            hook.SetPositionAndRotation(tip, look);
        }

        private static Transform Part(string partName, MeshFilter source, Material material, Transform parent)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            // Модель в файле повёрнута — её поворот держит вложенный объект, а сама деталь смотрит вперёд
            var body = new GameObject("Mesh");
            body.transform.SetParent(go.transform, false);
            body.transform.localRotation = source.transform.localRotation;
            body.transform.localScale = source.transform.localScale;
            body.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var rend = body.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }
    }
}
