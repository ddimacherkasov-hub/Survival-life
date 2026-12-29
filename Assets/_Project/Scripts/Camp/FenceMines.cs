using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Вид мин за забором и подписи сторон («Восток») над ним: подписи видны, пока открыт выбор стороны, а перед боем —
    /// с той, откуда радио обещает орду. Ставит себя сам (<see cref="FenceBreach"/>).
    /// </summary>
    public class FenceMines : MonoBehaviour
    {
        private const float FenceHalf = 22f;
        private const float LabelHeight = 3.6f;
        private const float EdgeX = 0.3f, EdgeBottom = 0.56f, EdgeTop = 0.86f; // доли экрана: по краям кнопки, снизу окно

        private readonly GameObject[,] mines = new GameObject[4, CampController.MinesPerSide];
        private readonly TextMesh[] labels = new TextMesh[4];
        private CampController camp;
        private NightAttackController attacks;
        private GameObject prefab;
        private Camera cam;

        public static string SideKey(int side) => "ui.mines.side" + side;

        /// <summary>Игрок выбирает сторону: подписать все четыре.</summary>
        public bool Choosing { get; set; }

        internal void Setup(CampController controller, GameObject mine)
        {
            camp = controller;
            attacks = controller.GetComponent<NightAttackController>();
            prefab = mine;
            camp.MinesChanged += Show;
            for (int side = 0; side < 4; side++)
            {
                Show(side);
            }
        }

        private void OnDestroy()
        {
            if (camp != null)
            {
                camp.MinesChanged -= Show;
            }
        }

        private void Show(int side)
        {
            for (int i = 0; i < CampController.MinesPerSide; i++)
            {
                bool on = camp.HasMine(side, i);
                if (on && mines[side, i] == null && prefab != null)
                {
                    mines[side, i] = Instantiate(prefab, CampController.MinePoint(side, i, FenceHalf), Quaternion.Euler(0f, i * 73f % 360f, 0f), transform);
                }
                if (mines[side, i] != null)
                {
                    mines[side, i].SetActive(on);
                }
            }
        }

        private void LateUpdate()
        {
            int coming = attacks != null && attacks.RadioWarns ? attacks.ComingSide : -1;
            for (int side = 0; side < 4; side++)
            {
                bool on = Choosing || side == coming;
                if (!on)
                {
                    if (labels[side] != null)
                    {
                        labels[side].gameObject.SetActive(false);
                    }
                    continue;
                }
                Label(side, side == coming);
            }
        }

        private void Label(int side, bool danger)
        {
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (labels[side] == null)
            {
                var go = new GameObject("Side_" + side);
                go.transform.SetParent(transform, false);
                TextMesh made = labels[side] = go.AddComponent<TextMesh>();
                made.font = UiSkin.Heavy;
                made.fontSize = 72;
                made.characterSize = 0.16f;
                made.anchor = TextAnchor.MiddleCenter;
                made.alignment = TextAlignment.Center;
                go.GetComponent<MeshRenderer>().sharedMaterial = made.font.material;
            }
            TextMesh label = labels[side];
            label.gameObject.SetActive(true);
            label.text = Loc.Get(SideKey(side));
            label.color = danger ? new Color(1f, 0.32f, 0.2f) : new Color(1f, 0.85f, 0.35f);
            Vector3 middle = CampController.MinePoint(side, 5, FenceHalf) + CampController.MinePoint(side, 6, FenceHalf);
            label.transform.position = middle * 0.5f + Vector3.up * LabelHeight;
            if (cam != null)
            {
                // Стена за краем экрана — подпись у края, в ту сторону
                Vector3 view = cam.WorldToViewportPoint(label.transform.position);
                if (view.z > 0f)
                {
                    view.x = Mathf.Clamp(view.x, EdgeX, 1f - EdgeX);
                    view.y = Mathf.Clamp(view.y, EdgeBottom, EdgeTop);
                    label.transform.position = cam.ViewportToWorldPoint(view);
                }
                label.transform.rotation = cam.transform.rotation;
            }
        }
    }
}
