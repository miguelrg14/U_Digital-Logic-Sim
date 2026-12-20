// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using LogicSim.CustomChips;
using LogicSim.Shared;
using UnityEngine;

namespace LogicSim.Memory
{
    /// <summary>
    ///     Above, a live timing diagram: one clock and one data line drive a D latch and a flip-flop, and two SR
    ///     latches, one made of identical gates and one with a slower gate, are let go at once. Below, eight bytes
    ///     of RAM built from those flip-flops, written and read a clock cycle at a time
    /// </summary>
    [DemoScene("ME_Memory")]
    public class MemoryDemo : MonoBehaviour
    {
        const int History = 72, Lanes = 9;
        const float LaneTop = 4.75f, LaneHeight = 0.42f, TraceLeft = -5.6f, TraceRight = 7.8f;
        const float CellSize = 0.62f, GridTop = -0.35f;

        Compiled latch, flipFlop, even, slow;
        MemoryPort ram;
        readonly List<int> registers = new List<int>();
        readonly bool[][] history = new bool[Lanes][];
        int head, halfPeriod = 8, clockCounter, releaseCountdown = -1;
        bool clock, data, autoData = true, paused;
        float ticksPerSecond = 12f, accumulator;
        int address = 3, value = 0x5A, lastWritten = -1, lastEvents, lastRead = -1;
        float writeFlash;
        int nandsRam, gatesRam;
        System.Random random = new System.Random(4);
        Camera cam;
        ShapeBatch shapes;
        GUIStyle label, small;

        static readonly string[] LaneNames = { "clk", "d", "latch Q", "flip-flop Q", "", "even Q", "even /Q", "slow-gate Q", "slow-gate /Q" };
        static readonly Color Low = new Color(0.25f, 0.28f, 0.36f), High = new Color(1f, 0.38f, 0.3f), ClockColour = new Color(0.4f, 0.75f, 1f);
        static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (!cam.TryGetComponent(out Camera2D c2d)) c2d = cam.gameObject.AddComponent<Camera2D>();
            c2d.View = new Rect(-8.5f, -5.6f, 17f, 11.2f);
            cam.backgroundColor = new Color32(14, 15, 21, 255);

            var lib = MemoryChips.Build();
            latch = lib.Compile(MemoryChips.DLatch);
            flipFlop = lib.Compile(MemoryChips.FlipFlop);
            even = lib.Compile(MemoryChips.SrLatchEven);
            slow = lib.Compile(MemoryChips.SrLatch);
            // Power-up leaves both outputs of a latch equal; set it first, so it starts holding a definite bit
            foreach (var sr in new[] { even, slow })
            {
                sr.Circuit.Write(sr.Inputs, 0b10);
                sr.Circuit.Settle(50);
                sr.Circuit.Write(sr.Inputs, 0b11);
                sr.Circuit.Settle(50);
            }
            var ramChip = lib.Compile(MemoryChips.Ram8);
            ram = new MemoryPort(ramChip, 3);
            foreach (var p in lib.Get(MemoryChips.Ram8).Parts)
                if (p.Chip == MemoryChips.Register)
                    registers.Add(p.Id);
            nandsRam = lib.NandCount(MemoryChips.Ram8);
            gatesRam = ramChip.Circuit.GateCount;
            for (int i = 0; i < Lanes; i++) history[i] = new bool[History];
            for (int t = 0; t < History; t++) Step(); // start with a full diagram, past the power-up

            string[] args = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(args, "-meWrite");
            if (k >= 0 && k + 1 < args.Length)
                foreach (var pair in args[k + 1].Split(','))
                    if (pair.Split(':') is { Length: 2 } av && int.TryParse(av[0], out int a) && int.TryParse(av[1], out int v))
                        Write(a & 7, v & 0xFF);
            k = Array.IndexOf(args, "-meTicks");
            if (k >= 0 && k + 1 < args.Length && int.TryParse(args[k + 1], out int ticks))
                for (int t = 0; t < ticks; t++) Step();
            if (Array.IndexOf(args, "-meRelease") >= 0) Release();
        }

        void OnDestroy() => shapes?.Dispose();

        void Write(int a, int v)
        {
            long before = ram.Events;
            ram.Write(a, v);
            lastEvents = (int)(ram.Events - before);
            lastWritten = a;
            writeFlash = 1f;
            lastRead = ram.Read(address);
        }

