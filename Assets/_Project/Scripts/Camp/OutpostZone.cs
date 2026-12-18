using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Застава у дороги (18.12): пока история деда не закончилась, проход из площадки у ворот закрыт брёвнами,
    /// участки заставы — с замком. После финала проход открывается, участки — тоже (CampController.IsLotOpen).
    /// </summary>
    public class OutpostZone : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [Tooltip("Брёвна в проходе на заставу: стоят, пока застава закрыта")]
        [SerializeField] private GameObject passBlock;

        private float nextCheck;

        public bool IsOpen => camp != null && camp.FinaleDone;

        private void Start() => Apply();

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Apply();
            }
        }

        private void Apply()
        {
            if (passBlock != null && passBlock.activeSelf == IsOpen)
            {
                passBlock.SetActive(!IsOpen);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, GameObject block)
        {
            camp = controller;
            passBlock = block;
        }
#endif
    }
}
