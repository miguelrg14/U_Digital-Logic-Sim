// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.IO;
using LogicSim.GatesAndWires;
using LogicSim.Shared;
using UnityEngine;

namespace LogicSim.CustomChips
{
    /// <summary>
    ///     A chip editor: the chip's inputs are switches on the left edge, its outputs lamps on the right, and in
    ///     between go instances of any chip in the library. Open a library chip to see how it is built; save the
    ///     one on the board as a new chip and it joins the palette, usable inside the next one
    /// </summary>
    [DemoScene("CC_CustomChips")]
    public class CustomChipsDemo : MonoBehaviour
    {
        const float EdgeX = 7f, PinRadius = 0.15f, PartWidth = 2.4f;

        ChipLibrary library;
        ChipDefinition working;
        Compiled compiled;
        string problem, status, table;
        ulong inputs;
        float ticksPerSecond = 20f, accumulator;
        bool showTable = true;
        Camera cam;
        ShapeBatch shapes;
        readonly List<Vector3> line = new List<Vector3>();

        PartInstance dragging;
        Vector2 dragOffset;
        (int part, int pin)? wiringFrom;
        Vector2 scroll;

        static readonly Color Off = new Color(0.25f, 0.28f, 0.36f), On = new Color(1f, 0.38f, 0.3f);
        static string LibraryPath => Path.Combine(Application.persistentDataPath, "chip-library.json");

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (!cam.TryGetComponent(out Camera2D c2d)) c2d = cam.gameObject.AddComponent<Camera2D>();
            c2d.View = new Rect(-8.5f, -5.5f, 17f, 11f);
            cam.backgroundColor = new Color32(14, 15, 21, 255);

            library = StandardChips.Build();
            status = "Starter library: everything from NAND";
            if (File.Exists(LibraryPath))
                try
                {
                    library = ChipLibrary.FromJson(File.ReadAllText(LibraryPath));
                    status = $"Loaded {library.Chips.Count} chips from the saved library";
                }
                catch (Exception e)
                {
                    status = "The saved library could not be read: " + e.Message;
                }

            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ccOpen");
            Open(i >= 0 && i + 1 < args.Length && library.Get(args[i + 1]) != null ? args[i + 1] : "FULL ADDER");
            i = Array.IndexOf(args, "-ccInputs");
            if (i >= 0 && i + 1 < args.Length && ulong.TryParse(args[i + 1], out ulong v)) SetInputs(v);
        }

        void OnDestroy() => shapes?.Dispose();

        static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
        Vector2 Mouse => cam.ScreenToWorldPoint(LabInput.MousePosition);

        void Open(string name)
        {
            working = library.Get(name).Clone(name);
            inputs = 0;
            Recompile();
        }

        void NewChip()
        {
            working = new ChipDefinition { Name = "MY CHIP", Colour = new Color32(90, 140, 120, 255) };
            working.Inputs.AddRange(new[] { "a", "b" });
            working.Outputs.Add("out");
            inputs = 0;
            Recompile();
        }

        void Recompile()
        {
            // The chip on the board is compiled as if it were in the library, under a name nothing else uses
            var probe = working.Clone("\u0001board");
            var scratch = ChipLibrary.FromJson(library.ToJson());
            problem = scratch.Problem(probe);
            table = null;
            if (problem != null)
            {
                compiled = null;
                return;
            }
            scratch.Define(probe);
            compiled = scratch.Compile(probe.Name);
            compiled.Circuit.Write(compiled.Inputs, inputs);
            compiled.Circuit.Settle(500);
            if (working.Inputs.Count <= 4) table = Table(scratch, probe.Name);
        }

