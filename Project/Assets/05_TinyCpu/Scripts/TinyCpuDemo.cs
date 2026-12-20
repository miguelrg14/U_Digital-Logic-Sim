// Miguel Rodríguez Gallego
using System;
using LogicSim.CustomChips;
using LogicSim.Shared;
using UnityEngine;

namespace LogicSim.TinyCpu
{
    /// <summary>
    ///     The 8-bit computer running its programs, every instruction simulated gate by gate: about ten thousand
    ///     NAND gates, a cycle at a time, checked against a plain emulator after every cycle
    /// </summary>
    [DemoScene("TC_TinyCpu")]
    public class TinyCpuDemo : MonoBehaviour
    {
        const float RowHeight = 0.4f, ListTop = 4.9f, ListLeft = -8.3f, Led = 0.17f, Cell = 0.66f;
        const int ListRows = 25;

        ChipLibrary library;
        Machine machine;
        int programIndex, nands;
        float cyclesPerSecond = 20f, accumulator, writeFlash;
        bool running = true;
        Camera cam;
        ShapeBatch shapes;
        GUIStyle mono, monoBold, label, small, cellStyle;

        static readonly Color High = new Color(1f, 0.38f, 0.3f), Off = new Color(0.18f, 0.2f, 0.27f), Instr = new Color(0.4f, 0.75f, 1f);
        static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (!cam.TryGetComponent(out Camera2D c2d)) c2d = cam.gameObject.AddComponent<Camera2D>();
            c2d.View = new Rect(-8.5f, -5.6f, 17f, 11.2f);
            cam.backgroundColor = new Color32(14, 15, 21, 255);
            library = CpuChips.Build();
            nands = library.NandCount(CpuChips.Computer);

            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
            if (int.TryParse(Arg("-tcProgram"), out int p)) programIndex = Mathf.Clamp(p, 0, Programs.All.Length - 1);
            Load(programIndex);
            if (int.TryParse(Arg("-tcCycles"), out int cycles))
                for (int i = 0; i < cycles && machine.Step(); i++) { }
            if (Array.IndexOf(args, "-tcPause") >= 0) running = false;
        }

        void OnDestroy() => shapes?.Dispose();

        void Load(int index)
        {
            programIndex = index;
            machine = new Machine(library, Assembler.Assemble(Programs.All[index].source));
            accumulator = 0f;
        }

        void Update()
        {
            if (running && !machine.Halted)
            {
                accumulator += Time.deltaTime * cyclesPerSecond;
                int n = 0;
                float start = Time.realtimeSinceStartup;
                while (accumulator >= 1f && n++ < 2000 && Time.realtimeSinceStartup - start < 0.03f)
                {
                    accumulator -= 1f;
                    machine.Step();
                    if (machine.LastWrite >= 0) writeFlash = 1f;
                    if (machine.Halted) break;
                }
                if (accumulator > 1f) accumulator = 1f;
            }
            writeFlash = Mathf.Max(0f, writeFlash - Time.deltaTime * 2f);
            Draw();
        }

        // Layout: listing on the left, registers top middle, RAM below them
        static Vector2 RegisterLed(int row, int bit, int bits) => new Vector2(1.9f - bit * 0.42f + (bits - 8) * 0f, 4.55f - row * 0.62f);
        static Vector2 InstructionLed(int bit) => new Vector2(3.3f - bit * 0.42f, 4.55f);
        static Vector2 RamCell(int address) => new Vector2(-1.45f + (address & 7) * Cell, 1.35f - (address >> 3) * Cell);

        int ListFirst => Mathf.Clamp(machine.Pc - ListRows / 2, 0, Mathf.Max(0, machine.Program.Code.Count - ListRows));

        void Draw()
        {
            shapes.Clear();
            int pc = machine.Pc;
            int row = pc - ListFirst;
            if (row >= 0 && row < ListRows)
                shapes.FillRect(new Rect(ListLeft - 0.1f, ListTop - row * RowHeight - RowHeight / 2f, 5.6f, RowHeight), Lin(new Color(0.2f, 0.25f, 0.4f)));

            ushort instruction = machine.Instruction;
            for (int b = 0; b < 16; b++) shapes.Disc(InstructionLed(b), Led, Lin((instruction >> b & 1) != 0 ? Instr : Off), 20);
            int[] values = { machine.Pc, machine.A, machine.D };
            for (int r = 0; r < 3; r++)
                for (int b = 0; b < 8; b++)
                    shapes.Disc(RegisterLed(r + 1, b, 8), Led * 1.2f, Lin((values[r] >> b & 1) != 0 ? High : Off), 20);

            for (int a = 0; a < Assembler.RamSize; a++)
            {
                int v = machine.Ram(a);
                var c = RamCell(a);
                var rect = new Rect(c.x - Cell * 0.47f, c.y - Cell * 0.47f, Cell * 0.94f, Cell * 0.94f);
                shapes.FillRect(rect, Lin(Color.Lerp(new Color(0.13f, 0.15f, 0.21f), new Color(0.25f, 0.45f, 0.85f), v / 255f)));
                if (a == machine.A % Assembler.RamSize) shapes.Rect(rect, Lin(new Color(0.7f, 0.75f, 0.9f)));
                if (a == machine.LastWrite && writeFlash > 0f) shapes.Rect(new Rect(rect.x - 0.03f, rect.y - 0.03f, rect.width + 0.06f, rect.height + 0.06f), Lin(new Color(1f, 0.85f, 0.4f, writeFlash)));
            }
            shapes.Render();
        }

