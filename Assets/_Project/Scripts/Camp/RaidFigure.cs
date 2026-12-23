using SurvivalLife.Enemies;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Рейдер в налёте на базу (<see cref="NightBattleView"/>) — 3D-модель вместо кубиков: идёт с оружием, целится и стреляет
    /// (часть отряда — с колена), бросает гранату рукой, падает от пули, убегает. Только вид: ходом боя заведует
    /// NightBattleView, исходом — RaiderController. Клипы ставит <see cref="RaiderBody"/>, тот же, что в рейдах.
    /// </summary>
    public class RaidFigure : MonoBehaviour
    {
        private const float KneelChance = 0.4f;
        private const float HurtChance = 0.4f;
        private const float TurnSpeed = 150f;
        private const float KickTime = 0.35f; // после выстрела ствол ещё смотрит туда, куда стрелял
        private const float ChestHeight = 1.2f;
        private const float SinkDelay = 3.5f;
        private const float SinkTime = 1.2f;

        private RaiderBody body;
        private Transform aim;       // куда смотрит ствол сейчас
        private Vector3 goal;        // цель следующего выстрела (точка на земле)
        private bool aimed;
        private float turnAt;
        private bool kneels;
        private bool hurt;
        private bool lies;
        private float lieTime;

        /// <summary>Дуло модели — отсюда трассер.</summary>
        public Vector3 Muzzle => body.Muzzle;
        /// <summary>Цель выстрела (точка на земле).</summary>
        public Vector3 Aim => goal;

        /// <summary>null — модели нет, рейдер остаётся на кубиках.</summary>
        public static RaidFigure Attach(GameObject root, RaiderData data)
        {
            if (data == null)
            {
                return null;
            }
            RaiderBody found = RaiderBody.Attach(CharacterVisual.Attach(root, data.skin, data.scale), data);
            if (found == null)
            {
                return null;
            }
            var figure = root.AddComponent<RaidFigure>();
            figure.body = found;
            figure.kneels = Random.value < KneelChance;
            figure.hurt = Random.value < HurtChance;
            figure.aim = new GameObject("Aim").transform;
            figure.aim.SetParent(root.transform.parent, false);
            return figure;
        }

        private void OnDestroy()
        {
            if (aim != null)
            {
                Destroy(aim.gameObject);
            }
        }

        /// <summary>Следующая цель: доворачивается к ней плавно, пока идёт пауза между выстрелами.</summary>
        public void AimAt(Vector3 point) => goal = new Vector3(point.x, 0f, point.z);

        public void Walk() => body.Set(false, false, false, false, null);

        /// <summary>Бежит в лагерь или прочь; часть отступающих ранена.</summary>
        public void Run(bool retreat) => body.Set(true, false, false, retreat && hurt, null);

        /// <summary>На позиции: доворачивается к цели и держит её на мушке.</summary>
        public void Hold(float dt)
        {
            Vector3 here = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 look = goal - here;
            if (look.sqrMagnitude > 0.01f)
            {
                Vector3 now = aimed ? aim.position - here : transform.forward;
                now.y = 0f;
                if (Time.time >= turnAt)
                {
                    now = Vector3.RotateTowards(now.normalized, look.normalized, TurnSpeed * Mathf.Deg2Rad * dt, 0f);
                }
                aimed = true;
                aim.position = here + now.normalized * Mathf.Max(3f, look.magnitude) + Vector3.up;
                transform.rotation = Quaternion.LookRotation(now);
            }
            body.Set(true, true, kneels, false, aim);
        }

        public void Shoot()
        {
            body.Shoot();
            turnAt = Time.time + KickTime;
        }

        public void Throw() => body.Throw();

        /// <summary>true один раз — граната вылетела из руки.</summary>
        public bool TakeGrenade() => body.TakeGrenade();

        /// <summary>Пуля задела и сдвинула: вздрагивает, но не считает сдвиг шагом.</summary>
        public void Flinch() => body.Flinch();

        /// <summary>Убит выстрелом с этой стороны.</summary>
        public void Die(Vector3 from) => body.Die(from);

        /// <summary>Бой о нём забыл: тело ещё лежит и потом уходит в землю.</summary>
        public void LeaveBody()
        {
            lies = true;
            Destroy(gameObject, SinkDelay + SinkTime);
        }

        private void Update()
        {
            if (!lies)
            {
                return;
            }
            lieTime += Time.deltaTime;
            if (lieTime > SinkDelay)
            {
                transform.position += Vector3.down * (0.8f / SinkTime * Time.deltaTime);
            }
        }

        /// <summary>Откуда бросает, пока граната ещё в руке (высота груди, как у выстрелов).</summary>
        public Vector3 Chest => transform.position + Vector3.up * ChestHeight;
    }
}
