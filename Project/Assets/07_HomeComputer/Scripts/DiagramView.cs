// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.CustomChips;
using LogicSim.Shared;
using UnityEngine;
using P = LogicSim.HomeComputer.ProcessorChips;

namespace LogicSim.HomeComputer
{
    /// <summary>
    ///     The block diagram of the processor, in the world. Every block is one of its chips: close enough, it opens
    ///     into the chips inside it, and so on down to NAND, with the bit on every pin and wire as the gates hold it
    /// </summary>
    public sealed class DiagramView
    {
        public static readonly Rect Memory = R(-6f, -1.75f, -3.6f, -0.25f), Sequencer = R(-3.05f, -1.75f, -0.75f, -0.25f),
            Decode = R(-0.2f, -1.75f, 2.75f, -0.25f), Branch = R(3.3f, -1.75f, 6f, -0.25f), Registers = R(-6f, -6f, -3.55f, -2.35f),
            Read = R(-3.05f, -3.8f, -1.2f, -2.35f), Write = R(-3.05f, -6f, -1.2f, -4.55f), Operand = R(-0.65f, -3.45f, 0.55f, -2.35f),
            Result = R(-0.65f, -6f, 0.55f, -4.4f), Alu = R(1.05f, -5.75f, 4.3f, -2.35f), Multiplier = R(4.65f, -5.75f, 6f, -2.35f);

        static Rect R(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);

        static readonly (int block, Rect rect, string title)[] Blocks =
        {
            (P.Sequencer, Sequencer, "SEQUENCER"), (P.Decode, Decode, "DECODE"), (P.Branch, Branch, "BRANCH"),
            (P.RegisterRead, Read, "REG READ"), (P.RegisterWrite, Write, "REG WRITE"), (P.Operand, Operand, "OPERAND"),
            (P.Result, Result, "RESULT"), (P.Alu, Alu, "ALU"), (P.Multiplier, Multiplier, "MULTIPLY"),
        };

        public static readonly Color Data = new Color32(84, 212, 224, 255), Address = new Color32(240, 180, 74, 255),
            Control = new Color32(172, 140, 255, 255);
        static readonly Color Box = new Color32(28, 33, 48, 255), BoxLit = new Color32(36, 48, 72, 255), Edge = new Color32(70, 82, 116, 255),
            Dim = new Color32(52, 60, 84, 255), PartEdge = new Color32(108, 124, 170, 255), High = new Color32(255, 196, 86, 255), Low = new Color32(58, 68, 96, 255);

        readonly Computer computer;
        readonly GateNet net;
        readonly ShapeBatch shapes;
        readonly ProcessorState state = new ProcessorState();
        Camera cam;
        float pixel; // world units per screen pixel
        Rect view;

        struct Text
        {
            public Vector2 At;
            public string Value;
            public float Size, MaxWidth;
            public Color Colour;
            public TextAnchor Anchor;
        }

        readonly List<Text> texts = new List<Text>(1024);
        readonly Dictionary<(int, Color32, TextAnchor), GUIStyle> styles = new Dictionary<(int, Color32, TextAnchor), GUIStyle>();
        readonly Dictionary<ChipDefinition, Rect[]> layouts = new Dictionary<ChipDefinition, Rect[]>();
        readonly Vector3[] path = new Vector3[8];
        Font mono;

        public DiagramView(Computer computer, ShapeBatch shapes)
        {
            this.computer = computer;
            net = computer.Gates.Net;
            this.shapes = shapes;
        }

        public static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        bool Bit(int wire) => net.Bit(wire);

        // ------------------------------------------------------------------ drawing

