// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogicSim.GatesAndWires
{
    public enum PartKind { Switch, Lamp, Clock, Gate }

    public sealed class Part
    {
        public int Id;
        public PartKind Kind;
        public GateKind Gate;
        public Vector2 Position;
        /// <summary> Switches: whether it is on. Gates: the output value it starts with </summary>
        public bool On;
        public string Label;
        /// <summary> Clocks only: ticks between flips </summary>
        public int HalfPeriod = 8;

        public int InputCount => Kind == PartKind.Lamp ? 1 : Kind == PartKind.Gate ? (Gate == GateKind.Not || Gate == GateKind.Buffer ? 1 : 2) : 0;
        public bool HasOutput => Kind != PartKind.Lamp;

        public const float Width = 1.6f;
        public float Height => Kind == PartKind.Gate ? 1.2f : 1f;
        public Rect Bounds => new Rect(Position.x - Width / 2f, Position.y - Height / 2f, Width, Height);

        public Vector2 InputPin(int i)
        {
            float span = Height * 0.6f;
            float y = InputCount == 1 ? 0f : span / 2f - span * i / (InputCount - 1);
            return Position + new Vector2(-Width / 2f, y);
        }

        public Vector2 OutputPin => Position + new Vector2(Width / 2f, 0f);
        public string Name => Kind == PartKind.Gate ? Gate.ToString().ToUpperInvariant() : Kind.ToString();
    }

    public struct Wire
    {
        public int From, To, Pin;
    }

    /// <summary>
    ///     What the editor works on: parts placed on a board and wires from an output to an input pin. It is
    ///     compiled into a <see cref="Circuit"/> whenever it changes, keeping every output's current value so a
    ///     latch does not forget its bit when a wire is added elsewhere
    /// </summary>
    public sealed class Board
    {
        public readonly List<Part> Parts = new List<Part>();
        public readonly List<Wire> Wires = new List<Wire>();
        public Circuit Circuit { get; private set; } = new Circuit();
        readonly Dictionary<int, int> outputNet = new Dictionary<int, int>();
        readonly Dictionary<int, int> lampNet = new Dictionary<int, int>();
        int nextId = 1;
        long clockTicks;

        public Part Add(PartKind kind, Vector2 position, GateKind gate = GateKind.Nand, string label = null)
        {
            var p = new Part { Id = nextId++, Kind = kind, Gate = gate, Position = position, Label = label };
            Parts.Add(p);
            return p;
        }

        public Part Find(int id) => Parts.Find(p => p.Id == id);

        /// <summary> Wires an output to an input pin, replacing whatever drove that pin </summary>
        public void Connect(Part from, Part to, int pin)
        {
            if (!from.HasOutput || pin < 0 || pin >= to.InputCount) return;
            Wires.RemoveAll(w => w.To == to.Id && w.Pin == pin);
            Wires.Add(new Wire { From = from.Id, To = to.Id, Pin = pin });
        }

        public void Remove(Part p)
        {
            Parts.Remove(p);
            Wires.RemoveAll(w => w.From == p.Id || w.To == p.Id);
        }

        public int OutputNet(Part p) => outputNet.TryGetValue(p.Id, out int n) ? n : -1;

        /// <summary> The value a part shows: an output's net, or what reaches a lamp </summary>
        public bool Value(Part p)
        {
            if (p.Kind == PartKind.Lamp) return lampNet.TryGetValue(p.Id, out int l) && l >= 0 && Circuit[l];
            int n = OutputNet(p);
            return n >= 0 && Circuit[n];
        }

        public bool WireValue(Wire w)
        {
            var from = Find(w.From);
            return from != null && Value(from);
        }

        public void Rebuild()
        {
            var old = Circuit;
            var oldNets = new Dictionary<int, int>(outputNet);
            Circuit = new Circuit();
            outputNet.Clear();
            lampNet.Clear();
            int ground = Circuit.AddNet();

            foreach (var p in Parts)
                if (p.HasOutput)
                {
                    // A gate keeps its last value; a new one starts from On, which presets use to begin in a known state
                    bool keep = oldNets.TryGetValue(p.Id, out int o) && o < old.NetCount ? old[o] : p.On;
                    if (p.Kind == PartKind.Switch) keep = p.On;
                    outputNet[p.Id] = Circuit.AddNet(keep);
                }

            int Driver(Part p, int pin)
            {
                foreach (var w in Wires)
                    if (w.To == p.Id && w.Pin == pin && outputNet.TryGetValue(w.From, out int n))
                        return n;
                return ground;
            }

            foreach (var p in Parts)
            {
                if (p.Kind == PartKind.Gate)
                {
                    var inputs = new int[p.InputCount];
                    for (int i = 0; i < inputs.Length; i++) inputs[i] = Driver(p, i);
                    Circuit.AddGate(p.Gate, outputNet[p.Id], inputs);
                }
                else if (p.Kind == PartKind.Lamp) lampNet[p.Id] = Driver(p, 0);
            }
        }

        public void Toggle(Part p)
        {
            if (p.Kind != PartKind.Switch) return;
            p.On = !p.On;
            Circuit.Set(outputNet[p.Id], p.On);
        }

        /// <summary> One tick: clocks flip on schedule, then the circuit advances </summary>
        public void Tick()
        {
            foreach (var p in Parts)
                if (p.Kind == PartKind.Clock && clockTicks % Math.Max(1, p.HalfPeriod) == 0 && clockTicks > 0)
                    Circuit.Set(outputNet[p.Id], !Circuit[outputNet[p.Id]]);
            clockTicks++;
            Circuit.Tick();
        }

        public static readonly string[] PresetNames = { "XOR from 4 NANDs", "Half adder", "SR latch", "Ring oscillator", "Glitch: A AND NOT A" };

        public static Board Preset(int index)
        {
            var b = new Board();
            switch (index)
            {
                case 0:
                {
                    var a = b.Add(PartKind.Switch, new Vector2(-6f, 1.5f), label: "A");
                    var c = b.Add(PartKind.Switch, new Vector2(-6f, -1.5f), label: "B");
                    var n1 = b.Add(PartKind.Gate, new Vector2(-3f, 0f), GateKind.Nand);
                    var n2 = b.Add(PartKind.Gate, new Vector2(0f, 1.8f), GateKind.Nand);
                    var n3 = b.Add(PartKind.Gate, new Vector2(0f, -1.8f), GateKind.Nand);
                    var n4 = b.Add(PartKind.Gate, new Vector2(3f, 0f), GateKind.Nand);
                    var y = b.Add(PartKind.Lamp, new Vector2(6f, 0f), label: "A XOR B");
                    b.Connect(a, n1, 0);
                    b.Connect(c, n1, 1);
                    b.Connect(a, n2, 0);
                    b.Connect(n1, n2, 1);
                    b.Connect(n1, n3, 0);
                    b.Connect(c, n3, 1);
                    b.Connect(n2, n4, 0);
                    b.Connect(n3, n4, 1);
                    b.Connect(n4, y, 0);
                    break;
                }
                case 1:
                {
                    var a = b.Add(PartKind.Switch, new Vector2(-5f, 1.5f), label: "A");
                    var c = b.Add(PartKind.Switch, new Vector2(-5f, -1.5f), label: "B");
                    var x = b.Add(PartKind.Gate, new Vector2(0f, 1.5f), GateKind.Xor);
                    var and = b.Add(PartKind.Gate, new Vector2(0f, -1.5f), GateKind.And);
                    var s = b.Add(PartKind.Lamp, new Vector2(5f, 1.5f), label: "Sum");
                    var k = b.Add(PartKind.Lamp, new Vector2(5f, -1.5f), label: "Carry");
                    b.Connect(a, x, 0);
                    b.Connect(c, x, 1);
                    b.Connect(a, and, 0);
                    b.Connect(c, and, 1);
                    b.Connect(x, s, 0);
                    b.Connect(and, k, 0);
                    break;
                }
                case 2:
                {
                    // Two cross-coupled NANDs: the inputs are active low, so both switches rest on
                    var set = b.Add(PartKind.Switch, new Vector2(-5f, 1.5f), label: "¬Set");
                    var reset = b.Add(PartKind.Switch, new Vector2(-5f, -1.5f), label: "¬Reset");
                    set.On = reset.On = true;
                    var top = b.Add(PartKind.Gate, new Vector2(0f, 1.5f), GateKind.Nand);
                    // Start remembering 1: with both outputs equal, two perfectly matched gates would oscillate forever
                    top.On = true;
                    var bottom = b.Add(PartKind.Gate, new Vector2(0f, -1.5f), GateKind.Nand);
                    var q = b.Add(PartKind.Lamp, new Vector2(5f, 1.5f), label: "Q");
                    var nq = b.Add(PartKind.Lamp, new Vector2(5f, -1.5f), label: "¬Q");
                    b.Connect(set, top, 0);
                    b.Connect(bottom, top, 1);
                    b.Connect(top, bottom, 0);
                    b.Connect(reset, bottom, 1);
                    b.Connect(top, q, 0);
                    b.Connect(bottom, nq, 0);
                    break;
                }
                case 3:
                {
                    // An odd number of inverters in a loop can never agree with itself
                    Part first = null, previous = null;
                    for (int i = 0; i < 5; i++)
                    {
                        float a = Mathf.PI / 2f - i * Mathf.PI * 2f / 5f;
                        var n = b.Add(PartKind.Gate, new Vector2(Mathf.Cos(a) * 4f, Mathf.Sin(a) * 3f), GateKind.Not);
                        // Alternate values: only one inverter disagrees, so a single edge runs round the ring
                        n.On = i % 2 == 1;
                        if (previous != null) b.Connect(previous, n, 0);
                        first ??= n;
                        previous = n;
                    }
                    b.Connect(previous, first, 0);
                    var lamp = b.Add(PartKind.Lamp, new Vector2(7f, 0f), label: "Out");
                    b.Connect(previous, lamp, 0);
                    break;
                }
                case 4:
                {
                    // In logic A·¬A is always 0, but the inverters make ¬A arrive late: a pulse slips through
                    var a = b.Add(PartKind.Switch, new Vector2(-7f, 0f), label: "A");
                    Part previous = a;
                    for (int i = 0; i < 3; i++)
                    {
                        var n = b.Add(PartKind.Gate, new Vector2(-4f + i * 2.6f, -2f), GateKind.Not);
                        b.Connect(previous, n, 0);
                        previous = n;
                    }
                    var and = b.Add(PartKind.Gate, new Vector2(4f, 0f), GateKind.And);
                    b.Connect(a, and, 0);
                    b.Connect(previous, and, 1);
                    var lamp = b.Add(PartKind.Lamp, new Vector2(7f, 0f), label: "A AND NOT A");
                    b.Connect(and, lamp, 0);
                    break;
                }
            }
            b.Rebuild();
            b.Circuit.Settle(200);
            return b;
        }
    }
}
