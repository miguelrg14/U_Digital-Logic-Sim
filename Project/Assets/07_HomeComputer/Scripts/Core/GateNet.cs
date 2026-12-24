// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using LogicSim.CustomChips;

namespace LogicSim.HomeComputer
{
    /// <summary> One chip as it sits inside the flattened machine: its pins' nets and the chips it is made of </summary>
    public sealed class Node
    {
        public ChipDefinition Definition;
        public string Chip;
        public int[] In, Out;
        /// <summary> In the order of <see cref="ChipDefinition.Parts"/>; null for a NAND </summary>
        public Node[] Parts;
    }

    /// <summary>
    ///     A chip with no feedback compiled for speed: flattened to NAND, the gates sorted so that each one comes
    ///     after whatever feeds it, and evaluated once each in that order. A net holds 64 bits, so 64 machines run
    ///     for the price of one. The gates of each top-level part lie together, and a part is only evaluated again
    ///     when something it reads has changed
    /// </summary>
    public sealed class GateNet
    {
        sealed class Block
        {
            public int First, Count;
            public int[] Reads;
            public ulong[] Seen;
        }

        public readonly ulong[] Values;
        public readonly int[] Inputs, Outputs;
        public readonly Node Root;
        public readonly int Gates, Depth;
        /// <summary> Gates evaluated so far, to measure what skipping unchanged blocks saves </summary>
        public long Evaluated { get; private set; }

        readonly int[] first, second;
        readonly int firstOutput;
        readonly Block[] blocks;
        bool fresh = true;

        sealed class Flattener
        {
            public ChipLibrary Library;
            public readonly List<int> Parent = new List<int>();
            public readonly List<int> A = new List<int>(), B = new List<int>(), Out = new List<int>(), BlockOf = new List<int>();
            public int Current;
            readonly Dictionary<string, Dictionary<long, Connection>> drivers = new Dictionary<string, Dictionary<long, Connection>>();

            public int Net()
            {
                Parent.Add(Parent.Count);
                return Parent.Count - 1;
            }

            public int Find(int n)
            {
                while (Parent[n] != n) n = Parent[n] = Parent[Parent[n]];
                return n;
            }

            static long Key(int part, int pin) => (long)(part + 2) << 32 | (uint)pin;

            public Node Expand(string chip, int[] inputs, int[] outputs, int depth)
            {
                var node = new Node { Chip = chip, In = inputs, Out = outputs };
                if (ChipLibrary.IsPrimitive(chip))
                {
                    A.Add(inputs[0]);
                    B.Add(inputs[1]);
                    Out.Add(outputs[0]);
                    BlockOf.Add(Current);
                    return node;
                }
                var d = node.Definition = Library.Get(chip);
                if (!drivers.TryGetValue(chip, out var wires))
                {
                    wires = drivers[chip] = new Dictionary<long, Connection>();
                    foreach (var c in d.Connections) wires[Key(c.ToPart, c.ToPin)] = c;
                }
                var made = new Dictionary<int, int[]>();
                foreach (var p in d.Parts)
                {
                    var nets = made[p.Id] = new int[Library.OutputCount(p.Chip)];
                    for (int i = 0; i < nets.Length; i++) nets[i] = Net();
                }
                // Net 0 is ground: what a pin with no wire, or a wire from nowhere, reads
                int Driver(int part, int pin)
                {
                    if (!wires.TryGetValue(Key(part, pin), out var w)) return 0;
                    if (w.FromPart == -1) return inputs[w.FromPin];
                    return made.TryGetValue(w.FromPart, out var o) ? o[w.FromPin] : 0;
                }
                node.Parts = new Node[d.Parts.Count];
                for (int k = 0; k < d.Parts.Count; k++)
                {
                    var p = d.Parts[k];
                    var ins = new int[Library.InputCount(p.Chip)];
                    for (int i = 0; i < ins.Length; i++) ins[i] = Driver(p.Id, i);
                    if (depth == 0) Current = k;
                    node.Parts[k] = Expand(p.Chip, ins, made[p.Id], depth + 1);
                }
                // A chip's output is the same wire as whatever drives it inside
                for (int o = 0; o < outputs.Length; o++) Parent[Find(outputs[o])] = Find(Driver(-1, o));
                return node;
            }
        }

        public GateNet(ChipLibrary library, string chip)
        {
            var f = new Flattener { Library = library };
            f.Net();
            var inputs = new int[library.InputCount(chip)];
            for (int i = 0; i < inputs.Length; i++) inputs[i] = f.Net();
            var outputs = new int[library.OutputCount(chip)];
            for (int i = 0; i < outputs.Length; i++) outputs[i] = f.Net();
            Root = f.Expand(chip, inputs, outputs, 0);
            Gates = f.Out.Count;

            // Level of each gate: one more than the deepest gate feeding it
            var driver = new int[f.Parent.Count];
            for (int n = 0; n < driver.Length; n++) driver[n] = -1;
            var a = new int[Gates];
            var b = new int[Gates];
            for (int g = 0; g < Gates; g++)
            {
                a[g] = f.Find(f.A[g]);
                b[g] = f.Find(f.B[g]);
                driver[f.Find(f.Out[g])] = g;
            }
            var level = new int[Gates];
            var stack = new Stack<int>();
            for (int start = 0; start < Gates; start++)
            {
                if (level[start] > 0) continue;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int g = stack.Peek();
                    int da = driver[a[g]], db = driver[b[g]];
                    if (da >= 0 && level[da] == 0) { Visit(da); continue; }
                    if (db >= 0 && level[db] == 0) { Visit(db); continue; }
                    stack.Pop();
                    level[g] = 1 + Math.Max(da < 0 ? 0 : level[da], db < 0 ? 0 : level[db]);
                    Depth = Math.Max(Depth, level[g]);
                }
                void Visit(int g)
                {
                    if (stack.Count > Gates) throw new InvalidOperationException("The circuit has a loop");
                    stack.Push(g);
                }
            }

