using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Ограда базы растёт с Домом: показывает вариант забора по уровню Дома (1 — ветхий, 2 — подлатанный,
    /// 3 — с колючей проволокой). Только вид: столкновения — у невидимых стен ограды.
    /// </summary>
    public class BaseFence : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [Tooltip("Корни вариантов забора: [0] — Дом 1, [1] — Дом 2, [2] — Дом 3 и выше")]
        [SerializeField] private GameObject[] levels;

        private int shown = -1;
        private float nextCheck;

        private void Start()
        {
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + 1f;
            Refresh();
        }

        private void Refresh()
        {
            if (camp == null || levels == null || levels.Length == 0 || GameSession.Instance == null)
            {
                return;
            }
            int index = Mathf.Clamp(camp.HomeLevel, 1, levels.Length) - 1;
            if (index == shown)
            {
                return;
            }
            shown = index;
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] != null)
                {
                    levels[i].SetActive(i == index);
                }
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController campController, GameObject[] levelRoots)
        {
            camp = campController;
            levels = levelRoots;
        }
#endif
    }
}