        string Table(ChipLibrary lib, string chip)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(string.Join(" ", working.Inputs)).Append("  →  ").Append(string.Join(" ", working.Outputs)).Append('\n');
            foreach (var (inp, outp, ticks) in TruthTable.Of(lib, chip))
            {
                for (int i = 0; i < working.Inputs.Count; i++) sb.Append((inp >> i & 1) != 0 ? "1 " : "0 ");
                sb.Append(" →  ");
                for (int i = 0; i < working.Outputs.Count; i++) sb.Append((outp >> i & 1) != 0 ? "1 " : "0 ");
                sb.Append(ticks < 0 ? "  (never settles)" : $"  {ticks} ticks").Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        void SetInputs(ulong value)
        {
            inputs = value;
            compiled?.Circuit.Write(compiled.Inputs, inputs);
        }

        float PartHeight(string chip) => Mathf.Max(library.InputCount(chip), library.OutputCount(chip)) * 0.5f + 0.5f;
        Rect PartRect(PartInstance p)
        {
            float h = PartHeight(p.Chip);
            return new Rect(p.Position.x - PartWidth / 2f, p.Position.y - h / 2f, PartWidth, h);
        }

        static float PinY(Rect r, int i, int n) => r.center.y + (n - 1) * 0.25f - i * 0.5f;
        Vector2 PartInput(PartInstance p, int i) { var r = PartRect(p); return new Vector2(r.xMin, PinY(r, i, library.InputCount(p.Chip))); }
        Vector2 PartOutput(PartInstance p, int i) { var r = PartRect(p); return new Vector2(r.xMax, PinY(r, i, library.OutputCount(p.Chip))); }
        float EdgeSpacing(int n) => Mathf.Min(1.1f, 9f / Mathf.Max(1, n));
        Vector2 ChipInput(int i) => new Vector2(-EdgeX, (working.Inputs.Count - 1) * EdgeSpacing(working.Inputs.Count) / 2f - i * EdgeSpacing(working.Inputs.Count));
        Vector2 ChipOutput(int i) => new Vector2(EdgeX, (working.Outputs.Count - 1) * EdgeSpacing(working.Outputs.Count) / 2f - i * EdgeSpacing(working.Outputs.Count));

        Vector2 Source(int part, int pin) => part == -1 ? ChipInput(pin) : PartOutput(working.Part(part), pin);
        Vector2 Sink(int part, int pin) => part == -1 ? ChipOutput(pin) : PartInput(working.Part(part), pin);

        bool SourceValue(int part, int pin)
        {
            if (compiled == null) return false;
            if (part == -1) return compiled.Circuit[compiled.Inputs[pin]];
            return compiled.PartOutputs.TryGetValue(part, out var nets) && compiled.Circuit[nets[pin]];
        }

        void Update()
        {
            HandleMouse();
            if (compiled != null)
            {
                accumulator += Time.deltaTime * ticksPerSecond;
                int steps = 0;
                while (accumulator >= 1f && steps++ < 500)
                {
                    accumulator -= 1f;
                    compiled.Circuit.Tick();
                }
                if (accumulator > 1f) accumulator = 0f;
            }
            Draw();
        }

        void HandleMouse()
        {
            if (LabInput.MouseOverPanel || LabInput.MousePosition.x < PanelGUI.LeftInset) return;
            var m = Mouse;
            if (LabInput.LeftDown)
            {
                for (int i = 0; i < working.Inputs.Count; i++)
                {
                    if (Vector2.Distance(m, ChipInput(i) + new Vector2(0.45f, 0f)) < PinRadius * 2f)
                    {
                        wiringFrom = (-1, i);
                        return;
                    }
                    if (Vector2.Distance(m, ChipInput(i)) < 0.4f)
                    {
                        SetInputs(inputs ^ (1UL << i));
                        return;
                    }
                }
                foreach (var p in working.Parts)
                    for (int o = 0; o < library.OutputCount(p.Chip); o++)
                        if (Vector2.Distance(m, PartOutput(p, o)) < PinRadius * 2f)
                        {
                            wiringFrom = (p.Id, o);
                            return;
                        }
                for (int k = working.Parts.Count - 1; k >= 0; k--)
                    if (PartRect(working.Parts[k]).Contains(m))
                    {
                        dragging = working.Parts[k];
                        dragOffset = dragging.Position - m;
                        break;
                    }
            }
            if (LabInput.LeftHeld && dragging != null)
            {
                var t = m + dragOffset;
                dragging.Position = new Vector2(Mathf.Round(t.x * 4f) / 4f, Mathf.Round(t.y * 4f) / 4f);
            }
            if (LabInput.LeftUp)
            {
                if (wiringFrom is { } from)
                {
                    foreach (var p in working.Parts)
                        for (int i = 0; i < library.InputCount(p.Chip); i++)
                            if (Vector2.Distance(m, PartInput(p, i)) < PinRadius * 2.5f)
                                Wire(from, p.Id, i);
                    for (int i = 0; i < working.Outputs.Count; i++)
                        if (Vector2.Distance(m, ChipOutput(i) - new Vector2(0.45f, 0f)) < PinRadius * 2.5f)
                            Wire(from, -1, i);
                }
                wiringFrom = null;
                dragging = null;
            }
            if (LabInput.RightDown)
            {
                foreach (var p in working.Parts)
                    for (int i = 0; i < library.InputCount(p.Chip); i++)
                        if (Vector2.Distance(m, PartInput(p, i)) < PinRadius * 2.5f)
                        {
                            Unwire(p.Id, i);
                            return;
                        }
                for (int i = 0; i < working.Outputs.Count; i++)
                    if (Vector2.Distance(m, ChipOutput(i) - new Vector2(0.45f, 0f)) < PinRadius * 2.5f)
                    {
                        Unwire(-1, i);
                        return;
                    }
                var hit = working.Parts.FindLast(p => PartRect(p).Contains(m));
                if (hit != null)
                {
                    working.Parts.Remove(hit);
                    working.Connections.RemoveAll(c => c.FromPart == hit.Id || c.ToPart == hit.Id);
                    Recompile();
                }
            }
        }

        void Wire((int part, int pin) from, int toPart, int toPin)
        {
            if (from.part == toPart && toPart != -1) return;
            working.Connect(from.part, from.pin, toPart, toPin);
            Recompile();
        }

        void Unwire(int part, int pin)
        {
            working.Connections.RemoveAll(c => c.ToPart == part && c.ToPin == pin);
            Recompile();
        }

        void Draw()
        {
            shapes.Clear();
            foreach (var c in working.Connections)
            {
                if (c.FromPart != -1 && working.Part(c.FromPart) == null || c.ToPart != -1 && working.Part(c.ToPart) == null) continue;
                Vector2 a = Source(c.FromPart, c.FromPin), b = Sink(c.ToPart, c.ToPin);
                if (c.FromPart == -1) a += new Vector2(0.45f, 0f);
                if (c.ToPart == -1) b -= new Vector2(0.45f, 0f);
                bool v = SourceValue(c.FromPart, c.FromPin);
                float mid = b.x > a.x + 0.4f ? Mathf.Lerp(a.x, b.x, 0.5f) : a.x + 0.3f;
                line.Clear();
                line.Add(a);
                line.Add(new Vector3(mid, a.y));
                line.Add(new Vector3(mid, b.y));
                line.Add(b);
                shapes.ThickPolyline(line, v ? 0.075f : 0.05f, Lin(v ? On : Off));
            }
            if (wiringFrom is { } wf)
            {
                var a = Source(wf.part, wf.pin) + (wf.part == -1 ? new Vector2(0.45f, 0f) : Vector2.zero);
                shapes.ThickLine(a, Mouse, 0.04f, Lin(new Color(1f, 1f, 1f, 0.6f)));
            }

            var pinColour = Lin(new Color(0.6f, 0.65f, 0.75f));
            foreach (var p in working.Parts)
            {
                var r = PartRect(p);
                Color body = library.Get(p.Chip)?.Colour ?? new Color32(60, 64, 80, 255);
                shapes.FillRect(r, Lin(body * 0.75f + new Color(0, 0, 0, 0.25f)));
                shapes.Rect(r, Lin(body));
                for (int i = 0; i < library.InputCount(p.Chip); i++) shapes.Disc(PartInput(p, i), PinRadius, pinColour, 16);
                for (int o = 0; o < library.OutputCount(p.Chip); o++) shapes.Disc(PartOutput(p, o), PinRadius, Lin(SourceValue(p.Id, o) ? On : pinColour), 16);
            }
            shapes.Line(new Vector3(-EdgeX, -5.2f), new Vector3(-EdgeX, 5.2f), Lin(new Color(0.3f, 0.33f, 0.42f)));
            shapes.Line(new Vector3(EdgeX, -5.2f), new Vector3(EdgeX, 5.2f), Lin(new Color(0.3f, 0.33f, 0.42f)));
            for (int i = 0; i < working.Inputs.Count; i++)
            {
                bool v = (inputs >> i & 1) != 0;
                shapes.Disc(ChipInput(i), 0.36f, Lin(v ? On : new Color(0.18f, 0.2f, 0.27f)), 32);
                shapes.Disc(ChipInput(i) + new Vector2(0.45f, 0f), PinRadius, pinColour, 16);
            }
            for (int i = 0; i < working.Outputs.Count; i++)
            {
                bool v = compiled != null && compiled.Circuit[compiled.Outputs[i]];
                shapes.Disc(ChipOutput(i), 0.36f, Lin(v ? new Color(1f, 0.85f, 0.4f) : new Color(0.18f, 0.2f, 0.27f)), 32);
                shapes.Disc(ChipOutput(i) - new Vector2(0.45f, 0f), PinRadius, pinColour, 16);
            }
            shapes.Render();
        }

        GUIStyle nameStyle, pinStyle;

        void Label(Vector2 world, string text, GUIStyle style, float dx = 0f)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            var size = style.CalcSize(new GUIContent(text));
            float x = dx < 0 ? s.x - size.x + dx : dx > 0 ? s.x + dx : s.x - size.x / 2f;
            GUI.Label(new Rect(x, Screen.height - s.y - size.y / 2f, size.x + 4f, size.y), text, style);
        }

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            nameStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            pinStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
            nameStyle.fontSize = Mathf.RoundToInt(14 * scale);
            pinStyle.fontSize = Mathf.RoundToInt(12 * scale);
            nameStyle.normal.textColor = Color.white;
            pinStyle.normal.textColor = new Color(0.7f, 0.75f, 0.85f);
            foreach (var p in working.Parts) Label(p.Position, p.Chip, nameStyle);
            float px = 0.22f * cam.pixelHeight / (cam.orthographicSize * 2f);
            for (int i = 0; i < working.Inputs.Count; i++) Label(ChipInput(i), working.Inputs[i], pinStyle, -px * 2.2f);
            for (int i = 0; i < working.Outputs.Count; i++) Label(ChipOutput(i), working.Outputs[i], pinStyle, px * 2.2f);

