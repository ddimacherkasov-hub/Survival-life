using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Жирная стрелка или галочка обучения с чернильным контуром, как в комиксе. Рисуется фигурой, а не буквой:
    /// значка «▼» в шрифтах игры нет. Стрелка смотрит вниз, поворот — у самого объекта.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class TutorialShape : MaskableGraphic
    {
        public enum Kind
        {
            Arrow,
            Check,
        }

        private static Color Ink => new Color(0.05f, 0.035f, 0.02f);

        private static readonly Vector2[][] ArrowParts =
        {
            new[] { new Vector2(-0.2f, 0.5f), new Vector2(0.2f, 0.5f), new Vector2(0.2f, -0.02f), new Vector2(-0.2f, -0.02f) },
            new[] { new Vector2(-0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -0.5f) },
        };

        private static readonly Vector2[][] CheckParts =
        {
            new[] { new Vector2(-0.5f, 0.02f), new Vector2(-0.34f, 0.18f), new Vector2(-0.02f, -0.14f), new Vector2(-0.18f, -0.3f) },
            new[] { new Vector2(-0.18f, -0.3f), new Vector2(-0.02f, -0.46f), new Vector2(0.5f, 0.22f), new Vector2(0.34f, 0.38f) },
        };

        private Kind kind;
        private float ink = 5f;

        public void Setup(Kind shape, float outline)
        {
            kind = shape;
            ink = outline;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 size = rectTransform.rect.size;
            Vector2[][] parts = kind == Kind.Arrow ? ArrowParts : CheckParts;
            Color outline = Ink;
            outline.a = color.a;
            foreach (Vector2[] part in parts)
            {
                Add(mesh, part, size, ink, outline);
            }
            foreach (Vector2[] part in parts)
            {
                Add(mesh, part, size, 0f, color);
            }
        }

        /// <summary>Выпуклый многоугольник, раздутый на <paramref name="grow"/> пикселей: стороны сдвигаются наружу.</summary>
        private static void Add(VertexHelper mesh, Vector2[] part, Vector2 size, float grow, Color tint)
        {
            Vector2 center = Vector2.zero;
            foreach (Vector2 point in part)
            {
                center += Vector2.Scale(point, size) / part.Length;
            }
            int first = mesh.currentVertCount;
            for (int i = 0; i < part.Length; i++)
            {
                Vector2 at = Vector2.Scale(part[i], size);
                Vector2 before = Outward(Vector2.Scale(part[(i + part.Length - 1) % part.Length], size), at, center);
                Vector2 after = Outward(at, Vector2.Scale(part[(i + 1) % part.Length], size), center);
                Vector2 corner = (before + after) / Mathf.Max(0.35f, 1f + Vector2.Dot(before, after));
                mesh.AddVert(at + corner * grow, tint, Vector2.zero);
            }
            for (int i = 2; i < part.Length; i++)
            {
                mesh.AddTriangle(first, first + i - 1, first + i);
            }
        }

        private static Vector2 Outward(Vector2 from, Vector2 to, Vector2 center)
        {
            Vector2 side = to - from;
            Vector2 normal = new Vector2(side.y, -side.x).normalized;
            return Vector2.Dot(normal, from - center) < 0f ? -normal : normal;
        }
    }
}
