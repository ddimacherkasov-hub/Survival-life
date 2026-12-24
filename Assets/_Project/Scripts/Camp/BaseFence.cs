using System;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Ограда базы растёт с Домом: показывает вариант забора по уровню Дома (1 — ветхий, 2 — подлатанный,
    /// 3 — с колючей проволокой) и ворот (створки, рама). Только вид: столкновения — у невидимых стен ограды.
    /// </summary>
    public class BaseFence : MonoBehaviour
    {
        /// <summary>Что показывать на одном уровне (забор, обе створки, рама ворот).</summary>
        [Serializable]
        public class Level
        {
            public GameObject[] parts;
        }

        [SerializeField] private CampController camp;
        [Tooltip("Варианты по уровню Дома: [0] — Дом 1, [1] — Дом 2, [2] — Дом 3 и выше")]
        [SerializeField] private Level[] levels;

        /// <summary>Какой вариант забора показан; −1 — ещё не выбран.</summary>
        public int Shown => shown;
        public int LevelCount => levels != null ? levels.Length : 0;
        public GameObject[] Parts(int level) => levels[level]?.parts ?? Array.Empty<GameObject>();

        /// <summary>Пролёт рухнул / починен на глазах у игрока (<see cref="FenceBreach"/>; на это подписан звук).</summary>
        public event Action<Vector3> Broke;
        public event Action<Vector3> Mended;

        internal void OnBroke(Vector3 point) => Broke?.Invoke(point);
        internal void OnMended(Vector3 point) => Mended?.Invoke(point);

        private int shown = -1;
        private float nextCheck;

        private void Start()
        {
            Refresh();
            FenceBreach.Attach(this, camp); // проломы рядом со сломанной обороной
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
                if (levels[i]?.parts == null)
                {
                    continue;
                }
                foreach (GameObject part in levels[i].parts)
                {
                    if (part != null)
                    {
                        part.SetActive(i == index);
                    }
                }
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController campController, Level[] levelParts)
        {
            camp = campController;
            levels = levelParts;
        }
#endif
    }
}
