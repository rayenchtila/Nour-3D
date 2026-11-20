using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    /// <summary>
    /// The pause symbol: two bold upright bars inside a ring, drawn with the vector API so it stays sharp at any size. The ring keeps
    /// it from reading as two letters "I". The pause menu puts it in front of the word PAUSED.
    /// </summary>
    [UxmlElement]
    public partial class PauseIcon : VisualElement
    {
        Color tint = new Color(0.918f, 0.957f, 0.969f, 1f);        // the UI's white (--c-text-hi)

        public Color Tint => tint;

        public PauseIcon()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerate;
        }

        public void Set(Color color)
        {
            if (tint == color) return;
            tint = color;
            MarkDirtyRepaint();
        }

        void OnGenerate(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size < 12f) return;
            Painter2D p = mgc.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            Vector2 c = r.center;
            float ring = Mathf.Max(2f, size * 0.085f);
            float rad = size * 0.5f - ring * 0.5f - 0.5f;

            // the ring (no fill: a translucent fill blends much brighter than its alpha in a linear colour space)
            p.lineWidth = ring;
            p.strokeColor = tint;
            p.BeginPath();
            p.Arc(c, rad, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();

            // the two bars, round at both ends
            float bar = size * 0.14f;
            float offset = size * 0.15f;                              // each bar sits this far from the centre
            float half = size * 0.20f - bar * 0.5f;                   // the round caps add half a bar at each end
            p.lineWidth = bar;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-offset, -half));
            p.LineTo(c + new Vector2(-offset, half));
            p.MoveTo(c + new Vector2(offset, -half));
            p.LineTo(c + new Vector2(offset, half));
            p.Stroke();
        }
    }
}
