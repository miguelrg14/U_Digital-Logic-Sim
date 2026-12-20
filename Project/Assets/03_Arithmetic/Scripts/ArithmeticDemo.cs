// Miguel Rodríguez Gallego
using System;
using LogicSim.CustomChips;
using LogicSim.Shared;
using UnityEngine;

namespace LogicSim.Arithmetic
{
    /// <summary>
    ///     Two 8-bit ALUs built from NAND gates, identical but for their adder, fed the same inputs. Each change
    ///     is replayed tick by tick as a logic analyser trace of both: the ripple-carry ALU's outputs flicker while
    ///     the carry walks up, the lookahead one's settle in a few ticks
    /// </summary>
    [DemoScene("AR_Arithmetic")]
    public class ArithmeticDemo : MonoBehaviour
    {
        const int Bits = ArithmeticChips.Bits, Lanes = Bits + 2;
        const float BitSpacing = 0.8f, BitRadius = 0.3f, LaneHeight = 0.3f, TraceLeft = -5.2f, TraceRight = 7.6f;

        Compiled ripple, lookahead;
        SettleTrace rippleTrace, lookTrace;
        int x = 100, y = 37, controls, nandsRipple, nandsLook;
        float playhead, ticksPerSecond = 12f;
        bool paused;
        Camera cam;
        ShapeBatch shapes;
        readonly System.Collections.Generic.List<Vector3> line = new System.Collections.Generic.List<Vector3>();
        GUIStyle label, small;

        static readonly Color Low = new Color(0.25f, 0.28f, 0.36f), High = new Color(1f, 0.38f, 0.3f), Settle = new Color(1f, 0.8f, 0.3f);
        static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (!cam.TryGetComponent(out Camera2D c2d)) c2d = cam.gameObject.AddComponent<Camera2D>();
            c2d.View = new Rect(-8.5f, -5.6f, 17f, 11.2f);
            cam.backgroundColor = new Color32(14, 15, 21, 255);

            var lib = ArithmeticChips.Build();
            ripple = lib.Compile(ArithmeticChips.AluRipple);
            lookahead = lib.Compile(ArithmeticChips.AluLookahead);
            nandsRipple = lib.NandCount(ArithmeticChips.AluRipple);
            nandsLook = lib.NandCount(ArithmeticChips.AluLookahead);
            controls = AluReference.Controls("000010");

            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
            if (Arg("-arFunction") is { } f)
                foreach (var (name, bits) in AluReference.Functions)
                    if (name == f)
                        controls = AluReference.Controls(bits);
            if (int.TryParse(Arg("-arX"), out int ax)) x = ax & 0xFF;
            if (int.TryParse(Arg("-arY"), out int ay)) y = ay & 0xFF;
            Apply();
            if (Array.IndexOf(args, "-arCarry") >= 0) CarryRipple();
            if (Arg("-arThen") is { } then && then.Split(',') is { Length: 2 } xy && int.TryParse(xy[0], out int tx) && int.TryParse(xy[1], out int ty))
            {
                x = tx & 0xFF;
                y = ty & 0xFF;
                Apply();
            }
            if (Array.IndexOf(args, "-arFull") >= 0) playhead = 1e6f;
        }

        void OnDestroy() => shapes?.Dispose();

        ulong Inputs => (ulong)x | (ulong)y << 8 | (ulong)controls << 16;

        void Apply()
        {
            rippleTrace = SettleTrace.Record(ripple, Inputs, 2000);
            lookTrace = SettleTrace.Record(lookahead, Inputs, 2000);
            playhead = 0f;
        }

        /// <summary> The slowest change for a ripple adder: 255 + 0, then 255 + 1, a carry from bit 0 to the top </summary>
        void CarryRipple()
        {
            controls = AluReference.Controls("000010");
            x = 0xFF;
            y = 0;
            Apply();
            y = 1;
            Apply();
        }

        int Length => Mathf.Max(rippleTrace.Outputs.Count, lookTrace.Outputs.Count, 16) - 1;
        float TickX(float t) => Mathf.Lerp(TraceLeft, TraceRight, t / Length);
        static Vector2 BitPos(int row, int bit) => new Vector2(2.8f - bit * BitSpacing, 4.75f - row * 0.85f);
        static Vector2 ControlPos(int i) => new Vector2(-2.0f + i * BitSpacing, 3.05f);
        static float LaneY(float top, int lane) => top - lane * LaneHeight;
        const float RippleTop = 1.45f, LookTop = -2.15f;

