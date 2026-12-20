// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using LogicSim.GatesAndWires;
using UnityEngine;

namespace LogicSim.CustomChips
{
    /// <summary> One chip inside another; <see cref="Chip"/> names its definition </summary>
    [Serializable]
    public class PartInstance
    {
        public int Id;
        public string Chip;
        public Vector2 Position;

        /// <summary>
        ///     Ticks a NAND takes to respond, 0 meaning the usual 1. Only NANDs use it. Real gates are never exactly
        ///     alike, and a latch made of two identical ones can oscillate for ever: one slower gate settles it
        /// </summary>
        public int Delay;
    }

    /// <summary>
    ///     A wire inside a chip. Part -1 on the source side is one of the chip's own inputs; on the sink side, one
    ///     of its outputs
    /// </summary>
    [Serializable]
    public class Connection
    {
        public int FromPart, FromPin, ToPart, ToPin;
    }

    [Serializable]
    public class ChipDefinition
    {
        public string Name;
        public Color32 Colour = new Color32(70, 110, 170, 255);
        public List<string> Inputs = new List<string>();
        public List<string> Outputs = new List<string>();
        public List<PartInstance> Parts = new List<PartInstance>();
        public List<Connection> Connections = new List<Connection>();

        public PartInstance Part(int id) => Parts.Find(p => p.Id == id);
        public int NextId => Parts.Count == 0 ? 1 : Parts.Max(p => p.Id) + 1;

        /// <summary> Wires a source to a sink pin, replacing whatever drove that pin before </summary>
        public void Connect(int fromPart, int fromPin, int toPart, int toPin)
        {
            Connections.RemoveAll(c => c.ToPart == toPart && c.ToPin == toPin);
            Connections.Add(new Connection { FromPart = fromPart, FromPin = fromPin, ToPart = toPart, ToPin = toPin });
        }

        public ChipDefinition Clone(string name) => JsonUtility.FromJson<ChipDefinition>(JsonUtility.ToJson(this)).Renamed(name);

        ChipDefinition Renamed(string name)
        {
            Name = name;
            return this;
        }
    }

    [Serializable]
    class LibraryFile
    {
        public int Version = 1;
        public List<ChipDefinition> Chips = new List<ChipDefinition>();
    }

    /// <summary> A chip flattened into gates: the circuit, the nets of its pins, and those of each top-level part </summary>
    public sealed class Compiled
    {
        public Circuit Circuit;
        public int[] Inputs, Outputs;
        public int Nands;
        public readonly Dictionary<int, int[]> PartOutputs = new Dictionary<int, int[]>();

        /// <summary>
        ///     The output nets of every part at every depth, by the path of part ids from the top, such as "3/5/2":
        ///     how a view reads a register deep inside a RAM without touching its pins
        /// </summary>
        public readonly Dictionary<string, int[]> Nested = new Dictionary<string, int[]>();
    }

    /// <summary>
    ///     Chips made of chips, all the way down to NAND, the one primitive. A chip may use any chip defined
    ///     before it but never itself, directly or not. To simulate, a chip is flattened: every instance is
    ///     expanded recursively into NAND gates on one <see cref="Circuit"/>, so a chip costs nothing at run time
    ///     beyond its gates. The library saves to and loads from JSON
    /// </summary>
    public sealed class ChipLibrary
    {
        public const string Nand = "NAND";
        readonly List<ChipDefinition> chips = new List<ChipDefinition>();

        public IReadOnlyList<ChipDefinition> Chips => chips;
        public static bool IsPrimitive(string name) => name == Nand;

        public ChipDefinition Get(string name) => chips.Find(c => c.Name == name);
        public bool Contains(string name) => IsPrimitive(name) || Get(name) != null;

        public int InputCount(string chip) => IsPrimitive(chip) ? 2 : Get(chip)?.Inputs.Count ?? 0;
        public int OutputCount(string chip) => IsPrimitive(chip) ? 1 : Get(chip)?.Outputs.Count ?? 0;
        public string InputName(string chip, int i) => IsPrimitive(chip) ? (i == 0 ? "a" : "b") : Get(chip).Inputs[i];
        public string OutputName(string chip, int i) => IsPrimitive(chip) ? "out" : Get(chip).Outputs[i];

        /// <summary> Whether <paramref name="chip"/> contains <paramref name="other"/> anywhere inside it </summary>
        public bool Uses(string chip, string other)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>();
            stack.Push(chip);
            while (stack.Count > 0)
            {
                var c = Get(stack.Pop());
                if (c == null) continue;
                foreach (var p in c.Parts)
                {
                    if (p.Chip == other) return true;
                    if (seen.Add(p.Chip)) stack.Push(p.Chip);
                }
            }
            return false;
        }

        /// <summary> Why a definition cannot go into the library, or null if it can </summary>
        public string Problem(ChipDefinition d)
        {
            if (string.IsNullOrWhiteSpace(d.Name)) return "A chip needs a name";
            if (IsPrimitive(d.Name)) return "NAND is built in";
            foreach (var p in d.Parts)
            {
                if (p.Chip == d.Name) return $"{d.Name} cannot contain itself";
                if (!Contains(p.Chip)) return $"{d.Name} uses {p.Chip}, which is not in the library";
                if (Uses(p.Chip, d.Name)) return $"{d.Name} cannot contain {p.Chip}, which already contains {d.Name}";
            }
            foreach (var c in d.Connections)
            {
                bool okFrom = c.FromPart == -1 ? c.FromPin >= 0 && c.FromPin < d.Inputs.Count : d.Part(c.FromPart) is { } f && c.FromPin >= 0 && c.FromPin < OutputCount(f.Chip);
                bool okTo = c.ToPart == -1 ? c.ToPin >= 0 && c.ToPin < d.Outputs.Count : d.Part(c.ToPart) is { } t && c.ToPin >= 0 && c.ToPin < InputCount(t.Chip);
                if (!okFrom || !okTo) return $"{d.Name} has a wire to a pin that does not exist";
            }
            return null;
        }

