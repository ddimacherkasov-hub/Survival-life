using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    public enum MineCheck
    {
        Ok,
        /// <summary>На этой стороне все мины на месте.</summary>
        Full,
        NeedWorkshop,
        TooFar,
        NotEnoughResources,
    }

    /// <summary>
    /// Мины за забором (29.12): одной кнопкой минируется целая сторона. Мина рвётся один раз под зомби и задевает соседних;
    /// свои и забор целы. После боя сторону дозаряжают: цена — по числу взорванных. К минному полю заставы отношения не имеют.
    /// Стороны — как в <see cref="NightBattleView.SideIndex"/>: 0 север, 1 восток, 2 юг (ворота), 3 запад.
    /// </summary>
    public partial class CampController
    {
        public const int MinesPerSide = 12;
        private const int AllMines = (1 << MinesPerSide) - 1;
        private const string MineWorkshopId = "workshop";

        /// <summary>Мины поставили или взорвали: на какой стороне.</summary>
        public event Action<int> MinesChanged;

        public int MineWorkshopLevel => attackSettings != null ? attackSettings.mineWorkshopLevel : 2;

        public bool MinesUnlocked => State.MaxBuiltLevel(MineWorkshopId) >= MineWorkshopLevel;

        public bool HasMine(int side, int index) => (MineMask(side) & (1 << index)) != 0;

        public int MinesLeft(int side)
        {
            int count = 0;
            for (int i = 0; i < MinesPerSide; i++)
            {
                count += HasMine(side, i) ? 1 : 0;
            }
            return count;
        }

        private int MineMask(int side) => State.mines != null && side >= 0 && side < State.mines.Count ? State.mines[side] : 0;

        private void SetMines(int side, int mask)
        {
            State.mines ??= new List<int>();
            while (State.mines.Count < 4)
            {
                State.mines.Add(0);
            }
            State.mines[side] = mask;
            MinesChanged?.Invoke(side);
        }

        /// <summary>Где лежит мина. На юге ряд ближе к забору и без середины: там дорога, орда расходится от неё вдоль забора.</summary>
        public static Vector3 MinePoint(int side, int index, float fenceHalf)
        {
            Vector3 outward = side switch { 0 => Vector3.forward, 1 => Vector3.right, 2 => Vector3.back, _ => Vector3.left };
            Vector3 along = new Vector3(Mathf.Abs(outward.z), 0f, Mathf.Abs(outward.x));
            const float step = 3f;
            float shift = (index - (MinesPerSide - 1) * 0.5f) * step;
            if (side == 2)
            {
                shift += Mathf.Sign(shift) * step * 0.5f;
            }
            float jitter = (index * 7 % 5 - 2) * 0.14f; // не по линейке
            return outward * (fenceHalf + (side == 2 ? 1.9f : 2.7f) + jitter) + along * (shift + jitter);
        }

        /// <summary>Цена за недостающие мины стороны (все на месте — пусто).</summary>
        public List<ItemStack> MinesCost(int side)
        {
            var cost = new List<ItemStack>();
            int missing = MinesPerSide - MinesLeft(side);
            if (attackSettings == null || missing <= 0)
            {
                return cost;
            }
            foreach (ItemStack stack in attackSettings.mineSideCost)
            {
                if (stack != null && stack.item != null)
                {
                    cost.Add(new ItemStack(stack.item, Mathf.CeilToInt(stack.count * missing / (float)MinesPerSide)));
                }
            }
            return cost;
        }

        public MineCheck CanLayMines(int side)
        {
            if (MinesLeft(side) >= MinesPerSide)
            {
                return MineCheck.Full;
            }
            if (!MinesUnlocked)
            {
                return MineCheck.NeedWorkshop;
            }
            if (!IsHeroNear(FenceLot))
            {
                return MineCheck.TooFar;
            }
            return Session.HasForCamp(MinesCost(side)) ? MineCheck.Ok : MineCheck.NotEnoughResources;
        }

        /// <summary>Заминировать всю сторону (или дозарядить): к самой стене идти не нужно, хватит стоять у забора.</summary>
        public bool TryLayMines(int side)
        {
            if (CanLayMines(side) != MineCheck.Ok || !Session.TryPayForCamp(MinesCost(side)))
            {
                return false;
            }
            SetMines(side, AllMines);
            Debug.Log($"[Camp] Мины: сторона {side}");
            Session.Save();
            return true;
        }

        /// <summary>Мина взорвалась.</summary>
        public void SpendMine(int side, int index) => SetMines(side, MineMask(side) & ~(1 << index));
    }
}