        public void Draw(Camera camera)
        {
            cam = camera;
            pixel = 2f * cam.orthographicSize / Mathf.Max(1, Screen.height);
            Vector2 corner = cam.ScreenToWorldPoint(Vector3.zero), other = cam.ScreenToWorldPoint(new Vector3(Screen.width, Screen.height));
            view = Rect.MinMaxRect(corner.x, corner.y, other.x, other.y);
            texts.Clear();
            computer.Snapshot(state);

            var decode = net.Root.Parts[P.Decode].Out;
            bool fetching = Bit(decode[0]), executing = Bit(decode[1]), accessing = Bit(decode[2]), useNumber = Bit(decode[6]),
                 write = Bit(decode[8]), scaling = Bit(decode[11]), load = Bit(decode[14]), store = Bit(decode[15]);
            bool busy = executing || accessing;
            Buses(fetching, executing, accessing, busy, useNumber, write, scaling, load, store);

            foreach (var (block, rect, title) in Blocks)
            {
                if (!view.Overlaps(rect)) continue;
                bool used = block == P.Sequencer || (block == P.Branch && (fetching || executing)) || (block == P.Decode && busy)
                            || (block == P.RegisterRead && busy) || (block == P.RegisterWrite && write) || (block == P.Operand && executing)
                            || (block == P.Result && write) || (block == P.Alu && executing && !scaling) || (block == P.Multiplier && scaling);
                var node = net.Root.Parts[block];
                Panel(rect, used);
                float head = Mathf.Min(rect.height * 0.17f, 0.26f);
                Label(new Vector2(rect.x + rect.width * 0.04f, rect.yMax - head * 0.65f), title, head * 0.66f, used ? Color.white : LabSkin.MutedText,
                      TextAnchor.MiddleLeft, rect.width * 0.6f);
                Label(new Vector2(rect.xMax - rect.width * 0.04f, rect.yMax - head * 0.65f), Count(node.Chip), head * 0.5f, LabSkin.MutedText,
                      TextAnchor.MiddleRight, rect.width * 0.4f);
                var inner = new Rect(rect.x + 0.05f * rect.width, rect.y + 0.04f * rect.height, rect.width * 0.9f, rect.height - head * 1.35f);
                if (Open(rect)) Inside(node, inner);
                else Summary(block, inner);
            }
            DrawMemory(fetching, accessing);
            DrawRegisters(busy, write);
            shapes.Render();
        }

        bool Open(Rect rect) => rect.height / pixel > 0.34f * Screen.height && rect.width / pixel > 170f;

        readonly Dictionary<string, string> counts = new Dictionary<string, string>();

        string Count(string chip)
        {
            if (!counts.TryGetValue(chip, out var text)) counts[chip] = text = $"{computer.Gates.Library.NandCount(chip):N0} NAND";
            return text;
        }

        void Outline(Rect r, Color colour, float width)
        {
            shapes.FillRect(new Rect(r.x, r.y, r.width, width), colour);
            shapes.FillRect(new Rect(r.x, r.yMax - width, r.width, width), colour);
            shapes.FillRect(new Rect(r.x, r.y, width, r.height), colour);
            shapes.FillRect(new Rect(r.xMax - width, r.y, width, r.height), colour);
        }

        void Panel(Rect rect, bool lit)
        {
            shapes.FillRect(rect, Lin(lit ? BoxLit : Box));
            shapes.Rect(rect, Lin(lit ? Data : Edge));
        }

        // Strings are kept once made, so a picture that does not change makes no new ones
        readonly Dictionary<int, string> hex = new Dictionary<int, string>();
        string Hex(int v) => hex.TryGetValue(v, out var s) ? s : hex[v] = v.ToString("X4");
        readonly Dictionary<int, string> lines = new Dictionary<int, string>();
        string Line(int word) => lines.TryGetValue(word, out var s) ? s : lines[word] = Isa.Disassemble((ushort)word);
        readonly Dictionary<long, string> made = new Dictionary<long, string>();
        string Made(int kind, int value, string format)
        {
            long key = (long)kind << 32 | (uint)value;
            return made.TryGetValue(key, out var s) ? s : made[key] = string.Format(format, Hex(value));
        }

