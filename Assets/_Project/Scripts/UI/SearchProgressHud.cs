using SurvivalLife.Items;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Полоска обыска ящика. Видна, пока герой стоит у необысканного контейнера.
    /// </summary>
    public class SearchProgressHud : MonoBehaviour
    {
        [SerializeField] private LootSearcher searcher;
        [Tooltip("Объект, который показываем/прячем (фон полоски)")]
        [SerializeField] private GameObject root;
        [Tooltip("Image с Image Type = Filled")]
        [SerializeField] private Image fill;

        private void Update()
        {
            bool visible = searcher != null && searcher.Current != null;
            if (root != null && root.activeSelf != visible)
            {
                root.SetActive(visible);
            }
            if (visible && fill != null)
            {
                fill.fillAmount = searcher.Progress;
            }
        }
    }
}
