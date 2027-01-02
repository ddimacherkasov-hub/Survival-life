using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Числа раскопок и стройки в бункере: сколько копать, сколькими людьми, что отдаёт порода, что стоит комната.
    /// Ассет Data/Bunker/BunkerRules создаёт Survival Life → Bunker → Build Rooms, готовый не переписывает: правь числа в нём.
    /// </summary>
    public class BunkerRules : ScriptableObject
    {
        [Serializable]
        public class Price
        {
            [Tooltip("id предмета")]
            public string item;
            public int count;
        }

        [Serializable]
        public class RoomRule
        {
            [Tooltip("Вид комнаты, как в BunkerKit")]
            public string kind;
            [Tooltip("Какая это постройка на ферме: оттуда уровень, который помнит бункер, и сколько комната даёт и вмещает")]
            public BuildingData building;
            [Min(1f)] public float minutes = 20f;
            [Tooltip("Сколько таких можно; 0 — сколько угодно")]
            public int max;
            [Tooltip("Сколько тока занимает")]
            public int power;
            [Tooltip("Вторую строят только рядом с первой: комната становится вдвое шире")]
            public bool nextToTwin;
            [Tooltip("Есть с переезда, в списке стройки её нет")]
            public bool given;
            public List<Price> cost = new List<Price>();
        }

        [Header("Раскопки")]
        [Tooltip("Первая комната: минут на одного человека с силой 5")]
        public float firstMinutes = 30f;
        [Tooltip("Каждая следующая дольше во столько раз")]
        public float growth = 1.15f;
        [Tooltip("Дольше не бывает, минут")]
        public float mostMinutes = 720f;
        [Tooltip("Сколько комнат готово сразу после переезда: они время не растят")]
        public int ready = 6;
        [Tooltip("Шахта: минут на одного до этажа −2; до каждого следующего ещё на столько же больше")]
        public float shaftMinutes = 90f;
        [Tooltip("Меньше людей шахту не копают")]
        public int shaftCrew = 2;
        public int mostCrew = 3;
        [Tooltip("Сколько пользы от первого, второго и третьего: в тесноте мешают друг другу")]
        public float[] crewShare = { 1f, 0.8f, 0.65f };
        [Tooltip("Прибавка к скорости за очко силы сверх пяти")]
        public float perStrength = 0.06f;
        [Tooltip("Какой уровень генераторной открывает этаж: первый — для этажа −2")]
        public int[] floorPower = { 0, 0, 2, 3 };
        [Tooltip("Что отдаёт порода одной комнаты; шахта — вдвое больше")]
        public List<Price> rockLoot = new List<Price>();

        [Header("Стройка")]
        public List<RoomRule> rooms = new List<RoomRule>();
        [Tooltip("Во сколько раз дороже и дольше каждый уровень; умножается на число объединённых комнат (только цена)")]
        public float[] levelPrice = { 1f, 1.5f, 2f, 3f };

        [Header("Тир")]
        [Tooltip("Сколько минут идёт урок")]
        public float lessonMinutes = 60f;

        [Header("Жизнь")]
        [Tooltip("Больше людей бункер не принимает")]
        public int mostPeople = 30;
        [Tooltip("Прибавка к настроению за каждую еду тому, кто спит в спальне из одной, двух, трёх комнат")]
        public float[] bedroomMood = { 0f, 2f, 4f };
        [Tooltip("На столько меньше у того, кто спит на матрасе")]
        public float matMood = 3f;

        [Header("Ток и объединение")]
        [Tooltip("Ток аварийного генератора комплекса: есть сразу")]
        public int emergency = 10;
        [Tooltip("Ток одной генераторной по уровням")]
        public int[] generator = { 8, 12, 16 };
        [Tooltip("Прибавка, когда вместе одна, две, три комнаты")]
        public float[] merge = { 0f, 0.1f, 0.2f };

        public RoomRule Room(string kind) => rooms.Find(r => r.kind == kind);

        /// <summary>Что даёт комната этого уровня; null — у комнаты нет постройки-образца.</summary>
        public BuildingLevel LevelOf(string kind, int level)
        {
            BuildingData building = Room(kind)?.building;
            return building != null ? building.GetLevel(Mathf.Clamp(level, 1, building.levels.Count)) : null;
        }

        /// <summary>Скорость одного человека: 1 — сила пять.</summary>
        public float SpeedOf(SurvivorState who) => Mathf.Max(0.5f, 1f + (Mathf.Clamp(who.strength, 1, 10) - 5) * perStrength);

        /// <summary>Скорость бригады: сильный идёт первым.</summary>
        public float SpeedOf(IEnumerable<SurvivorState> crew)
        {
            var each = new List<float>();
            foreach (SurvivorState who in crew)
            {
                each.Add(SpeedOf(who));
            }
            each.Sort((a, b) => b.CompareTo(a));
            float sum = 0f;
            for (int i = 0; i < each.Count; i++)
            {
                sum += each[i] * crewShare[Mathf.Min(i, crewShare.Length - 1)];
            }
            return sum;
        }

        /// <summary>Минут на одного: dug — сколько комнат уже открыто во всём бункере.</summary>
        public float RoomMinutes(int dug) => Mathf.Min(mostMinutes, firstMinutes * Mathf.Pow(growth, Mathf.Max(0, dug - ready)));

        public float ShaftMinutes(int floor) => Mathf.Min(mostMinutes, shaftMinutes * Mathf.Max(1, floor - 1));

        public float Merge(int count) => merge[Mathf.Clamp(count, 1, merge.Length) - 1];

        /// <summary>Ток объединённых генераторных.</summary>
        public int PowerOf(int level, int count) => Mathf.RoundToInt(generator[Mathf.Clamp(level, 1, generator.Length) - 1] * count * (1f + Merge(count)));

        private float LevelPrice(int level) => levelPrice[Mathf.Clamp(level, 1, levelPrice.Length) - 1];

        public float UpgradeMinutes(string kind, int level) => Mathf.Round(Room(kind).minutes * LevelPrice(level));

        public List<Price> UpgradeCost(string kind, int level, int count) =>
            Room(kind).cost.ConvertAll(p => new Price { item = p.item, count = Mathf.CeilToInt(p.count * LevelPrice(level) * count) });

        /// <summary>Какой этаж открывает генераторная этого уровня; 0 — никакой.</summary>
        public int FloorFor(int level)
        {
            for (int floor = 1; floor <= BunkerSize.Floors; floor++)
            {
                if (PowerFor(floor) == level)
                {
                    return floor;
                }
            }
            return 0;
        }

        public int PowerFor(int floor) => floor < 2 || floor - 2 >= floorPower.Length ? 0 : floorPower[floor - 2];
    }
}