            var order = new int[Gates];
            for (int g = 0; g < Gates; g++) order[g] = g;
            Array.Sort(order, (x, y) => f.BlockOf[x] != f.BlockOf[y] ? f.BlockOf[x] - f.BlockOf[y] : level[x] != level[y] ? level[x] - level[y] : x - y);

            // New numbers: ground, the inputs, then each gate's output in the order they are evaluated
            var number = new int[f.Parent.Count];
            for (int i = 0; i < inputs.Length; i++) number[inputs[i]] = 1 + i;
            firstOutput = 1 + inputs.Length;
            for (int i = 0; i < Gates; i++) number[f.Find(f.Out[order[i]])] = firstOutput + i;
            first = new int[Gates];
            second = new int[Gates];
            for (int i = 0; i < Gates; i++)
            {
                first[i] = number[a[order[i]]];
                second[i] = number[b[order[i]]];
                if (first[i] >= firstOutput + i || second[i] >= firstOutput + i) throw new InvalidOperationException("Gates out of order");
            }

            Values = new ulong[firstOutput + Gates];
            Inputs = new int[inputs.Length];
            for (int i = 0; i < inputs.Length; i++) Inputs[i] = 1 + i;
            Outputs = new int[outputs.Length];
            for (int i = 0; i < outputs.Length; i++) Outputs[i] = number[f.Find(outputs[i])];
            Renumber(Root, f, number);

            var list = new List<Block>();
            for (int start = 0; start < Gates;)
            {
                int end = start;
                while (end < Gates && f.BlockOf[order[end]] == f.BlockOf[order[start]]) end++;
                var reads = new SortedSet<int>();
                for (int i = start; i < end; i++)
                    foreach (int n in new[] { first[i], second[i] })
                        if (n != 0 && (n < firstOutput + start || n >= firstOutput + end))
                            reads.Add(n);
                var block = new Block { First = start, Count = end - start, Reads = new int[reads.Count], Seen = new ulong[reads.Count] };
                reads.CopyTo(block.Reads);
                list.Add(block);
                start = end;
            }
            blocks = list.ToArray();
        }

        /// <summary> Nodes share arrays with their parents' wiring, so each is renumbered into a new one </summary>
        static void Renumber(Node node, Flattener f, int[] number)
        {
            var ins = new int[node.In.Length];
            for (int i = 0; i < ins.Length; i++) ins[i] = number[f.Find(node.In[i])];
            var outs = new int[node.Out.Length];
            for (int i = 0; i < outs.Length; i++) outs[i] = number[f.Find(node.Out[i])];
            node.In = ins;
            node.Out = outs;
            if (node.Parts == null) return;
            foreach (var part in node.Parts) Renumber(part, f, number);
        }

        /// <summary>
        ///     Lets the logic settle: every block whose inputs changed is evaluated again, in order. Blocks left out of
        ///     <paramref name="wanted"/> (a bit each) keep their old outputs, for the caller to ignore
        /// </summary>
        public unsafe void Evaluate(int wanted = -1)
        {
            fixed (ulong* v = Values)
            fixed (int* a = first, b = second)
            {
                for (int k = 0; k < blocks.Length; k++)
                {
                    if ((wanted >> k & 1) == 0 && !fresh) continue;
                    var block = blocks[k];
                    bool changed = fresh;
                    var reads = block.Reads;
                    var seen = block.Seen;
                    for (int i = 0; i < reads.Length; i++)
                    {
                        ulong now = v[reads[i]];
                        if (seen[i] == now) continue;
                        seen[i] = now;
                        changed = true;
                    }
                    if (!changed) continue;
                    // Four gates a turn: within a level none feeds another, and across levels the order is kept
                    ulong* o = v + firstOutput + block.First;
                    int* x = a + block.First, y = b + block.First;
                    for (ulong* end = o + (block.Count & ~3); o < end; o += 4, x += 4, y += 4)
                    {
                        o[0] = ~(v[x[0]] & v[y[0]]);
                        o[1] = ~(v[x[1]] & v[y[1]]);
                        o[2] = ~(v[x[2]] & v[y[2]]);
                        o[3] = ~(v[x[3]] & v[y[3]]);
                    }
                    for (int i = 0, rest = block.Count & 3; i < rest; i++) o[i] = ~(v[x[i]] & v[y[i]]);
                    Evaluated += block.Count;
                }
            }
            fresh = false;
        }

        /// <summary> Evaluate everything next time, whether or not it seems to have changed </summary>
        public void Invalidate() => fresh = true;

        /// <summary> A bus read from one of the 64 lanes, least significant bit first </summary>
        public int Read(int[] nets, int from, int count, int lane = 0)
        {
            int value = 0;
            for (int i = 0; i < count; i++) value |= (int)(Values[nets[from + i]] >> lane & 1) << i;
            return value;
        }

        public bool Bit(int net) => (Values[net] & 1) != 0;
    }
}