        /// <summary> Pulls /S and /R of both SR latches low for a few ticks, then lets go of both at once </summary>
        void Release() => releaseCountdown = 4;

        void Step()
        {
            if (++clockCounter >= halfPeriod)
            {
                clockCounter = 0;
                clock = !clock;
            }
            // New data lands two ticks into either half of the clock: while the clock is high the latch copies it at
            // once and the flip-flop waits for the next rising edge. Changing it later in the low half would leave the
            // master latch too little time to settle before the edge (its setup time, about five ticks here)
            if (autoData && clockCounter == 2 && random.NextDouble() < 0.55) data = !data;

            ulong dIn = (data ? 1UL : 0) | (clock ? 2UL : 0);
            latch.Circuit.Write(latch.Inputs, dIn);
            flipFlop.Circuit.Write(flipFlop.Inputs, dIn);
            ulong sr = releaseCountdown > 0 ? 0b00UL : 0b11UL;
            if (releaseCountdown >= 0) releaseCountdown--;
            even.Circuit.Write(even.Inputs, sr);
            slow.Circuit.Write(slow.Inputs, sr);
            foreach (var c in new[] { latch, flipFlop, even, slow }) c.Circuit.Tick();

            head = (head + 1) % History;
            history[0][head] = clock;
            history[1][head] = data;
            history[2][head] = latch.Circuit[latch.Outputs[0]];
            history[3][head] = flipFlop.Circuit[flipFlop.Outputs[0]];
            history[5][head] = even.Circuit[even.Outputs[0]];
            history[6][head] = even.Circuit[even.Outputs[1]];
            history[7][head] = slow.Circuit[slow.Outputs[0]];
            history[8][head] = slow.Circuit[slow.Outputs[1]];
        }

        static float LaneY(int lane) => LaneTop - lane * LaneHeight;
        static float SampleX(int age) => Mathf.Lerp(TraceRight, TraceLeft, age / (float)(History - 1));
        static Vector2 Cell(int word, int bit) => new Vector2(2.2f - bit * CellSize, GridTop - word * CellSize);

        int RegisterValue(int word)
        {
            var nets = ram.Chip.PartOutputs[registers[word]];
            int v = 0;
            for (int i = 0; i < nets.Length; i++)
                if (ram.Chip.Circuit[nets[i]])
                    v |= 1 << i;
            return v;
        }

        void Update()
        {
            if (!paused)
            {
                accumulator += Time.deltaTime * ticksPerSecond;
                int n = 0;
                while (accumulator >= 1f && n++ < 200)
                {
                    accumulator -= 1f;
                    Step();
                }
                if (accumulator > 1f) accumulator = 0f;
            }
            writeFlash = Mathf.Max(0f, writeFlash - Time.deltaTime * 1.5f);

            if (LabInput.LeftDown && !LabInput.MouseOverPanel && LabInput.MousePosition.x > PanelGUI.LeftInset)
            {
                Vector2 m = cam.ScreenToWorldPoint(LabInput.MousePosition);
                if (m.x < TraceLeft && Mathf.Abs(m.y - LaneY(1)) < LaneHeight / 2f)
                {
                    autoData = false;
                    data = !data;
                }
                for (int w = 0; w < 8; w++)
                    if (Mathf.Abs(m.y - Cell(w, 0).y) < CellSize / 2f && m.x > Cell(w, 7).x - CellSize / 2f && m.x < Cell(w, 0).x + CellSize / 2f)
                    {
                        address = w;
                        lastRead = ram.Read(address);
                    }
            }
            Draw();
        }

