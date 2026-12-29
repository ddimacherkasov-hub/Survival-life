using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Можно ли сейчас переставить постройку (и почему нет).</summary>
    public enum MoveCheck
    {
        Ok,
        /// <summary>Не двигается совсем: второго такого места нет или участок пуст.</summary>
        Fixed,
        /// <summary>Идёт стройка или улучшение.</summary>
        Constructing,
        /// <summary>Внутри что-то делают (крафт ещё не готов).</summary>
        Crafting,
        /// <summary>У ограды бой: орда или рейдеры.</summary>
        Battle,
        /// <summary>Некуда: нет ни свободного места такого типа, ни постройки, с которой поменяться.</summary>
        NoPlace,
        /// <summary>Герой далеко.</summary>
        TooFar,
    }

    /// <summary>
    /// Перестановка построек: бесплатно и сразу. Во дворе — куда угодно (<see cref="TryMoveAt"/>), у забора и на заставе —
    /// на свободный участок того же типа или местами с другой постройкой.
    /// Переезжает всё состояние участка (<see cref="LotState"/>: уровень, поломка, запасы, ловушка, мебель), меняется только
    /// его адрес; работники идут следом. Выбор места — тот же режим, что у новой постройки (<see cref="Placing"/>).
    /// </summary>
    public partial class CampController
    {
        /// <summary>С какого участка сейчас переставляем (null — выбирают место для новой постройки или ничего не выбирают).</summary>
        public BuildingLot Moving { get; private set; }

        /// <summary>Постройка переехала: (откуда, куда). При обмене местами на «откуда» стоит вторая постройка.</summary>
        public event Action<BuildingLot, BuildingLot> LotMoved;

        private NightAttackController nightAttacks;
        private RaiderController raiderAttacks;

        /// <summary>У ограды сейчас бой (орда ночью или рейдеры днём).</summary>
        public bool IsUnderAttack
        {
            get
            {
                if (nightAttacks == null)
                {
                    nightAttacks = GetComponent<NightAttackController>();
                }
                if (raiderAttacks == null)
                {
                    raiderAttacks = GetComponent<RaiderController>();
                }
                return (nightAttacks != null && nightAttacks.HoldsHero) || (raiderAttacks != null && raiderAttacks.IsBattle);
            }
        }

        /// <summary>Двигается ли такая постройка вообще: во дворе — любая, у забора и на заставе — если мест её типа больше одного.</summary>
        public bool IsMovable(BuildingLot lot) =>
            lot != null && !lot.IsEmpty && (IsYardLot(lot) || lots.Exists(l => l != lot && l.Size == lot.Size));

        /// <summary>Можно ли снять постройку с места прямо сейчас (без расстояния и без поиска нового места).</summary>
        private MoveCheck CanLift(BuildingLot lot)
        {
            LotState state = GetState(lot);
            if (state == null || !IsMovable(lot))
            {
                return MoveCheck.Fixed;
            }
            if (IsYardLot(lot))
            {
                return IsUnderAttack ? MoveCheck.Battle : MoveCheck.Ok; // адрес прежний: стройке и крафту переезд не мешает
            }
            if (state.IsConstructing)
            {
                return MoveCheck.Constructing;
            }
            if (state.HasCraft && state.CraftRemainingSeconds(DateTime.UtcNow) > 0f)
            {
                return MoveCheck.Crafting;
            }
            return IsUnderAttack ? MoveCheck.Battle : MoveCheck.Ok;
        }

        public MoveCheck CanMove(BuildingLot lot)
        {
            MoveCheck lift = CanLift(lot);
            if (lift != MoveCheck.Ok)
            {
                return lift;
            }
            if (!IsYardLot(lot) && !lots.Exists(to => CanMoveTo(lot, to)))
            {
                return MoveCheck.NoPlace;
            }
            return IsYardLot(lot) || IsHeroNear(lot) ? MoveCheck.Ok : MoveCheck.TooFar; // во дворе и ставят, и двигают издалека
        }

        /// <summary>Подходит ли место: открытый свободный участок того же типа или постройка, с которой можно поменяться.</summary>
        public bool CanMoveTo(BuildingLot from, BuildingLot to)
        {
            if (from == null || to == null || to == from || from.IsEmpty || !to.CanHost(from.Building) || !IsLotOpen(to))
            {
                return false;
            }
            if (to.IsEmpty)
            {
                // Постройка из сохранения, которой игра не знает, — участок только выглядит пустым
                LotState state = GetState(to);
                return state == null || string.IsNullOrEmpty(state.buildingId);
            }
            // Одинаковые менять местами незачем
            bool same = to.Building == from.Building && to.Level == from.Level && to.Branch == from.Branch;
            return !same && CanLift(to) == MoveCheck.Ok;
        }

        /// <summary>Начать перестановку: подходящие места мигают, выбор — нажатием по участку или «Действием» рядом с ним.</summary>
        public bool BeginMove(BuildingLot lot)
        {
            if (CanMove(lot) != MoveCheck.Ok)
            {
                return false;
            }
            CancelPlacement();
            Moving = lot;
            if (IsYardLot(lot))
            {
                StartYardPlacing(lot.Building);
                return true;
            }
            StartChoosing(lot.Building, lot.Center);
            return true;
        }

        /// <summary>Пока выбирали место, начался бой — выбор отменяется, окно постройки скажет почему.</summary>
        private void StopMovingIfBlocked()
        {
            if (Moving == null && IsYardPlacing && IsUnderAttack)
            {
                CancelPlacement();
                return;
            }
            if (Moving != null && CanLift(Moving) != MoveCheck.Ok)
            {
                BuildingLot lot = Moving;
                CancelPlacement();
                Select(lot);
            }
        }

        /// <summary>Переставить постройку. Место занято — постройки меняются местами.</summary>
        public bool TryMove(BuildingLot from, BuildingLot to)
        {
            if (CanLift(from) != MoveCheck.Ok || !CanMoveTo(from, to))
            {
                return false;
            }
            LotState moved = GetState(from);
            LotState other = GetState(to);
            string fromTrap = moved.trapId, toTrap = other?.trapId; // ловушки остаются на своих местах
            // Накопленное — по прежним работникам, пока адреса старые
            long now = DateTime.UtcNow.Ticks;
            AccrueProduction(moved, now);
            if (other != null && string.IsNullOrEmpty(other.buildingId))
            {
                State.lots.Remove(other);
                other = null;
            }
            if (other != null)
            {
                AccrueProduction(other, now);
            }

            List<SurvivorState> workers = WorkersOf(from.Id);
            List<SurvivorState> otherWorkers = WorkersOf(to.Id);
            workers.ForEach(s => s.job = SurvivorState.LotJobPrefix + to.Id);
            otherWorkers.ForEach(s => s.job = SurvivorState.LotJobPrefix + from.Id);

            bool ready = readyCrafts.Remove(from.Id);
            bool otherReady = readyCrafts.Remove(to.Id);
            if (ready)
            {
                readyCrafts.Add(to.Id);
            }
            if (otherReady)
            {
                readyCrafts.Add(from.Id);
            }

            moved.lotId = to.Id;
            if (other != null)
            {
                other.lotId = from.Id;
                other.trapId = fromTrap;
            }
            else if (!string.IsNullOrEmpty(fromTrap))
            {
                State.GetOrCreate(from.Id).trapId = fromTrap;
            }
            moved.trapId = toTrap;
            Debug.Log($"[Camp] Перестановка: {moved.buildingId} {from.Id} → {to.Id}" +
                      (other != null ? $", {other.buildingId} — обратно" : string.Empty));

            ShowLot(from);
            ShowLot(to);
            to.PlayArrived();
            if (!from.IsEmpty)
            {
                from.PlayArrived();
            }
            FreeHeroFrom(to);
            FreeHeroFrom(from);
            LotMoved?.Invoke(from, to);
            LotChanged?.Invoke(from);
            LotChanged?.Invoke(to);
            Session.NotifySurvivorsChanged();
            Session.Save();
            return true;
        }

        /// <summary>Постройка встала туда, где стоит герой, — отвести его к ближайшему свободному краю участка.</summary>
        private void FreeHeroFrom(BuildingLot lot)
        {
            const float body = 0.35f;
            if (hero == null || lot.IsEmpty)
            {
                return;
            }
            Vector3 center = lot.Center;
            Vector3 offset = hero.position - center;
            Vector2 half = lot.Footprint * 0.5f;
            if (Mathf.Abs(offset.x) >= half.x + body || Mathf.Abs(offset.z) >= half.y + body)
            {
                return;
            }

            float x = Mathf.Clamp(offset.x, -half.x, half.x);
            float z = Mathf.Clamp(offset.z, -half.y, half.y);
            float outX = half.x + body + 0.25f;
            float outZ = half.y + body + 0.25f;
            var sides = new List<Vector3>
            {
                new Vector3(outX, 0f, z), new Vector3(-outX, 0f, z), new Vector3(x, 0f, outZ), new Vector3(x, 0f, -outZ),
            };
            if (lot.Size == LotSize.Perimeter)
            {
                // Между постройкой и забором герой застрянет
                sides.RemoveAll(s => (center + s).sqrMagnitude > center.sqrMagnitude + 0.01f);
            }
            sides.Sort((a, b) => (a - offset).sqrMagnitude.CompareTo((b - offset).sqrMagnitude));
            Physics.SyncTransforms();
            int mask = ~(1 << hero.gameObject.layer);
            int free = sides.FindIndex(s => !Physics.CheckCapsule(center + s + Vector3.up * (body + 0.2f), center + s + Vector3.up * 1.5f,
                body, mask, QueryTriggerInteraction.Ignore));
            Vector3 place = center + sides[Mathf.Max(0, free)];

            var controller = hero.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }
            hero.position = new Vector3(place.x, hero.position.y, place.z);
            if (controller != null)
            {
                controller.enabled = true;
            }
            Physics.SyncTransforms();
        }
    }
}
