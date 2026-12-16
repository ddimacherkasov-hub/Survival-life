using System;
using System.Collections.Generic;
using System.IO;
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
    }

    /// <summary>
    /// Состояние игры между сценами: склад базы, сборы в рейд, итог рейда.
    /// Живёт всю игру (DontDestroyOnLoad). Склад сохраняется в JSON.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class GameSession : MonoBehaviour
    {
        private const string SaveFileName = "survival_life_save.json";
        private const int SaveVersion = 1;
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
        public RaidResult LastRaid { get; private set; }
        public bool HasPendingLoadout => pendingLoadout != null;

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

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
                        AddToStash(stack.item, stack.count);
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

        public void AddToStash(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return;
            }
            Merge(stash, item, count);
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
            return removed;
        }

        public void ResetSave()
        {
            stash.Clear();
            LastRaid = null;
            pendingLoadout = null;
            if (File.Exists(SavePath))
            {
                File.Delete(SavePath);
            }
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

        [Serializable]
        private class SaveData
        {
            public int version;
            public List<SavedStack> stash = new List<SavedStack>();
        }

        [Serializable]
        private class SavedStack
        {
            public string id;
            public int count;
        }

        public void Save()
        {
            var data = new SaveData { version = SaveVersion };
            foreach (ItemStack stack in stash)
            {
                if (!stack.IsEmpty)
                {
                    data.stash.Add(new SavedStack { id = stack.item.id, count = stack.count });
                }
            }

            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogError("[GameSession] Не удалось сохранить: " + e.Message);
            }
        }

        private void Load()
        {
            stash.Clear();
            if (!File.Exists(SavePath))
            {
                return;
            }

            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                if (data == null || data.stash == null)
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
                    AddToStash(item, saved.count);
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
