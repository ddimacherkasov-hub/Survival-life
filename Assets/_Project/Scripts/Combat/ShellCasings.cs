using System;
using SurvivalLife.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>Какая гильза вылетает из ствола.</summary>
    public enum CasingKind { None, Pistol, Rifle, Shotgun }

    /// <summary>
    /// Объёмные гильзы: вылетают из ствола героя, подпрыгивают, лежат на полу и пропадают. Без физики движка: пол под
    /// гильзой ищется одним лучом при вылете. Числа — Resources/ShellCasings.asset, собирает Models → Build Hero Hands.
    /// </summary>
    public sealed partial class ShellCasings : ScriptableObject
    {
        [Serializable]
        public class Kind
        {
            public CasingKind kind;
            public Mesh mesh;
            [Tooltip("Половина толщины: насколько гильза выше пола, когда лежит")] public float radius = 0.015f;
        }

        [Tooltip("Какая гильза у какого ствола (WeaponData.Family). Нет в списке — гильз нет")]
        public Gun[] guns = new Gun[0];
        public Kind[] kinds = new Kind[0];
        public Material material;
        [Tooltip("Сколько гильз лежит сразу: телефон на низком качестве и все остальные")]
        public int limitLow = 24, limit = 60;
        [Tooltip("Сколько секунд лежит")] public float life = 14f;
        public float gravity = 11f, bounce = 0.38f;

        [Serializable]
        public struct Gun
        {
            public string family;
            public CasingKind kind;
            [Tooltip("Откуда вылетает, в осях ствола")] public Vector3 port;
            [Tooltip("Через сколько секунд после выстрела (затвор, цевьё)")] public float delay;
        }

        [AutoStaticsCleanup] private static ShellCasings loaded;
        [AutoStaticsCleanup] private static CasingPool pool;

        public static ShellCasings Get()
        {
            if (!loaded) loaded = Resources.Load<ShellCasings>("ShellCasings");
            return loaded;
        }

        public bool Of(string family, out Gun gun)
        {
            int i = Array.FindIndex(guns, g => g.family == family);
            gun = i >= 0 ? guns[i] : default;
            return i >= 0 && gun.kind != CasingKind.None;
        }

        /// <summary>Выбросить гильзу. <paramref name="outward"/> — в какую сторону от ствола.</summary>
        public void Throw(Gun casing, Vector3 from, Vector3 outward, Vector3 along, Transform gun)
        {
            Kind look = Array.Find(kinds, k => k.kind == casing.kind);
            if (look == null || !look.mesh || !material) return;
            if (!pool) pool = CasingPool.Create(this, GameSettings.Quality == 0 ? limitLow : limit);
            if (casing.delay > 0f && gun) pool.Later(look, casing, gun);
            else pool.Throw(look, from, outward, along);
        }
    }
}
