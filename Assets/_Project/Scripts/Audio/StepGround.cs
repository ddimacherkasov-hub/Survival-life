using System;
using UnityEngine;

namespace SurvivalLife.Audio
{
    /// <summary>По чему идут. Порядок хранится в картах, новое — только в конец (не больше восьми).</summary>
    public enum StepSurface : byte
    {
        Dirt,
        Grass,
        Concrete,
        Metal,
        Wood,
        Water,
    }

    /// <summary>
    /// Карта поверхностей сцены: на каждый метр записано, земля там, трава, бетон, металл, дерево или вода и есть ли крыша.
    /// Узнать поверхность — прочитать один байт, поэтому хватает и на героя, и на толпу. Карты Resources/StepMaps/&lt;сцена&gt;.bytes
    /// снимает со сцен Survival Life → Sound → Build Step Maps: пересоздал сцену рейда или базы — запусти и его.
    /// </summary>
    public sealed class StepGround
    {
        public const string Folder = "StepMaps/";
        public const int Header = 16;
        public const byte Roof = 8;
        private const byte KindMask = 7;

        /// <summary>Конец имени звука: step_metal, step_zombie_metal… Порядок как у <see cref="StepSurface"/>.</summary>
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        public static readonly string[] Names = { "dirt", "grass", "concrete", "metal", "wood", "water" };

        private readonly byte[] cells;
        private readonly int width, height;
        private readonly float minX, minZ;

        private StepGround(byte[] bytes)
        {
            cells = bytes;
            width = BitConverter.ToInt32(bytes, 0);
            height = BitConverter.ToInt32(bytes, 4);
            minX = BitConverter.ToSingle(bytes, 8);
            minZ = BitConverter.ToSingle(bytes, 12);
        }

        /// <summary>Карта сцены; нет её — null, тогда шаги по одному звуку на всю локацию, как раньше.</summary>
        public static StepGround Load(string scene)
        {
            var asset = Resources.Load<TextAsset>(Folder + scene);
            byte[] bytes = asset != null ? asset.bytes : null;
            return bytes != null && bytes.Length > Header ? new StepGround(bytes) : null;
        }

        /// <summary>Что под ногами. За краем карты — false.</summary>
        public bool TryGet(Vector3 position, out StepSurface surface, out bool roof)
        {
            int x = Mathf.FloorToInt(position.x - minX), z = Mathf.FloorToInt(position.z - minZ);
            bool inside = x >= 0 && z >= 0 && x < width && z < height;
            byte cell = inside ? cells[Header + z * width + x] : (byte)0;
            surface = (StepSurface)(cell & KindMask);
            roof = (cell & Roof) != 0;
            return inside;
        }
    }
}