            PanelGUI.Begin();
            PanelGUI.Title("Custom Chips", "Chips of chips, down to NAND");

            PanelGUI.Header("Library (add · open)");
            foreach (var c in new List<ChipDefinition>(library.Chips))
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button($"+ {c.Name}  ({library.NandCount(c.Name)} NAND)"))
                {
                    working.Parts.Add(new PartInstance { Id = working.NextId, Chip = c.Name, Position = (Vector2)cam.transform.position + UnityEngine.Random.insideUnitCircle });
                    Recompile();
                }
                if (GUILayout.Button("open", GUILayout.Width(60 * scale))) Open(c.Name);
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button("+ NAND (the one primitive)"))
            {
                working.Parts.Add(new PartInstance { Id = working.NextId, Chip = ChipLibrary.Nand, Position = (Vector2)cam.transform.position });
                Recompile();
            }

            PanelGUI.Header("On the board");
            working.Name = GUILayout.TextField(working.Name ?? "", 24).ToUpperInvariant();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Inputs {working.Inputs.Count}");
            if (GUILayout.Button("−") && working.Inputs.Count > 1)
            {
                working.Inputs.RemoveAt(working.Inputs.Count - 1);
                working.Connections.RemoveAll(c => c.FromPart == -1 && c.FromPin >= working.Inputs.Count);
                Recompile();
            }
            if (GUILayout.Button("+") && working.Inputs.Count < 12)
            {
                working.Inputs.Add(((char)('a' + working.Inputs.Count)).ToString());
                Recompile();
            }
            GUILayout.Label($"Outputs {working.Outputs.Count}");
            if (GUILayout.Button("−") && working.Outputs.Count > 1)
            {
                working.Outputs.RemoveAt(working.Outputs.Count - 1);
                working.Connections.RemoveAll(c => c.ToPart == -1 && c.ToPin >= working.Outputs.Count);
                Recompile();
            }
            if (GUILayout.Button("+") && working.Outputs.Count < 8)
            {
                working.Outputs.Add("out" + working.Outputs.Count);
                Recompile();
            }
            GUILayout.EndHorizontal();

            if (problem != null) PanelGUI.Value("Problem", problem, new Color(1f, 0.5f, 0.4f));
            else
            {
                int nands = 0;
                foreach (var p in working.Parts) nands += library.NandCount(p.Chip);
                PanelGUI.Value("Flattened", $"{nands} NAND · {compiled.Circuit.GateCount} gates");
                PanelGUI.Value("Simulated", $"{compiled.Circuit.EventsApplied} events · {compiled.Circuit.Evaluations} evaluations");
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save as chip"))
            {
                var definition = working.Clone(working.Name.Trim());
                string why = library.Problem(definition);
                if (why == null)
                {
                    library.Define(definition);
                    status = $"{definition.Name} is in the library";
                }
                else status = why;
            }
            if (GUILayout.Button("New chip")) NewChip();
            GUILayout.EndHorizontal();

            PanelGUI.Header("Library file");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save"))
            {
                File.WriteAllText(LibraryPath, library.ToJson());
                status = $"Saved {library.Chips.Count} chips to chip-library.json";
            }
            if (GUILayout.Button("Load") && File.Exists(LibraryPath))
            {
                try
                {
                    library = ChipLibrary.FromJson(File.ReadAllText(LibraryPath));
                    status = $"Loaded {library.Chips.Count} chips";
                }
                catch (Exception e)
                {
                    status = e.Message;
                }
            }
            if (GUILayout.Button("Starter"))
            {
                library = StandardChips.Build();
                status = "Back to the starter library";
            }
            GUILayout.EndHorizontal();
            PanelGUI.Muted(status);

            PanelGUI.Header("Time");
            ticksPerSecond = PanelGUI.Slider("Ticks per second", ticksPerSecond, 1f, 200f, "0");

            if (compiled != null && working.Inputs.Count <= 4)
            {
                showTable = PanelGUI.Toggle("Truth table", showTable);
                if (showTable && table != null) PanelGUI.Text(table);
            }
            PanelGUI.Muted("Click an input to flip it. Drag from an output pin to an input pin to wire; right-click a part or an input pin to delete.");
            PanelGUI.End();
        }
    }
}
