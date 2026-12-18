using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Кодовый замок сейфа главаря (Старый карьер): три цифры — у трёх помощников (<see cref="CodeCarrier"/>,
    /// красные повязки). Убил помощника — цифра твоя («Код: 4 _ 7»). Собрал все и подошёл к сейфу — открыт
    /// (<see cref="StashGate.PowerOpen"/>). Цифры каждый рейд новые.
    /// </summary>
    public class SafeLock : MonoBehaviour
    {
        [SerializeField] private StashGate gate;
        [SerializeField] private CodeCarrier[] carriers = new CodeCarrier[0];
        [SerializeField] private float openDistance = 3.5f;

        private readonly List<int> digits = new List<int>();
        private bool[] known = new bool[0];
        private Transform player;
        private bool opened;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            known = new bool[carriers.Length];
            for (int i = 0; i < carriers.Length; i++)
            {
                digits.Add(Random.Range(0, 10));
                int index = i;
                if (carriers[i] != null && carriers[i].Health != null)
                {
                    carriers[i].Health.Died += () => OnCarrierKilled(index);
                }
                else
                {
                    known[i] = true; // помощника нет на сцене — цифра «известна», чтобы сейф можно было открыть
                }
            }
        }

        private void OnCarrierKilled(int index)
        {
            if (index < 0 || index >= known.Length || known[index])
            {
                return;
            }
            known[index] = true;
            RaidNotice.Show(Loc.Format("ui.raid.code_found", digits[index], CodeText()));
        }

        private string CodeText()
        {
            var parts = new string[digits.Count];
            for (int i = 0; i < digits.Count; i++)
            {
                parts[i] = known[i] ? digits[i].ToString() : "_";
            }
            return string.Join(" ", parts);
        }

        private bool AllKnown()
        {
            foreach (bool k in known)
            {
                if (!k)
                {
                    return false;
                }
            }
            return true;
        }

        private void Update()
        {
            if (opened || player == null || gate == null || !AllKnown())
            {
                return;
            }
            Vector3 d = player.position - gate.transform.position;
            d.y = 0f;
            if (d.magnitude <= openDistance)
            {
                opened = true;
                gate.PowerOpen();
                RaidNotice.Show(Loc.Format("ui.raid.safe_opened", CodeText()));
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(StashGate stashGate, CodeCarrier[] codeCarriers)
        {
            gate = stashGate;
            carriers = codeCarriers;
        }
#endif
    }
}
