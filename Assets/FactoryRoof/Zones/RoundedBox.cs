using UnityEngine;
using UnityEngine.UI;

namespace FactoryZones
{
    internal sealed class RoundedBox : VectorGraphic
    {
        public float Radius = 8f;
        public float BorderWidth;
        public Color BorderColor;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width <= 0.5f || rect.height <= 0.5f) return;
            if (BorderWidth > 0f)
            {
                Fill(mesh, Outline(rect, Radius), BorderColor * color.a);
                rect = new Rect(rect.x + BorderWidth, rect.y + BorderWidth,
                    rect.width - 2f * BorderWidth, rect.height - 2f * BorderWidth);
            }

            Fill(mesh, Outline(rect, Mathf.Max(0f, Radius - BorderWidth)), color);
        }

        private static Vector2[] Outline(Rect rect, float radius)
        {
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            int Steps = Mathf.Clamp(Mathf.CeilToInt(r * 0.8f), 3, 14);
            var centers = new[]
            {
                new Vector2(rect.xMax - r, rect.yMax - r), new Vector2(rect.xMin + r, rect.yMax - r),
                new Vector2(rect.xMin + r, rect.yMin + r), new Vector2(rect.xMax - r, rect.yMin + r)
            };
            var points = new Vector2[4 * (Steps + 1)];
            for (int corner = 0; corner < 4; corner++)
            {
                for (int step = 0; step <= Steps; step++)
                {
                    float angle = (corner + step / (float)Steps) * Mathf.PI * 0.5f;
                    points[corner * (Steps + 1) + step] =
                        centers[corner] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
                }
            }

            return points;
        }
    }
}
