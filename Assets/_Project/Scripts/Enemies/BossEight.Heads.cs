using System;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>Головы Восьмого: передняя (седая, Хейл) хватает, левая плюётся, правая зовёт хор.</summary>
    public enum EightHead { Front, Left, Right }

    /// <summary>
    /// Три головы Восьмого, у каждой своё здоровье. Пуля летит на высоте пояса, поэтому голову выбирает прицел (<see cref="IAimParts"/>):
    /// мышью — та, на которую навёл, на телефоне и без мыши — та, что сейчас готовит удар (она светится), иначе ближняя целая.
    /// Расстрелял голову — она повисла, и её удара нет <see cref="headRest"/> секунд; с каждым разом она очухивается быстрее. Урон по голове идёт и в общее здоровье.
    /// </summary>
    public partial class BossEight : IAimParts
    {
        /// <summary>Одна голова. Здоровье — в долях от всей туши, поэтому растёт и с уровнем опасности.</summary>
        public sealed class Head
        {
            public float Max, Health, BackAt, RestSeconds;
            public int Knocks;
            public bool IsOut => Health <= 0f;
            public float Share => Max > 0f ? Mathf.Clamp01(Health / Max) : 0f;
            /// <summary>Сколько секунд ещё висеть.</summary>
            public float Rest => IsOut ? Mathf.Max(0f, BackAt - Time.time) : 0f;
        }

        [Header("Головы")]
        [Tooltip("Здоровье одной головы — доля всего здоровья")]
        [SerializeField] private float headShare = 0.065f;
        [SerializeField] private float headRest = 20f;
        [Tooltip("Каждый следующий раз голова висит на столько секунд меньше")]
        [SerializeField] private float headRestDrop = 4f;
        [SerializeField] private float headRestMin = 9f;
        [Tooltip("Голову, которая готовит удар, сбить легче")]
        [SerializeField] private float actingMultiplier = 1.5f;
        [Tooltip("Насколько близко к голове на экране должен быть прицел мыши, м")]
        [SerializeField] private float pickRadius = 0.75f;

        private static readonly Color[] HeadColors = { new Color(1f, 0.20f, 0.14f), new Color(0.45f, 1f, 0.20f), new Color(0.78f, 0.45f, 1f) };

        private readonly Head[] heads = { new Head(), new Head(), new Head() };
        private DamageType lastType;
        private EightHead? acting, picked;
        private float pickedUntil;
        private NightLamps night;
        private int glow = -1;
        private const int GlowGroup = 9;

        /// <summary>Голову выбили или она очнулась.</summary>
        public event Action<EightHead, bool> HeadChanged;
        public Head HeadAt(EightHead head) => heads[(int)head];
        /// <summary>Какая голова сейчас готовит удар.</summary>
        public EightHead? Acting => acting;
        /// <summary>По какой голове придётся следующая пуля.</summary>
        public EightHead? Aimed => picked.HasValue && Time.time < pickedUntil ? picked : acting ?? NearestHead();

        /// <summary>По этой голове есть смысл стрелять: не висит и уже в деле (хор — со второй части).</summary>
        private bool InPlay(int head) => !heads[head].IsOut && (head != (int)EightHead.Right || IsEnraged);

        private bool CanUse(EightHead head) => !heads[(int)head].IsOut;

        private void SetupHeads()
        {
            foreach (Head head in heads)
            {
                head.Max = head.Health = health.Max * headShare;
            }
            health.Damaged += OnHeadHurt;
            night = FindAnyObjectByType<NightLamps>();
            if (night != null)
            {
                night.Power(GlowGroup, true);
            }
            EightHeadsBar.Attach(this);
        }

        private static EightHead? HeadOf(EightAction action)
        {
            switch (action)
            {
                case EightAction.GrabWindup:
                case EightAction.Dragging: return EightHead.Front;
                case EightAction.SpitWindup: return EightHead.Left;
                case EightAction.ChorusWindup: return EightHead.Right;
                default: return null;
            }
        }

        /// <summary>Голова готовит удар: светится своим цветом, и автоприцел берёт её.</summary>
        private void ShowActing(EightHead? head)
        {
            acting = head;
            if (night == null)
            {
                return;
            }
            if (head == null)
            {
                if (glow >= 0)
                {
                    night.Remove(glow);
                    glow = -1;
                }
                return;
            }
            var lamp = new NightLamps.Lamp { group = GlowGroup, range = 5f, color = HeadColors[(int)head.Value] * 0.75f, at = GlowPoint(head.Value), bounds = new Vector4(-1000f, -1000f, 1000f, 1000f) };
            if (glow < 0)
            {
                glow = night.Add(lamp);
            }
            else
            {
                night.Set(glow, lamp);
            }
        }

        private void TickHeads()
        {
            for (int i = 0; i < heads.Length; i++)
            {
                if (heads[i].IsOut && Time.time >= heads[i].BackAt)
                {
                    heads[i].Health = heads[i].Max;
                    body?.Knock(i, false);
                    HeadChanged?.Invoke((EightHead)i, false);
                }
            }
            if (glow >= 0 && acting.HasValue)
            {
                NightLamps.Lamp lamp = night.All[glow];
                lamp.at = GlowPoint(acting.Value);
                night.Set(glow, lamp);
            }
        }

        private void ClearHeads() => ShowActing(null);

        private Vector3 HeadPoint(EightHead head) => body != null ? body.HeadPlace((int)head) : transform.position + Vector3.up;

        /// <summary>Сияние — чуть ближе к камере, чем сама голова: иначе волосы его прорезают.</summary>
        private Vector3 GlowPoint(EightHead head)
        {
            Camera view = Camera.main;
            return HeadPoint(head) - (view != null ? view.transform.forward * 0.6f : Vector3.zero);
        }

        /// <summary>Ближняя к герою целая голова: спереди — седая, сбоку — боковая.</summary>
        private EightHead? NearestHead()
        {
            if (target == null)
            {
                return EightHead.Front;
            }
            EightHead? best = null;
            float least = float.MaxValue;
            for (int i = 0; i < heads.Length; i++)
            {
                float away = Flatten(HeadPoint((EightHead)i) - target.transform.position).magnitude;
                if (InPlay(i) && away < least)
                {
                    least = away;
                    best = (EightHead)i;
                }
            }
            return best;
        }

        private void OnHeadHurt(float amount)
        {
            DamageType type = lastType;
            lastType = DamageType.Fire; // урон мимо брони (сыворотка) головам не засчитывать
            if (type != DamageType.Physical || !(Aimed is EightHead aimed) || IsDead)
            {
                return; // огонь, взрыв и яд жгут тушу целиком
            }
            Head head = heads[(int)aimed];
            if (head.IsOut)
            {
                return;
            }
            head.Health -= amount * (acting == aimed ? actingMultiplier : 1f);
            if (head.IsOut)
            {
                KnockOut(aimed);
            }
        }

        private void KnockOut(EightHead head)
        {
            heads[(int)head].Health = 0f;
            heads[(int)head].RestSeconds = Mathf.Max(headRestMin, headRest - headRestDrop * heads[(int)head].Knocks++);
            heads[(int)head].BackAt = Time.time + heads[(int)head].RestSeconds;
            body?.Knock((int)head, true);
            Say("head", head);
            if (head == EightHead.Right)
            {
                Shut("chorus");
            }
            else if (head == EightHead.Left)
            {
                Shut("spit");
            }
            EffectPool.Death(HeadPoint(head), 1.1f, data != null ? data.BloodTint : null);
            IsometricCameraFollow.ShakeMain(0.2f, 0.25f);
            RaidNotice.ShowOnce("eight_head_" + head.ToString().ToLowerInvariant(), Loc.Get("ui.raid.eight_out_" + head.ToString().ToLowerInvariant()), 3.5f);
            HeadChanged?.Invoke(head, true);
            // Удар, который она готовила, сорван. Хватку разжимает TickDrag
            if (acting == head && current != EightAction.Dragging)
            {
                body?.Hold(null);
                Begin(EightAction.Flinch, 0.7f, CrawlBody.Move.Roar);
            }
        }

        // ---------- Прицел ----------

        Vector3 IAimParts.AimPoint
        {
            get
            {
                Vector3 middle = GetComponent<Collider>().bounds.center;
                if (!(Aimed is EightHead head))
                {
                    return middle;
                }
                Vector3 at = HeadPoint(head);
                return new Vector3(Mathf.Lerp(middle.x, at.x, 0.8f), middle.y, Mathf.Lerp(middle.z, at.z, 0.8f)); // голова висит над краем туши, а пуля идёт ниже
            }
        }

        void IAimParts.Point(Ray cursor)
        {
            picked = null;
            float least = pickRadius;
            for (int i = 0; i < heads.Length; i++)
            {
                Vector3 to = HeadPoint((EightHead)i) - cursor.origin;
                float off = Vector3.Cross(cursor.direction, to).magnitude;
                if (off < least && InPlay(i))
                {
                    least = off;
                    picked = (EightHead)i;
                }
            }
            pickedUntil = Time.time + 0.4f; // пуля ещё летит
        }
    }
}