        void Label(Vector2 world, string text, GUIStyle style, TextAnchor anchor)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            var size = style.CalcSize(new GUIContent(text));
            float px = anchor == TextAnchor.MiddleRight ? s.x - size.x : anchor == TextAnchor.MiddleLeft ? s.x : s.x - size.x / 2f;
            GUI.Label(new Rect(px, Screen.height - s.y - size.y / 2f, size.x + 4f, size.y), text, style);
        }

        static GUIStyle Style(GUIStyle from, int size, Color colour, bool bold = false, Font font = null)
        {
            var s = new GUIStyle(from) { wordWrap = false, clipping = TextClipping.Overflow, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
            if (font != null) s.font = font;
            s.normal.textColor = colour;
            return s;
        }

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            if (mono == null || mono.fontSize != Mathf.RoundToInt(12 * scale))
            {
                var font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New", "Menlo", "monospace" }, 14);
                mono = Style(GUI.skin.label, Mathf.RoundToInt(12 * scale), new Color(0.72f, 0.76f, 0.86f), false, font);
                monoBold = Style(GUI.skin.label, Mathf.RoundToInt(12 * scale), Color.white, true, font);
                label = Style(GUI.skin.label, Mathf.RoundToInt(14 * scale), Color.white, true);
                small = Style(GUI.skin.label, Mathf.RoundToInt(12 * scale), new Color(0.72f, 0.76f, 0.86f));
                cellStyle = Style(GUI.skin.label, Mathf.RoundToInt(11 * scale), Color.white, false, font);
            }

            var program = machine.Program;
            int first = ListFirst;
            for (int r = 0; r < ListRows && first + r < program.Code.Count; r++)
            {
                int address = first + r;
                bool current = address == machine.Pc;
                Label(new Vector2(ListLeft, ListTop - r * RowHeight), $"{address,3}  {program.Text[address]}", current ? monoBold : mono, TextAnchor.MiddleLeft);
            }

            Label(InstructionLed(15) - new Vector2(0.4f, 0f), "ROM[pc]", small, TextAnchor.MiddleRight);
            Label(InstructionLed(0) + new Vector2(0.35f, 0f), Assembler.Disassemble(machine.Instruction), monoBold, TextAnchor.MiddleLeft);
            string[] names = { "PC", "A", "D" };
            int[] values = { machine.Pc, machine.A, machine.D };
            for (int r = 0; r < 3; r++)
            {
                Label(RegisterLed(r + 1, 7, 8) - new Vector2(0.45f, 0f), names[r], label, TextAnchor.MiddleRight);
                Label(RegisterLed(r + 1, 0, 8) + new Vector2(0.4f, 0f), $"{values[r],3}", monoBold, TextAnchor.MiddleLeft);
            }

            Label(RamCell(0) + new Vector2(-Cell * 0.5f, Cell * 0.75f), "RAM (64 bytes)", label, TextAnchor.MiddleLeft);
            for (int a = 0; a < Assembler.RamSize; a++)
            {
                if ((a & 7) == 0) Label(RamCell(a) - new Vector2(Cell * 0.6f, 0f), a.ToString(), small, TextAnchor.MiddleRight);
                Label(RamCell(a), machine.Ram(a).ToString(), cellStyle, TextAnchor.MiddleCenter);
            }

            PanelGUI.Begin();
            PanelGUI.Title("Tiny CPU", "An 8-bit computer of NAND gates");
            PanelGUI.Header("Program");
            var labels = new string[Programs.All.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Programs.All[i].name;
            int picked = GUILayout.SelectionGrid(programIndex, labels, 2);
            if (picked != programIndex) Load(picked);
            PanelGUI.Muted(Programs.All[programIndex].description);

            PanelGUI.Header("Run");
            cyclesPerSecond = PanelGUI.LogSlider("Cycles per second", cyclesPerSecond, 1f, 2000f, "0");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Run")) running = !running;
            if (GUILayout.Button("Step"))
            {
                machine.Step();
                if (machine.LastWrite >= 0) writeFlash = 1f;
            }
            if (GUILayout.Button("Reset")) Load(programIndex);
            GUILayout.EndHorizontal();

            PanelGUI.Header("Gates");
            PanelGUI.Value("Computer", $"{nands:N0} NAND");
            PanelGUI.Value("Cycles", machine.Halted ? $"{machine.Cycles:N0} · halted" : $"{machine.Cycles:N0}");
            PanelGUI.Value("Last cycle", $"{machine.LastCycleTicks} ticks · {machine.LastCycleEvents:N0} events");
            PanelGUI.Value("Slowest cycle", $"{machine.MaxCycleTicks} ticks");
            if (machine.Mismatch == null) PanelGUI.Value("Emulator check", "every register and byte agree");
            else PanelGUI.Value("Emulator check", machine.Mismatch, new Color(1f, 0.5f, 0.4f));
            PanelGUI.Muted("Each cycle puts ROM[pc] on the CPU's 16 instruction pins, lets the gates settle and clocks them. The highlighted byte is RAM[A].");
            PanelGUI.End();
        }
    }
}
