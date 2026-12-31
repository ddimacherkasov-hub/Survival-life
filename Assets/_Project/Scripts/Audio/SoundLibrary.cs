using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Audio
{
    /// <summary>Один звук игры: несколько похожих записей (выбирается случайная) и как их играть.</summary>
    [Serializable]
    public class SoundCue
    {
        [Tooltip("Имя, по которому звук зовёт код (shot_pistol, zombie_idle…). Не менять")]
        public string id;
        [Tooltip("Каким ползунком настроек управляется")]
        public VolumeChannel channel = VolumeChannel.Effects;
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 0.8f;
        [Tooltip("Случайная высота звука от и до (1 — как записано)")]
        public Vector2 pitch = new Vector2(0.95f, 1.05f);
        [Tooltip("Слышно с места события (тише вдали). Выключено — одинаково везде: кнопки, музыка")]
        public bool spatial = true;
        [Tooltip("Ближе этого (м) — полная громкость")]
        [Min(0.1f)] public float minDistance = 5f;
        [Tooltip("Дальше этого (м) — не слышно")]
        [Min(1f)] public float maxDistance = 30f;
        [Tooltip("Не чаще раза в столько секунд")]
        [Min(0f)] public float cooldown = 0.03f;
        [Tooltip("Сколько таких звуков может звучать сразу")]
        [Min(1)] public int maxVoices = 4;
        [Tooltip("Все голоса заняты — новый звук вместо самого старого такого же. Для выстрелов: иначе в очереди пропадают выстрелы")]
        public bool replaceOldest;
        [Tooltip("Важность: 0 — самый важный, 255 — первым уступает место, когда звуков слишком много")]
        [Range(0, 255)] public int priority = 128;
    }

    /// <summary>Какими звуками стреляет и перезаряжается оружие.</summary>
    [Serializable]
    public class WeaponSound
    {
        public WeaponData weapon;
        public string shot = "shot_pistol";
        public string reload = "reload_pistol";
    }

    /// <summary>Чем стреляет защитник базы со своей моделью (боец, снайпер): оружие видно в руках, звук — такой же.</summary>
    [Serializable]
    public class FigureSound
    {
        public CharacterSkin skin;
        public string shot = "shot_assault";
    }

    /// <summary>Как звучит локация рейда: фон, шаги героя, редкие далёкие звуки.</summary>
    [Serializable]
    public class LocationSound
    {
        [Tooltip("id локации (Data/Locations)")]
        public string locationId;
        public string ambience;
        public string steps = "step_dirt";
        public string[] far = new string[0];
        [Tooltip("Пауза между далёкими звуками, секунд (от и до)")]
        public Vector2 farPause = new Vector2(9f, 22f);
        [Tooltip("Под землёй: ни дождя, ни ночных звуков, всегда свой фон")]
        public bool indoors;
    }

    /// <summary>
    /// Когда в анимации врага ступни встают на землю. Измеряет меню Survival Life → Sound → Measure Enemy Steps.
    /// Аниматор записан по имени: ссылка держала бы анимации рейдеров в памяти на всех сценах.
    /// </summary>
    [Serializable]
    public class StrideSound
    {
        public string controller;
        public string state;
        [Tooltip("Speed аниматора при замере; 0 — в этом состоянии одна анимация")]
        public float speed;
        [Range(0f, 1f)] public float left;
        [Range(0f, 1f)] public float right;

        [NonSerialized] private int hash;

        public int StateHash => hash != 0 ? hash : hash = Animator.StringToHash(state);
    }

    /// <summary>
    /// Все звуки игры и их настройка. Ассет — <c>Resources/SoundLibrary.asset</c>, создаёт и пополняет меню
    /// <b>Survival Life → Sound → Build Sound Library</b>; громкости, дистанции и паузы потом правятся прямо в ассете
    /// (меню их не перезаписывает). Нет ассета — игра просто молчит.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        public const string ResourcePath = "SoundLibrary";

        public List<SoundCue> cues = new List<SoundCue>();
        public List<WeaponSound> weapons = new List<WeaponSound>();
        [Tooltip("Защитники базы с моделью: у остальных (турели, охрана) — shot_turret")]
        public List<FigureSound> figures = new List<FigureSound>();
        public List<LocationSound> locations = new List<LocationSound>();
        [Tooltip("База днём и ночью (id локации не нужен)")]
        public LocationSound baseCamp = new LocationSound();

        [Header("Музыка")]
        [Tooltip("За сколько секунд одна мелодия сменяет другую")]
        [Min(0.1f)] public float musicFade = 2.5f;
        [Tooltip("Сколько раз подряд играет спокойная мелодия, потом тишина")]
        [Min(1)] public int calmRepeats = 2;
        [Tooltip("Тишина между спокойными мелодиями, секунд")]
        [Min(0f)] public float calmPause = 35f;
        [Tooltip("Громкость музыки на паузе")]
        [Range(0f, 1f)] public float pausedMusic = 0.45f;
        [Tooltip("Боевая музыка в рейде — когда за героем гонится столько врагов")]
        [Min(1)] public int fightEnemies = 3;
        [Tooltip("…не дальше стольких метров")]
        [Min(1f)] public float fightDistance = 22f;
        [Tooltip("Сколько секунд боевая музыка держится, когда врагов уже нет")]
        [Min(0f)] public float fightHold = 7f;

        [Header("Шаги и здоровье героя")]
        [Min(0.3f)] public float heroStepLength = 1.9f;
        [Min(0.3f)] public float bossStepLength = 1.7f;
        [Tooltip("Сердце стучит, когда здоровья меньше этой доли")]
        [Range(0f, 1f)] public float heartbeatBelow = 0.25f;
        [Tooltip("Урон меньше этого (горение, кислота по чуть-чуть) не озвучивается")]
        [Min(0f)] public float quietDamage = 3f;

        [Header("Шаги врагов")]
        [Tooltip("Сколько врагов слышно по шагам сразу: ближайшие, а кого не видно — в первую очередь")]
        [Range(1, 12)] public int stepEnemies = 6;
        [Tooltip("Громкость шагов того, кто перед глазами (за спиной и за краем экрана — 1)")]
        [Range(0f, 1f)] public float stepInFront = 0.75f;
        [Tooltip("Громкость, когда враг идёт шагом (бегом — 1)")]
        [Range(0f, 1f)] public float stepWalking = 0.75f;
        [Tooltip("Толпа: каждый следующий враг тише предыдущего во столько раз")]
        [Range(0.3f, 1f)] public float stepCrowd = 0.7f;
        [Tooltip("Насколько размыта сторона: 0 — строго из точки, 180 — отовсюду")]
        [Range(0f, 180f)] public float stepSpread = 70f;
        [Tooltip("Бой за базу: шаги слышно во столько раз дальше, чем в рейде (там слушает герой, здесь — центр экрана)")]
        [Range(1f, 4f)] public float stepBaseReach = 1.8f;
        [Tooltip("Бой за базу: во сколько раз шаги громче, чем в рейде (иначе тонут в стрельбе турелей)")]
        [Range(0f, 3f)] public float stepBaseVolume = 1.7f;
        [Tooltip("Когда ступни касаются земли, а личинка делает рывок. Заполняет меню Measure Enemy Steps")]
        public List<StrideSound> strides = new List<StrideSound>();

        [NonSerialized] private Dictionary<string, SoundCue> byId;

        /// <summary>Звук по имени; null — такого нет или нет ни одной записи.</summary>
        public SoundCue Find(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            if (byId == null)
            {
                byId = new Dictionary<string, SoundCue>();
                foreach (SoundCue cue in cues)
                {
                    if (cue != null && !string.IsNullOrEmpty(cue.id) && cue.clips != null && cue.clips.Length > 0)
                    {
                        byId[cue.id] = cue;
                    }
                }
            }
            return byId.TryGetValue(id, out SoundCue found) ? found : null;
        }

        /// <summary>Звуки оружия; нового оружия нет в списке — звучит как пистолет.</summary>
        public WeaponSound ForWeapon(WeaponData weapon)
        {
            WeaponSound found = weapon != null ? weapons.Find(w => w.weapon == weapon || w.weapon.Family == weapon.Family) : null;
            return found ?? DefaultWeapon;
        }

        /// <summary>Выстрел защитника базы; null — звучит как турель.</summary>
        public string ForFigure(CharacterSkin skin) => skin != null ? figures.Find(f => f.skin == skin)?.shot : null;

        public LocationSound ForLocation(string locationId) => locations.Find(l => l.locationId == locationId);

        [field: NonSerialized] private WeaponSound DefaultWeapon { get; } = new WeaponSound();

        private void OnValidate() => byId = null;
    }
}