        void Summary(int block, Rect r)
        {
            var node = net.Root.Parts[block];
            float size = Mathf.Min(r.height * 0.24f, 0.24f);
            string first = null, second = null;
            var colour = Color.white;
            switch (block)
            {
                case P.Sequencer:
                    first = Made(1, state.IR, "IR  {0}");
                    second = Made(2, state.MAR, "MAR {0}");
                    break;
                case P.Decode:
                    first = computer.Halted ? "stopped" : computer.Phase == 0 ? "fetch" : Line(state.IR);
                    second = computer.Phase == 0 ? "phase 1" : computer.Phase == 1 ? "phase 2 · execute" : "phase 3 · memory";
                    colour = Control;
                    break;
                case P.Branch:
                    first = Made(3, state.PC, "PC  {0}");
                    second = state.Z ? state.N ? "flags Z N" : "flags Z" : state.N ? "flags N" : state.C ? "flags C" : "flags –";
                    break;
                case P.RegisterRead:
                    first = Made(4, net.Read(node.Out, 0, 16), "A {0}");
                    second = Made(5, net.Read(node.Out, 16, 16), "B {0}");
                    break;
                case P.RegisterWrite:
                    first = "value in";
                    second = Made(6, net.Read(net.Root.Parts[P.Result].Out, 0, 16), "{0}");
                    break;
                case P.Operand:
                    first = "y";
                    second = Hex(net.Read(node.Out, 0, 16));
                    break;
                case P.Result:
                    first = "out";
                    second = Hex(net.Read(node.Out, 0, 16));
                    break;
                case P.Alu:
                    first = Isa.Functions[net.Read(node.In, 32, 3)];
                    second = Made(7, net.Read(node.Out, 0, 16), "= {0}");
                    size = Mathf.Min(r.height * 0.14f, 0.34f);
                    break;
                case P.Multiplier:
                    first = "16 × 16";
                    second = Hex(net.Read(node.Out, 0, 16));
                    break;
            }
            Label(new Vector2(r.center.x, r.center.y + size * 0.7f), first, size, colour, TextAnchor.MiddleCenter, r.width, true);
            Label(new Vector2(r.center.x, r.center.y - size * 0.7f), second, size, Data, TextAnchor.MiddleCenter, r.width, true);
        }

        void DrawMemory(bool fetching, bool accessing)
        {
            var r = Memory;
            Panel(r, fetching || accessing);
            Label(new Vector2(r.x + 0.1f, r.yMax - 0.17f), "MEMORY", 0.17f, Color.white, TextAnchor.MiddleLeft, r.width);
            Label(new Vector2(r.center.x, r.center.y - 0.02f), "4,096 words", 0.19f, LabSkin.MutedText, TextAnchor.MiddleCenter, r.width);
            Label(new Vector2(r.center.x, r.y + 0.3f), Made(8, net.Read(net.Root.Parts[P.Sequencer].Out, 35, 16), "at {0}"), 0.22f, Address,
                  TextAnchor.MiddleCenter, r.width, true);
        }

        void DrawRegisters(bool reading, bool write)
        {
            var r = Registers;
            Panel(r, reading || write);
            Label(new Vector2(r.x + 0.1f, r.yMax - 0.17f), "REGISTERS", 0.17f, Color.white, TextAnchor.MiddleLeft, r.width);
            Label(new Vector2(r.xMax - 0.1f, r.yMax - 0.17f), "flip-flops", 0.12f, LabSkin.MutedText, TextAnchor.MiddleRight, r.width);
            float row = (r.height - 0.45f) / Isa.Registers;
            for (int i = 0; i < Isa.Registers; i++)
            {
                float y = r.yMax - 0.45f - row * (i + 0.5f);
                Label(new Vector2(r.x + 0.1f, y + row * 0.14f), RegisterNames[i], 0.17f, LabSkin.MutedText, TextAnchor.MiddleLeft, 0.4f);
                Label(new Vector2(r.xMax - 0.1f, y + row * 0.14f), Hex(state.R[i]), 0.19f, Color.white, TextAnchor.MiddleRight, 1f, true);
                float width = (r.width - 0.2f) / 16f;
                for (int b = 0; b < 16; b++)
                    shapes.FillRect(new Rect(r.xMax - 0.1f - (b + 1) * width + width * 0.12f , y - row * 0.36f, width * 0.76f, row * 0.16f),
                                    Lin((state.R[i] >> b & 1) != 0 ? High : Low));
            }
        }

        static readonly string[] RegisterNames = { "R0", "R1", "R2", "R3", "R4", "R5", "R6", "R7" };

