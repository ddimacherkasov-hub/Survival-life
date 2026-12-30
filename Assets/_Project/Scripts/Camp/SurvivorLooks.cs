using System;
using System.Collections.Generic;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Что житель делает на рабочем месте: клип и инструмент модели (<see cref="ResidentFigure"/>).</summary>
    public enum WorkPose
    {
        None,
        /// <summary>Рыхлит грядку тяпкой.</summary>
        Dig,
        /// <summary>Чинит деталь молотком на наковальне.</summary>
        Repair,
        /// <summary>Сматывает бинт, проверяет лекарства.</summary>
        Heal,
    }

    /// <summary>
    /// Как выглядят выжившие: какая 3D-модель у кого. Модель выбирается по имени, поэтому человек всегда выглядит одинаково
    /// (у ворот, в лагере, после загрузки), а в сохранение ничего не пишется. Только вид.
    /// Ассет — Data/Survivors/SurvivorLooks.asset (создаёт генератор базы, если нет). Новое имя в SurvivorSettings — добавь его и сюда.
    /// </summary>
    [CreateAssetMenu(fileName = "SurvivorLooks", menuName = "Survival Life/Survivor Looks")]
    public class SurvivorLooks : ScriptableObject
    {
        [Serializable]
        public class Look
        {
            public CharacterSkin skin;
            [Tooltip("Имена из SurvivorSettings, которым идёт эта модель")]
            public List<string> names = new List<string>();
            [Tooltip("id постройки, у которой он сам занимается делом, когда свободен (garden, workshop, infirmary); пусто — просто гуляет")]
            public string trade;
            [Tooltip("Боец: так выглядят только те, чьё имя в списке. Человек с незнакомым именем его лица не получит")]
            public bool fighter;
            [Tooltip("Только для тех, чьё имя в списке: человеку с незнакомым именем не достанется (Нора)")]
            public bool personal;
            [Tooltip("Наряды этой модели, у каждого имени свой; пусто — все одеты одинаково")]
            public Wardrobe wardrobe;
        }

        [Serializable]
        public class WorkSpot
        {
            [Tooltip("Путь от края участка до места, от центра участка (X, Z — как на карте базы); последняя точка — где стоять")]
            public Vector3[] way;
            [Tooltip("Куда смотрит, градусы")]
            public float yaw;
        }

        [Serializable]
        public class WorkPlace
        {
            [Tooltip("id постройки")]
            public string buildingId;
            public WorkPose pose;
            [Tooltip("Места по порядку; кому не хватило — стоит у края участка")]
            public List<WorkSpot> spots = new List<WorkSpot>();
        }

        public List<Look> looks = new List<Look>();
        [Tooltip("Радистка у радиовышки (RadioOperator)")]
        public CharacterSkin radioOperator;
        [Tooltip("Снайпер на сторожевой вышке (TowerSniper)")]
        public CharacterSkin towerSniper;
        [Tooltip("Где и как работают на виду (CampLife.Work)")]
        public List<WorkPlace> workPlaces = new List<WorkPlace>();

        public WorkPlace PlaceFor(string buildingId) => workPlaces.Find(p => p.buildingId == buildingId);

        /// <summary>id постройки по ремеслу выжившего или null.</summary>
        public string TradeOf(SurvivorState survivor) => survivor != null && survivor.IsNora ? "workshop" : LookFor(survivor)?.trade;

        /// <summary>Модель выжившего; null — моделей нет, остаётся капсула. Имени нет в списках — любая, но всегда одна и та же.</summary>
        public CharacterSkin SkinFor(SurvivorState survivor) => LookFor(survivor)?.skin;

        /// <summary>Он выглядит бойцом (автомат или дробовик, разгрузка).</summary>
        public bool IsFighter(SurvivorState survivor) => LookFor(survivor)?.fighter ?? false;

        /// <summary>Одеть его модель: у людей с одной моделью разная одежда.</summary>
        public void Dress(ResidentFigure figure, SurvivorState survivor)
        {
            Wardrobe wardrobe = LookFor(survivor)?.wardrobe;
            if (figure != null && wardrobe != null)
            {
                figure.Wear(wardrobe, wardrobe.OutfitFor(SurvivorNames.Key(survivor.name), Hash(survivor) / Mathf.Max(1, looks.Count)));
            }
        }

        private Look LookFor(SurvivorState survivor)
        {
            if (survivor == null || looks.Count == 0)
            {
                return null;
            }
            foreach (Look look in looks)
            {
                if (look.names.Contains(SurvivorNames.Key(survivor.name)))
                {
                    return look;
                }
            }
            int sum = Hash(survivor);
            List<Look> common = looks.FindAll(l => !l.fighter && !l.personal);
            return common.Count > 0 ? common[sum % common.Count] : null;
        }

        /// <summary>Число для человека с незнакомым именем: всегда одно и то же.</summary>
        private static int Hash(SurvivorState survivor)
        {
            int sum = 0;
            foreach (char letter in survivor.id ?? survivor.name ?? string.Empty)
            {
                sum = (sum * 31 + letter) & 0xffff;
            }
            return sum;
        }
    }
}
