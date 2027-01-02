using SurvivalLife.Visual;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// 3D-модель жителя лагеря вместо капсулы (<see cref="CampLife"/>): ходит и стоит, на посту держит ружьё, днём ружьё
    /// за спиной, спит на спине головой на подушке, за работой держит инструмент (<see cref="WorkPose"/>). Только вид: куда идти и что делать, решает CampLife.
    /// Так выглядят дед, выжившие (<see cref="SurvivorLooks"/>) и гости у ворот. Ружьё — часть модели (меш «Gun»).
    /// </summary>
    public partial class ResidentFigure : MonoBehaviour
    {
        private const string GunPart = "Gun";
        private const string GuardFlag = "Guard";
        private const string SleepFlag = "Sleep";
        [NoAutoStaticsCleanup] private static readonly string[] ToolParts = { null, "Hoe", "Hammer", "Bandage" }; // меши модели
        [NoAutoStaticsCleanup] private static readonly string[] WorkFlags = { null, "Dig", "Repair", "Heal" };     // флаги аниматора
        private const float Ground = 0f;           // двор базы ровный; сетка ходьбы местами висит до 13 см над ним
        public const float PostStep = 0.05f;       // на посту он стоит у края настила
        private const float BedTop = -0.3f;        // верх кровати относительно места спящего (BedSlot.Position)
        private const float BackThickness = 0.2f;  // от оси тела до спины
        private const float FeetOnBed = -1.07f;    // ступни от середины кровати: голова ложится на подушку

        private Transform look;
        private CharacterVisual visual;
        private Renderer gun;
        private readonly Renderer[] tools = new Renderer[ToolParts.Length]; // по WorkPose
        private bool lies;
        private Transform muzzle;
        private float aimUntil;
        private float raisedAt;
        private bool fighter;     // боец охраны: опускает оружие между целями, житель весь бой держит у плеча
        private bool pumps;       // ружьё с подвижным цевьём (кость «Pump»): патроны по одному
        private bool magazine;    // автомат с магазином (кость «Mag»): меняет магазин целиком
        private int shells = Tube;

        private const float AimHold = 3f;     // не опускает оружие столько секунд после последней цели
        private const float RaiseTime = 0.3f; // вскидывает к плечу
        private const int Tube = 5;               // патронов в ружье; только вид, стрельбу не ограничивает
        private const float FireTime = 0.6f;      // клип Fire: отдача и цевьё
        private const float LoadTime = 0.85f;     // клип Load с переходом: один патрон с пояса в ружьё
        private const int LowTube = 3;            // осталось столько — спешит зарядить и в короткую паузу
        private const float Hurry = 0.72f;        // самая быстрая зарядка: доля обычного времени
        private const int Magazine = 6;           // выстрелов до смены магазина (один выстрел в бою — короткая очередь); только вид
        private const float RifleFireTime = 0.3f; // отдача автомата; остаток клипа Fire пропускает
        private const float SwapTime = 1.35f;     // клип Load автомата с переходом: смена магазина
        private const float SwapHurry = 0.78f;

        /// <summary>Конец ствола — отсюда вспышка и пуля. Только у моделей, которые умеют стрелять (<see cref="Aim"/>).</summary>
        public Vector3 Barrel => muzzle.position;
        /// <summary>Стоит не на земле, а на столько выше: люлька крана.</summary>
        public float Raised { get; set; }
        /// <summary>Во сколько раз меньше лёжа: ступни вытянуты, и в кровать обычной длины
        /// рослый человек целиком не входит. В Доме и Палатке между спинками 2,36 м, в бункере меньше.</summary>
        public float LyingSize { get; set; } = 0.92f;
        /// <summary>Шаг в сторону, чтобы разойтись со встречным (бункер).</summary>
        public Vector3 Aside { get; set; }

        /// <summary>Ночной бой: держит цель на мушке. false — ещё поднимает оружие; у модели без прицеливания (Shoots = false) не звать.</summary>
        public bool Aim()
        {
            if (Time.time >= aimUntil)
            {
                raisedAt = Time.time + RaiseTime;
            }
            aimUntil = Time.time + AimHold;
            return Time.time >= raisedAt;
        }

        /// <summary>Выстрел: отдача в плечо.</summary>
        public void Fire() => visual.Action("Fire", 1f);

        /// <summary>
        /// Выстрел с отдачей; если до следующего выстрела хватает времени — заряжает: дробовик по патрону, автомат — магазин.
        /// Темп стрельбы задаёт бой, движения под него подстраиваются.
        /// </summary>
        public void Fire(float pause)
        {
            Fire();
            shells = Mathf.Max(0, shells - 1);
            LoadShell(pause - (magazine ? RifleFireTime : FireTime), false);
        }

        /// <summary>Заряжает, если есть куда и до следующего выстрела хватает времени. idle — целей сейчас нет.</summary>
        public void LoadShell(float pause, bool idle)
        {
            if (!pumps && !magazine || Time.time + pause > aimUntil)
            {
                return; // нечем заряжать или вот-вот опустит оружие
            }
            float time = magazine ? SwapTime : LoadTime;
            float hurry = magazine ? SwapHurry : Hurry;
            bool low = magazine || shells <= LowTube;
            bool need = magazine ? shells <= (idle ? Magazine / 2 : 0) : shells < Tube;
            if (need && pause >= time * (low ? hurry : 1f))
            {
                shells = magazine ? Magazine : shells + 1;
                visual.Action("Load", Mathf.Clamp(pause / time, hurry, 1f));
            }
        }

        /// <summary>Модель умеет целиться и стрелять?</summary>
        public bool Shoots => muzzle != null;

        /// <summary>Обычный житель, который умеет стрелять (не боец).</summary>
        public bool Resident => pumps && !fighter;

        /// <summary>Обычный житель с ружьём в руках: весь бой держит его у плеча.</summary>
        public bool Steady => Resident && gun != null && gun.enabled;

        /// <summary>null — модели нет, житель остаётся капсулой.</summary>
        public static ResidentFigure Attach(GameObject root, CharacterSkin skin, bool fighter = false)
        {
            if (skin == null || skin.model == null)
            {
                return null;
            }
            // Капсула уменьшена, поэтому модель живёт на своём объекте в настоящем размере
            var look = new GameObject("Look").transform;
            look.SetParent(root.transform, false);
            Vector3 scale = root.transform.lossyScale;
            look.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            CharacterVisual found = CharacterVisual.Attach(look.gameObject, skin);
            foreach (MeshRenderer part in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                part.enabled = part.transform.IsChildOf(look) && part.enabled;
            }
            var figure = root.AddComponent<ResidentFigure>();
            figure.look = look;
            figure.visual = found;
            figure.fighter = fighter;
            foreach (Renderer part in look.GetComponentsInChildren<Renderer>(true))
            {
                if (part.name == GunPart)
                {
                    figure.gun = part;
                }
                int tool = System.Array.IndexOf(ToolParts, part.name);
                if (tool > 0)
                {
                    figure.tools[tool] = part;
                }
                // Предмет в руках далеко от места, где он лежит в файле модели: без этого у края экрана он пропадал бы
                if ((tool > 0 || part.name == GunPart) && part is SkinnedMeshRenderer held)
                {
                    held.updateWhenOffscreen = true;
                }
            }
            foreach (Transform bone in look.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "Muzzle")
                {
                    figure.muzzle = bone;
                }
                figure.pumps |= bone.name == "Pump";
                figure.magazine |= bone.name == "Mag";
            }
            figure.shells = figure.magazine ? Magazine : Tube;
            figure.Show(false, false, false, WorkPose.None);
            // Двое с одной моделью не должны двигаться в такт
            if (found.Animator != null)
            {
                found.Animator.Play("Locomotion", 0, Random.value);
            }
            return figure;
        }

        /// <summary>Модель умеет эту работу (у неё есть инструмент)? У деда таких движений нет.</summary>
        public bool Can(WorkPose work) => tools[(int)work] != null;

        /// <summary>Каждый кадр: спит, стоит на посту, выдано ли оружие, что делает на рабочем месте.</summary>
        public void Show(bool asleep, bool onPost, bool armed, WorkPose work)
        {
            if (asleep)
            {
                Lie();
            }
            else
            {
                Stand(onPost);
            }
            visual.SetFlag(SleepFlag, asleep);
            visual.SetFlag(GuardFlag, onPost && armed && !asleep);
            visual.SetFlag("Aim", onPost && armed && !asleep && Time.time < aimUntil);
            if (gun != null)
            {
                gun.enabled = armed && !asleep;
            }
            ShowThing(asleep, armed);
            if (pick != null)
            {
                pick.enabled = picks && work == WorkPose.Dig && !asleep;
            }
            for (int i = 1; i < tools.Length; i++)
            {
                bool busy = i == (int)work && !asleep;
                visual.SetFlag(WorkFlags[i], busy);
                if (tools[i] != null)
                {
                    tools[i].enabled = busy && !(picks && i == (int)WorkPose.Dig);
                }
            }
        }

        private void Stand(bool onPost)
        {
            Vector3 position = transform.position;
            position.y = (onPost ? PostStep : Ground) + Raised;
            look.SetPositionAndRotation(position + Aside, transform.rotation);
            if (lies)
            {
                look.localScale /= LyingSize;
            }
            lies = false;
        }

        /// <summary>Капсула лежит осью вдоль кровати, головой к подушке; модель — ещё и лицом вверх.</summary>
        private void Lie()
        {
            if (lies)
            {
                return;
            }
            lies = true;
            Vector3 head = transform.up;
            look.localScale *= LyingSize;
            look.SetPositionAndRotation(transform.position + head * (FeetOnBed * LyingSize) + Vector3.up * (BedTop + BackThickness * LyingSize),
                Quaternion.LookRotation(Vector3.up, head));
        }
    }
}