        // ------------------------------------------------------------------ buses

        void Buses(bool fetching, bool executing, bool accessing, bool busy, bool useNumber, bool write, bool scaling, bool load, bool store)
        {
            // Instruction and addresses along the top row
            Bus(fetching, Data, V(Memory.xMax, -0.75f), V(Sequencer.x, -0.75f));
            Bus(accessing, Address, V(Sequencer.x, -1.25f), V(Memory.xMax, -1.25f));
            Bus(fetching, Address, V(4.4f, Branch.yMax), V(4.4f, -0.02f), V(-4.4f, -0.02f), V(-4.4f, Memory.yMax));
            Bus(busy, Control, V(Sequencer.xMax, -1f), V(Decode.x, -1f));
            Bus(busy, Control, V(Decode.xMax, -1f), V(Branch.x, -1f));
            // Registers out to the arithmetic
            Bus(busy, Data, V(Registers.xMax, -3f), V(Read.x, -3f));
            Bus(executing, Data, V(Read.xMax, -2.75f), V(Operand.x, -2.75f));
            Bus(executing && !scaling, Data, V(Read.xMax, -3.62f), V(0.8f, -3.62f), V(0.8f, -3.9f), V(Alu.x, -3.9f));
            Bus(executing && !scaling, Data, V(Operand.xMax, -2.75f), V(Alu.x, -2.75f));
            Bus(executing && useNumber, Control, V(0f, Decode.y), V(0f, Operand.yMax));
            Bus(executing, Control, V(1.9f, Decode.y), V(1.9f, Alu.yMax));
            Bus(scaling, Data, V(Read.xMax, -3.72f), V(0.7f, -3.72f), V(0.7f, -2.15f), V(5.3f, -2.15f), V(5.3f, Multiplier.yMax));
            // Results back to the registers
            Bus(write && !scaling && !accessing, Data, V(Alu.x, -5.1f), V(Result.xMax, -5.1f));
            Bus(scaling, Data, V(5.3f, Multiplier.y), V(5.3f, -6.15f), V(0f, -6.15f), V(0f, Result.y));
            Bus(write, Data, V(Result.x, -5.3f), V(Write.xMax, -5.3f));
            Bus(write, Data, V(Write.x, -5.3f), V(Registers.xMax, -5.3f));
            // Memory data: in for a load, out for a store
            Bus(accessing && load, Data, V(-5.2f, Memory.y), V(-5.2f, -2.1f), V(-0.9f, -2.1f), V(-0.9f, -4.7f), V(Result.x, -4.7f));
            Bus(accessing && store, Data, V(-2.1f, Read.yMax), V(-2.1f, -1.95f), V(-4.8f, -1.95f), V(-4.8f, Memory.y));
            // The ALU's answer as an address
            Bus(executing && (load || store), Address, V(2.5f, Alu.yMax), V(2.5f, -2f), V(-1.6f, -2f), V(-1.6f, Sequencer.y));
        }

        static Vector3 V(float x, float y) => new Vector3(x, y, 0f);

