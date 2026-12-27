using System;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>Какой набор анимаций у персонажа.</summary>
    public enum SkinKind
    {
        /// <summary>Зомби и боссы-зомби: Resources/Animators/AC_Zombie.</summary>
        Zombie,
        /// <summary>Герой, рейдеры, выжившие: Resources/Animators/AC_Human (стрельба, перезарядка, бросок).</summary>
        Human,
    }

    /// <summary>
    /// 3D-модель персонажа (внешний вид поверх «кубиков»): FBX с гуманоидным скелетом, рост, детали на костях.
    /// Логика, коллайдеры и хитбоксы от модели не зависят. Создаётся меню Survival Life → Models → Setup Skins
    /// по файлам Art/Models/Characters/&lt;id&gt;.fbx (id = id зомби/рейдера, hero — герой).
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Character Skin", fileName = "Skin_")]
    public class CharacterSkin : ScriptableObject
    {
        [Serializable]
        public struct Attachment
        {
            [Tooltip("Модель детали (каска, бронежилет, нарост...)")]
            public GameObject prefab;
            public HumanBodyBones bone;
            public Vector3 position;
            public Vector3 rotation;
            [Tooltip("0 — масштаб 1")]
            public float scale;
        }

        [Serializable]
        public struct MaterialOverride
        {
            [Tooltip("Материал из FBX")]
            public Material source;
            [Tooltip("Чем заменить: свой Toon-материал модели (Data/Skins/Materials/M_<id>), свет и тени настраиваются в нём")]
            public Material material;
        }

        [Tooltip("FBX (Rig: Humanoid) или префаб с Animator")]
        public GameObject model;
        [Tooltip("Пистолет и вариант меша с позами кистей под его рукоятку")]
        public GameObject pistolPrefab;
        public Mesh pistolGripMesh;
        public SkinKind kind = SkinKind.Zombie;
        [Tooltip("Рост в метрах при размере 1 (у зомби умножается на размер типа)")]
        [Min(0.2f)] public float height = 1.8f;
        [Tooltip("Считать рост по исходной позе модели и учитывать зазор CharacterController")]
        public bool fitStandingMesh;
        [Tooltip("Если модель смотрит не вперёд — поворот вокруг вертикали, градусы")]
        public float yawOffset;
        [Tooltip("Свой аниматор (пусто — общий по виду)")]
        public RuntimeAnimatorController controller;
        [Tooltip("Скорость, на которой анимация бега (м/с); ходьба — половина")]
        [Min(0.5f)] public float runSpeed = 4f;
        public Attachment[] attachments = new Attachment[0];
        [Tooltip("Свои материалы вместо материалов из FBX (Setup Skins создаёт их сам, мягче общего Toon). Пусто — как в FBX")]
        public MaterialOverride[] materials = new MaterialOverride[0];
        [Tooltip("Какие «кубики» не прятать (по имени объекта)")]
        public string[] keepParts = new string[0];
        [Tooltip("Красный силуэт за стеной: преграда должна быть ближе к камере на столько метров. 0 — сам по росту. " +
                 "Больше — если оружие или руки далеко от тела и силуэт рисуется поверх него самого")]
        [Min(0f)] public float silhouetteBias;

        /// <summary>Низ подошв в исходной позе, в единицах модели. Меряется один раз на вид (<see cref="CharacterVisual"/>), в ассет не пишется.</summary>
        [NonSerialized] public float? soles;
    }
}
