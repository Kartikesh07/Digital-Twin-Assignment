using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryZones
{
    internal sealed class LineGraph : VectorGraphic
    {
        private readonly List<float> values = new List<float>();
        private float minimum;
        private float maximum = 1f;
        private bool dots;
        private float drawn;

        private const float DrawSeconds = 0.7f;

        protected override void OnEnable()
        {
            drawn = 0f;
            base.OnEnable();
        }

        private void Update()
        {
            if (drawn >= 1f || !Application.isPlaying) return;
            drawn = Mathf.Min(1f, drawn + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / DrawSeconds);
            SetVerticesDirty();
        }

        public void Show(IReadOnlyList<float> data, float low, float high, bool showDots)
        {
            values.Clear();
            values.AddRange(data);
            minimum = low;
            maximum = Mathf.Max(low + 0.001f, high);
            dots = showDots;
            SetVerticesDirty();
        }

        // The part of the line left of "edge", ending exactly on it.
        private static Vector2[] Upto(Vector2[] points, float edge)
        {
            var part = new List<Vector2> { points[0] };
            for (int i = 1; i < points.Length; i++)
            {
                if (points[i].x <= edge)
                {
                    part.Add(points[i]);
                    continue;
                }

                float along = Mathf.InverseLerp(points[i - 1].x, points[i].x, edge);
                if (along > 0f) part.Add(Vector2.Lerp(points[i - 1], points[i], along));
                break;
            }

            return part.ToArray();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (values.Count < 2) return;
            Rect rect = rectTransform.rect;
            var points = new Vector2[values.Count];
            for (int i = 0; i < values.Count; i++)
            {
                float x = rect.xMin + rect.width * i / (values.Count - 1);
                float y = rect.yMin + rect.height * Mathf.InverseLerp(minimum, maximum, values[i]);
                points[i] = new Vector2(x, y);
            }

            points = Upto(points, rect.xMin + rect.width * (1f - Mathf.Pow(1f - drawn, 3f)));
            if (points.Length < 2) return;

            Color32 top = new Color(color.r, color.g, color.b, 0.16f);
            Color32 bottom = new Color(color.r, color.g, color.b, 0f);
            for (int i = 1; i < points.Length; i++)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(new Vector3(points[i - 1].x, rect.yMin), bottom, Vector2.zero);
                mesh.AddVert(points[i - 1], top, Vector2.zero);
                mesh.AddVert(points[i], top, Vector2.zero);
                mesh.AddVert(new Vector3(points[i].x, rect.yMin), bottom, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }

            for (int i = 1; i < points.Length; i++) Line(mesh, points[i - 1], points[i], 1.6f, color);
            if (!dots) return;
            // Only the latest value is marked.
            Disc(mesh, points[points.Length - 1], 3.5f, color, 20);
        }
    }
}
