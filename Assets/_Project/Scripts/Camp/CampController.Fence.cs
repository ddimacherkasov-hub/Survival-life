using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Одна секция забора: кусок ограды с собственной прочностью.</summary>
    public class FenceSection
    {
        /// <summary>Номер по порядку — тот же, что у пролёта в <see cref="FenceBreach"/>.</summary>
        public int Index;
        /// <summary>Сторона × 100 + место вдоль неё: идёт в сохранение.</summary>
        public int Key;
        public Vector3 Center;
        public Vector3 Outward;
        internal float Damage;
    }

    /// <summary>
    /// Забор базы (29.12): прокачивается сразу весь, а прочность у каждой секции своя. Уровень — обычная постройка
    /// «fence» на особом участке lot_fence (вокруг всего двора), поэтому цена, таймер, строители и окно — общие.
    /// Орда ломает секции; сломанная секция — дыра, пока забор не починят (одной кнопкой, весь).
    /// До этого у ограды ставили частоколы: в старых играх они разобраны, а потраченное вернулось на склад.
    /// </summary>
    public partial class CampController
    {
        public const string FenceId = "fence";
        /// <summary>Частокол: больше не строится, данные нужны, чтобы вернуть его цену.</summary>
        public const string PalisadeId = "wall";

        [Header("Забор")]
        [Tooltip("С какого расстояния до забора (м) с ним можно работать: между ним и героем стоят турели")]
        [SerializeField] private float fenceReach = 4.5f;

        private BuildingLot fenceLot;
        private List<FenceSection> sections;

        /// <summary>Прочность какой-то секции изменилась (удар, починка, новый уровень).</summary>
        public event Action FenceChanged;

        /// <summary>Что вернулось за разобранные частоколы (пусто — их не было). Один раз, при первом входе в старую игру.</summary>
        public List<ItemStack> PalisadeRefund { get; } = new List<ItemStack>();

        public static bool IsFence(BuildingLot lot) => lot != null && lot.Size == LotSize.Fence;

        /// <summary>Участок забора; null — на сцене его нет.</summary>
        public BuildingLot FenceLot => fenceLot != null ? fenceLot : fenceLot = lots.Find(IsFence);

        /// <summary>Уровень забора, не меньше 1.</summary>
        public int FenceLevel => Mathf.Max(1, State.MaxBuiltLevel(FenceId));

        /// <summary>Прочность одной целой секции.</summary>
        public float FenceHealth
        {
            get
            {
                BuildingData data = buildingDatabase != null ? buildingDatabase.GetById(FenceId) : null;
                BuildingLevel level = data != null ? data.GetLevel(Mathf.Min(FenceLevel, data.MaxLevel)) : null;
                return Mathf.Max(1f, level != null ? level.fenceHealth : 60f);
            }
        }

        public IReadOnlyList<FenceSection> FenceSections => sections ??= FindSections();

        private List<FenceSection> FindSections()
        {
            var found = new List<FenceSection>();
            foreach (BaseFence fence in FindObjectsByType<BaseFence>())
            {
                List<Transform> spans = FenceBreach.SpansOf(fence);
                for (int i = 0; i < spans.Count; i++)
                {
                    Vector3 at = spans[i].position;
                    Vector3 outward = spans[i].forward;
                    found.Add(new FenceSection
                    {
                        Index = i,
                        Center = new Vector3(at.x, 0f, at.z),
                        Outward = new Vector3(outward.x, 0f, outward.z).normalized,
                    });
                }
                if (found.Count > 0)
                {
                    break; // у ворот пролётов нет
                }
            }
            for (int side = 0; side < 4; side++)
            {
                List<FenceSection> own = found.FindAll(s => NightBattleView.SideIndex(s.Outward) == side);
                own.Sort((a, b) => side % 2 == 0 ? a.Center.x.CompareTo(b.Center.x) : a.Center.z.CompareTo(b.Center.z));
                for (int i = 0; i < own.Count; i++)
                {
                    own[i].Key = side * 100 + i;
                }
            }
            foreach (FenceDamage saved in State.fence)
            {
                FenceSection section = found.Find(s => s.Key == saved.key);
                if (section != null)
                {
                    section.Damage = saved.damage;
                }
            }
            return found;
        }

        // ---------- Прочность ----------

        public bool IsSectionBroken(int index) => SectionLeft(index) <= 0f;

        public float SectionLeft(int index) =>
            index < 0 || index >= FenceSections.Count ? 0f : Mathf.Max(0f, FenceHealth - sections[index].Damage);

        /// <summary>Доля поломки секции 0..1.</summary>
        public float SectionDamage(int index) =>
            index < 0 || index >= FenceSections.Count ? 0f : Mathf.Clamp01(sections[index].Damage / FenceHealth);

        public int BrokenSections
        {
            get
            {
                int count = 0;
                for (int i = 0; i < FenceSections.Count; i++)
                {
                    count += IsSectionBroken(i) ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>Доля поломки всего забора 0..1.</summary>
        public float FenceDamageFraction
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < FenceSections.Count; i++)
                {
                    sum += SectionDamage(i);
                }
                return sections.Count > 0 ? sum / sections.Count : 0f;
            }
        }

        /// <summary>Ударить секцию. Возвращает, сколько урона она приняла.</summary>
        public float DamageSection(int index, float amount)
        {
            float taken = Mathf.Min(amount, SectionLeft(index));
            if (taken <= 0f)
            {
                return 0f;
            }
            FenceSection section = sections[index];
            section.Damage += taken;
            FenceDamage saved = State.fence.Find(d => d.key == section.Key);
            if (saved == null)
            {
                State.fence.Add(saved = new FenceDamage { key = section.Key });
            }
            saved.damage = section.Damage;
            FenceChanged?.Invoke();
            return taken;
        }

        /// <summary>
        /// Удар орды или рейдеров, который считается на цифрах: ломают несколько секций (не больше
        /// <see cref="NightAttackSettings.fallSections"/>), в дыры лезут дальше. Возвращает, сколько урона осталось.
        /// </summary>
        public float DamageFence(float damage)
        {
            int limit = attackSettings != null ? attackSettings.fallSections : 6;
            var standing = new List<int>();
            for (int i = 0; i < FenceSections.Count; i++)
            {
                if (!IsSectionBroken(i))
                {
                    standing.Add(i);
                }
            }
            while (damage > 0.01f && limit-- > 0 && standing.Count > 0)
            {
                int pick = UnityEngine.Random.Range(0, standing.Count);
                damage -= DamageSection(standing[pick], damage);
                standing.RemoveAt(pick);
            }
            return Mathf.Max(0f, damage);
        }

        /// <summary>Весь забор снова цел (починили или достроили новый уровень).</summary>
        private void MendFence()
        {
            State.fence.Clear();
            foreach (FenceSection section in FenceSections)
            {
                section.Damage = 0f;
            }
            FenceChanged?.Invoke();
        }

        /// <summary>
        /// Цена починки всего забора. Сломанная секция стоит долю цены уровня: полная цена рассчитана на
        /// <see cref="NightAttackSettings.repairSections"/> секций, а не на весь периметр.
        /// </summary>
        private List<ItemStack> FenceRepairCost()
        {
            var cost = new List<ItemStack>();
            BuildingLevel level = LevelData(GetState(FenceLot));
            float broken = FenceDamageFraction * FenceSections.Count;
            if (level == null || broken <= 0f)
            {
                return cost;
            }
            float factor = (attackSettings != null ? attackSettings.repairCostFactor / attackSettings.repairSections : 0.025f) *
                           broken * (1f - ManagerBonus(SurvivorStat.Wits));
            foreach (ItemStack stack in level.cost)
            {
                int count = Mathf.CeilToInt(stack.count * factor - 0.001f);
                if (stack.item != null && count > 0)
                {
                    cost.Add(new ItemStack(stack.item, count));
                }
            }
            return cost;
        }

        // ---------- Где забор ----------

        /// <summary>Ближайшая к точке секция; −1 — забора нет.</summary>
        public int NearestSection(Vector3 from)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < FenceSections.Count; i++)
            {
                Vector3 to = sections[i].Center - from;
                to.y = 0f;
                if (to.sqrMagnitude < bestDistance)
                {
                    bestDistance = to.sqrMagnitude;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Сколько от героя до линии забора.</summary>
        private float DistanceToFence()
        {
            int near = hero != null ? NearestSection(hero.position) : -1;
            return near < 0 ? 0f : Mathf.Abs(Vector3.Dot(hero.position - sections[near].Center, sections[near].Outward));
        }

        /// <summary>Участок забора «живёт» у ближайшей к герою секции: сюда ведут стрелки и камера.</summary>
        private void UpdateFenceAnchor()
        {
            if (FenceLot == null || hero == null)
            {
                return;
            }
            int near = NearestSection(hero.position);
            if (near >= 0)
            {
                fenceLot.SetAnchor(sections[near].Center);
            }
        }

        // ---------- Старые игры ----------

        /// <summary>
        /// Забор появляется в любой игре. В старой он не хуже, чем выглядел (раньше вид шёл от уровня Дома), частоколы
        /// разобраны, и всё, что на них потратили, лежит на складе — даже сверх его вместимости.
        /// </summary>
        private void EnsureFence()
        {
            if (FenceLot == null || State.Get(fenceLot.Id) != null)
            {
                return;
            }
            List<LotState> palisades = State.lots.FindAll(l => l.buildingId == PalisadeId);
            BuildingData old = buildingDatabase != null ? buildingDatabase.GetById(PalisadeId) : null;
            foreach (LotState state in palisades)
            {
                for (int level = 1; old != null && level <= Mathf.Max(state.level, state.targetLevel); level++)
                {
                    foreach (ItemStack stack in old.GetLevel(level)?.cost ?? new List<ItemStack>())
                    {
                        ItemStack sum = PalisadeRefund.Find(s => s.item == stack.item);
                        if (sum != null)
                        {
                            sum.count += stack.count;
                        }
                        else if (stack.item != null)
                        {
                            PalisadeRefund.Add(new ItemStack(stack.item, stack.count));
                        }
                    }
                }
                Vacate(state);
            }
            foreach (ItemStack stack in PalisadeRefund)
            {
                Session.ReturnToStash(stack.item, stack.count);
            }
            LotState fence = State.GetOrCreate(fenceLot.Id);
            fence.buildingId = FenceId;
            fence.level = fence.targetLevel = Mathf.Max(palisades.Count > 0 ? 2 : 1, State.initialized ? Mathf.Clamp(HomeLevel, 1, 3) : 1);
            Debug.Log($"[Camp] Забор: ур. {fence.level}, разобрано частоколов {palisades.Count}");
            Session.Save();
        }

        /// <summary>Освободить участок. Ловушка перед оградой остаётся на месте.</summary>
        private void Vacate(LotState state)
        {
            State.lots.Remove(state);
            if (!string.IsNullOrEmpty(state.trapId))
            {
                State.GetOrCreate(state.lotId).trapId = state.trapId;
            }
        }
    }
}