        /// <summary> Adds or replaces a chip </summary>
        public void Define(ChipDefinition d)
        {
            var problem = Problem(d);
            if (problem != null) throw new InvalidOperationException(problem);
            int at = chips.FindIndex(c => c.Name == d.Name);
            if (at >= 0) chips[at] = d;
            else chips.Add(d);
        }

        /// <summary> Removes a chip unless another one uses it; returns why not, or null </summary>
        public string Remove(string name)
        {
            foreach (var c in chips)
                if (c.Name != name && c.Parts.Exists(p => p.Chip == name))
                    return $"{c.Name} uses {name}";
            chips.RemoveAll(c => c.Name == name);
            return null;
        }

        public string ToJson()
        {
            var file = new LibraryFile();
            file.Chips.AddRange(chips);
            return JsonUtility.ToJson(file, true);
        }

        /// <summary> Replaces the library with one read from JSON; chips must come after the ones they use </summary>
        public static ChipLibrary FromJson(string json)
        {
            var file = JsonUtility.FromJson<LibraryFile>(json) ?? throw new FormatException("Not a chip library");
            var library = new ChipLibrary();
            foreach (var c in file.Chips) library.Define(c);
            return library;
        }

        public int NandCount(string chip)
        {
            if (IsPrimitive(chip)) return 1;
            int n = 0;
            foreach (var p in Get(chip).Parts) n += NandCount(p.Chip);
            return n;
        }

        public Compiled Compile(string chip)
        {
            var result = new Compiled { Circuit = new Circuit() };
            var c = result.Circuit;
            int ground = c.AddNet();
            int inputs = InputCount(chip);
            result.Inputs = new int[inputs];
            for (int i = 0; i < inputs; i++) result.Inputs[i] = c.AddNet();
            var wanted = new int[OutputCount(chip)];
            for (int i = 0; i < wanted.Length; i++) wanted[i] = c.AddNet();
            Expand(chip, 0, result.Inputs, wanted, c, ground, result.PartOutputs, "", result.Nested);
            result.Outputs = wanted;
            result.Nands = NandCount(chip);
            c.Settle(1000);
            return result;
        }

        /// <summary>
        ///     Builds <paramref name="chip"/> on the circuit with the given input nets, driving the given output
        ///     nets. Each part's outputs get their nets before any part is built, so parts can be wired in any order
        ///     and in loops. A part that drives one of the chip's outputs drives that net itself, so crossing a chip
        ///     boundary costs no delay; only an output wired straight to an input (or to nothing) needs a buffer
        /// </summary>
        void Expand(string chip, int delay, int[] inputNets, int[] outputNets, Circuit c, int ground, Dictionary<int, int[]> record,
            string path, Dictionary<string, int[]> nested)
        {
            if (IsPrimitive(chip))
            {
                c.AddGate(GateKind.Nand, outputNets[0], new[] { inputNets[0], inputNets[1] }, Math.Max(1, delay));
                return;
            }
            var d = Get(chip);
            Connection OutputDriver(int pin) => d.Connections.Find(w => w.ToPart == -1 && w.ToPin == pin);

            var outputs = new Dictionary<int, int[]>();
            foreach (var p in d.Parts) outputs[p.Id] = new int[OutputCount(p.Chip)];
            var claimed = new bool[outputNets.Length];
            foreach (var p in d.Parts)
                for (int pin = 0; pin < outputs[p.Id].Length; pin++)
                {
                    int net = -1;
                    for (int o = 0; o < outputNets.Length && net < 0; o++)
                    {
                        var w = OutputDriver(o);
                        if (!claimed[o] && w != null && w.FromPart == p.Id && w.FromPin == pin)
                        {
                            claimed[o] = true;
                            net = outputNets[o];
                        }
                    }
                    outputs[p.Id][pin] = net >= 0 ? net : c.AddNet();
                }

            int Source(int part, int pin) => part == -1 ? inputNets[pin] : outputs.TryGetValue(part, out var o) ? o[pin] : ground;
            int Driver(int part, int pin)
            {
                foreach (var w in d.Connections)
                    if (w.ToPart == part && w.ToPin == pin)
                        return Source(w.FromPart, w.FromPin);
                return ground;
            }

            foreach (var p in d.Parts)
            {
                var ins = new int[InputCount(p.Chip)];
                for (int i = 0; i < ins.Length; i++) ins[i] = Driver(p.Id, i);
                Expand(p.Chip, p.Delay, ins, outputs[p.Id], c, ground, null, path + p.Id + "/", nested);
                nested[path + p.Id] = outputs[p.Id];
            }
            for (int o = 0; o < outputNets.Length; o++)
                if (!claimed[o])
                    c.AddGate(GateKind.Buffer, outputNets[o], new[] { Driver(-1, o) });

            if (record != null)
                foreach (var kv in outputs)
                    record[kv.Key] = kv.Value;
        }
    }
}
