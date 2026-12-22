// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using LogicSim.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LogicSim.Minimiser
{
    /// <summary>
    ///     Fill in a truth table on a Karnaugh map and get the smallest two-level circuit for it, running gate by gate:
    ///     slowly enough to watch a glitch go through
    /// </summary>
    [DemoScene("MN_Minimiser")]
    public class MinimiserDemo : MonoBehaviour
    {
        static readonly string[] Names = { "Multiplexer", "Digit display", "Prime digit", "AB > CD", "Three of four", "Odd ones", "Random" };
        static readonly Color[] Palette =
        {
            new Color(1f, 0.45f, 0.35f), new Color(0.35f, 0.72f, 1f), new Color(0.5f, 0.87f, 0.45f), new Color(1f, 0.78f, 0.28f), new Color(0.8f, 0.52f, 1f),
            new Color(0.3f, 0.88f, 0.8f), new Color(1f, 0.55f, 0.8f), new Color(0.72f, 0.75f, 0.85f),
        };
        static readonly Color Low = new Color(0.3f, 0.34f, 0.44f), High = new Color(1f, 0.38f, 0.3f), Body = new Color(0.13f, 0.145f, 0.2f);
        static readonly Color[] CellColors = { new Color(0.115f, 0.125f, 0.17f), new Color(0.27f, 0.3f, 0.4f), new Color(0.165f, 0.165f, 0.19f) };
        static Color Lin(Color c) => c.linear;

        int preset, segment, row, seed = 1;
        bool noHazards, counting = true;
        float speed = 5, ticks, wait;
        Cell[] table;
        Minimised sum;
        TwoLevel gates, plain;
        (int glitches, int changes) hazards;
        readonly Minimised[] segments = new Minimised[7];
        int termsApart, termsShared;
        // The last ticks of each input and of the output
        readonly List<int> trace = new List<int>();
        const int TraceLength = 48;

        Camera cam;
        ShapeBatch shapes;
        GUIStyle label, small;

        const float Cell_ = 1.12f, MapLeft = -7.2f, MapTop = 3.9f;
        int Inputs => sum.Inputs;
        int Lines => 1 << Map.RowBits(Inputs);
        int Columns => 1 << Map.ColumnBits(Inputs);

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (!cam.TryGetComponent(out Camera2D c2d)) c2d = cam.gameObject.AddComponent<Camera2D>();
            c2d.View = new Rect(-8.5f, -5.6f, 17f, 11.2f);
            cam.backgroundColor = new Color32(14, 15, 21, 255);
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-mnTable");
            if (at >= 0 && at + 1 < args.Length) int.TryParse(args[at + 1], out preset);
            noHazards = Array.IndexOf(args, "-mnSafe") >= 0;
            Load();
        }

        void OnDestroy() => shapes?.Dispose();

        void Load()
        {
            table = preset switch
            {
                0 => Tables.Multiplexer(),
                1 => Tables.Segment(segment),
                2 => Tables.PrimeDigits(),
                3 => Tables.Greater(),
                4 => Tables.Majority(),
                5 => Tables.Odd(),
                _ => Tables.Random(4, seed),
            };
            // The change the multiplexer trips on: B and C are 1 and A lets go
            row = preset == 0 ? 7 : 0;
            Solve();
        }

        void Solve()
        {
            sum = QuineMcCluskey.Solve(table, noHazards);
            hazards = new TwoLevel(sum).Hazards(table);
            gates = new TwoLevel(sum);
            gates.Set(row);
            gates.Circuit.Settle();
            plain = new TwoLevel(QuineMcCluskey.Unminimised(table));
            trace.Clear();
            wait = 0;
            if (preset != 1) return;
            var shared = new HashSet<Cube>();
            termsApart = 0;
            for (int s = 0; s < 7; s++)
            {
                segments[s] = QuineMcCluskey.Solve(Tables.Segment(s), noHazards);
                termsApart += segments[s].Cover.Count;
                shared.UnionWith(segments[s].Cover);
            }
            termsShared = shared.Count;
        }

        void Go(int to)
        {
            row = to;
            gates.Set(row);
        }

        Vector2 CellAt(int line, int column) => new Vector2(MapLeft + (column + 0.5f) * Cell_, MapTop - (line + 0.5f) * Cell_);

        // The circuit: each input comes down two rails, as it is and inverted; the products hang from them
        float RailX(int bit) => 0.15f + (Inputs - 1 - bit) * 1.0f;
        const float RailTop = 4.3f, Inverter = 0.46f, GateX = 4.75f, LastX = 6.75f;
        float TermY(int i) => 2.75f - (i + 0.5f) * TermStep;
        float TermStep => Mathf.Min(1.15f, 7.2f / Mathf.Max(1, gates.Terms.Count));
        float LastY => 2.75f - TermStep * Mathf.Max(1, gates.Terms.Count) / 2;
        float PinStep => Mathf.Min(0.34f, 2.6f / Mathf.Max(1, gates.Terms.Count));

        void Update()
        {
            if (LabInput.KeyDown(Key.Space)) counting = !counting;
            if (LabInput.LeftDown && !LabInput.MouseOverPanel && LabInput.MousePosition.x > PanelGUI.LeftInset)
            {
                Vector2 m = cam.ScreenToWorldPoint(LabInput.MousePosition);
                for (int l = 0; l < Lines; l++)
                    for (int c = 0; c < Columns; c++)
                    {
                        var d = m - CellAt(l, c);
                        if (Mathf.Abs(d.x) > Cell_ / 2 || Mathf.Abs(d.y) > Cell_ / 2) continue;
                        int cell = Map.At(Inputs, l, c);
                        table[cell] = (Cell)(((int)table[cell] + 1) % 3);
                        if (preset == 1) preset = -1;
                        Solve();
                    }
                for (int bit = 0; bit < Inputs; bit++)
                    if (Vector2.Distance(m, new Vector2(RailX(bit), RailTop + 0.35f)) < 0.4f)
                    {
                        counting = false;
                        Go(row ^ 1 << bit);
                    }
            }

            ticks += Time.deltaTime * speed;
            for (; ticks >= 1; ticks--)
            {
                gates.Circuit.Tick();
                trace.Add(row | (gates.Circuit[gates.Output] ? 1 << Inputs : 0));
                if (trace.Count > TraceLength) trace.RemoveAt(0);
                if (++wait < 7 || !counting) continue;
                wait = 0;
                Go(Next());
            }
            Draw();
        }

        /// <summary> Digits count up; anything else goes round the map changing one input at a time </summary>
        int Next()
        {
            if (preset == 1 || preset == 2) return (row + 1) % 10;
            if (preset == 0) return row ^ 4;
            int step = 0;
            while ((step ^ step >> 1) != row) step++;
            step = (step + 1) % (1 << Inputs);
            return step ^ step >> 1;
        }

        void Wire(Vector2 a, Vector2 b, bool on, Color? tint = null) =>
            shapes.ThickLine(a, b, on ? 0.055f : 0.04f, Lin(on ? High : tint is { } t ? Color.Lerp(Low, t, 0.35f) : Low));

        void Draw()
        {
            shapes.Clear();
            DrawMap();
            DrawCircuit();
            DrawTrace();
            if (preset == 1) DrawDigit();
            shapes.Render();
        }

        void DrawMap()
        {
            for (int l = 0; l < Lines; l++)
                for (int c = 0; c < Columns; c++)
                {
                    int cell = Map.At(Inputs, l, c);
                    var p = CellAt(l, c);
                    var r = new Rect(p.x - Cell_ / 2 + 0.03f, p.y - Cell_ / 2 + 0.03f, Cell_ - 0.06f, Cell_ - 0.06f);
                    shapes.FillRect(r, Lin(CellColors[(int)table[cell]]));
                    if (cell == row) shapes.FillRect(new Rect(r.x + 0.06f, r.y + 0.06f, r.width - 0.12f, 0.09f), Lin(Color.white));
                }
            for (int i = 0; i < sum.Cover.Count; i++)
            {
                var cube = sum.Cover[i];
                int columnBits = Map.ColumnBits(Inputs), low = (1 << columnBits) - 1;
                var (line, lines) = Map.Span(cube.Value >> columnBits, cube.Free >> columnBits, Map.RowBits(Inputs));
                var (column, columns) = Map.Span(cube.Value & low, cube.Free & low, columnBits);
                // Groups lie on top of each other: each is drawn a little further in
                float inset = 0.08f + i % 5 * 0.055f;
                bool on = cube.Holds(row);
                for (int dl = 0; dl <= (line + lines > Lines ? 1 : 0); dl++)
                    for (int dc = 0; dc <= (column + columns > Columns ? 1 : 0); dc++)
                        Group(line - dl * Lines, lines, column - dc * Columns, columns, inset, Palette[i % Palette.Length], on);
            }
        }

        /// <summary> A group that goes over an edge is drawn at both, open on that side </summary>
        void Group(int line, int lines, int column, int columns, float inset, Color color, bool on)
        {
            float x0 = MapLeft + column * Cell_ + inset, x1 = MapLeft + (column + columns) * Cell_ - inset;
            float y1 = MapTop - line * Cell_ - inset, y0 = MapTop - (line + lines) * Cell_ + inset;
            float left = MapLeft - 0.16f, right = MapLeft + Columns * Cell_ + 0.16f, top = MapTop + 0.16f, bottom = MapTop - Lines * Cell_ - 0.16f;
            bool l = x0 > left, r = x1 < right, t = y1 < top, b = y0 > bottom;
            x0 = Mathf.Max(x0, left);
            x1 = Mathf.Min(x1, right);
            y0 = Mathf.Max(y0, bottom);
            y1 = Mathf.Min(y1, top);
            var fill = Lin(color);
            fill.a = on ? 0.3f : 0.12f;
            shapes.FillRect(new Rect(x0, y0, x1 - x0, y1 - y0), fill);
            float w = on ? 0.075f : 0.045f;
            var edge = Lin(color);
            if (l) shapes.ThickLine(new Vector3(x0, y0), new Vector3(x0, y1), w, edge);
            if (r) shapes.ThickLine(new Vector3(x1, y0), new Vector3(x1, y1), w, edge);
            if (t) shapes.ThickLine(new Vector3(x0, y1), new Vector3(x1, y1), w, edge);
            if (b) shapes.ThickLine(new Vector3(x0, y0), new Vector3(x1, y0), w, edge);
        }

        readonly List<Vector3> outline = new List<Vector3>();

        /// <summary> A NAND: flat at the back, round at the front, and the bubble that inverts </summary>
        void Gate(Vector2 p, float half, Color color)
        {
            float round = Mathf.Min(half, 0.36f);
            outline.Clear();
            outline.Add(p + new Vector2(-0.4f, -half));
            for (int i = 0; i <= 14; i++)
            {
                float a = (i / 14f - 0.5f) * Mathf.PI;
                outline.Add(p + new Vector2(0.05f + Mathf.Cos(a) * round, Mathf.Sin(a) * half));
            }
            outline.Add(p + new Vector2(-0.4f, half));
            outline.Add(outline[0]);
            for (int i = 1; i < 15; i++)
            {
                // Filled in slices from the back to the round front
                float y0 = outline[i].y, y1 = outline[i + 1].y, x = Mathf.Min(outline[i].x, outline[i + 1].x);
                shapes.FillRect(new Rect(p.x - 0.4f, y0, x - p.x + 0.4f, y1 - y0), Lin(Body));
            }
            shapes.ThickPolyline(outline, 0.045f, Lin(color));
            shapes.Disc(p + new Vector2(0.05f + round + 0.09f, 0), 0.085f, Lin(color), 20);
        }

        void DrawCircuit()
        {
            var circuit = gates.Circuit;
            float bottom = gates.Terms.Count == 0 ? RailTop - 1.6f : TermY(gates.Terms.Count - 1) - TermStep * 0.45f;
            for (int bit = 0; bit < Inputs; bit++)
            {
                float x = RailX(bit);
                bool on = circuit[gates.Inputs[bit]];
                shapes.Disc(new Vector3(x, RailTop + 0.35f), 0.3f, Lin(on ? High : new Color(0.18f, 0.2f, 0.27f)), 28);
                Wire(new Vector2(x, RailTop + 0.05f), new Vector2(x, bottom), on);
                if (gates.Inverted[bit] < 0) continue;
                bool other = circuit[gates.Inverted[bit]];
                float y = RailTop - 0.35f;
                Wire(new Vector2(x, y), new Vector2(x + Inverter, y), on);
                Wire(new Vector2(x + Inverter, y), new Vector2(x + Inverter, y - 0.3f), on);
                Wire(new Vector2(x + Inverter, y - 0.75f), new Vector2(x + Inverter, bottom), other);
                outline.Clear();
                outline.Add(new Vector3(x + Inverter - 0.17f, y - 0.28f));
                outline.Add(new Vector3(x + Inverter + 0.17f, y - 0.28f));
                outline.Add(new Vector3(x + Inverter, y - 0.6f));
                outline.Add(outline[0]);
                shapes.ThickPolyline(outline, 0.04f, Lin(new Color(0.7f, 0.74f, 0.84f)));
                shapes.Disc(new Vector3(x + Inverter, y - 0.67f), 0.065f, Lin(new Color(0.7f, 0.74f, 0.84f)), 16);
            }

            int count = gates.Terms.Count;
            bool lit = circuit[gates.Output];
            var lamp = new Vector3(8.0f, LastY);
            if (count > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    var cube = sum.Cover[i];
                    var color = Palette[i % Palette.Length];
                    float y = TermY(i);
                    int literals = cube.Literals(Inputs), k = 0;
                    bool alone = literals == 1;
                    float step = Mathf.Min(0.2f, TermStep * 0.7f / literals);
                    for (int bit = Inputs - 1; bit >= 0; bit--)
                    {
                        if ((cube.Free >> bit & 1) != 0) continue;
                        bool straight = (cube.Value >> bit & 1) != 0 != alone;
                        float x = RailX(bit) + (straight ? 0 : Inverter), py = y + ((literals - 1) * 0.5f - k++) * step;
                        bool on = circuit[straight ? gates.Inputs[bit] : gates.Inverted[bit]];
                        Wire(new Vector2(x, py), new Vector2(alone ? GateX + 0.5f : GateX - 0.4f, py), on, color);
                        shapes.Disc(new Vector3(x, py), 0.07f, Lin(on ? High : Color.Lerp(Low, color, 0.5f)), 14);
                    }
                    // Those further from the middle turn first, so that no two wires cross
                    bool sent = circuit[gates.Terms[i]];
                    float pin = LastY + ((count - 1) * 0.5f - i) * PinStep, turn = GateX + 0.72f + Mathf.Min(i, count - 1 - i) * 0.13f;
                    Wire(new Vector2(GateX + 0.5f, y), new Vector2(turn, y), sent, color);
                    Wire(new Vector2(turn, y), new Vector2(turn, pin), sent, color);
                    Wire(new Vector2(turn, pin), new Vector2(LastX - 0.4f, pin), sent, color);
                    if (!alone) Gate(new Vector2(GateX, y), Mathf.Min(0.36f, TermStep * 0.42f), color);
                }
                Wire(new Vector2(LastX + 0.5f, LastY), lamp, lit);
                Gate(new Vector2(LastX, LastY), Mathf.Max(0.36f, count * PinStep * 0.5f + 0.08f), Color.white);
            }
            shapes.Disc(lamp, 0.32f, Lin(lit ? new Color(1f, 0.85f, 0.35f) : new Color(0.18f, 0.2f, 0.27f)), 32);
        }

        const float TraceX = -4.7f, TraceWidth = 4.0f, TraceTop = -3f, TraceStep = 0.52f;

        void DrawTrace()
        {
            float dx = TraceWidth / TraceLength;
            for (int lane = 0; lane <= Inputs; lane++)
            {
                int bit = lane == Inputs ? Inputs : Inputs - 1 - lane;
                float y = TraceTop - lane * TraceStep, h = 0.3f;
                shapes.Line(new Vector3(TraceX, y), new Vector3(TraceX + TraceWidth, y), Lin(new Color(0.2f, 0.22f, 0.29f)));
                for (int t = 0; t < trace.Count; t++)
                {
                    bool on = (trace[t] >> bit & 1) != 0;
                    float x = TraceX + t * dx, at = on ? y + h : y;
                    var color = Lin(lane == Inputs ? new Color(1f, 0.85f, 0.35f) : on ? High : Low);
                    shapes.ThickLine(new Vector3(x, at), new Vector3(x + dx, at), 0.045f, color);
                    if (t > 0 && (trace[t - 1] >> bit & 1) != 0 != on) shapes.ThickLine(new Vector3(x, y), new Vector3(x, y + h), 0.035f, color);
                }
            }
        }

        void DrawDigit()
        {
            const float w = 1.0f, h = 1.05f, x = -7.3f, y = -4.1f;
            // a to g: top, right up, right down, bottom, left down, left up, middle
            var ends = new[] { (0f, h, w, h), (w, 0f, w, h), (w, -h, w, 0f), (0f, -h, w, -h), (0f, -h, 0f, 0f), (0f, 0f, 0f, h), (0f, 0f, w, 0f) };
            for (int s = 0; s < 7; s++)
            {
                var (x0, y0, x1, y1) = ends[s];
                Vector3 a = new Vector3(x + x0, y + y0), b = new Vector3(x + x1, y + y1), gap = (b - a).normalized * 0.1f;
                bool on = segments[s][row];
                if (s == segment) shapes.ThickLine(a + gap * 0.7f, b - gap * 0.7f, 0.24f, Lin(new Color(0.45f, 0.5f, 0.62f)));
                shapes.ThickLine(a + gap, b - gap, 0.17f, Lin(on ? new Color(1f, 0.42f, 0.25f) : new Color(0.15f, 0.12f, 0.13f)));
            }
        }

        void Label(Vector2 world, string text, GUIStyle style, TextAnchor anchor, Color? color = null)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            var size = style.CalcSize(new GUIContent(text));
            float px = anchor == TextAnchor.MiddleRight ? s.x - size.x : anchor == TextAnchor.MiddleLeft ? s.x : s.x - size.x / 2f;
            var before = GUI.color;
            GUI.color = color ?? Color.white;
            GUI.Label(new Rect(px, Screen.height - s.y - size.y / 2f, size.x + 4f, size.y), text, style);
            GUI.color = before;
        }

        static string Bits(int value, int bits) => Convert.ToString(value, 2).PadLeft(bits, '0');

        void Labels()
        {
            int rowBits = Map.RowBits(Inputs), columnBits = Map.ColumnBits(Inputs);
            string down = "", across = "";
            for (int bit = Inputs - 1; bit >= 0; bit--)
                if (bit >= columnBits) down += Cube.Name(bit, Inputs);
                else across += Cube.Name(bit, Inputs);
            Label(new Vector2(MapLeft - 0.3f, MapTop + 0.75f), $"{down} \\ {across}", small, TextAnchor.MiddleCenter);
            for (int c = 0; c < Columns; c++) Label(CellAt(0, c) + new Vector2(0, Cell_ * 0.5f + 0.4f), Bits(Map.At(Inputs, 0, c), columnBits), small, TextAnchor.MiddleCenter);
            for (int l = 0; l < Lines; l++) Label(CellAt(l, 0) - new Vector2(Cell_ * 0.5f + 0.32f, 0), Bits(Map.At(Inputs, l, 0) >> columnBits, rowBits), small, TextAnchor.MiddleRight);
            for (int l = 0; l < Lines; l++)
                for (int c = 0; c < Columns; c++)
                {
                    var cell = table[Map.At(Inputs, l, c)];
                    Label(CellAt(l, c), cell == Cell.One ? "1" : cell == Cell.Zero ? "0" : "×", label, TextAnchor.MiddleCenter, cell == Cell.One ? Color.white : new Color(1, 1, 1, 0.45f));
                }

            // The formula, each product in the colour of its group, over as many lines as it takes
            float x = MapLeft - 0.3f, y = MapTop - Lines * Cell_ - 0.65f, end = -0.7f;
            Label(new Vector2(x, y), "F =", label, TextAnchor.MiddleLeft);
            float unit = Mathf.Abs(cam.WorldToScreenPoint(Vector3.right).x - cam.WorldToScreenPoint(Vector3.zero).x);
            float from = x + (label.CalcSize(new GUIContent("F = ")).x + 4) / unit;
            x = from;
            if (sum.Cover.Count == 0) Label(new Vector2(x, y), "0", label, TextAnchor.MiddleLeft);
            for (int i = 0; i < sum.Cover.Count; i++)
            {
                string text = sum.Cover[i].Text(Inputs) + (i + 1 < sum.Cover.Count ? " +" : "");
                float width = (label.CalcSize(new GUIContent(text)).x + 6) / unit;
                if (x + width > end && x > from) (x, y) = (from, y - 0.42f);
                Label(new Vector2(x, y), text, label, TextAnchor.MiddleLeft, Palette[i % Palette.Length]);
                x += width;
            }

            for (int bit = 0; bit < Inputs; bit++)
            {
                Label(new Vector2(RailX(bit), RailTop + 0.35f), (row >> bit & 1).ToString(), label, TextAnchor.MiddleCenter);
                Label(new Vector2(RailX(bit), RailTop + 0.9f), Cube.Name(bit, Inputs), label, TextAnchor.MiddleCenter);
            }
            if (gates.Terms.Count == 0) Label(new Vector2(6.5f, LastY), sum.Cover.Count == 0 ? "always 0" : "always 1", label, TextAnchor.MiddleCenter);
            Label(new Vector2(8.0f, LastY + 0.6f), "F", label, TextAnchor.MiddleCenter);
            for (int lane = 0; lane <= Inputs; lane++)
                Label(new Vector2(TraceX - 0.2f, TraceTop - lane * TraceStep + 0.15f), lane == Inputs ? "F" : Cube.Name(Inputs - 1 - lane, Inputs), small, TextAnchor.MiddleRight);
        }

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            small ??= new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
            label.fontSize = Mathf.RoundToInt(15 * scale);
            small.fontSize = Mathf.RoundToInt(13 * scale);
            label.normal.textColor = Color.white;
            small.normal.textColor = new Color(0.72f, 0.76f, 0.86f);
            Labels();

            PanelGUI.Begin();
            PanelGUI.Title("Minimiser", "The smallest circuit for a truth table");
            PanelGUI.Header("Truth table");
            int picked = GUILayout.SelectionGrid(preset, Names, 2);
            if (picked != preset || picked == 6 && GUI.changed && preset == 6)
            {
                if (picked == 6) seed++;
                preset = picked;
                Load();
            }
            if (preset == 1)
            {
                PanelGUI.Muted("Segment");
                int s = PanelGUI.Toolbar(segment, new[] { "a", "b", "c", "d", "e", "f", "g" });
                if (s != segment)
                {
                    segment = s;
                    Load();
                }
            }
            bool safe = PanelGUI.Toggle("No glitches", noHazards);
            if (safe != noHazards)
            {
                noHazards = safe;
                Solve();
            }
            PanelGUI.Muted("Adds the groups that hold the output up while an input changes.");

            PanelGUI.Header("Running");
            counting = PanelGUI.Toggle("Change the inputs by itself", counting);
            speed = PanelGUI.Slider("Ticks per second", speed, 1, 40, "0");

            PanelGUI.Header("Search");
            string rounds = "";
            for (int i = 0; i < sum.Rounds.Count; i++) rounds += (i > 0 ? " · " : "") + sum.Rounds[i];
            PanelGUI.Value("Groups of 1 · 2 · 4 · 8", rounds == "" ? "none" : rounds);
            PanelGUI.Value("That cannot grow", sum.Primes.Count.ToString());
            PanelGUI.Value("Forced · used", $"{sum.Essential.Count} · {sum.Cover.Count}");
            PanelGUI.Value("Choices tried", sum.Tried.ToString());

            PanelGUI.Header("Circuit");
            PanelGUI.Value("Gates", $"{gates.Gates}  (table as it is: {plain.Gates})");
            PanelGUI.Value("Transistors", $"{gates.Transistors}  (table as it is: {plain.Transistors})");
            PanelGUI.Value("Changes that glitch", $"{hazards.glitches} of {hazards.changes}", hazards.glitches > 0 ? new Color(1f, 0.7f, 0.3f) : new Color(0.5f, 0.9f, 0.55f));
            if (preset == 1) PanelGUI.Value("Products, all seven", $"{termsApart}, {termsShared} different");
            PanelGUI.End();
        }
    }
}
