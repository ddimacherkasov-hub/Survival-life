using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Лагерь на сцене базы: знает все участки и какой из них выбран.
    /// Тап камеры по участку (или постройке на нём) — выбрать, тап мимо — снять выбор.
    /// UI слушает <see cref="SelectionChanged"/>.
    /// </summary>
    public class CampController : MonoBehaviour
    {
        [SerializeField] private BaseCameraController cameraController;
        [Tooltip("Какие слои считаются при тапе по миру")]
        [SerializeField] private LayerMask tapMask = ~0;
        [SerializeField] private float tapMaxDistance = 200f;

        private readonly List<BuildingLot> lots = new List<BuildingLot>();

        public IReadOnlyList<BuildingLot> Lots => lots;
        public BuildingLot Selected { get; private set; }

        /// <summary>Выбран другой участок (null — выбор снят).</summary>
        public event Action<BuildingLot> SelectionChanged;

        private void Awake()
        {
            GetComponentsInChildren(true, lots);
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<BaseCameraController>();
            }
        }

        private void OnEnable()
        {
            if (cameraController != null)
            {
                cameraController.Tapped += OnTapped;
            }
        }

        private void OnDisable()
        {
            if (cameraController != null)
            {
                cameraController.Tapped -= OnTapped;
            }
        }

        public BuildingLot GetLot(string lotId)
        {
            return lots.Find(l => l.Id == lotId);
        }

        public void Select(BuildingLot lot)
        {
            if (lot == Selected)
            {
                return;
            }
            if (Selected != null)
            {
                Selected.SetSelected(false);
            }
            Selected = lot;
            if (Selected != null)
            {
                Selected.SetSelected(true);
            }
            SelectionChanged?.Invoke(Selected);
        }

        public void ClearSelection() => Select(null);

        private void OnTapped(Vector2 screenPosition)
        {
            Camera cam = cameraController.Camera;
            if (cam == null)
            {
                return;
            }

            Ray ray = cam.ScreenPointToRay(screenPosition);
            BuildingLot lot = null;
            if (Physics.Raycast(ray, out RaycastHit hit, tapMaxDistance, tapMask, QueryTriggerInteraction.Ignore))
            {
                lot = hit.collider.GetComponentInParent<BuildingLot>();
            }
            Select(lot);
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(BaseCameraController controller)
        {
            cameraController = controller;
        }
#endif
    }
}
