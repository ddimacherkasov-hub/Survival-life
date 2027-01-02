using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Броня на герое: по вещи на слот, каждая надевается отдельно. Под вещью тело прячется или чуть втягивается,
    /// чтобы не торчало наружу. Собирает Survival Life → Models → Build Hero Hands из Art/Wear.
    /// </summary>
    public sealed partial class HeroWearData : ScriptableObject
    {
        [Serializable]
        public class Piece
        {
            [Tooltip("Начало id вещи: уровни _2 и _3 выглядят так же")] public string item;
            public WearMesh wear;
            public Material material;
            [Tooltip("Какие треугольники тела не видны под вещью")] public int[] hidden = new int[0];
            [Tooltip("Какие точки тела втянуть и насколько")] public int[] index = new int[0];
            public Vector3[] shift = new Vector3[0];
            [Tooltip("На сколько метров вещь толще одежды на спине: настолько дальше висит оружие за спиной")] public float back;
        }

        [Tooltip("Тело героя целиком, порядок точек и треугольников как у модели")] public Mesh body;
        [Tooltip("Треугольники кистей: на их месте перчатки")] public int[] hands = new int[0];
        [Tooltip("Точки голой руки под манжетой перчатки: втянуты, пока перчатки надеты")] public int[] cuffIndex = new int[0];
        public Vector3[] cuffShift = new Vector3[0];
        public Piece[] pieces = new Piece[0];

        [AutoStaticsCleanup] private static HeroWearData loaded;

        public static HeroWearData Get()
        {
            if (!loaded) loaded = Resources.Load<HeroWearData>("HeroWear");
            return loaded;
        }

        public Piece Of(string itemId) => Array.Find(pieces, p => itemId == p.item || itemId.StartsWith(p.item + "_", StringComparison.Ordinal));
    }
}
