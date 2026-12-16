using System;
using System.Collections.Generic;
using System.IO;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Save
{
    /// <summary>Итог последнего рейда (для экрана базы).</summary>
    public class RaidResult
    {
        public bool Survived;
        public List<ItemStack> Items = new List<ItemStack>();
        /// <summary>Не поместилось на склад — потеряно.</summary>
        public List<ItemStack> Lost = new List<ItemStack>();
    }

    /// <summary>
    /// Состояние игры между сценами: склад базы, лагерь (постройки и стройки), сборы в рейд, итог рейда.
    /// Живёт всю игру (DontDestroyOnLoad). Склад и лагерь сохраняются в JSON
    /// (после действий, при сворачивании и выходе из игры).
    /// </summary>
    [AutoStaticsCleanup]
    public partial class GameSession : MonoBehaviour
    {
        private const string SaveFileName = "survival_life_save.json";
        // 1 — склад; 2 — + лагерь (постройки, стройки, производство)
        private const int SaveVersion = 2;
        private const int EmergencyAmmo = 12;

        private static GameSession instance;

        private readonly List<ItemStack> stash = new List<ItemStack>();
        private ItemDatabase database;
        private List<ItemStack> pendingLoadout;
        private bool loaded;

        public static GameSession Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[GameSession]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<GameSession>();
                }
                return instance;
            }
        }

        public IReadOnlyList<ItemStack> Stash => stash;
        /// <summary>Постройки на участках, идущие стройки и производство. Сохраняется в JSON.</summary>
        public CampState Camp { get; private set; } = new CampState();

        /// <summary>Склад изменился (добавили, забрали, сбросили).</summary>
        public event Action StashChanged;
        public RaidResult LastRaid { get; private set; }
        public bool HasPendingLoadout => pendingLoadout != null;

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);
        private static string TempSavePath => SavePath + ".tmp";

        /// <summary>Вызывается из SessionBootstrap в каждой сцене.</summary>
        public void Initialize(ItemDatabase itemDatabase)
        {
            if (itemDatabase != null)
            {
                database = itemDatabase;
            }
            if (!loaded && database != null)
            {
                Load();
                loaded = true;
            }
        }

        // ---------- Рейд ----------

        /// <summary>Сколько и чего возьмём в рейд со склада (без изменения склада).</summary>
        public List<ItemStack> PreviewLoadout() => BuildLoadout(false);

        public void StartRaid()
        {
            pendingLoadout = BuildLoadout(true);
            LastRaid = null;
            Save();
            SceneManager.LoadScene(SceneNames.Raid);
        }

        /// <summary>Рюкзак забирает сборы один раз при старте рейда.</summary>
        public List<ItemStack> TakePendingLoadout()
        {
            List<ItemStack> loadout = pendingLoadout;
            pendingLoadout = null;
            return loadout;
        }

        /// <summary>Конец рейда: выжил — всё из рюкзака на склад; погиб — всё потеряно.</summary>
        public void CompleteRaid(bool survived, IEnumerable<ItemStack> carried)
        {
            var result = new RaidResult { Survived = survived };
            if (carried != null)
            {
                foreach (ItemStack stack in carried)
                {
                    if (stack == null || stack.IsEmpty)
                    {
                        continue;
                    }
                    Merge(result.Items, stack.item, stack.count);
                    if (survived)
                    {
                        int added = AddToStash(stack.item, stack.count);
                        if (added < stack.count)
                        {
                            Merge(result.Lost, stack.item, stack.count - added);
                        }
                    }
                }
            }

            LastRaid = result;
            pendingLoadout = null;
            Save();
        }

        public void ReturnToBase()
        {
            SceneManager.LoadScene(SceneNames.Base);
        }

        // ---------- Склад ----------

        public int CountInStash(ItemData item)
        {
            ItemStack stack = stash.Find(s => s.item == item);
            return stack != null ? stack.count : 0;
        }

        /// <summary>Вместимость склада в штуках (0 — без лимита: лагерь ещё не открывали).</summary>
        public int StashCapacity => Camp.storageCapacity;

        /// <summary>Сколько всего штук на складе.</summary>
        public int StashTotal
        {
            get
            {
                int total = 0;
                foreach (ItemStack stack in stash)
                {
                    total += stack.count;
                }
                return total;
            }
        }

        public int StashFree => StashCapacity > 0 ? Mathf.Max(0, StashCapacity - StashTotal) : int.MaxValue;

        /// <summary>Кладёт на склад сколько влезет. Возвращает, сколько положено.</summary>
        public int AddToStash(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return 0;
            }
            int added = Mathf.Min(count, StashFree);
            if (added <= 0)
            {
                return 0;
            }
            Merge(stash, item, added);
            StashChanged?.Invoke();
            return added;
        }

        /// <summary>Вызывает база, когда меняются постройки со вместимостью.</summary>
        public void SetStashCapacity(int capacity)
        {
            capacity = Mathf.Max(0, capacity);
            if (Camp.storageCapacity == capacity)
            {
                return;
            }
            Camp.storageCapacity = capacity;
            StashChanged?.Invoke();
        }

        public int RemoveFromStash(ItemData item, int count)
        {
            ItemStack stack = stash.Find(s => s.item == item);
            if (stack == null || count <= 0)
            {
                return 0;
            }
            int removed = Mathf.Min(count, stack.count);
            stack.count -= removed;
            if (stack.count <= 0)
            {
                stash.Remove(stack);
            }
            StashChanged?.Invoke();
            return removed;
        }

        /// <summary>Хватает ли на складе всего из списка.</summary>
        public bool HasInStash(IEnumerable<ItemStack> cost)
        {
            if (cost == null)
            {
                return true;
            }
            foreach (ItemStack stack in cost)
            {
                if (stack != null && !stack.IsEmpty && CountInStash(stack.item) < stack.count)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Списывает всё из списка, только если хватает всего. Иначе ничего не трогает.</summary>
        public bool TryPayFromStash(IEnumerable<ItemStack> cost)
        {
            if (!HasInStash(cost))
            {
                return false;
            }
            if (cost != null)
            {
                foreach (ItemStack stack in cost)
                {
                    if (stack != null && !stack.IsEmpty)
                    {
                        RemoveFromStash(stack.item, stack.count);
                    }
                }
            }
            return true;
        }

        /// <summary>Отладка: по N штук каждого ресурса, еды/воды и патронов на склад.</summary>
        public void DebugAddResources(int count)
        {
            if (database == null)
            {
                return;
            }
            foreach (ItemData item in database.Items)
            {
                if (item != null && (item.category == ItemCategory.Resource ||
                                     item.category == ItemCategory.Food ||
                                     item.category == ItemCategory.Ammo))
                {
                    AddToStash(item, count);
                }
            }
            Save();
        }

        public void ResetSave()
        {
            stash.Clear();
            Camp = new CampState();
            LastRaid = null;
            pendingLoadout = null;
            foreach (string path in new[] { SavePath, TempSavePath })
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            StashChanged?.Invoke();
            Debug.Log("[GameSession] Сохранение сброшено.");
        }

        // ---------- Сборы ----------

        private List<ItemStack> BuildLoadout(bool removeFromStash)
        {
            var loadout = new List<ItemStack>();
            if (database == null)
            {
                return loadout;
            }

            // (id, сколько максимум берём)
            var rules = new (string id, int max)[]
            {
                ("ammo_pistol", 48),
                ("bandage", 2),
                ("medkit", 1),
                ("grenade", 2),
            };

            foreach (var rule in rules)
            {
                ItemData item = database.GetById(rule.id);
                if (item == null)
                {
                    continue;
                }

                int take = Mathf.Min(CountInStash(item), rule.max);
                if (removeFromStash && take > 0)
                {
                    RemoveFromStash(item, take);
                }

                // Аварийные патроны, чтобы не застрять без возможности стрелять
                if (rule.id == "ammo_pistol" && take < EmergencyAmmo)
                {
                    take = EmergencyAmmo;
                }

                if (take > 0)
                {
                    loadout.Add(new ItemStack(item, take));
                }
            }

            return loadout;
        }

        // ---------- Сохранение ----------

        private void OnApplicationPause(bool paused)
        {
            // Телефон: свернули игру — дальше её могут закрыть без предупреждения
            if (paused && loaded)
            {
                Save();
            }
        }

        private void OnApplicationQuit()
        {
            if (loaded)
            {
                Save();
            }
        }

        [Serializable]
        private class SaveData
        {
            public int version;
            public List<SavedStack> stash = new List<SavedStack>();
            /// <summary>С версии 2. В старых сохранениях нет — лагерь начнётся с дома и склада.</summary>
            public CampState camp;
        }

        [Serializable]
        private class SavedStack
        {
            public string id;
            public int count;
        }

        public void Save()
        {
            var data = new SaveData { version = SaveVersion, camp = Camp };
            foreach (ItemStack stack in stash)
            {
                if (!stack.IsEmpty)
                {
                    data.stash.Add(new SavedStack { id = stack.item.id, count = stack.count });
                }
            }

            try
            {
                // Сначала во временный файл, потом подменяем: если игру убьют посреди записи,
                // старое сохранение останется целым
                File.WriteAllText(TempSavePath, JsonUtility.ToJson(data, true));
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                }
                File.Move(TempSavePath, SavePath);
            }
            catch (Exception e)
            {
                Debug.LogError("[GameSession] Не удалось сохранить: " + e.Message);
            }
        }

        private void Load()
        {
            stash.Clear();
            Camp = new CampState();

            // Запись прервалась между удалением старого и переименованием нового — берём новый
            string path = File.Exists(SavePath) ? SavePath : TempSavePath;
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data == null)
                {
                    return;
                }
                if (data.version > SaveVersion)
                {
                    Debug.LogWarning($"[GameSession] Сохранение из более новой версии игры ({data.version} > {SaveVersion})");
                }

                if (data.camp != null && data.camp.lots != null)
                {
                    Camp = data.camp;
                }
                if (data.stash == null)
                {
                    return;
                }

                foreach (SavedStack saved in data.stash)
                {
                    ItemData item = database.GetById(saved.id);
                    if (item == null)
                    {
                        Debug.LogWarning("[GameSession] В сохранении неизвестный предмет: " + saved.id);
                        continue;
                    }
                    Merge(stash, item, saved.count); // без лимита: вместимость пересчитает база
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[GameSession] Не удалось загрузить сохранение: " + e.Message);
            }
        }

        private static void Merge(List<ItemStack> list, ItemData item, int count)
        {
            ItemStack existing = list.Find(s => s.item == item);
            if (existing != null)
            {
                existing.count += count;
            }
            else
            {
                list.Add(new ItemStack(item, count));
            }
        }
    }
}
