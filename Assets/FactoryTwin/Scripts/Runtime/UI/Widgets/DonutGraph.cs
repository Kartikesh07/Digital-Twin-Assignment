using UnityEngine;
using UnityEngine.UI;

namespace FactoryZones
{
    /// <summary>A ring split into coloured shares.</summary>
    internal sealed class DonutGraph : VectorGraphic
    {
        private float[] values = new float[0];
        private Color[] colors = new Color[0];

        public void Show(float[] shares, Color[] shareColors)
        {
            values = shares;
            colors = shareColors;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float total = 0f;
            foreach (float value in values) total += value;
            if (total <= 0f) return;

            Rect rect = rectTransform.rect;
            float outer = Mathf.Min(rect.width, rect.height) * 0.5f;
            float inner = outer * 0.8f;
            float start = 0f;
            for (int i = 0; i < values.Length; i++)
            {
                float sweep = values[i] / total;
                int steps = Mathf.CeilToInt(sweep * 64f);
                for (int step = 0; step < steps; step++)
                {
                    // Clockwise from the top.
                    float a = (0.25f - start - sweep * step / steps) * Mathf.PI * 2f;
                    float b = (0.25f - start - sweep * (step + 1) / steps) * Mathf.PI * 2f;
                    var from = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var to = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                    Fill(mesh, new[]
                    {
                        rect.center + from * inner, rect.center + from * outer,
                        rect.center + to * outer, rect.center + to * inner
                    }, colors[i]);
                }

                start += sweep;
            }
        }
    }
}
