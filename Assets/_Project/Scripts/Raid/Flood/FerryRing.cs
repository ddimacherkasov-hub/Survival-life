using SurvivalLife.Audio;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Спасательный круг Паромщика на герое: бежать нельзя, пока не сорвёшь. Сорвать — постоять (стрелять при этом можно).
    /// Сам спадает через <see cref="Longest"/> секунд.
    /// </summary>
    public class FerryRing : MonoBehaviour
    {
        private const float Longest = 9f, Speed = 0.38f;

        private PlayerMovement hero;
        private Transform ring;
        private float need, still, until;

        /// <summary>Сколько сорвано, 0…1.</summary>
        public float Progress => need > 0f ? Mathf.Clamp01(still / need) : 1f;

        public static FerryRing Catch(PlayerMovement hero, GameObject model, float seconds)
        {
            if (hero.TryGetComponent(out FerryRing old))
            {
                return old; // второй круг поверх первого не лезет
            }
            var made = hero.gameObject.AddComponent<FerryRing>();
            made.hero = hero;
            made.need = seconds;
            made.until = Time.time + Longest;
            if (model != null)
            {
                made.ring = Instantiate(model).transform;
            }
            hero.Snare = Speed;
            SoundPlayer.PlayAt("hit_flesh", hero.transform.position, 1f, 0.7f);
            RaidNotice.Show(Loc.Get("ui.raid.ferry_ring"), 3.5f);
            return made;
        }

        private void LateUpdate()
        {
            still = hero.IsMoving ? Mathf.Max(0f, still - Time.deltaTime) : still + Time.deltaTime;
            if (ring != null)
            {
                Vector3 at = hero.transform.position;
                float shake = hero.IsMoving ? 0f : Mathf.Sin(Time.time * 26f) * 9f * Progress;
                ring.SetPositionAndRotation(at + Vector3.up * (0.05f + 0.75f * Progress), Quaternion.Euler(shake, Time.time * 40f, 8f + shake));
            }
            if (still >= need || Time.time >= until)
            {
                Destroy(this);
            }
        }

        private void OnDestroy()
        {
            if (hero != null)
            {
                hero.Snare = 1f;
            }
            if (ring != null)
            {
                Destroy(ring.gameObject);
            }
        }
    }
}
