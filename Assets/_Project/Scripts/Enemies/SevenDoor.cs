using SurvivalLife.Audio;
using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Стальная створка камеры в зале Седьмого. Пока висит на стене — он может её сорвать и кинуть. Упала — стоит в полу и
    /// закрывает героя: цепь в неё бьётся, но с одного удара и сносит.
    /// </summary>
    public class SevenDoor : MonoBehaviour
    {
        private const float Width = 1.9f, Height = 2.5f;

        /// <summary>Откуда её срывать: шаг от стены.</summary>
        public Vector3 Stand => transform.position + transform.forward * 1.9f;
        public bool Torn { get; private set; }

        public void Tear()
        {
            Torn = true;
            SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 0.5f);
            EffectPool.Impact(transform.position, transform.forward, null);
            gameObject.SetActive(false);
        }

        /// <summary>Створка упала сюда и осталась укрытием. from — откуда летела.</summary>
        public static SevenDoor Drop(GameObject model, Vector3 at, Vector3 from, float scale)
        {
            Vector3 face = from - at;
            face.y = 0f;
            Quaternion turn = Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward);
            var root = new GameObject("SevenCover");
            root.transform.SetPositionAndRotation(new Vector3(at.x, 0f, at.z), turn);
            Transform look = Instantiate(model, root.transform).transform;
            // Встала на бок и ушла углом в пол: низкая широкая плита
            look.localPosition = new Vector3(0f, 0.72f * scale, 0f);
            look.localRotation = Quaternion.Euler(-11f, 0f, 90f + Random.Range(-7f, 7f));
            look.localScale = Vector3.one * scale;
            foreach (Collider c in look.GetComponentsInChildren<Collider>())
            {
                Destroy(c);
            }
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.85f * scale, 0f);
            box.size = new Vector3(Height * scale * 0.96f, 1.7f * scale, 0.35f);
            var hole = root.AddComponent<NavMeshObstacle>();
            hole.center = box.center;
            hole.size = box.size;
            hole.carving = true;
            EffectPool.Stomp(root.transform.position, 1.6f);
            SoundPlayer.PlayAt("hit_metal", root.transform.position, 1f, 0.6f);
            return root.AddComponent<SevenDoor>();
        }

        /// <summary>Укрытие снесли.</summary>
        public void Smash()
        {
            for (int i = 0; i < 4; i++)
            {
                EffectPool.Impact(transform.position + transform.right * Random.Range(-1f, 1f) + Vector3.up * Random.Range(0.2f, 1.4f), Vector3.up, null);
            }
            EffectPool.Stomp(transform.position, 1.2f);
            SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 0.7f);
            Destroy(gameObject);
        }
    }
}
