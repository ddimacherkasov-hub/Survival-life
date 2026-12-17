using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Мебель для интерьера (Дом): размер в клетках, цена, сколько даёт кроватей.
    /// Ассеты — Data/Furniture/F_*.asset, создаёт меню Survival Life → Create Default Buildings. id в сохранениях не менять.
    /// </summary>
    [CreateAssetMenu(fileName = "F_NewFurniture", menuName = "Survival Life/Furniture")]
    public class FurnitureData : ScriptableObject
    {
        public string id = "new_furniture";
        public string devName = "Новая мебель";
        public string nameKey = "furniture.new_furniture.name";

        [Header("Размер в клетках (без поворота)")]
        [Min(1)] public int width = 1;
        [Min(1)] public int height = 2;

        [Tooltip("Цена со склада (при «Убрать» возвращается целиком)")]
        public List<ItemStack> cost = new List<ItemStack>();
        [Tooltip("Сколько кроватей даёт")]
        [Min(0)] public int beds;
        [Tooltip("Цвет на схеме интерьера")]
        public Color color = new Color(0.55f, 0.4f, 0.3f);

        /// <summary>Размер с учётом поворота.</summary>
        public Vector2Int Size(bool rotated) => rotated ? new Vector2Int(height, width) : new Vector2Int(width, height);
    }
}
