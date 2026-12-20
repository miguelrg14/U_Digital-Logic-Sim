// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using LogicSim.Shared;
using UnityEngine;

namespace LogicSim.GatesAndWires
{
    /// <summary>
    ///     A small circuit editor on the event-driven simulator: place gates, drag wires from outputs to inputs,
    ///     flip switches, and watch signals move one gate delay per tick, with a timing diagram of the switches
    ///     and lamps that shows glitches and oscillations
    /// </summary>
    [DemoScene("GW_GatesAndWires")]
    public class GatesAndWiresDemo : MonoBehaviour
    {
        const int History = 48;
        const float PinRadius = 0.16f;

        Board board;
        int preset;
        float ticksPerSecond = 6f, accumulator;
        bool paused;
        Camera cam;
        ShapeBatch shapes;
        readonly List<Vector3> line = new List<Vector3>();

        Part dragging, wiringFrom;
        Vector2 dragOffset;
        bool moved;
        readonly Dictionary<int, long> lastChange = new Dictionary<int, long>();
        readonly List<(Part part, List<bool> trace)> traces = new List<(Part, List<bool>)>();

        static readonly Color Off = new Color(0.25f, 0.28f, 0.36f), On = new Color(1f, 0.38f, 0.3f), Body = new Color(0.16f, 0.18f, 0.24f);

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (!cam.TryGetComponent(out Camera2D c2d)) c2d = cam.gameObject.AddComponent<Camera2D>();
            c2d.View = new Rect(-9f, -6f, 18f, 12f);
            cam.backgroundColor = new Color32(14, 15, 21, 255);

            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-gwPreset");
            if (i >= 0 && i + 1 < args.Length) int.TryParse(args[i + 1], out preset);
            Load(preset);
            if (Array.IndexOf(args, "-gwToggle") >= 0) Invoke(nameof(ToggleFirstSwitch), 1.5f);
        }

        void OnDestroy() => shapes?.Dispose();

        void ToggleFirstSwitch()
        {
            var s = board.Parts.Find(p => p.Kind == PartKind.Switch);
            if (s != null) board.Toggle(s);
        }

        void Load(int index)
        {
            preset = index;
            board = Board.Preset(index);
            Hook();
        }

        void Hook()
        {
            lastChange.Clear();
            board.Circuit.NetChanged += (net, v, t) => lastChange[net] = t;
            var old = new Dictionary<int, List<bool>>();
            foreach (var (p, trace) in traces) old[p.Id] = trace;
            traces.Clear();
            foreach (var p in board.Parts)
                if (p.Kind == PartKind.Switch || p.Kind == PartKind.Lamp || p.Kind == PartKind.Clock)
                    traces.Add((p, old.TryGetValue(p.Id, out var t) ? t : new List<bool>()));
        }

        void Edited()
        {
            board.Rebuild();
            Hook();
        }

        static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        Vector2 Mouse => cam.ScreenToWorldPoint(LabInput.MousePosition);

        void Update()
        {
            HandleMouse();

            if (!paused)
            {
                accumulator += Time.deltaTime * ticksPerSecond;
                int steps = 0;
                while (accumulator >= 1f && steps++ < 200)
                {
                    accumulator -= 1f;
                    Step();
                }
                if (accumulator > 1f) accumulator = 0f;
            }
            Draw();
        }

        void Step()
        {
            board.Tick();
            foreach (var (p, trace) in traces)
            {
                trace.Add(board.Value(p));
                if (trace.Count > History) trace.RemoveAt(0);
            }
        }

        Part PartAt(Vector2 w)
        {
            for (int i = board.Parts.Count - 1; i >= 0; i--)
                if (board.Parts[i].Bounds.Contains(w))
                    return board.Parts[i];
            return null;
        }

