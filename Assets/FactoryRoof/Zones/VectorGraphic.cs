using UnityEngine;
using UnityEngine.UI;

namespace FactoryZones
{
    /// <summary>Base for the card's mesh-drawn shapes: anti-aliased fills and strokes.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal abstract class VectorGraphic : MaskableGraphic
    {
        private const float Feather = 0.8f;

        /// <summary>Fills a convex polygon given in clockwise or counter-clockwise order.</summary>
        protected void Fill(VertexHelper mesh, Vector2[] points, Color32 tint)
        {
            int count = points.Length;
            Vector2 center = Vector2.zero;
            foreach (Vector2 point in points) center += point;
            center /= count;

            int start = mesh.currentVertCount;
            Color32 clear = new Color32(tint.r, tint.g, tint.b, 0);
            Add(mesh, center, tint);
            for (int i = 0; i < count; i++)
            {
                Add(mesh, points[i], tint);
                Add(mesh, points[i] + Outward(points, i, center) * Feather, clear);
            }

            for (int i = 0; i < count; i++)
            {
                int inner = start + 1 + i * 2;
                int next = start + 1 + (i + 1) % count * 2;
                mesh.AddTriangle(start, inner, next);
                mesh.AddTriangle(inner, inner + 1, next + 1);
                mesh.AddTriangle(inner, next + 1, next);
            }
        }

        // How far a corner moves so that the soft edge is the same width along both of its sides.
        private static Vector2 Outward(Vector2[] points, int i, Vector2 center)
        {
            Vector2 before = EdgeNormal(points, i, -1, center);
            Vector2 after = EdgeNormal(points, i, 1, center);
            return (before + after) / Mathf.Max(0.5f, 1f + Vector2.Dot(before, after));
        }

        // Skips repeated points, which a fully rounded end produces.
        private static Vector2 EdgeNormal(Vector2[] points, int i, int way, Vector2 center)
        {
            int count = points.Length;
            for (int k = 1; k < count; k++)
            {
                Vector2 edge = points[((i + way * k) % count + count) % count] - points[i];
                if (edge.sqrMagnitude < 0.0001f) continue;
                var normal = new Vector2(-edge.y, edge.x).normalized;
                return Vector2.Dot(normal, points[i] - center) < 0f ? -normal : normal;
            }

            return Vector2.zero;
        }

        protected void Line(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color32 tint)
        {
            Vector2 direction = (to - from).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * width * 0.5f;
            Fill(mesh, new[] { from + side, to + side, to - side, from - side }, tint);
        }

        protected void Disc(VertexHelper mesh, Vector2 center, float radius, Color32 tint, int segments = 16)
        {
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }

            Fill(mesh, points, tint);
        }

        private static void Add(VertexHelper mesh, Vector2 position, Color32 tint) =>
            mesh.AddVert(position, tint, Vector2.zero);
    }
}