        void Update()
        {
            if (!paused) playhead = Mathf.Min(playhead + Time.deltaTime * ticksPerSecond, Length);
            if (LabInput.LeftDown && !LabInput.MouseOverPanel && LabInput.MousePosition.x > PanelGUI.LeftInset)
            {
                Vector2 m = cam.ScreenToWorldPoint(LabInput.MousePosition);
                for (int b = 0; b < Bits; b++)
                {
                    if (Vector2.Distance(m, BitPos(0, b)) < BitRadius * 1.3f) { x ^= 1 << b; Apply(); }
                    if (Vector2.Distance(m, BitPos(1, b)) < BitRadius * 1.3f) { y ^= 1 << b; Apply(); }
                }
                for (int i = 0; i < 6; i++)
                    if (Vector2.Distance(m, ControlPos(i)) < BitRadius * 1.3f) { controls ^= 1 << i; Apply(); }
            }
            Draw();
        }

        void DrawTrace(SettleTrace trace, float top)
        {
            int now = Mathf.FloorToInt(playhead);
            var grid = Lin(new Color(0.2f, 0.22f, 0.29f));
            for (int t = 0; t <= Length; t++)
                shapes.Line(new Vector3(TickX(t), top + 0.25f), new Vector3(TickX(t), LaneY(top, Lanes - 1) - 0.1f), t % 5 == 0 ? grid : grid * 0.6f);
            for (int lane = 0; lane < Lanes; lane++)
            {
                float y0 = LaneY(top, lane) - 0.1f, y1 = y0 + 0.2f;
                bool glitch = trace.Flips(lane) > (int)((trace.Outputs[0] ^ trace.Final) >> lane & 1UL);
                for (int t = 0; t < trace.Outputs.Count && t <= now; t++)
                {
                    bool v = (trace.Outputs[t] >> lane & 1) != 0;
                    float end = t + 1 < trace.Outputs.Count ? Mathf.Min(t + 1, playhead) : Mathf.Min(Length, playhead);
                    if (end <= t && t > 0) break;
                    float h = v ? y1 : y0;
                    shapes.ThickLine(new Vector3(TickX(t), h), new Vector3(TickX(Mathf.Max(end, t + 0.0001f)), h), 0.045f, Lin(v ? High : glitch ? new Color(0.5f, 0.42f, 0.5f) : Low));
                    if (t > 0 && ((trace.Outputs[t] ^ trace.Outputs[t - 1]) >> lane & 1) != 0)
                        shapes.ThickLine(new Vector3(TickX(t), y0), new Vector3(TickX(t), y1), 0.03f, Lin(glitch ? new Color(1f, 0.55f, 0.85f) : High * 0.8f));
                }
            }
            float s = TickX(trace.SettledAt);
            if (playhead >= trace.SettledAt)
                shapes.ThickLine(new Vector3(s, top + 0.25f), new Vector3(s, LaneY(top, Lanes - 1) - 0.15f), 0.035f, Lin(Settle));
            shapes.ThickLine(new Vector3(TickX(playhead), top + 0.3f), new Vector3(TickX(playhead), LaneY(top, Lanes - 1) - 0.2f), 0.02f, Lin(new Color(1, 1, 1, 0.5f)));
        }

        void Draw()
        {
            shapes.Clear();
            for (int b = 0; b < Bits; b++)
            {
                shapes.Disc(BitPos(0, b), BitRadius, Lin((x >> b & 1) != 0 ? High : new Color(0.18f, 0.2f, 0.27f)), 28);
                shapes.Disc(BitPos(1, b), BitRadius, Lin((y >> b & 1) != 0 ? High : new Color(0.18f, 0.2f, 0.27f)), 28);
            }
            for (int i = 0; i < 6; i++)
                shapes.Disc(ControlPos(i), BitRadius * 0.85f, Lin((controls >> i & 1) != 0 ? new Color(0.4f, 0.75f, 1f) : new Color(0.18f, 0.2f, 0.27f)), 28);
            DrawTrace(rippleTrace, RippleTop);
            DrawTrace(lookTrace, LookTop);
            shapes.Render();
        }