        void HandleMouse()
        {
            if (LabInput.MouseOverPanel) return;
            var m = Mouse;

            if (LabInput.LeftDown)
            {
                // Pins first: dragging from an output draws a wire
                foreach (var p in board.Parts)
                    if (p.HasOutput && Vector2.Distance(m, p.OutputPin) < PinRadius * 2f)
                    {
                        wiringFrom = p;
                        return;
                    }
                dragging = PartAt(m);
                moved = false;
                if (dragging != null) dragOffset = dragging.Position - m;
            }

            if (LabInput.LeftHeld && dragging != null)
            {
                var target = m + dragOffset;
                if ((target - dragging.Position).sqrMagnitude > 1e-4f) moved = true;
                // Snap to a quarter grid so wires line up
                dragging.Position = new Vector2(Mathf.Round(target.x * 4f) / 4f, Mathf.Round(target.y * 4f) / 4f);
            }

            if (LabInput.LeftUp)
            {
                if (wiringFrom != null)
                {
                    foreach (var p in board.Parts)
                        for (int i = 0; i < p.InputCount; i++)
                            if (p != wiringFrom && Vector2.Distance(m, p.InputPin(i)) < PinRadius * 2.5f)
                            {
                                board.Connect(wiringFrom, p, i);
                                Edited();
                            }
                    wiringFrom = null;
                }
                else if (dragging != null && !moved && dragging.Kind == PartKind.Switch) board.Toggle(dragging);
                dragging = null;
            }

            if (LabInput.RightDown)
            {
                // Right click: a part goes; on an input pin, just its wire
                foreach (var p in board.Parts)
                    for (int i = 0; i < p.InputCount; i++)
                        if (Vector2.Distance(m, p.InputPin(i)) < PinRadius * 2.5f)
                        {
                            board.Wires.RemoveAll(w => w.To == p.Id && w.Pin == i);
                            Edited();
                            return;
                        }
                var hit = PartAt(m);
                if (hit != null)
                {
                    board.Remove(hit);
                    Edited();
                }
            }
        }

        void Draw()
        {
            shapes.Clear();
            long now = board.Circuit.Time;
            foreach (var w in board.Wires)
            {
                var from = board.Find(w.From);
                var to = board.Find(w.To);
                if (from == null || to == null) continue;
                bool v = board.WireValue(w);
                int net = board.OutputNet(from);
                // A wire glows for a moment after it changes, so the wave front can be followed
                float fresh = lastChange.TryGetValue(net, out long t) ? Mathf.Clamp01(1f - (now - t) / 2f) : 0f;
                var color = Color.Lerp(v ? On : Off, Color.white, fresh * 0.6f);
                Vector2 a = from.OutputPin, b = to.InputPin(w.Pin);
                float mid = b.x > a.x + 0.4f ? (a.x + b.x) / 2f : a.x + 0.4f;
                line.Clear();
                line.Add(a);
                line.Add(new Vector3(mid, a.y));
                if (b.x > a.x + 0.4f) line.Add(new Vector3(mid, b.y));
                else
                {
                    float y = (a.y + b.y) / 2f + (Mathf.Abs(a.y - b.y) < 0.5f ? 1.2f : 0f);
                    line.Add(new Vector3(mid, y));
                    line.Add(new Vector3(b.x - 0.4f, y));
                    line.Add(new Vector3(b.x - 0.4f, b.y));
                }
                line.Add(b);
                shapes.ThickPolyline(line, v ? 0.09f : 0.06f, Lin(color));
            }
            if (wiringFrom != null) shapes.ThickLine(wiringFrom.OutputPin, Mouse, 0.05f, Lin(new Color(1f, 1f, 1f, 0.6f)));

            foreach (var p in board.Parts)
            {
                bool v = board.Value(p);
                var r = p.Bounds;
                switch (p.Kind)
                {
                    case PartKind.Switch:
                        shapes.FillRect(r, Lin(v ? On : Body));
                        break;
                    case PartKind.Lamp:
                        shapes.Disc(p.Position, 0.5f, Lin(v ? new Color(1f, 0.85f, 0.4f) : Body), 40);
                        shapes.Circle(p.Position, 0.5f, Lin(new Color(0.5f, 0.55f, 0.65f)), 40);
                        break;
                    default:
                        shapes.FillRect(r, Lin(Body));
                        shapes.Rect(r, Lin(new Color(0.45f, 0.5f, 0.62f)));
                        break;
                }
                for (int i = 0; i < p.InputCount; i++) shapes.Disc(p.InputPin(i), PinRadius, Lin(new Color(0.6f, 0.65f, 0.75f)), 16);
                if (p.HasOutput) shapes.Disc(p.OutputPin, PinRadius, Lin(v ? On : new Color(0.6f, 0.65f, 0.75f)), 16);
            }
            shapes.Render();
        }

