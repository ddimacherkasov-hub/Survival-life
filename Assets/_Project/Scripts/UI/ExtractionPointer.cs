using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Стрелка у края экрана, указывающая на зону эвакуации, с расстоянием («ВЫХОД 42 м»).
    /// Прячется, когда зона и так видна на экране.
    /// </summary>
    public class ExtractionPointer : MonoBehaviour
    {
        [SerializeField] private ExtractionZone zone;
        [SerializeField] private RectTransform arrow;
        [SerializeField] private Text label;
        [Tooltip("Отступ от края экрана в пикселях")]
        [SerializeField] private float edgeMargin = 90f;
        [Tooltip("Исходная стрелка в спрайте смотрит вниз — поправка угла")]
        [SerializeField] private float spriteAngleOffset = 90f;

        private RectTransform canvasRect;
        private Camera cam;
        private Transform player;

        private void Start()
        {
            canvasRect = GetComponentInParent<Canvas>().GetComponent<RectTransform>();
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;
        }

        private void LateUpdate()
        {
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (zone == null || arrow == null || cam == null)
            {
                SetVisible(false);
                return;
            }

            Vector3 screen = cam.WorldToScreenPoint(zone.transform.position);
            bool onScreen = screen.z > 0f &&
                            screen.x > edgeMargin && screen.x < Screen.width - edgeMargin &&
                            screen.y > edgeMargin && screen.y < Screen.height - edgeMargin;

            if (onScreen || zone.PlayerInside)
            {
                SetVisible(false);
                return;
            }
            SetVisible(true);

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            // Направление считаем по земле от героя к выходу и переводим в экран через две близкие к герою точки.
            // (Проекция самой дальней точки ломается, когда она «за спиной» камеры — стрелка смотрела не туда.)
            Vector2 dir;
            if (player != null)
            {
                Vector3 flat = zone.transform.position - player.position;
                flat.y = 0f;
                Vector3 a = cam.WorldToScreenPoint(player.position);
                Vector3 b = cam.WorldToScreenPoint(player.position + flat.normalized * 2f);
                dir = (Vector2)(b - a);
            }
            else
            {
                dir = (Vector2)screen - center;
                if (screen.z < 0f)
                {
                    dir = -dir;
                }
            }
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = Vector2.down;
            }

            // Точка на краю экрана по направлению к цели
            float halfW = Screen.width * 0.5f - edgeMargin;
            float halfH = Screen.height * 0.5f - edgeMargin;
            float scale = Mathf.Min(halfW / Mathf.Max(Mathf.Abs(dir.x), 0.001f), halfH / Mathf.Max(Mathf.Abs(dir.y), 0.001f));
            Vector2 edgePoint = center + dir * scale;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, edgePoint, null, out Vector2 local))
            {
                arrow.anchoredPosition = local;
            }

            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            arrow.localRotation = Quaternion.Euler(0f, 0f, angle + spriteAngleOffset);

            if (label != null)
            {
                // Подпись не вращаем вместе со стрелкой
                label.rectTransform.localRotation = Quaternion.Inverse(arrow.localRotation);
                label.rectTransform.anchoredPosition = -dir.normalized * 70f;
                float meters = player != null
                    ? Vector3.Distance(new Vector3(player.position.x, 0f, player.position.z),
                        new Vector3(zone.transform.position.x, 0f, zone.transform.position.z))
                    : 0f;
                label.text = Loc.Format("ui.raid.exit_distance", Mathf.RoundToInt(meters));
            }
        }

        private void SetVisible(bool visible)
        {
            if (arrow != null && arrow.gameObject.activeSelf != visible)
            {
                arrow.gameObject.SetActive(visible);
            }
        }
    }
}