        void Bus(bool lit, Color colour, Vector3 a, Vector3 b) { path[0] = a; path[1] = b; Trace(lit, colour, 2); }
        void Bus(bool lit, Color colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { path[0] = a; path[1] = b; path[2] = c; path[3] = d; Trace(lit, colour, 4); }
        void Bus(bool lit, Color colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e) { path[0] = a; path[1] = b; path[2] = c; path[3] = d; path[4] = e; Trace(lit, colour, 5); }
        void Bus(bool lit, Color colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e, Vector3 f)
        {
            path[0] = a; path[1] = b; path[2] = c; path[3] = d; path[4] = e; path[5] = f;
            Trace(lit, colour, 6);
        }

        void Trace(bool lit, Color colour, int n)
        {
            float width = lit ? 0.055f : 0.03f;
            var c = Lin(lit ? colour : Dim);
            float travelled = 0f;
            for (int i = 1; i < n; i++)
            {
                Vector3 a = path[i - 1], b = path[i];
                shapes.ThickLine(a, b, width, c);
                shapes.FillRect(new Rect(b.x - width / 2f, b.y - width / 2f, width, width), c);
                if (!lit) continue;
                // Dots running along the bus, the way the data goes
                float length = Vector3.Distance(a, b);
                for (float d = Mathf.Repeat(Time.unscaledTime * 1.2f - travelled, 0.45f); d < length; d += 0.45f)
                    shapes.Disc(Vector3.Lerp(a, b, d / length), 0.05f, Lin(Color.Lerp(colour, Color.white, 0.6f)), 8);
                travelled += length;
            }
            if (lit)
            {
                Vector3 end = path[n - 1], along = (end - path[n - 2]).normalized;
                shapes.Disc(end - along * 0.05f, 0.085f, c, 10);
            }
        }

        // ------------------------------------------------------------------ inside a chip

        /// <summary> Where the parts of a chip go, as fractions of the room it has </summary>
        Rect[] Layout(Node node, float aspect)
        {
            var d = node.Definition;
            if (layouts.TryGetValue(d, out var known)) return known;
            var at = new Rect[d.Parts.Count];
            switch (d.Name)
            {
                case "ALU":
                    // one of 8, invert, adder, logic, shifter, OR, OR, pick, then the flag gates
                    Place(at, 0, .00f, .80f, .17f, .20f);
                    Place(at, 1, .22f, .76f, .26f, .24f);
                    Place(at, 2, .12f, .36f, .66f, .34f);
                    Place(at, 3, .00f, .04f, .36f, .24f);
                    Place(at, 4, .42f, .04f, .36f, .24f);
                    Place(at, 5, .55f, .86f, .09f, .08f);
                    Place(at, 6, .55f, .75f, .09f, .08f);
                    Place(at, 7, .83f, .20f, .17f, .50f);
                    for (int i = 8; i < at.Length; i++) Place(at, i, .68f + (i - 8) % 2 * .12f, .86f - (i - 8) / 2 * .11f, .09f, .08f);
                    break;
                case "FULL ADDER":
                    Place(at, 0, .02f, .42f, .34f, .52f);
                    Place(at, 1, .44f, .22f, .34f, .52f);
                    Place(at, 2, .84f, .04f, .15f, .30f);
                    break;
                case "HALF ADDER":
                    Place(at, 0, .10f, .50f, .80f, .48f);
                    Place(at, 1, .20f, .03f, .60f, .38f);
                    break;
                case "XOR":
                    Place(at, 0, .03f, .38f, .18f, .24f);
                    Place(at, 1, .39f, .68f, .18f, .24f);
                    Place(at, 2, .39f, .08f, .18f, .24f);
                    Place(at, 3, .77f, .38f, .18f, .24f);
                    break;
                default:
                    if (at.Length > 6) Grid(at, aspect, d.Name == "ADDER 16" || d.Name == "INC 16");
                    else Levels(d, at);
                    break;
            }
            return layouts[d] = at;
        }

        static void Place(Rect[] at, int i, float x, float y, float w, float h)
        {
            if (i < at.Length) at[i] = new Rect(x, y, w, h);
        }

        static void Grid(Rect[] at, float aspect, bool rightToLeft)
        {
            // An adder's bits in two rows of eight, as they would be written; anything else as square as it comes
            int columns = rightToLeft ? 8 : Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(at.Length * aspect / 1.2f)), 1, at.Length);
            int rows = (at.Length + columns - 1) / columns;
            for (int i = 0; i < at.Length; i++)
            {
                int column = i % columns, row = i / columns;
                if (rightToLeft) column = columns - 1 - column;
                float tall = rightToLeft ? 0.62f : 0.8f;
                at[i] = new Rect((column + 0.08f) / columns, 1f - (row + 0.5f + tall / 2f) / rows, 0.84f / columns, tall / rows);
            }
        }

