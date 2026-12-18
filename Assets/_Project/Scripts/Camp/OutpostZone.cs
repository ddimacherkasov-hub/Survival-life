using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Застава у дороги (18.12): дорога из площадки у ворот идёт через неё на юг — торговец заезжает по ней.
    /// Пока история деда не закончилась, застава — развалины старого поста, участки с замком. После финала —
    /// новый частокол и ворота на дорогу, участки открыты (CampController.IsLotOpen).
    /// </summary>
    public class OutpostZone : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [Tooltip("Развалины старого поста: видны, пока застава закрыта")]
        [SerializeField] private GameObject ruins;
        [Tooltip("Новый частокол с воротами: виден после финала")]
        [SerializeField] private GameObject walls;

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
            bool open = IsOpen;
            if (walls != null && walls.activeSelf != open)
            {
                walls.SetActive(open);
            }
            if (ruins != null && ruins.activeSelf == open)
            {
                ruins.SetActive(!open);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, GameObject ruinsRoot, GameObject wallsRoot)
        {
            camp = controller;
            ruins = ruinsRoot;
            walls = wallsRoot;
        }
#endif
    }
}
