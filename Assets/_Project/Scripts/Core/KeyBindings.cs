using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Клавиши ПК, которые игрок меняет в настройках («Управление» → «Клавиши»). Каждое действие узнаётся по клавише,
    /// заданной в коде: собрал <see cref="InputAction"/> — позвал <see cref="Track"/>, дальше замена подставляется сама.
    /// Стрелки, цифры и вторые клавиши (I — рюкзак) не меняются, но уступают, если игрок занял их под другое действие.
    /// Геймпад и экранные кнопки не затрагиваются. Хранится в <see cref="GameSettings"/> (id действий не менять).
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class KeyBindings
    {
        private const string Device = "<Keyboard>/";

        public const string Fire = "fire";
        public const string SeeThrough = "see_through";

        /// <summary>id действия → клавиша по умолчанию. Порядок — как в окне настроек.</summary>
        private static readonly string[,] Defaults =
        {
            { "move_up", "w" }, { "move_down", "s" }, { "move_left", "a" }, { "move_right", "d" },
            { "interact", "e" }, { Fire, "space" }, { "reload", "r" }, { "melee", "f" }, { "swap", "q" },
            { "ammo", "b" }, { "grenade", "g" }, { "grenade_next", "t" }, { "heal", "h" },
            { "bag", "tab" }, { "map", "m" }, { SeeThrough, "leftAlt" },
        };

        private static readonly List<WeakReference<InputAction>> tracked = new List<WeakReference<InputAction>>();

        public static int Count => Defaults.GetLength(0);

        public static string IdAt(int index) => Defaults[index, 0];

        /// <summary>Подставлять в это действие клавиши игрока — сейчас и при каждой смене. Звать после всех AddBinding.</summary>
        public static void Track(InputAction action)
        {
            tracked.RemoveAll(link => !link.TryGetTarget(out _));
            tracked.Add(new WeakReference<InputAction>(action));
            Apply(action);
        }

        /// <summary>Надпись для клавиши действия: «R», «Tab», «Left Alt».</summary>
        public static string Label(string id)
        {
            return InputControlPath.ToHumanReadableString(PathOf(IndexOf(id)), InputControlPath.HumanReadableStringOptions.OmitDevice);
        }

        public static bool WasPressed(string id) => Key(id) is KeyControl key && key.wasPressedThisFrame;

        public static bool IsHeld(string id) => Key(id) is KeyControl key && key.isPressed;

        /// <summary>Назначить клавишу. Если она занята другим действием — клавиши меняются местами.</summary>
        public static void Set(string id, KeyControl key)
        {
            int index = IndexOf(id);
            string path = Device + key.name;
            string old = PathOf(index);
            if (index < 0 || path == old)
            {
                return;
            }
            var changes = new Dictionary<string, string> { [id] = Stored(index, path) };
            int other = Owner(path);
            if (other >= 0)
            {
                changes[IdAt(other)] = Stored(other, old);
            }
            GameSettings.SetKeyPaths(changes);
            ApplyAll();
        }

        public static void ResetAll()
        {
            var changes = new Dictionary<string, string>();
            for (int i = 0; i < Count; i++)
            {
                changes[IdAt(i)] = null;
            }
            GameSettings.SetKeyPaths(changes);
            ApplyAll();
        }

        // ---------- Внутреннее ----------

        private static string Default(int index) => Device + Defaults[index, 1];

        /// <summary>Клавишу по умолчанию не храним: null — удалить запись.</summary>
        private static string Stored(int index, string path) => path == Default(index) ? null : path;

        private static int IndexOf(string id)
        {
            for (int i = 0; i < Count; i++)
            {
                if (IdAt(i) == id)
                {
                    return i;
                }
            }
            return -1;
        }

        private static string PathOf(int index)
        {
            if (index < 0)
            {
                return string.Empty;
            }
            string saved = GameSettings.KeyPath(IdAt(index));
            return string.IsNullOrEmpty(saved) ? Default(index) : saved;
        }

        /// <summary>Какое действие сейчас на этой клавише; −1 — свободна.</summary>
        private static int Owner(string path)
        {
            for (int i = 0; i < Count; i++)
            {
                if (PathOf(i) == path)
                {
                    return i;
                }
            }
            return -1;
        }

        private static KeyControl Key(string id)
        {
            return Keyboard.current != null
                ? InputControlPath.TryFindControl(Keyboard.current, PathOf(IndexOf(id))) as KeyControl
                : null;
        }

        private static void ApplyAll()
        {
            foreach (WeakReference<InputAction> link in tracked)
            {
                if (link.TryGetTarget(out InputAction action))
                {
                    Apply(action);
                }
            }
        }

        private static void Apply(InputAction action)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.path == null || !binding.path.StartsWith(Device, StringComparison.Ordinal))
                {
                    continue;
                }
                string target = Target(binding.path);
                if (binding.effectivePath == target)
                {
                    continue;
                }
                if (target == binding.path)
                {
                    action.RemoveBindingOverride(i);
                }
                else
                {
                    action.ApplyBindingOverride(i, target); // пустой путь — привязка выключена
                }
            }
        }

        private static string Target(string path)
        {
            for (int i = 0; i < Count; i++)
            {
                if (Default(i) == path)
                {
                    return PathOf(i);
                }
            }
            return Owner(path) >= 0 ? string.Empty : path;
        }
    }
}