        /// <summary> Columns by depth: each part one to the right of whatever feeds it </summary>
        static void Levels(ChipDefinition d, Rect[] at)
        {
            var level = new int[at.Length];
            for (int pass = 0; pass < at.Length; pass++)
                foreach (var c in d.Connections)
                {
                    if (c.FromPart < 0 || c.ToPart < 0) continue;
                    int from = d.Parts.FindIndex(p => p.Id == c.FromPart), to = d.Parts.FindIndex(p => p.Id == c.ToPart);
                    if (from >= 0 && to >= 0) level[to] = Mathf.Max(level[to], level[from] + 1);
                }
            int columns = 1;
            foreach (int l in level) columns = Mathf.Max(columns, l + 1);
            for (int column = 0; column < columns; column++)
            {
                int here = 0, seen = 0;
                foreach (int l in level) if (l == column) here++;
                for (int i = 0; i < at.Length; i++)
                {
                    if (level[i] != column) continue;
                    float h = Mathf.Min(0.7f, 0.9f / here);
                    at[i] = new Rect((column + 0.14f) / columns, 1f - (seen + 0.5f) / here - h * 0.45f, 0.72f / columns, h * 0.9f);
                    seen++;
                }
            }
        }

        static Rect Fit(Rect room, Rect fraction) => new Rect(room.x + fraction.x * room.width, room.y + fraction.y * room.height,
                                                              fraction.width * room.width, fraction.height * room.height);

        static Rect Body(Rect part)
        {
            float head = part.height * 0.14f;
            return new Rect(part.x + part.width * 0.07f, part.y + part.height * 0.05f, part.width * 0.86f, part.height - head - part.height * 0.08f);
        }

        static Vector3 InPin(Rect r, int i, int n) => new Vector3(r.x, r.yMax - r.height * (i + 1f) / (n + 1f), 0f);
        static Vector3 OutPin(Rect r, int i, int n) => new Vector3(r.xMax, r.yMax - r.height * (i + 1f) / (n + 1f), 0f);

        void Inside(Node node, Rect room)
        {
            var d = node.Definition;
            var at = Layout(node, room.width / room.height);
            float tall = room.height / pixel;

            // Wires first, under the chips: between the parts, and from the chip's own pins when there are few
            if (d.Parts.Count <= 40)
                foreach (var c in d.Connections)
                {
                    if (c.FromPart < 0 && node.In.Length > 8) continue;
                    if (c.ToPart < 0 && node.Out.Length > 8) continue;
                    Vector3 from, to;
                    int wire;
                    if (c.FromPart < 0)
                    {
                        from = InPin(room, c.FromPin, node.In.Length);
                        wire = node.In[c.FromPin];
                    }
                    else
                    {
                        int k = Index(d, c.FromPart);
                        if (k < 0) continue;
                        from = OutPin(Fit(room, at[k]), c.FromPin, node.Parts[k].Out.Length);
                        wire = node.Parts[k].Out[c.FromPin];
                    }
                    if (c.ToPart < 0) to = OutPin(room, c.ToPin, node.Out.Length);
                    else
                    {
                        int k = Index(d, c.ToPart);
                        if (k < 0) continue;
                        to = InPin(Fit(room, at[k]), c.ToPin, node.Parts[k].In.Length);
                    }
                    bool bit = Bit(wire);
                    var colour = Lin(bit ? High : Low);
                    float middle = from.x < to.x ? (from.x + to.x) * 0.5f : from.x + room.width * 0.015f;
                    float thick = Mathf.Min(pixel * (bit ? 2.2f : 1.3f), room.height * 0.008f);
                    shapes.ThickLine(from, new Vector3(middle, from.y), thick, colour);
                    shapes.ThickLine(new Vector3(middle, from.y), new Vector3(middle, to.y), thick, colour);
                    shapes.ThickLine(new Vector3(middle, to.y), to, thick, colour);
                }

            for (int i = 0; i < d.Parts.Count; i++)
            {
                var part = node.Parts[i];
                var r = Fit(room, at[i]);
                if (!view.Overlaps(r) || r.height / pixel < 3f) continue;
                if (part.Parts == null)
                {
                    Nand(part, r);
                    continue;
                }
                bool any = false;
                foreach (int o in part.Out) any |= Bit(o);
                shapes.FillRect(r, Lin(Color.Lerp(new Color32(38, 45, 66, 255), High, any && r.height / pixel < 40f ? 0.35f : 0f)));
                Outline(r, Lin(PartEdge), Mathf.Min(pixel * 1.5f, r.height * 0.012f));
                float head = r.height * 0.14f;
                if (head / pixel >= 7f)
                {
                    string name = part.Chip;
                    if (d.Name == "ADDER 16") name = BitNames[i];
                    Label(new Vector2(r.center.x, r.yMax - head * 0.55f), name, head * 0.72f, Color.white, TextAnchor.MiddleCenter, r.width);
                }
                Pins(part, r);
                if (r.height / pixel > 70f && r.width / pixel > 60f) Inside(part, Body(r));
            }
            if (tall > 0.42f * Screen.height) Ports(node, room);
        }

