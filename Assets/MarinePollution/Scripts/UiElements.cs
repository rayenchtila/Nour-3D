using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    /// <summary>Circular progress meter drawn with the vector API (Painter2D). Used for ocean health and action progress.</summary>
    [UxmlElement]
    public partial class RingMeter : VisualElement
    {
        float value;
        float thickness = 6f;
        Color fill = new Color(0.282f, 0.82f, 0.753f, 1f);
        Color track = new Color(1f, 1f, 1f, 0.12f);
        float startAngle = -90f;
        bool showTrack = true;

        [UxmlAttribute]
        public float Value
        {
            get => value;
            set { this.value = Mathf.Clamp01(value); MarkDirtyRepaint(); }
        }

        [UxmlAttribute]
        public float Thickness
        {
            get => thickness;
            set { thickness = Mathf.Max(1f, value); MarkDirtyRepaint(); }
        }

        public Color Fill
        {
            get => fill;
            set { fill = value; MarkDirtyRepaint(); }
        }

        public Color Track
        {
            get => track;
            set { track = value; MarkDirtyRepaint(); }
        }

        public bool ShowTrack
        {
            get => showTrack;
            set { showTrack = value; MarkDirtyRepaint(); }
        }

        public RingMeter()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerate;
        }

        void OnGenerate(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size < 4f) return;
            Painter2D p = mgc.painter2D;
            Vector2 c = r.center;
            float radius = size * 0.5f - thickness * 0.5f - 0.5f;
            p.lineWidth = thickness;
            if (showTrack)
            {
                p.strokeColor = track;
                p.lineCap = LineCap.Butt;
                p.BeginPath();
                p.Arc(c, radius, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();
            }
            if (value > 0.002f)
            {
                p.strokeColor = fill;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.Arc(c, radius, Angle.Degrees(startAngle), Angle.Degrees(startAngle + 359.9f * value));
                p.Stroke();
            }
        }
    }

    /// <summary>
    /// Top-down pollution map: a heat-map texture plus vector markers for the diver, the current objective and the sea turtle.
    /// The same element serves the corner map and the full-screen map; the markers grow with the view (up to 2.6 times).
    /// </summary>
    [UxmlElement]
    public partial class MiniMapView : VisualElement
    {
        static readonly Color TurtleTrapped = new Color(1f, 0.87f, 0.15f, 1f);
        static readonly Color TurtleFree = new Color(0.373f, 0.827f, 0.553f, 1f);
        static readonly Color TurtleOutline = new Color(0.01f, 0.06f, 0.09f, 0.9f);
        static readonly Vector2[] UnitCircle = BuildUnitCircle(20);
        // turtle outline in units of the icon radius, x to the turtle's right and y to its front (mirrored for the left side)
        static readonly Vector2[] FrontFlipper = { new Vector2(0.34f, 0.38f), new Vector2(1.00f, 0.12f), new Vector2(0.96f, -0.10f), new Vector2(0.30f, 0.02f) };
        static readonly Vector2[] RearFlipper = { new Vector2(0.26f, -0.40f), new Vector2(0.62f, -0.74f), new Vector2(0.46f, -0.80f), new Vector2(0.18f, -0.52f) };
        static readonly Vector2[] Tail = { new Vector2(0.09f, -0.60f), new Vector2(0f, -0.95f), new Vector2(-0.09f, -0.60f) };

        Vector2 player;
        float yaw;
        Vector2 target;
        bool hasTarget;
        bool hasPlayer;
        Vector2 turtle;
        float turtleYaw;
        bool turtleFree;
        bool hasTurtle;

        /// <summary>True while a turtle icon is on the map (the turtle exists).</summary>
        public bool HasTurtle => hasTurtle;
        /// <summary>Where the turtle icon sits, 0..1 across the map with 0,0 at the south-west corner.</summary>
        public Vector2 TurtleUv => turtle;
        public bool TurtleIsFree => turtleFree;

        public MiniMapView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerate;
        }

        public void SetTexture(Texture2D tex)
        {
            style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
        }

        public void SetPlayer(Vector2 uv01, float yawDegrees)
        {
            player = uv01;
            yaw = yawDegrees;
            hasPlayer = true;
            MarkDirtyRepaint();
        }

        public void SetTarget(Vector2? uv01)
        {
            hasTarget = uv01.HasValue;
            if (hasTarget) target = uv01.Value;
            MarkDirtyRepaint();
        }

        /// <summary>The sea turtle: yellow with a pulsing ring while it is trapped in the net, green once it is free. <paramref name="yawDegrees"/> is its heading (0 = north).</summary>
        public void SetTurtle(Vector2? uv01, float yawDegrees, bool free)
        {
            hasTurtle = uv01.HasValue;
            if (hasTurtle)
            {
                turtle = uv01.Value;
                turtleYaw = yawDegrees;
                turtleFree = free;
            }
            MarkDirtyRepaint();
        }

        static Vector2[] BuildUnitCircle(int n)
        {
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return pts;
        }

        void OnGenerate(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width < 4f) return;
            Painter2D p = mgc.painter2D;
            float k = Mathf.Clamp(r.width / 258f, 1f, 2.6f);   // 1 in the corner map, bigger markers on the full-screen map

            // grid
            p.lineWidth = 1f;
            p.strokeColor = new Color(0.63f, 0.8f, 0.87f, 0.10f);
            for (int i = 1; i < 4; i++)
            {
                float x = r.width * i / 4f;
                float y = r.height * i / 4f;
                p.BeginPath(); p.MoveTo(new Vector2(x, 0f)); p.LineTo(new Vector2(x, r.height)); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(0f, y)); p.LineTo(new Vector2(r.width, y)); p.Stroke();
            }

            if (hasTarget)
            {
                Vector2 t = new Vector2(target.x * r.width, (1f - target.y) * r.height);
                float d = 7f * k;
                p.lineWidth = 2f * Mathf.Min(k, 1.6f);
                p.strokeColor = new Color(0.282f, 0.82f, 0.753f, 1f);
                p.BeginPath();
                p.MoveTo(t + new Vector2(0f, -d)); p.LineTo(t + new Vector2(d, 0f)); p.LineTo(t + new Vector2(0f, d)); p.LineTo(t + new Vector2(-d, 0f));
                p.ClosePath();
                p.Stroke();
            }

            if (hasTurtle)
                DrawTurtle(p, new Vector2(turtle.x * r.width, (1f - turtle.y) * r.height), turtleYaw, 10f * k, turtleFree);

            if (hasPlayer)
            {
                Vector2 c = new Vector2(player.x * r.width, (1f - player.y) * r.height);
                float a = yaw * Mathf.Deg2Rad;
                // heading: yaw 0 = +Z (north = up)
                Vector2 f = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                Vector2 s = new Vector2(-f.y, f.x);
                p.fillColor = new Color(0.92f, 0.96f, 0.97f, 1f);
                p.BeginPath();
                p.MoveTo(c + f * (9f * k));
                p.LineTo(c - f * (6f * k) + s * (6f * k));
                p.LineTo(c - f * (3f * k));
                p.LineTo(c - f * (6f * k) - s * (6f * k));
                p.ClosePath();
                p.Fill();
            }
        }

        /// <summary>A top-down sea turtle (shell, head, four flippers, tail) with a dark outline so it reads on any map colour.</summary>
        static void DrawTurtle(Painter2D p, Vector2 c, float yawDegrees, float radius, bool free)
        {
            float a = yawDegrees * Mathf.Deg2Rad;
            Vector2 f = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));    // its front in panel space (yaw 0 = north = up)
            Vector2 s = new Vector2(-f.y, f.x);                       // its right
            Color body = free ? TurtleFree : TurtleTrapped;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            if (!free)
            {
                // a slow pulse around the trapped turtle, so it is found at a glance
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                p.lineWidth = Mathf.Max(2f, radius * 0.14f);
                p.strokeColor = new Color(body.r, body.g, body.b, Mathf.Lerp(0.85f, 0.25f, pulse));
                p.BeginPath();
                p.Arc(c, radius * Mathf.Lerp(1.3f, 1.8f, pulse), Angle.Degrees(0f), Angle.Degrees(360f));
                p.Stroke();
            }

            p.fillColor = body;
            for (int side = -1; side <= 1; side += 2)
            {
                FillPolygon(p, c, f, s, radius, FrontFlipper, side);
                FillPolygon(p, c, f, s, radius, RearFlipper, side);
            }
            FillPolygon(p, c, f, s, radius, Tail, 1f);

            Blob(p, c, f, s, radius, new Vector2(0f, -0.02f), 0.56f, 0.70f, body);   // shell
            Blob(p, c, f, s, radius, new Vector2(0f, 0.86f), 0.22f, 0.22f, body);    // head

            // two seams on the shell, so it reads as a turtle and not as a blob
            p.lineWidth = Mathf.Max(1f, radius * 0.08f);
            p.strokeColor = new Color(TurtleOutline.r, TurtleOutline.g, TurtleOutline.b, 0.55f);
            p.BeginPath();
            p.MoveTo(c + (s * 0f + f * 0.52f) * radius); p.LineTo(c + (s * 0f + f * -0.52f) * radius);
            p.MoveTo(c + (s * -0.40f + f * 0.10f) * radius); p.LineTo(c + (s * 0.40f + f * 0.10f) * radius);
            p.Stroke();
        }

        static void FillPolygon(Painter2D p, Vector2 c, Vector2 f, Vector2 s, float radius, Vector2[] points, float mirror)
        {
            p.BeginPath();
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 q = c + (s * (points[i].x * mirror) + f * points[i].y) * radius;
                if (i == 0) p.MoveTo(q); else p.LineTo(q);
            }
            p.ClosePath();
            p.Fill();
        }

        /// <summary>An ellipse (centre in icon units) filled with <paramref name="fill"/> and edged with the dark outline.</summary>
        static void Blob(Painter2D p, Vector2 c, Vector2 f, Vector2 s, float radius, Vector2 centre, float rx, float ry, Color fill)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                p.BeginPath();
                for (int i = 0; i < UnitCircle.Length; i++)
                {
                    Vector2 q = c + (s * (centre.x + UnitCircle[i].x * rx) + f * (centre.y + UnitCircle[i].y * ry)) * radius;
                    if (i == 0) p.MoveTo(q); else p.LineTo(q);
                }
                p.ClosePath();
                if (pass == 0)
                {
                    p.fillColor = fill;
                    p.Fill();
                }
                else
                {
                    p.lineWidth = Mathf.Max(1.5f, radius * 0.12f);
                    p.strokeColor = TurtleOutline;
                    p.Stroke();
                }
            }
        }
    }

    /// <summary>
    /// Full-screen overlay that points at things in the world with the vector API: a slim arrow above every target that is
    /// on screen and the same arrow pinned inside the view and rotated toward targets that are not. Flat strokes over a thin
    /// dark under-stroke keep it readable on bright and on dark water, with no glow, gradient or icon font. Optional captions
    /// (distance, bin name) are pooled labels so they follow the USS theme.
    /// </summary>
    [UxmlElement]
    public partial class MarkerLayer : VisualElement
    {
        public struct Marker
        {
            /// <summary>Panel pixels: the arrow tip. On screen the tip touches the target; off screen it sits on the edge ellipse.</summary>
            public Vector2 position;
            /// <summary>Radians, direction the arrow points in panel space (0 = right, +90° = down).</summary>
            public float angle;
            public bool offscreen;
            public Color color;
            public float scale;
            public float alpha;
            /// <summary>Optional caption: above an on-screen arrow, inside the view behind an arrow pinned to the edge.</summary>
            public string text;
        }

        const string CaptionClass = "hud-marker__caption";
        static readonly Color Underlay = new Color(0.01f, 0.06f, 0.09f, 1f);

        readonly List<Marker> markers = new List<Marker>(48);
        readonly List<Label> captions = new List<Label>(8);

        public int Count => markers.Count;
        public int OnScreenCount { get; private set; }
        public int EdgeCount { get; private set; }
        public IReadOnlyList<Marker> Markers => markers;

        public MarkerLayer()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerate;
        }

        public void SetMarkers(List<Marker> source)
        {
            if (markers.Count == 0 && source.Count == 0) return; // nothing shown before or after: no repaint
            markers.Clear();
            markers.AddRange(source);
            OnScreenCount = 0;
            EdgeCount = 0;
            int used = 0;
            for (int i = 0; i < markers.Count; i++)
            {
                Marker m = markers[i];
                if (m.offscreen) EdgeCount++; else OnScreenCount++;
                if (string.IsNullOrEmpty(m.text)) continue;
                Label l = Caption(used++);
                l.text = m.text;
                l.style.display = DisplayStyle.Flex;
                if (m.offscreen)
                {
                    // an arrow pinned to the edge of the view: the caption sits inside the view, behind the arrow's tail
                    Vector2 dir = new Vector2(Mathf.Cos(m.angle), Mathf.Sin(m.angle));
                    float back = 13f * m.scale + 8f + Mathf.Lerp(9f, 52f, Mathf.Abs(dir.x));
                    Vector2 at = m.position - dir * back;
                    l.style.left = at.x;
                    l.style.top = at.y - 8f;
                }
                else
                {
                    l.style.left = m.position.x;
                    l.style.top = m.position.y - (17f * m.scale + 22f);     // sits just above the arrow's stem, like a waypoint tag
                }
                Color c = m.color;
                l.style.color = new Color(c.r, c.g, c.b, 1f);
                l.style.opacity = Mathf.Clamp01(m.alpha);
            }
            for (int i = used; i < captions.Count; i++) captions[i].style.display = DisplayStyle.None;
            MarkDirtyRepaint();
        }

        Label Caption(int index)
        {
            while (captions.Count <= index)
            {
                var l = new Label();
                l.AddToClassList(CaptionClass);
                l.pickingMode = PickingMode.Ignore;
                Add(l);
                captions.Add(l);
            }
            return captions[index];
        }

        void OnGenerate(MeshGenerationContext mgc)
        {
            if (markers.Count == 0) return;
            Painter2D p = mgc.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            for (int i = 0; i < markers.Count; i++)
            {
                Marker m = markers[i];
                if (m.alpha <= 0.01f) continue;
                DrawArrow(p, m.position, m.offscreen ? m.angle : Mathf.PI * 0.5f, m.scale, m.color, m.alpha, m.offscreen);
            }
        }

        static Vector2 Rotate(Vector2 v, float a)
        {
            float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
        }

        /// <summary>A stem with an open arrow head; the tip is at <paramref name="tip"/> and the arrow points along <paramref name="angle"/>.</summary>
        static void DrawArrow(Painter2D p, Vector2 tip, float angle, float s, Color color, float alpha, bool edge)
        {
            float stem = (edge ? 13f : 17f) * s;
            float headLen = 8f * s, headHalf = 7f * s;
            Vector2 tail = tip + Rotate(new Vector2(-stem, 0f), angle);
            Vector2 wingA = tip + Rotate(new Vector2(-headLen, -headHalf), angle);
            Vector2 wingB = tip + Rotate(new Vector2(-headLen, headHalf), angle);

            // under-stroke: a soft dark edge, nudged down, so the arrow separates from any background. Dim, distant arrows are
            // small and faint enough not to need it, which also halves the vector work for the busiest views.
            if (alpha > 0.75f)
                Stroke(p, tail, tip, wingA, wingB, new Vector2(0f, 1.6f), new Color(Underlay.r, Underlay.g, Underlay.b, 0.6f * alpha), 4.6f * s);
            Color c = color;
            c.a = Mathf.Clamp01(c.a * alpha);
            Stroke(p, tail, tip, wingA, wingB, Vector2.zero, c, 2.5f * s);
        }

        /// <summary>One path, two sub-paths (stem and head), one stroke call.</summary>
        static void Stroke(Painter2D p, Vector2 tail, Vector2 tip, Vector2 wingA, Vector2 wingB, Vector2 offset, Color col, float width)
        {
            p.lineWidth = Mathf.Max(1f, width);
            p.strokeColor = col;
            p.BeginPath();
            p.MoveTo(tail + offset);
            p.LineTo(tip + offset);
            p.MoveTo(wingA + offset);
            p.LineTo(tip + offset);
            p.LineTo(wingB + offset);
            p.Stroke();
        }
    }

    /// <summary>Circular status badge with a check mark (success) or a cross (error), drawn with the vector API.</summary>
    [UxmlElement]
    public partial class StatusGlyph : VisualElement
    {
        public enum GlyphKind { Success, Error }

        GlyphKind kind;
        Color color = new Color(0.373f, 0.827f, 0.553f, 1f);

        public GlyphKind Kind => kind;

        public StatusGlyph()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerate;
        }

        public void Set(GlyphKind k, Color c)
        {
            kind = k;
            color = c;
            MarkDirtyRepaint();
        }

        void OnGenerate(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size < 8f) return;
            Painter2D p = mgc.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            Vector2 c = r.center;
            float rad = size * 0.5f - 1.5f;

            p.fillColor = new Color(color.r, color.g, color.b, 0.16f);
            p.BeginPath();
            p.Arc(c, rad, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
            p.lineWidth = Mathf.Max(1.5f, size * 0.055f);
            p.strokeColor = color;
            p.BeginPath();
            p.Arc(c, rad, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();

            p.lineWidth = Mathf.Max(2f, size * 0.085f);
            p.BeginPath();
            if (kind == GlyphKind.Success)
            {
                p.MoveTo(c + new Vector2(-rad * 0.42f, rad * 0.04f));
                p.LineTo(c + new Vector2(-rad * 0.10f, rad * 0.36f));
                p.LineTo(c + new Vector2(rad * 0.46f, -rad * 0.30f));
            }
            else
            {
                p.MoveTo(c + new Vector2(-rad * 0.34f, -rad * 0.34f));
                p.LineTo(c + new Vector2(rad * 0.34f, rad * 0.34f));
                p.MoveTo(c + new Vector2(rad * 0.34f, -rad * 0.34f));
                p.LineTo(c + new Vector2(-rad * 0.34f, rad * 0.34f));
            }
            p.Stroke();
        }
    }
}
