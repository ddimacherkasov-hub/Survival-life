using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Quests;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Фонарь героя ночью: светит туда, куда он смотрит, и немного вокруг. Стены и машины луч останавливают —
    /// докуда видно, меряют лучи физики. Сам свет считают шейдеры (Art/Shaders/HeroLamp.hlsl), источник света не тратится.
    /// Враги на фонарь не реагируют.
    /// </summary>
    public class HeroLamp : MonoBehaviour
    {
        private const int Rays = 32; // как HERO_LAMP_RAYS в шейдере
        private const float Height = 1.35f;
        private const float Behind = 0.9f; // настолько свет заходит за край преграды: освещён сам предмет, а за ним темно
        private const float TurnSmooth = 0.05f;

        private static readonly int PosId = Shader.PropertyToID("_SLLampPos");
        private static readonly int DirId = Shader.PropertyToID("_SLLampDir");
        private static readonly int ColorId = Shader.PropertyToID("_SLLampColor");
        private static readonly int ReachId = Shader.PropertyToID("_SLLampReach");

        private readonly float[] reach = new float[Rays];
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly Dictionary<Collider, bool> blocks = new Dictionary<Collider, bool>();
        private bool odd;
        private bool measured;
        private Transform hero;
        private RaidConditionSettings settings;
        private float range; // с фонарём Тома дальше
        private float full, cover = 1f;
        private float yaw;
        private float yawSpeed;

        /// <summary>Прикрыт рукой: доля обычной дальности. 1 — светит как всегда.</summary>
        public float Shade { get; set; } = 1f;

        public void Setup(Transform target, RaidConditionSettings conditionSettings)
        {
            hero = target;
            settings = conditionSettings;
            range = full = settings.lampRange * (1f + LastingGifts.Value(LastingGifts.TomLamp));
            yaw = hero.eulerAngles.y;
        }

        private void LateUpdate()
        {
            if (hero == null)
            {
                return;
            }
            cover = Mathf.MoveTowards(cover, Shade, Time.deltaTime);
            range = full * cover;
            yaw = Mathf.SmoothDampAngle(yaw, hero.eulerAngles.y, ref yawSpeed, TurnSmooth);
            Vector3 lamp = new Vector3(hero.position.x, Ground + Height, hero.position.z);
            float half = settings.lampAngle * 0.5f;
            odd = !odd;
            for (int i = odd && measured ? 1 : 0; i < Rays; i += measured ? 2 : 1) // по половине лучей за кадр — дешевле
            {
                Vector3 way = Quaternion.Euler(0f, yaw + Mathf.Lerp(-half, half, i / (Rays - 1f)), 0f) * Vector3.forward;
                reach[i] = Reach(lamp, way) + Behind;
            }
            measured = true;
            Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Shader.SetGlobalVector(PosId, new Vector4(lamp.x, lamp.y, lamp.z, range));
            Shader.SetGlobalVector(DirId, new Vector4(ahead.x, ahead.z, half * Mathf.Deg2Rad, settings.lampHalo.x));
            Color color = settings.lampColor;
            Shader.SetGlobalVector(ColorId, new Vector4(color.r, color.g, color.b, settings.lampHalo.y));
            Shader.SetGlobalFloatArray(ReachId, reach);
        }

        /// <summary>Докуда светло в эту сторону. Живые свет не загораживают: иначе вплотную к стае фонарь бы пропадал.</summary>
        private float Reach(Vector3 lamp, Vector3 way)
        {
            float best = range;
            int count = Physics.RaycastNonAlloc(lamp, way, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance < best && Blocks(hits[i].collider))
                {
                    best = hits[i].distance;
                }
            }
            return best;
        }

        private bool Blocks(Collider body)
        {
            if (!blocks.TryGetValue(body, out bool blocking))
            {
                blocking = body.GetComponentInParent<NavMeshAgent>() == null;
                blocks[body] = blocking;
            }
            return blocking;
        }

        /// <summary>Высота земли под героем: точка героя — середина капсулы.</summary>
        private float Ground => hero.TryGetComponent(out CharacterController body) ? body.bounds.min.y : hero.position.y;

        private void OnDisable() => Shader.SetGlobalVector(PosId, Vector4.zero);
    }
}