        static int Index(ChipDefinition d, int id)
        {
            // Parts are numbered from 1 in the order they were added
            return id >= 1 && id <= d.Parts.Count ? id - 1 : -1;
        }

        static readonly string[] BitNames =
            { "bit 0", "bit 1", "bit 2", "bit 3", "bit 4", "bit 5", "bit 6", "bit 7", "bit 8", "bit 9", "bit 10", "bit 11", "bit 12", "bit 13", "bit 14", "bit 15" };

        void Pins(Node part, Rect r)
        {
            Side(part.In, r, true);
            Side(part.Out, r, false);
        }

        void Side(int[] nets, Rect r, bool inputs)
        {
            int n = nets.Length;
            float room = r.height / (n + 1f);
            if (room / pixel < 1.2f) return;
            float size = Mathf.Min(room * 0.7f, Mathf.Min(r.height * 0.07f, pixel * 12f));
            for (int i = 0; i < n; i++)
            {
                var p = inputs ? InPin(r, i, n) : OutPin(r, i, n);
                shapes.FillRect(new Rect(p.x - size / 2f, p.y - size / 2f, size, size), Lin(Bit(nets[i]) ? High : Low));
            }
        }

        /// <summary> The names and values of an opened chip's pins, when there is room to read them </summary>
        void Ports(Node node, Rect room)
        {
            var d = node.Definition;
            for (int side = 0; side < 2; side++)
            {
                var nets = side == 0 ? node.In : node.Out;
                int n = nets.Length;
                float gap = room.height / (n + 1f);
                if (n > 4 || gap / pixel < 14f) continue;
                for (int i = 0; i < n; i++)
                {
                    var p = side == 0 ? InPin(room, i, n) : OutPin(room, i, n);
                    bool bit = Bit(nets[i]);
                    float size = Mathf.Min(gap * 0.3f, room.height * 0.045f);
                    shapes.Disc(p, size * 0.45f, Lin(bit ? High : Low), 12);
                    Label(new Vector2(p.x, p.y + size), Port(side == 0 ? d.Inputs[i] : d.Outputs[i], bit), size, bit ? High : LabSkin.MutedText,
                          TextAnchor.MiddleCenter, room.width);
                }
            }
        }

        readonly Dictionary<(string, bool), string> ports = new Dictionary<(string, bool), string>();

        string Port(string name, bool bit) => ports.TryGetValue((name, bit), out var s) ? s : ports[(name, bit)] = name + (bit ? " = 1" : " = 0");