        void Label(Vector2 world, string text, GUIStyle style)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            var size = style.CalcSize(new GUIContent(text));
            GUI.Label(new Rect(s.x - size.x / 2f - 4f, Screen.height - s.y - size.y / 2f - 2f, size.x + 8f, size.y + 4f), text, style);
        }

        GUIStyle partStyle, tagStyle;

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            partStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset() };
            tagStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset() };
            partStyle.fontSize = Mathf.RoundToInt(16 * scale);
            tagStyle.fontSize = Mathf.RoundToInt(15 * scale);
            partStyle.normal.textColor = new Color(0.85f, 0.88f, 0.95f);
            tagStyle.normal.textColor = new Color(0.65f, 0.7f, 0.8f);
            foreach (var p in board.Parts)
            {
                if (p.Kind == PartKind.Gate) Label(p.Position, p.Name, partStyle);
                else if (p.Kind == PartKind.Switch) Label(p.Position, board.Value(p) ? "ON" : "OFF", partStyle);
                if (p.Label != null) Label(p.Position + new Vector2(0f, p.Kind == PartKind.Lamp ? -0.9f : -0.85f), p.Label, tagStyle);
            }

            PanelGUI.Begin();
            PanelGUI.Title("Gates & Wires", "Event-driven simulation");
            PanelGUI.Header("Circuit");
            for (int i = 0; i < Board.PresetNames.Length; i++)
                if (PanelGUI.Button((i == preset ? "▶ " : "") + Board.PresetNames[i]))
                    Load(i);

            PanelGUI.Header("Add a part");
            int add = PanelGUI.Toolbar(-1, new[] { "NAND", "AND", "OR", "XOR", "NOT" });
            int add2 = PanelGUI.Toolbar(-1, new[] { "Switch", "Lamp", "Clock" });
            Vector2 spot = (Vector2)cam.transform.position + new Vector2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f));
            if (add >= 0)
            {
                board.Add(PartKind.Gate, spot, new[] { GateKind.Nand, GateKind.And, GateKind.Or, GateKind.Xor, GateKind.Not }[add]);
                Edited();
            }
            if (add2 >= 0)
            {
                board.Add(new[] { PartKind.Switch, PartKind.Lamp, PartKind.Clock }[add2], spot);
                Edited();
            }

            PanelGUI.Header("Time");
            ticksPerSecond = PanelGUI.Slider("Ticks per second", ticksPerSecond, 1f, 60f, "0");
            paused = PanelGUI.Toggle("Paused", paused);
            if (paused && PanelGUI.Button("Step one tick")) Step();
            var c = board.Circuit;
            PanelGUI.Value("Time", $"{c.Time} ticks");
            PanelGUI.Value("Gates · events queued", $"{c.GateCount} · {c.Pending}");
            PanelGUI.Value("Events · evaluations", $"{c.EventsApplied} · {c.Evaluations}");

            if (traces.Count > 0)
            {
                PanelGUI.Header("Timing diagram (one column per tick)");
                float rowH = 22f;
                var area = PanelGUI.Reserve(rowH * traces.Count);
                float labelW = area.width * 0.28f, colW = (area.width - labelW) / History;
                var old = GUI.color;
                for (int r = 0; r < traces.Count; r++)
                {
                    var (p, trace) = traces[r];
                    float y = area.y + r * area.height / traces.Count, h = area.height / traces.Count;
                    GUI.color = old;
                    GUI.Label(new Rect(area.x, y, labelW, h), p.Label ?? p.Name);
                    int start = History - trace.Count;
                    for (int k = 0; k < trace.Count; k++)
                    {
                        bool v = trace[k];
                        GUI.color = v ? On : Off;
                        float top = v ? y + h * 0.15f : y + h * 0.7f;
                        GUI.DrawTexture(new Rect(area.x + labelW + (start + k) * colW, top, colW + 0.5f, v ? h * 0.65f : h * 0.12f), Texture2D.whiteTexture);
                    }
                }
                GUI.color = old;
            }
            PanelGUI.Muted("Click a switch to flip it. Drag from an output pin to an input pin to wire; right-click a part or an input pin to delete.");
            PanelGUI.End();
        }
    }
}
