using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Модели комнат жилья для <see cref="LivingRooms"/>: Дом (стены по размеру сетки, жилая часть с кухней, мебель игрока) и Палатка.
    /// Начало координат моделей — клетка (0,0) сетки интерьера, X — вправо, Z — вглубь, пол на нуле. Коллайдеры и свет — в префабах.
    /// Нет модели под размер — комната собирается из простых коробок, как раньше. Ассет создаёт генератор базы.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Room Kit", fileName = "RoomKit")]
    public class RoomKit : ScriptableObject
    {
        [Serializable]
        public class Shell
        {
            [Tooltip("Размер сетки интерьера, под который сделаны стены")]
            public Vector2Int grid;
            public GameObject prefab;
            [Tooltip("Комната сверху для окна мебели: сетка и по PlanMargin метра с каждой стороны")]
            public Sprite plan;
        }

        [Serializable]
        public class Piece
        {
            [Tooltip("id мебели (FurnitureData)")]
            public string id;
            [Tooltip("Несколько видов — чередуются по месту. Середина занятых клеток — в нуле")]
            public GameObject[] variants = new GameObject[0];
            [Tooltip("Те же виды сверху, для окна мебели")]
            public Sprite[] pictures = new Sprite[0];
        }

        /// <summary>Поле вокруг сетки на картинке комнаты, метры.</summary>
        public const float PlanMargin = 0.35f;

        [Header("Дом")]
        [SerializeField] private List<Shell> houseShells = new List<Shell>();
        [Tooltip("Кухня, камин, стол деда с радио — стоят с самого начала, игрок их не двигает")]
        [SerializeField] private GameObject houseLiving;
        [SerializeField] private List<Piece> furniture = new List<Piece>();
        [Tooltip("Где герой встаёт, когда входит")]
        [SerializeField] private Vector3 houseEntry = new Vector3(-3.5f, 0f, 0.8f);
        [Tooltip("Жилая часть с кухней: на сколько метров комната уходит на запад от сетки и вглубь")]
        [SerializeField] private Vector2 livingSize = new Vector2(7.7f, 5.6f);

        [Header("Палатка")]
        [Tooltip("Палатка с раскладушками; размер — места + 1 на 2")]
        [SerializeField] private Shell tent = new Shell();
        [SerializeField] private Rect tentArea = new Rect(-2.8f, 0f, 7f, 3.5f);

        public GameObject HouseLiving => houseLiving;
        public Vector3 HouseEntry => houseEntry;
        public Vector2 LivingSize => livingSize;
        public Rect TentArea => tentArea;

        public GameObject HouseShell(Vector2Int grid)
        {
            Shell shell = houseLiving != null ? houseShells.Find(s => s.grid == grid) : null;
            return shell != null ? shell.prefab : null;
        }

        /// <summary>Комната сверху (null — картинки нет, окно рисует простую сетку).</summary>
        public Sprite Plan(Vector2Int grid) => houseShells.Find(s => s.grid == grid)?.plan;

        /// <summary>Мебель сверху, без поворота. index — как у <see cref="Furniture"/>.</summary>
        public Sprite Picture(string id, int index)
        {
            Piece piece = furniture.Find(p => p.id == id);
            return piece != null && piece.pictures.Length > 0 ? piece.pictures[Mathf.Abs(index) % piece.pictures.Length] : null;
        }

        public GameObject Tent(Vector2Int grid) => tent.grid == grid ? tent.prefab : null;

        /// <summary>Модель мебели; index — любое число, постоянное для этого места.</summary>
        public GameObject Furniture(string id, int index)
        {
            Piece piece = furniture.Find(p => p.id == id);
            return piece != null && piece.variants.Length > 0 ? piece.variants[Mathf.Abs(index) % piece.variants.Length] : null;
        }

#if UNITY_EDITOR
        public List<Shell> ShellsInEditor => houseShells;
        public List<Piece> PiecesInEditor => furniture;

        public void SetupInEditor(List<Shell> shells, GameObject living, List<Piece> pieces, Shell tentShell)
        {
            houseShells = shells;
            houseLiving = living;
            furniture = pieces;
            tent = tentShell;
        }
#endif
    }
}
