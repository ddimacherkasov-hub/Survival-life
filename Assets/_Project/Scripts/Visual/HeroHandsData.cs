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
            [Tooltip("Насколько ствол наклонён: 1 — как в середине старой перезарядки")] public float dip;
            public Place right;
            [Tooltip("Левая кисть на магазине, когда он в гнезде")] public Place left;
            [Tooltip("Куда вынимается магазин")] public Vector3 pull;
            [Tooltip("Магазин относительно кисти")] public Place mag;
            [Tooltip("Патрон у окна, в осях ствола")] public Place seat;
            [Tooltip("Путь магазина «Осы» по шагам")] public Step[] steps;
        }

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
            [Tooltip("Ствол без магазина и сам магазин")] public Mesh body, magazine;
        }

        public WearMesh left, right, pouchClosed, pouchOpen;
        public Material glove, pouch;
        [Tooltip("Патроны в пальцах")] public Material rounds;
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