        void Label(Vector2 world, string text, GUIStyle style, TextAnchor anchor)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            var size = style.CalcSize(new GUIContent(text));
            float px = anchor == TextAnchor.MiddleRight ? s.x - size.x : anchor == TextAnchor.MiddleLeft ? s.x : s.x - size.x / 2f;
            GUI.Label(new Rect(px, Screen.height - s.y - size.y / 2f, size.x + 4f, size.y), text, style);
        }

        static string Signed(int v) => ((sbyte)(byte)v).ToString();

        string FunctionName()
        {
            foreach (var (name, bits) in AluReference.Functions)
                if (AluReference.Controls(bits) == controls)
                    return name;
            return "(no Hack name)";
        }

        void TraceLabels(string title, SettleTrace trace, float top, int nands)
        {
            int now = Mathf.Min(Mathf.FloorToInt(playhead), trace.Outputs.Count - 1);
            ulong shown = trace.Outputs[now];
            int value = (int)(shown & 0xFF);
            Label(new Vector2(TraceLeft, top + 0.45f), $"{title}  ·  {nands} NAND", label, TextAnchor.MiddleLeft);
            string settled = playhead >= trace.SettledAt ? $"settled at tick {trace.SettledAt} · {trace.Events} events" : "settling…";
            Label(new Vector2(TraceRight, top + 0.45f), $"out {value} ({Signed(value)})   {settled}", small, TextAnchor.MiddleRight);
            for (int lane = 0; lane < Lanes; lane++)
            {
                string name = lane < Bits ? "out" + lane : lane == Bits ? "zr" : "ng";
                int extra = trace.Flips(lane) - (int)((trace.Outputs[0] ^ trace.Final) >> lane & 1UL);
                Label(new Vector2(TraceLeft - 0.15f, LaneY(top, lane)), extra > 0 ? $"{name} +{extra}" : name, small, TextAnchor.MiddleRight);
            }
        }

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            small ??= new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
            label.fontSize = Mathf.RoundToInt(14 * scale);
            small.fontSize = Mathf.RoundToInt(12 * scale);
            label.normal.textColor = Color.white;
            small.normal.textColor = new Color(0.72f, 0.76f, 0.86f);

            Label(BitPos(0, Bits - 1) - new Vector2(0.55f, 0f), "x", label, TextAnchor.MiddleRight);
            Label(BitPos(1, Bits - 1) - new Vector2(0.55f, 0f), "y", label, TextAnchor.MiddleRight);
            Label(BitPos(0, 0) + new Vector2(0.55f, 0f), $"{x}  ({Signed(x)})", label, TextAnchor.MiddleLeft);
            Label(BitPos(1, 0) + new Vector2(0.55f, 0f), $"{y}  ({Signed(y)})", label, TextAnchor.MiddleLeft);
            for (int i = 0; i < 6; i++) Label(ControlPos(i) - new Vector2(0f, 0.48f), ArithmeticChips.Controls[i], small, TextAnchor.MiddleCenter);
            Label(ControlPos(5) + new Vector2(0.6f, 0f), $"= {FunctionName()}", label, TextAnchor.MiddleLeft);
            TraceLabels("Ripple-carry ALU", rippleTrace, RippleTop, nandsRipple);
            TraceLabels("Lookahead ALU (Kogge–Stone)", lookTrace, LookTop, nandsLook);

            PanelGUI.Begin();
            PanelGUI.Title("Arithmetic", "Two 8-bit ALUs from NAND");
            PanelGUI.Header("Function (Hack ALU)");
            int selected = -1;
            for (int i = 0; i < AluReference.Functions.Length; i++)
                if (AluReference.Controls(AluReference.Functions[i].bits) == controls)
                    selected = i;
            var names = new string[AluReference.Functions.Length];
            for (int i = 0; i < names.Length; i++) names[i] = AluReference.Functions[i].name;
            int picked = GUILayout.SelectionGrid(selected, names, 6);
            if (picked != selected)
            {
                controls = AluReference.Controls(AluReference.Functions[picked].bits);
                Apply();
            }
            PanelGUI.Header("Inputs");
            int nx = PanelGUI.IntSlider("x", x, 0, 255), ny = PanelGUI.IntSlider("y", y, 0, 255);
            if (nx != x || ny != y)
            {
                x = nx;
                y = ny;
                Apply();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Random"))
            {
                x = UnityEngine.Random.Range(0, 256);
                y = UnityEngine.Random.Range(0, 256);
                Apply();
            }
            if (GUILayout.Button("Carry ripple")) CarryRipple();
            GUILayout.EndHorizontal();

            PanelGUI.Header("Replay");
            ticksPerSecond = PanelGUI.Slider("Ticks per second", ticksPerSecond, 1f, 60f, "0");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(paused ? "Play" : "Pause")) paused = !paused;
            if (GUILayout.Button("Replay")) playhead = 0f;
            if (GUILayout.Button("End")) playhead = Length;
            GUILayout.EndHorizontal();

            PanelGUI.Header("Compared");
            PanelGUI.Value("Ripple", $"{nandsRipple} NAND · settles in {rippleTrace.SettledAt} ticks");
            PanelGUI.Value("Lookahead", $"{nandsLook} NAND · settles in {lookTrace.SettledAt} ticks");
            var (r, _, _) = AluReference.Compute(x, y, controls);
            bool agree = (rippleTrace.Final & 0xFF) == (ulong)r && (lookTrace.Final & 0xFF) == (ulong)r;
            PanelGUI.Value("Reference", $"{r} ({Signed(r)}) {(agree ? "· both agree" : "· MISMATCH")}", agree ? (Color?)null : new Color(1f, 0.5f, 0.4f));
            PanelGUI.Muted("Click the bits of x, y and the six control bits. A lane marked +n flipped n more times than it had to: a glitch.");
            PanelGUI.End();
        }
    }
}