        void Draw()
        {
            shapes.Clear();
            var grid = Lin(new Color(0.2f, 0.22f, 0.29f));
            for (int age = 0; age < History; age++)
                if ((head - age + History) % History % 6 == 0)
                    shapes.Line(new Vector3(SampleX(age), LaneY(0) + 0.25f), new Vector3(SampleX(age), LaneY(Lanes - 1) - 0.2f), grid * 0.6f);
            for (int lane = 0; lane < Lanes; lane++)
            {
                if (LaneNames[lane] == "") continue;
                float y0 = LaneY(lane) - 0.13f, y1 = y0 + 0.26f;
                Color on = Lin(lane == 0 ? ClockColour : High), off = Lin(Low);
                for (int age = 0; age < History - 1; age++)
                {
                    bool v = history[lane][(head - age + History) % History];
                    bool before = history[lane][(head - age - 1 + 2 * History) % History];
                    float xa = SampleX(age), xb = SampleX(age + 1);
                    shapes.ThickLine(new Vector3(xb, v ? y1 : y0), new Vector3(xa, v ? y1 : y0), 0.045f, v ? on : off);
                    if (v != before) shapes.ThickLine(new Vector3(xb, y0), new Vector3(xb, y1), 0.03f, on * 0.8f);
                }
            }

            for (int w = 0; w < 8; w++)
            {
                int v = RegisterValue(w);
                if (w == address)
                    shapes.FillRect(new Rect(Cell(w, 7).x - CellSize * 0.55f, Cell(w, 0).y - CellSize * 0.5f, CellSize * 8.1f, CellSize), Lin(new Color(0.2f, 0.25f, 0.38f)));
                if (w == lastWritten && writeFlash > 0f)
                    shapes.Rect(new Rect(Cell(w, 7).x - CellSize * 0.55f, Cell(w, 0).y - CellSize * 0.5f, CellSize * 8.1f, CellSize), Lin(new Color(1f, 0.85f, 0.4f, writeFlash)));
                for (int b = 0; b < 8; b++)
                    shapes.Disc(Cell(w, b), CellSize * 0.36f, Lin((v >> b & 1) != 0 ? High : new Color(0.18f, 0.2f, 0.27f)), 24);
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

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            small ??= new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
            label.fontSize = Mathf.RoundToInt(14 * scale);
            small.fontSize = Mathf.RoundToInt(12 * scale);
            label.normal.textColor = Color.white;
            small.normal.textColor = new Color(0.72f, 0.76f, 0.86f);

            for (int lane = 0; lane < Lanes; lane++)
                if (LaneNames[lane] != "")
                    Label(new Vector2(TraceLeft - 0.2f, LaneY(lane)), LaneNames[lane] + (lane == 1 && !autoData ? " (click)" : ""), lane == 1 ? label : small, TextAnchor.MiddleRight);
            Label(new Vector2(TraceLeft, LaneY(4)), "two SR latches let go of /S and /R on the same tick:", small, TextAnchor.MiddleLeft);
            Label(new Vector2(Cell(0, 7).x - 0.6f, GridTop + 0.62f), "RAM8 · eight registers of eight flip-flops", label, TextAnchor.MiddleLeft);
            for (int w = 0; w < 8; w++)
            {
                Label(Cell(w, 7) - new Vector2(0.5f, 0f), w.ToString(), w == address ? label : small, TextAnchor.MiddleRight);
                int v = RegisterValue(w);
                Label(Cell(w, 0) + new Vector2(0.5f, 0f), $"{v,3}  0x{v:X2}", w == address ? label : small, TextAnchor.MiddleLeft);
            }

            PanelGUI.Begin();
            PanelGUI.Title("Memory", "From two NANDs to RAM");
            PanelGUI.Header("Clock and data");
            ticksPerSecond = PanelGUI.Slider("Ticks per second", ticksPerSecond, 1f, 60f, "0");
            halfPeriod = PanelGUI.IntSlider("Clock half period (ticks)", halfPeriod, 4, 16);
            autoData = PanelGUI.Toggle("Random data", autoData);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(paused ? "Run" : "Pause")) paused = !paused;
            if (GUILayout.Button("Step")) Step();
            if (GUILayout.Button("Release SR latches")) Release();
            GUILayout.EndHorizontal();

            PanelGUI.Header("RAM8");
            address = PanelGUI.IntSlider("Address", address, 0, 7);
            value = PanelGUI.IntSlider("Value", value, 0, 255);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Write (one clock cycle)")) Write(address, value);
            if (GUILayout.Button("Read")) lastRead = ram.Read(address);
            GUILayout.EndHorizontal();
            if (lastRead >= 0) PanelGUI.Value("out", $"{lastRead}  (0x{lastRead:X2})");
            PanelGUI.Value("Size", $"{nandsRam} NAND · {gatesRam} gates");
            if (lastEvents > 0) PanelGUI.Value("Last write", $"{lastEvents} events");
            PanelGUI.Muted("The latch follows d while the clock is high; the flip-flop only takes d as the clock rises. " +
                           "Release the SR latches: the even one never settles, the one with a slower gate does.");
            PanelGUI.End();
        }
    }
}
