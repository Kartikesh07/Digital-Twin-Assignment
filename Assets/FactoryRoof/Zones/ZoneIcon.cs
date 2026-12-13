using UnityEngine;
using UnityEngine.UI;

namespace FactoryZones
{
    /// <summary>Small icons drawn as meshes, so they stay sharp without texture assets.</summary>
    internal sealed class ZoneIcon : VectorGraphic
    {
        private IconKind kind;

        public IconKind Kind
        {
            set
            {
                kind = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            float size = Mathf.Min(rect.width, rect.height);
            // Icon coordinates run from 0 to 1, origin bottom-left.
            Vector2 P(float x, float y) => rect.center + new Vector2(x - 0.5f, y - 0.5f) * size;
            void Stroke(float ax, float ay, float bx, float by, float width = 0.1f) =>
                Line(mesh, P(ax, ay), P(bx, by), width * size, color);
            void Box(float x0, float y0, float x1, float y1, Color32 tint) =>
                Fill(mesh, new[] { P(x0, y0), P(x0, y1), P(x1, y1), P(x1, y0) }, tint);
            void Dot(float x, float y, float radius, Color32 tint) => Disc(mesh, P(x, y), radius * size, tint, 24);
            void Path(float width, params float[] points)
            {
                for (int i = 2; i < points.Length; i += 2)
                {
                    Stroke(points[i - 2], points[i - 1], points[i], points[i + 1], width);
                    Dot(points[i], points[i + 1], width * 0.5f, color);
                }
            }

            Color32 cut = new Color32(18, 20, 24, 255);
            switch (kind)
            {
                case IconKind.Machine:
                    Box(0.05f, 0.1f, 0.95f, 0.72f, color);
                    Box(0.15f, 0.34f, 0.6f, 0.62f, cut);
                    Box(0.7f, 0.48f, 0.86f, 0.62f, cut);
                    Box(0.2f, 0.72f, 0.5f, 0.9f, color);
                    break;
                case IconKind.Play:
                    Dot(0.5f, 0.5f, 0.5f, color);
                    Fill(mesh, new[] { P(0.38f, 0.27f), P(0.38f, 0.73f), P(0.76f, 0.5f) }, cut);
                    break;
                case IconKind.Pause:
                    Dot(0.5f, 0.5f, 0.5f, color);
                    Box(0.32f, 0.28f, 0.43f, 0.72f, cut);
                    Box(0.57f, 0.28f, 0.68f, 0.72f, cut);
                    break;
                case IconKind.Fault:
                    Dot(0.5f, 0.5f, 0.5f, color);
                    Box(0.44f, 0.42f, 0.56f, 0.78f, cut);
                    Box(0.44f, 0.22f, 0.56f, 0.33f, cut);
                    break;
                case IconKind.Offline:
                    Dot(0.5f, 0.5f, 0.5f, color);
                    Box(0.26f, 0.44f, 0.74f, 0.56f, cut);
                    break;
                case IconKind.Temperature:
                    Path(0.3f, 0.5f, 0.3f, 0.5f, 0.82f);
                    Dot(0.5f, 0.22f, 0.22f, color);
                    Box(0.45f, 0.44f, 0.55f, 0.82f, cut);
                    break;
                case IconKind.Vibration:
                    Path(0.09f, 0.02f, 0.5f, 0.22f, 0.5f, 0.36f, 0.86f, 0.55f, 0.12f, 0.7f, 0.66f, 0.8f, 0.5f, 0.98f, 0.5f);
                    break;
                case IconKind.Bolt:
                    Fill(mesh, new[] { P(0.62f, 1f), P(0.2f, 0.45f), P(0.52f, 0.45f) }, color);
                    Fill(mesh, new[] { P(0.38f, 0f), P(0.8f, 0.55f), P(0.48f, 0.55f) }, color);
                    break;
                case IconKind.Box:
                    Path(0.08f, 0.5f, 0.95f, 0.92f, 0.73f, 0.92f, 0.27f, 0.5f, 0.05f, 0.08f, 0.27f, 0.08f, 0.73f, 0.5f, 0.95f);
                    Path(0.08f, 0.08f, 0.73f, 0.5f, 0.52f, 0.92f, 0.73f);
                    Path(0.08f, 0.5f, 0.52f, 0.5f, 0.05f);
                    break;
                case IconKind.Camera:
                    Box(0.04f, 0.24f, 0.66f, 0.76f, color);
                    Fill(mesh, new[] { P(0.68f, 0.5f), P(0.96f, 0.74f), P(0.96f, 0.26f) }, color);
                    Dot(0.3f, 0.5f, 0.13f, cut);
                    break;
                case IconKind.Close:
                    Path(0.1f, 0.2f, 0.2f, 0.8f, 0.8f);
                    Path(0.1f, 0.2f, 0.8f, 0.8f, 0.2f);
                    break;
                case IconKind.Back:
                    Path(0.11f, 0.62f, 0.82f, 0.3f, 0.5f, 0.62f, 0.18f);
                    break;
                case IconKind.Robot:
                    Box(0.1f, 0.04f, 0.6f, 0.18f, color);
                    Path(0.13f, 0.35f, 0.18f, 0.24f, 0.55f, 0.6f, 0.82f, 0.84f, 0.62f);
                    Dot(0.24f, 0.55f, 0.11f, color);
                    Dot(0.6f, 0.82f, 0.11f, color);
                    Path(0.07f, 0.76f, 0.5f, 0.74f, 0.36f);
                    Path(0.07f, 0.92f, 0.52f, 0.94f, 0.38f);
                    break;
                case IconKind.Inspect:
                    Dot(0.4f, 0.6f, 0.34f, color);
                    Dot(0.4f, 0.6f, 0.22f, cut);
                    Path(0.14f, 0.62f, 0.38f, 0.92f, 0.08f);
                    break;
                case IconKind.Home:
                    Fill(mesh, new[] { P(0.02f, 0.52f), P(0.5f, 0.95f), P(0.98f, 0.52f) }, color);
                    Box(0.18f, 0.08f, 0.82f, 0.55f, color);
                    Box(0.41f, 0.08f, 0.59f, 0.36f, cut);
                    break;
                case IconKind.Sun:
                    Dot(0.5f, 0.5f, 0.23f, color);
                    for (int ray = 0; ray < 8; ray++)
                    {
                        float angle = ray * Mathf.PI / 4f;
                        var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        Stroke(0.5f + way.x * 0.34f, 0.5f + way.y * 0.34f, 0.5f + way.x * 0.48f,
                            0.5f + way.y * 0.48f, 0.08f);
                    }
                    break;
                case IconKind.Moon:
                    Dot(0.5f, 0.5f, 0.42f, color);
                    Dot(0.68f, 0.62f, 0.34f, cut);
                    break;
                case IconKind.Cloud:
                case IconKind.Rain:
                case IconKind.Storm:
                    Dot(0.32f, 0.52f, 0.2f, color);
                    Dot(0.54f, 0.64f, 0.27f, color);
                    Dot(0.74f, 0.52f, 0.18f, color);
                    Box(0.32f, 0.34f, 0.74f, 0.56f, color);
                    if (kind == IconKind.Rain)
                    {
                        Stroke(0.34f, 0.24f, 0.28f, 0.06f, 0.07f);
                        Stroke(0.54f, 0.24f, 0.48f, 0.06f, 0.07f);
                        Stroke(0.74f, 0.24f, 0.68f, 0.06f, 0.07f);
                    }
                    else if (kind == IconKind.Storm)
                    {
                        Path(0.08f, 0.58f, 0.32f, 0.44f, 0.18f, 0.56f, 0.18f, 0.44f, 0.01f);
                    }
                    break;
                case IconKind.Fog:
                    for (int bar = 0; bar < 4; bar++)
                        Stroke(0.1f + bar % 2 * 0.08f, 0.2f + bar * 0.2f, 0.82f + bar % 2 * 0.08f, 0.2f + bar * 0.2f,
                            0.09f);
                    break;
                case IconKind.People:
                    Dot(0.36f, 0.72f, 0.18f, color);
                    Box(0.08f, 0.1f, 0.64f, 0.46f, color);
                    Dot(0.74f, 0.66f, 0.13f, color);
                    Box(0.7f, 0.1f, 0.94f, 0.42f, color);
                    break;
            }
        }
    }
}