        /// <summary> A NAND in its own shape: a flat back, a round front and the bubble that says "not" </summary>
        void Nand(Node gate, Rect r)
        {
            bool a = Bit(gate.In[0]), b = Bit(gate.In[1]), o = Bit(gate.Out[0]);
            var body = Lin(o ? new Color32(132, 100, 52, 255) : new Color32(48, 56, 82, 255));
            float h = Mathf.Min(r.height, r.width * 0.8f), w = h * 1.05f;
            float x = r.center.x - w / 2f, y = r.center.y - h / 2f, radius = h / 2f;
            shapes.FillRect(new Rect(x, y, w - radius, h), body);
            shapes.Disc(new Vector3(x + w - radius, r.center.y), radius, body, 32);
            float bubble = h * 0.1f, thick = h * 0.05f;
            shapes.Disc(new Vector3(x + w + bubble, r.center.y), bubble, Lin(o ? High : Low), 16);
            shapes.ThickLine(InPin(r, 0, 2), new Vector3(x, InPin(r, 0, 2).y), thick, Lin(a ? High : Low));
            shapes.ThickLine(InPin(r, 1, 2), new Vector3(x, InPin(r, 1, 2).y), thick, Lin(b ? High : Low));
            shapes.ThickLine(new Vector3(x + w + 2f * bubble, r.center.y), new Vector3(r.xMax, r.center.y), thick, Lin(o ? High : Low));
            if (h / pixel < 34f) return;
            Label(new Vector2(x + w * 0.45f, r.center.y), "NAND", h * 0.19f, Color.white, TextAnchor.MiddleCenter, w);
            Label(new Vector2(x + h * 0.1f, InPin(r, 0, 2).y), a ? "1" : "0", h * 0.17f, a ? High : LabSkin.MutedText, TextAnchor.MiddleCenter, w);
            Label(new Vector2(x + h * 0.1f, InPin(r, 1, 2).y), b ? "1" : "0", h * 0.17f, b ? High : LabSkin.MutedText, TextAnchor.MiddleCenter, w);
            Label(new Vector2(x + w * 0.88f, r.center.y), o ? "1" : "0", h * 0.2f, o ? High : LabSkin.MutedText, TextAnchor.MiddleCenter, w);
        }

        // ------------------------------------------------------------------ places to look at

        /// <summary>
        ///     The rectangle of a part inside a block, following chip names: the first part of that name at each
        ///     step, where the view would draw it
        /// </summary>
        public Rect Find(int block, Rect rect, params string[] chips)
        {
            var node = net.Root.Parts[block];
            float head = Mathf.Min(rect.height * 0.17f, 0.26f);
            var room = new Rect(rect.x + 0.05f * rect.width, rect.y + 0.04f * rect.height, rect.width * 0.9f, rect.height - head * 1.35f);
            var found = rect;
            foreach (string chip in chips)
            {
                int i = 0;
                while (i < node.Parts.Length - 1 && node.Parts[i].Chip != chip) i++;
                found = Fit(room, Layout(node, room.width / room.height)[i]);
                node = node.Parts[i];
                room = Body(found);
            }
            return found;
        }

        // ------------------------------------------------------------------ text

        public void Label(Vector2 at, string value, float size, Color colour, TextAnchor anchor, float maxWidth, bool fixedWidth = false)
        {
            if (value == null || size / pixel < 6.5f || !view.Overlaps(new Rect(at.x - maxWidth, at.y - size, maxWidth * 2f, size * 2f))) return;
            texts.Add(new Text { At = at, Value = value, Size = size, Colour = colour, Anchor = anchor, MaxWidth = maxWidth });
        }

        readonly GUIContent content = new GUIContent();

        /// <summary> The words of the last <see cref="Draw"/>, from OnGUI, inside the part of the screen left free </summary>
        public void DrawText(float left, float right)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (mono == null) mono = LabSkin.Monospace(14);
            foreach (var t in texts)
            {
                int size = Mathf.Clamp(Mathf.RoundToInt(t.Size / pixel * 1.05f), 8, 28);
                var key = (size, (Color32)t.Colour, t.Anchor);
                if (!styles.TryGetValue(key, out var style))
                {
                    style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = false, clipping = TextClipping.Overflow, alignment = t.Anchor };
                    style.padding = new RectOffset(0, 0, 0, 0);
                    style.margin = new RectOffset(0, 0, 0, 0);
                    style.normal.textColor = t.Colour;
                    if (mono != null) style.font = mono;
                    styles[key] = style;
                }
                content.text = t.Value;
                float width = style.CalcSize(content).x, allowed = t.MaxWidth / pixel;
                var s = cam.WorldToScreenPoint(t.At);
                float y = Screen.height - s.y;
                float x = t.Anchor == TextAnchor.MiddleLeft ? s.x : t.Anchor == TextAnchor.MiddleRight ? s.x - width : s.x - width / 2f;
                if (width > allowed * 1.04f || x < left || x + width > right) continue;
                GUI.Label(new Rect(x, y - size, width + 2f, size * 2f), content, style);
            }
        }
    }
}
