using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>Куда показывает шаг обучения: кнопка на экране или место в мире.</summary>
    public struct TutorialTarget
    {
        public RectTransform Ui;
        public Vector3? World;
        /// <summary>С какой стороны от кнопки стрелка; ноль — где свободно.</summary>
        public Vector2 Side;

        public static TutorialTarget Button(RectTransform rect) => new TutorialTarget { Ui = rect };
        public static TutorialTarget Place(Vector3 position) => new TutorialTarget { World = position };
    }

    /// <summary>
    /// Шаг обучения. Тексты: <c>tutorial.&lt;id&gt;.task</c> — что сделать, <c>tutorial.&lt;id&gt;.hint</c> — как,
    /// <c>tutorial.&lt;id&gt;.why</c> — зачем (может не быть).
    /// </summary>
    public class TutorialStep
    {
        /// <summary>Лежит в сохранениях — не менять.</summary>
        public string Id;
        /// <summary>Когда шаг появляется.</summary>
        public Func<bool> Start;
        /// <summary>Когда он выполнен.</summary>
        public Func<bool> Done;
        /// <summary>Висит, пока не выполнят. false — только пока верно <see cref="Start"/> (перезарядись, перевяжись).</summary>
        public bool Sticky = true;
        public Func<TutorialTarget> Target;
        /// <summary>Свои тексты вместо обычных: числа, названия предметов.</summary>
        public Func<string> Task;
        public Func<string> Hint;
        /// <summary>Подробнее, когда долго не получается. Обычно — <c>tutorial.&lt;id&gt;.more</c>, если такой текст есть.</summary>
        public Func<string> More;
        /// <summary>«Зачем». Обычно — <c>tutorial.&lt;id&gt;.why</c>, если такой текст есть.</summary>
        public Func<string> Why;
        /// <summary>Клавиша на жёлтой плашке (ПК).</summary>
        public Func<string> Key;
        /// <summary>Урок ночного боя или совет о боссе: показывается один раз и тем, у кого обычное обучение позади (старые игры).</summary>
        public bool Horde;
        /// <summary>Просто прочитать: без «Готово!».</summary>
        public bool Silent;
    }

    /// <summary>
    /// Ход обучения, общий для базы и рейда: какой шаг сейчас, выполнен ли он, что показать на <see cref="TutorialBanner"/>.
    /// Порядок в списке — важность: выше стоит то, что нельзя отложить. Ничего не блокирует. Пройденное — <see cref="TutorialState"/>.
    /// </summary>
    public class TutorialFlow
    {
        private const float StuckSeconds = 35f; // столько ничего не меняется — подсказка подробнее
        private const float KeepSeconds = 2f; // короткая подсказка не мигает, когда зомби то ближе, то дальше

        /// <summary>Отметка в «пройдено»: уроки ночного боя выключены.</summary>
        public const string HordeOff = "horde_off";

        private readonly List<TutorialStep> steps = new List<TutorialStep>();
        private readonly HashSet<string> shown = new HashSet<string>();
        private readonly Dictionary<string, float> wanted = new Dictionary<string, float>();
        private readonly TutorialBanner banner;
        private readonly Func<TutorialStep, TutorialTarget, bool> blocked;

        private static GameSession Session => GameSession.Instance;
        private static TutorialState State => Session.Camp.tutorial;

        private string place;       // шаг и куда он показывает: сменилось — человек продвинулся
        private float placeSince;
        private bool stuck;

        public TutorialStep Current { get; private set; }
        /// <summary>Шаг давно не выходит, на табличке подробная подсказка.</summary>
        public bool Stuck => stuck;
        public TutorialTarget Target { get; private set; }

        /// <summary>blocked — этому шагу сейчас нельзя быть на экране: открыто чужое окно.</summary>
        public TutorialFlow(TutorialBanner view, Func<TutorialStep, TutorialTarget, bool> isBlocked)
        {
            banner = view;
            blocked = isBlocked;
            banner.StepSkipped += SkipStep;
            banner.AllSkipped += SkipAll;
        }

        public void Add(TutorialStep step) => steps.Add(step);

        /// <summary>Дело, которое ждёт, пока на экране срочная подсказка <paramref name="over"/>.</summary>
        public TutorialStep Waiting(TutorialStep over) =>
            steps.Find(step => step != over && step.Sticky && !Off(step) && !IsDone(step.Id) && step.Start() && !step.Done());

        public static bool IsDone(string id) => State.done.Contains(id);

        public void Evaluate()
        {
            if (Session == null || State == null)
            {
                Clear();
                return;
            }
            if (banner.Celebrating || banner.DialogOpen)
            {
                return;
            }
            if (Current != null && IsDone(Current.Id) && banner.Visible)
            {
                Current = null; // шаг отметило само окно (вещи выжившего)
                banner.Celebrate();
                return;
            }
            TutorialStep next = null;
            foreach (TutorialStep step in steps)
            {
                if (Off(step) || IsDone(step.Id) || !Wanted(step))
                {
                    continue;
                }
                if (step.Done())
                {
                    MarkDone(step.Id);
                    if (step == Current && banner.Visible && !step.Silent)
                    {
                        Current = null;
                        banner.Celebrate(step.Task?.Invoke()); // счёт в задаче — уже полный
                        return;
                    }
                    continue; // сделано раньше, чем подсказали, — молча
                }
                next = step;
                break;
            }
            Current = next;
            if (next == null)
            {
                Clear();
                return;
            }
            shown.Add(next.Id);
            Target = next.Target != null ? next.Target() : default;
            if (blocked(next, Target))
            {
                banner.Hide();
                return;
            }
            string now = next.Id + (Target.Ui != null ? Target.Ui.name : Target.World.HasValue ? " место" : string.Empty);
            if (now != place)
            {
                place = now;
                placeSince = Time.unscaledTime;
                stuck = false;
            }
            string more = Time.unscaledTime - placeSince > StuckSeconds ? next.More != null ? next.More() : TextOf(next.Id, "more") : null;
            string hint = !string.IsNullOrEmpty(more) ? more : next.Hint != null ? next.Hint() : Loc.Get("tutorial." + next.Id + ".hint");
            string why = next.Why != null ? next.Why() : TextOf(next.Id, "why");
            banner.Show(next.Task != null ? next.Task() : Loc.Get("tutorial." + next.Id + ".task"),
                why != null ? hint + "\n<color=#e8c56a>" + Loc.Format("ui.tutorial.why", why) + "</color>" : hint, next.Key?.Invoke());
            banner.Point(Target.Ui, Target.World, Target.Side);
            if (!stuck && !string.IsNullOrEmpty(more))
            {
                stuck = true;
                banner.Remind();
            }
        }

        /// <summary>Текст шага, если он написан (иначе null).</summary>
        public static string TextOf(string id, string part)
        {
            string key = "tutorial." + id + "." + part;
            return Loc.Russian.ContainsKey(key) ? Loc.Get(key) : null;
        }

        private static bool Off(TutorialStep step) => step.Horde ? IsDone(HordeOff) : State.skipped;

        private bool Wanted(TutorialStep step)
        {
            if (step.Sticky && shown.Contains(step.Id))
            {
                return true;
            }
            if (step.Start())
            {
                wanted[step.Id] = Time.unscaledTime;
                return true;
            }
            return shown.Contains(step.Id) && wanted.TryGetValue(step.Id, out float last) && Time.unscaledTime - last < KeepSeconds;
        }

        private void Clear()
        {
            Current = null;
            Target = default;
            if (banner.Visible)
            {
                banner.Hide();
            }
        }

        private void SkipStep()
        {
            if (Current != null)
            {
                MarkDone(Current.Id);
                Clear();
                Evaluate();
            }
        }

        private void SkipAll()
        {
            State.skipped = true; // общий флаг: выключает и базу, и рейд
            MarkDone(HordeOff);   // и ночной бой
            Session.Save();
            Clear();
        }

        public static void MarkDone(string id)
        {
            if (!State.done.Contains(id))
            {
                State.done.Add(id);
                Session.Save();
            }
        }
    }
}
