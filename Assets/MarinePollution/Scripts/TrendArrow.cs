using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    /// <summary>
    /// A bold up or down arrow drawn with the vector API: up means good, down means bad. The HUD's water-quality readout uses it
    /// (green up for good water, an amber or red down arrow when the water is not good) in place of a coloured dot.
    /// </summary>
    [UxmlElement]
    public partial class TrendArrow : VisualElement
    {
        bool up = true;
        Color tint = new Color(0.373f, 0.827f, 0.553f, 1f);

        public bool Up => up;
        public Color Tint => tint;

        public TrendArrow()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerate;
        }

        public void Set(bool isUp, Color color)
        {
            if (up == isUp && tint == color) return;
            up = isUp;
            tint = color;
            MarkDirtyRepaint();
        }

        void OnGenerate(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size < 6f) return;
            Painter2D p = mgc.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.lineWidth = Mathf.Max(2f, size * 0.17f);
            p.strokeColor = tint;

            Vector2 c = r.center;
            float h = size * 0.5f - p.lineWidth * 0.5f;          // half the height of the arrow
            float dir = up ? -1f : 1f;                            // the panel's y axis points down, so an arrow that points up goes to smaller y
            Vector2 tip = c + new Vector2(0f, dir * h);
            Vector2 tail = c - new Vector2(0f, dir * h);
            float wing = h * 0.8f;

            p.BeginPath();
            p.MoveTo(tail);
            p.LineTo(tip);
            p.MoveTo(tip + new Vector2(-wing, -dir * wing));
            p.LineTo(tip);
            p.LineTo(tip + new Vector2(wing, -dir * wing));
            p.Stroke();
        }
    }
}
