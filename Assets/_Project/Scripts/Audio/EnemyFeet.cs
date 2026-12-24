using System.Collections.Generic;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Audio
{
    /// <summary>Чьи шаги: от этого зависит звук.</summary>
    internal enum StepKind { Zombie, Raider, Larva }

    /// <summary>
    /// Ноги одного врага: говорит, в каком кадре ступня коснулась земли (у личинки — когда тело рванулось вперёд). Смотрит не на пройденный путь, а на анимацию,
    /// поэтому звук шага совпадает с ногой, как бы быстро враг ни шёл. Только читает аниматор и ничего в нём не меняет.
    /// Кадры касания измерены заранее (<see cref="StrideSound"/>, меню Survival Life → Sound → Measure Enemy Steps):
    /// кости врага за краем экрана Unity не двигает, а время анимации идёт всегда.
    /// </summary>
    internal sealed class EnemyFeet
    {
        private const float MinSpeed = 0.35f;     // медленнее — топчется на месте
        private const float MaxSpeed = 20f;       // быстрее — телепорт
        private const float StepLength = 0.9f;    // модель без замеров: шаг по пройденному пути
        private const float MinMove = 0.05f;      // за время между проверками сдвинулся хоть на столько — идёт
        private static readonly int SpeedId = Animator.StringToHash("Speed");

        private readonly Transform body;
        private readonly List<StrideSound> strides = new List<StrideSound>();
        private CharacterVisual visual;
        private Animator animator;
        private bool ready;
        private bool measured;
        private int lastFrame = -1;
        private int lastState;
        private float lastPhase;
        private float walked;
        private Vector3 lastPosition;
        private Vector3 lastCheck;
        private bool muted;

        public EnemyFeet(Transform body, StepKind kind, float pitch = 1f)
        {
            this.body = body;
            Kind = kind;
            Pitch = pitch;
            lastCheck = body.position;
        }

        public StepKind Kind { get; }

        /// <summary>Крупный — басовитее.</summary>
        public float Pitch { get; }

        public Vector3 Position => body.position;

        /// <summary>false — погиб или исчез: больше не шагает.</summary>
        public bool Alive => !muted && body != null && (visual == null || !visual.IsDead);

        public void Mute() => muted = true;

        /// <summary>Сдвинулся ли с прошлого вызова: стоящего на месте слушать незачем.</summary>
        public bool MovedSinceLastCheck()
        {
            Vector3 moved = body.position - lastCheck;
            moved.y = 0f;
            lastCheck = body.position;
            return moved.sqrMagnitude > MinMove * MinMove;
        }

        /// <summary>Скорость врага, м/с.</summary>
        public float Speed { get; private set; }

        /// <summary>Звать каждый кадр после анимации. true — в этом кадре нога встала на землю.</summary>
        public bool Step(SoundLibrary library, float dt)
        {
            Prepare(library);
            Vector3 position = body.position;
            Vector3 moved = position - lastPosition;
            moved.y = 0f;
            bool fresh = lastFrame != Time.frameCount - 1; // за ним не следили: сравнивать не с чем
            lastFrame = Time.frameCount;
            lastPosition = position;
            float now = fresh || dt <= 0f ? 0f : moved.magnitude / dt;
            if (fresh || now > MaxSpeed)
            {
                Speed = 0f;
                lastState = 0;
                return false;
            }
            Speed = Mathf.Lerp(Speed, now, 1f - Mathf.Exp(-12f * dt));
            if (measured && animator != null)
            {
                return StepByAnimation() && Speed >= MinSpeed;
            }
            walked = Speed < MinSpeed ? 0f : walked + moved.magnitude;
            if (walked < StepLength)
            {
                return false;
            }
            walked -= StepLength;
            return true;
        }

        private void Prepare(SoundLibrary library)
        {
            if (ready)
            {
                return;
            }
            ready = true;
            animator = body.TryGetComponent(out visual) ? visual.Animator : null;
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }
            string controller = animator.runtimeAnimatorController.name;
            foreach (StrideSound stride in library.strides)
            {
                if (stride.controller == controller)
                {
                    strides.Add(stride);
                }
            }
            measured = strides.Count > 0;
        }

        private bool StepByAnimation()
        {
            AnimatorStateInfo state = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);
            float phase = Mathf.Repeat(state.normalizedTime, 1f);
            float from = lastPhase;
            bool same = lastState == state.shortNameHash;
            lastState = state.shortNameHash;
            lastPhase = phase;
            float passed = Mathf.Repeat(phase - from, 1f);
            if (!same || passed <= 0f || passed > 0.5f)
            {
                return false; // только что пошёл или анимация прыгнула
            }
            StrideSound stride = Find(state.shortNameHash);
            return stride != null && (Crossed(from, passed, stride.left) || Crossed(from, passed, stride.right));
        }

        private StrideSound Find(int state)
        {
            StrideSound best = null;
            float bestGap = float.MaxValue;
            float speed = -1f;
            foreach (StrideSound stride in strides)
            {
                if (stride.StateHash != state)
                {
                    continue;
                }
                if (stride.speed > 0f && speed < 0f)
                {
                    speed = animator.GetFloat(SpeedId);
                }
                float gap = stride.speed > 0f ? Mathf.Abs(stride.speed - speed) : 0f;
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = stride;
                }
            }
            return best;
        }

        private static bool Crossed(float from, float passed, float contact)
        {
            float way = Mathf.Repeat(contact - from, 1f);
            return way > 0f && way <= passed;
        }
    }
}
