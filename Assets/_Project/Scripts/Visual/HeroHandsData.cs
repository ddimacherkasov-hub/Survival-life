using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Кисти героя: перчатки с позами пальцев, подсумок и для каждого ствола — где лежат руки, как он держится при
    /// перезарядке и что делает левая рука. Числа сняты с примерки (Art/Wear/hands.json), собирает
    /// Survival Life → Models → Build Hero Hands.
    /// </summary>
    public sealed partial class HeroHandsData : ScriptableObject
    {
        public const string Path = "HeroHands";

        /// <summary>Место и поворот относительно опоры (ствол, таз или кисть), метры.</summary>
        [Serializable]
        public struct Place
        {
            public Vector3 p;
            public Quaternion q;
        }

        [Serializable]
        public class Hold
        {
            [Tooltip("На сколько ствол дальше от плеча")] public float fw;
            public Place right, left;
        }

        [Serializable]
        public class Load
        {
            [Tooltip("Сдвиг ствола: вперёд, вправо, вверх; повороты в градусах")] public float fw, sd, up, yaw, roll;
            [Tooltip("Новая перезарядка: ствол прижат к правому боку, корпус и голова участвуют")] public bool tucked;
            [Tooltip("Где рукоятка от середины плеч: вправо, вверх, вперёд; и наклон ствола, градусы")] public Vector3 work, tilt;
            [Tooltip("Насколько ствол наклонён: 1 — как в середине старой перезарядки")] public float dip;
            public Place right;
            [Tooltip("Левая кисть на магазине, когда он в гнезде")] public Place left;
            [Tooltip("Куда вынимается магазин")] public Vector3 pull;
            [Tooltip("Магазин относительно кисти")] public Place mag;
            [Tooltip("Патрон у окна, в осях ствола")] public Place seat;
            [Tooltip("Путь магазина «Осы» по шагам")] public Step[] steps;
            [Tooltip("Откуда рука заводит гранату в барабан, от места у гнезда, в осях ствола")] public Vector3 near;
        }

        /// <summary>Ствол с обвесом бывает другой сеткой (без своего фонаря): для каждой своя пара без магазина и цевья.</summary>
        [Serializable]
        public class Variant
        {
            public Mesh source, body;
        }

        /// <summary>Барабан гранатомёта: на перезарядку откидывается вбок на кронштейне. Всё в осях ствола.</summary>
        [Serializable]
        public class Drum
        {
            [Tooltip("Ось кронштейна")] public Vector3 hinge;
            [Tooltip("На сколько откидывается, градусы")] public float angle;
            [Tooltip("Гнёзда: расстояние от оси барабана; задняя стенка и середина барабана — на сколько впереди рукоятки")] public float ring, depth, axis;
            [Tooltip("Какое гнездо стоит под рукой (0 — верхнее, дальше к левому боку)")] public int chamber;
            [Tooltip("Задняя стенка с гнёздами, кронштейн и донце вложенной гранаты")] public Mesh back, crane, loaded;
        }

        public enum Cycle { None, Pump, Bolt }

        [Serializable]
        public class Step
        {
            public Place hand, mag, seat;
        }

        [Serializable]
        public class Bag
        {
            [Tooltip("Кисть у подсумка, от таза")] public Place left;
            public Place mag;
        }

        [Serializable]
        public class Gun
        {
            [Tooltip("Семейство ствола (WeaponData.Family)")] public string family;
            [Tooltip("Имя в файле поз: позы зовутся id, id_r, id_mag, id_bag")] public string id;
            [Tooltip("Заряжается по одному патрону")] public bool one;
            [Tooltip("Заряжает правая рука, ствол держит левая (винтовка)")] public bool rightLoads;
            public Hold hold;
            public Load reload;
            public Bag bag;
            [Tooltip("Ствол без отдельных частей: обычный и с обвесами")] public Variant[] bodies = new Variant[0];
            [Tooltip("Магазин или патрон в пальцах")] public Mesh magazine;
            [Tooltip("После выстрела: цевьё или затвор ходит назад и вперёд")] public Cycle cycle;
            [Tooltip("Подвижная часть и её ход назад, метры")] public Mesh slider;
            public float slide;
            [Tooltip("Цевьё стоит на столько ближе к герою, чем на модели, метры: левая рука не вытянута в струну")] public float rest;
            [Tooltip("Правая кисть на рукоятке затвора")] public Place bolt;
            [Tooltip("Магазин сделан отдельно и красится своей картинкой (пистолет, узи)")] public bool ownMagazine;
            [Tooltip("Вставленный магазин целиком в рукоятке, его не видно (пистолет)")] public bool magazineInside;
            [Tooltip("Второй узи за ремнём, от таза, и его вид без того, что под ремнём")] public Place belt;
            public Mesh beltBody;
            public Drum drum;
        }

        /// <summary>Рукоять в сжатой перчатке, оси кисти: середина и направление к большому пальцу.</summary>
        [Serializable]
        public class Fist
        {
            public Vector3 centre, along;
        }

        public Fist fistRight = new Fist(), fistLeft = new Fist();
        public WearMesh left, right, pouchClosed, pouchOpen, pouchRightClosed, pouchRightOpen;
        public Material glove, pouch;
        [Tooltip("Патроны в пальцах")] public Material rounds;
        [Tooltip("Магазины пистолета и узи")] public Material magazines;
        [Tooltip("Тело героя без кистей")] public Mesh bareBody;
        public Gun[] guns = new Gun[0];

        [AutoStaticsCleanup] private static HeroHandsData loaded;

        public static HeroHandsData Get()
        {
            if (!loaded) loaded = Resources.Load<HeroHandsData>(Path);
            return loaded;
        }

        public Gun Of(string family) => Array.Find(guns, g => g.family == family);
    }
}
