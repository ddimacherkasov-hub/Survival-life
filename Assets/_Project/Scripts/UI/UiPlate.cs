using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Вид плашки под шейдер <c>SurvivalLife/UI/Plate</c>: передаёт ему размер прямоугольника и вид
    /// (кнопка, окно, строка, бумага, полоса, желоб). Цвет краски — обычный <c>Image.color</c>: код окон меняет его как раньше.
    /// Ставит <see cref="UiSkin"/>, руками добавлять не нужно.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class UiPlate : BaseMeshEffect
    {
        public enum Kind
        {
            Button = 0, Window = 1, Row = 2, Paper = 3, Strip = 4, Groove = 5,
            /// <summary>Светлый цвет — бумага, тёмный — строка (карточка обучения меняет цвет на ходу).</summary>
            Card = 6,
        }

        [SerializeField] private Kind kind;
        [SerializeField] private float cut = 7f;
        [SerializeField] private bool bolts = true;

        private const AdditionalCanvasShaderChannels Channels =
            AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;

        public void Setup(Kind value, float corner, bool withBolts)
        {
            kind = value;
            cut = corner;
            bolts = withBolts;
            EnsureChannels();
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureChannels();
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            EnsureChannels();
        }

        /// <summary>Холст по умолчанию не передаёт шейдеру лишние координаты — включаем нужные.</summary>
        private void EnsureChannels()
        {
            Canvas canvas = graphic != null ? graphic.canvas : null;
            if (canvas != null && (canvas.additionalShaderChannels & Channels) != Channels)
            {
                canvas.additionalShaderChannels |= Channels;
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive())
            {
                return;
            }
            Rect rect = graphic.rectTransform.rect;
            Color32 color = graphic.color;
            Kind shown = kind != Kind.Card ? kind : graphic.color.grayscale > 0.5f ? Kind.Paper : Kind.Row;
            if (kind == Kind.Card && color.a > 128)
            {
                color.a = 255; // карточка ложится поверх окон: строки под ней не должны просвечивать
            }
            Vector2 half = rect.size * 0.5f;
            // Свой рисунок сколов у каждой плашки, но одинаковый от кадра к кадру
            float seed = Mathf.Repeat(transform.GetSiblingIndex() * 0.371f + name.Length * 0.137f + half.x * 0.0131f + half.y * 0.0217f, 1f);
            var look = new Vector4((float)shown, seed, Mathf.Min(cut, half.y * 0.6f), bolts ? 1f : 0f);

            vh.Clear();
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector2(i == 0 || i == 1 ? -half.x : half.x, i == 0 || i == 3 ? -half.y : half.y);
                UIVertex vertex = UIVertex.simpleVert;
                vertex.color = color;
                vertex.position = rect.center + corner;
                vertex.uv0 = new Vector4(corner.x < 0f ? 0f : 1f, corner.y < 0f ? 0f : 1f);
                vertex.uv1 = new Vector4(corner.x, corner.y, half.x, half.y);
                vertex.uv2 = look;
                vh.AddVert(vertex);
            }
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
