using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Таран — особый сильный зомби последней волны «Последнего рубежа». Ходит и бьёт обычный <see cref="ZombieAI"/>, забор ломает
    /// в разы быстрее прочих (урон забору считается от здоровья). Сверх этого ревёт: после рёва он и все зомби рядом бегут быстрее.
    /// Анимации — готовые клипы (аниматор собирает Survival Life → Last Stand → Build).
    /// </summary>
    [RequireComponent(typeof(ZombieAI))]
    public class StandBoss : MonoBehaviour
    {
        [Tooltip("Рёв: секунды до пика — в этот момент остальные срываются с места")]
        [SerializeField] private float roarWindup = 0.9f;
        [Tooltip("Сколько всего стоит, пока ревёт")]
        [SerializeField] private float roarSeconds = 1.9f;
        [SerializeField] private float firstRoar = 2.5f;
        [SerializeField] private float cooldown = 15f;
        [SerializeField] private float callRadius = 26f;
        [SerializeField] private float rushSpeed = 1.45f;
        [SerializeField] private float rushSeconds = 5f;
        [Tooltip("Осталась половина здоровья — ревёт чаще: пауза короче во столько раз")]
        [SerializeField] private float enragedPause = 0.6f;

        private ZombieAI zombie;
        private Health health;
        private CharacterVisual visual;
        private float nextRoar;
        private float callAt = -1f;
        private float freeAt = -1f;

        public Health Health => health;
        public bool IsAlive => health != null && health.IsAlive;
        public string NameKey => zombie.Data.nameKey;
        public bool IsRoaring => freeAt > 0f;

        private void Awake()
        {
            zombie = GetComponent<ZombieAI>();
            health = GetComponent<Health>();
            nextRoar = Time.time + firstRoar;
        }

        private void Update()
        {
            if (!IsAlive)
            {
                return;
            }
            if (callAt > 0f && Time.time >= callAt)
            {
                callAt = -1f;
                Call();
            }
            if (freeAt > 0f)
            {
                if (Time.time >= freeAt)
                {
                    freeAt = -1f;
                    zombie.Root(false);
                }
                return;
            }
            if (Time.time >= nextRoar)
            {
                Roar();
            }
        }

        private void Roar()
        {
            bool enraged = health.Current < health.Max * 0.5f;
            nextRoar = Time.time + cooldown * (enraged ? enragedPause : 1f);
            callAt = Time.time + roarWindup;
            freeAt = Time.time + roarSeconds;
            zombie.Root(true);
            if (visual == null)
            {
                visual = GetComponent<CharacterVisual>();
            }
            if (visual != null)
            {
                visual.Action("Roar", roarWindup);
            }
            SoundPlayer.PlayFirstAt(transform.position, "stand_boss_roar", "roadman_roar");
        }

        /// <summary>Пик рёва: все рядом срываются с места.</summary>
        private void Call()
        {
            EffectPool.Impact(transform.position + Vector3.down * 0.8f, Vector3.up, null);
            foreach (ZombieAI other in FindObjectsByType<ZombieAI>())
            {
                Vector3 to = other.transform.position - transform.position;
                to.y = 0f;
                if (!other.IsDead && to.sqrMagnitude < callRadius * callRadius)
                {
                    other.ApplyHaste(rushSpeed, rushSeconds);
                }
            }
        }
    }
}
