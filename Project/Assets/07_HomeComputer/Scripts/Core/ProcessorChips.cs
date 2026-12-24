// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.Arithmetic;
using LogicSim.CustomChips;
using UnityEngine;

namespace LogicSim.HomeComputer
{
    /// <summary>
    ///     The processor's logic as chips of the library of 02, down to NAND. It holds no memory of its own: the
    ///     flip-flops are outside, so the chip takes what they hold and gives what they must hold after the next
    ///     clock edge. Buses go least significant bit first
    /// </summary>
    public static class ProcessorChips
    {
        public const string Processor = "PROCESSOR";

        /// <summary> Where each register sits among the state bits </summary>
        public const int StateR = 0, StatePC = 128, StateIR = 144, StateMAR = 160, StateZ = 176, StateN = 177,
                         StateC = 178, StateV = 179, StateExecute = 180, StateMemory = 181, StateHalted = 182, StateBits = 183;

        /// <summary> Inputs: the state, then the 16 bits coming from memory </summary>
        public const int InData = StateBits, Inputs = StateBits + 16;
        /// <summary> Outputs: the next state, the address bus, the data to store and the write line </summary>
        public const int OutAddress = StateBits, OutData = StateBits + 16, OutWrite = StateBits + 32, Outputs = StateBits + 33;

        /// <summary> The top-level blocks, in the order they are wired (each only reads the ones before it) </summary>
        public const int Decode = 0, RegisterRead = 1, Operand = 2, Alu = 3, Hold = 4, Multiplier = 5, Result = 6, Branch = 7,
                         RegisterWrite = 8, Sequencer = 9, Blocks = 10;

        static string[] Bus(string name, int n) => ArithmeticChips.Bus(name, n);
        static string[] Names(params string[] names) => names;
        static string[] Concat(params string[][] parts) => ArithmeticChips.Concat(parts);

        static readonly Color32 Blue = new Color32(70, 110, 170, 255);

        const int Unwired = -2;

        /// <summary> A chip being written: signals in, parts plugged together, signals out </summary>
        sealed class Chip
        {
            readonly Builder builder;
            readonly Wiring w;
            readonly ChipLibrary lib;
            int inputs, outputs;

            public Chip(ChipLibrary lib, string name, string[] inputNames, string[] outputNames)
            {
                this.lib = lib;
                builder = new Builder(name, Blue, inputNames, outputNames);
                w = new Wiring(builder);
            }

            public Sig In() => Sig.In(inputs++);
            public Sig[] In(int n)
            {
                var s = new Sig[n];
                for (int i = 0; i < n; i++) s[i] = In();
                return s;
            }

            public void Out(params Sig[] signals)
            {
                foreach (var s in signals)
                {
                    if (s.Part != Unwired) w.Out(s, outputs);
                    outputs++;
                }
            }

            public Sig Part(string chip, params Sig[] pins)
            {
                var part = w.Part(chip);
                for (int i = 0; i < pins.Length; i++)
                    if (pins[i].Part != Unwired) w.Into(pins[i], part, i);
                return part;
            }

            public Sig[] Parts(string chip, params Sig[][] pins)
            {
                var all = new List<Sig>();
                foreach (var p in pins) all.AddRange(p);
                var part = Part(chip, all.ToArray());
                var result = new Sig[lib.OutputCount(chip)];
                for (int i = 0; i < result.Length; i++) result[i] = part.Output(i);
                return result;
            }

            public Sig Not(Sig a) => Part("NOT", a);
            public Sig And(Sig a, Sig b) => Part("AND", a, b);
            public Sig Or(params Sig[] s)
            {
                var level = new List<Sig>(s);
                while (level.Count > 1)
                {
                    var next = new List<Sig>();
                    for (int i = 0; i + 1 < level.Count; i += 2) next.Add(Part("OR", level[i], level[i + 1]));
                    if (level.Count % 2 == 1) next.Add(level[level.Count - 1]);
                    level = next;
                }
                return level[0];
            }
            public Sig Xor(Sig a, Sig b) => Part("XOR", a, b);
            public Sig Mux(Sig no, Sig yes, Sig sel) => Part(ArithmeticChips.Mux, no, yes, sel);
            public Sig[] Mux16(Sig[] no, Sig[] yes, Sig sel) => Parts("MUX 16", no, yes, new[] { sel });
            /// <summary> A wire nothing drives reads 0 </summary>
            public Sig Zero => new Sig(Unwired, 0);
            public Sig One => Not(Zero);

            public void Done() => lib.Define(builder.D);
        }

        static Sig[] Slice(Sig[] bus, int from, int n)
        {
            var s = new Sig[n];
            System.Array.Copy(bus, from, s, 0, n);
            return s;
        }

        static Sig[] One(Sig s) => new[] { s };

        public static ChipLibrary Build()
        {
            var lib = ArithmeticChips.Build();
            Helpers(lib);
            AluBlocks(lib);
            MultiplierBlock(lib);
            ControlBlocks(lib);
            Top(lib);
            return lib;
        }

        static void Helpers(ChipLibrary lib)
        {
            var c = new Chip(lib, "MUX 16", Concat(Bus("a", 16), Bus("b", 16), Names("sel")), Bus("out", 16));
            Sig[] a = c.In(16), b = c.In(16);
            var sel = c.In();
            for (int i = 0; i < 16; i++) c.Out(c.Mux(a[i], b[i], sel));
            c.Done();

            // One word of eight, chosen by three bits: seven two-way choices a bit
            c = new Chip(lib, "SELECT 8", Concat(Bus("w", 128), Bus("n", 3)), Bus("out", 16));
            var words = c.In(128);
            var n = c.In(3);
            var level = new List<Sig[]>();
            for (int r = 0; r < 8; r++) level.Add(Slice(words, r * 16, 16));
            for (int bit = 0; bit < 3; bit++)
            {
                var next = new List<Sig[]>();
                for (int i = 0; i < level.Count; i += 2) next.Add(c.Mux16(level[i], level[i + 1], n[bit]));
                level = next;
            }
            c.Out(level[0]);
            c.Done();

            // A one-of-eight decoder
            c = new Chip(lib, "ONE OF 8", Bus("n", 3), Bus("is", 8));
            var bits = c.In(3);
            var not = new[] { c.Not(bits[0]), c.Not(bits[1]), c.Not(bits[2]) };
            for (int k = 0; k < 8; k++)
                c.Out(c.And(c.And((k & 1) != 0 ? bits[0] : not[0], (k & 2) != 0 ? bits[1] : not[1]), (k & 4) != 0 ? bits[2] : not[2]));
            c.Done();

            // Sixteen full adders, the carry passed from each to the next
            c = new Chip(lib, "ADDER 16", Concat(Bus("a", 16), Bus("b", 16), Names("carry in")), Concat(Bus("s", 16), Names("carry", "carry 15")));
            a = c.In(16);
            b = c.In(16);
            var carry = c.In();
            var sums = new Sig[16];
            var before = carry;
            for (int i = 0; i < 16; i++)
            {
                var full = c.Part("FULL ADDER", a[i], b[i], carry);
                sums[i] = full;
                before = carry;
                carry = full.Output(1);
            }
            c.Out(sums);
            c.Out(carry, before);
            c.Done();

            c = new Chip(lib, "INC 16", Bus("in", 16), Bus("out", 16));
            a = c.In(16);
            carry = c.One;
            for (int i = 0; i < 16; i++)
            {
                var half = c.Part("HALF ADDER", a[i], carry);
                c.Out(half);
                carry = half.Output(1);
            }
            c.Done();
        }

        static void AluBlocks(ChipLibrary lib)
        {
            var c = new Chip(lib, "LOGIC 16", Concat(Bus("a", 16), Bus("b", 16)), Concat(Bus("and", 16), Bus("or", 16), Bus("xor", 16)));
            Sig[] a = c.In(16), b = c.In(16);
            foreach (string gate in new[] { "AND", "OR", "XOR" })
                for (int i = 0; i < 16; i++) c.Out(c.Part(gate, a[i], b[i]));
            c.Done();

            // Shifts left; a right shift is a left shift of the word read backwards, read backwards again
            c = new Chip(lib, "SHIFTER", Concat(Bus("a", 16), Bus("n", 4), Names("right")), Bus("out", 16));
            a = c.In(16);
            var n = c.In(4);
            var right = c.In();
            var x = new Sig[16];
            for (int i = 0; i < 16; i++) x[i] = c.Mux(a[i], a[15 - i], right);
            for (int s = 0; s < 4; s++)
            {
                var next = new Sig[16];
                int step = 1 << s;
                for (int i = 0; i < 16; i++) next[i] = c.Mux(x[i], i >= step ? x[i - step] : c.Zero, n[s]);
                x = next;
            }
            for (int i = 0; i < 16; i++) c.Out(c.Mux(x[i], x[15 - i], right));
            c.Done();

            // Sixteen XORs: the second operand as it is, or with every bit flipped to take it away
            c = new Chip(lib, "INVERT 16", Concat(Bus("b", 16), Names("flip")), Bus("out", 16));
            var word = c.In(16);
            var flip = c.In();
            for (int i = 0; i < 16; i++) c.Out(c.Xor(word[i], flip));
            c.Done();

            // The result the function asks for: each candidate ANDed with its line, then ORed together
            c = new Chip(lib, "PICK 16", Concat(Bus("sum", 16), Bus("and", 16), Bus("or", 16), Bus("xor", 16), Bus("shift", 16),
                Names("adding", "both", "either", "differ", "shifting")), Bus("out", 16));
            var candidates = c.In(80);
            var line = c.In(5);
            for (int i = 0; i < 16; i++)
                c.Out(c.Or(c.And(candidates[i], line[0]), c.And(candidates[16 + i], line[1]), c.And(candidates[32 + i], line[2]),
                    c.And(candidates[48 + i], line[3]), c.And(candidates[64 + i], line[4])));
            c.Done();

            c = new Chip(lib, "ALU", Concat(Bus("a", 16), Bus("b", 16), Bus("fn", 3)), Concat(Bus("out", 16), Names("carry", "overflow")));
            a = c.In(16);
            b = c.In(16);
            var fn = c.In(3);
            var is_ = c.Parts("ONE OF 8", fn);
            var take = is_[Isa.FnTake];
            var flipped = c.Parts("INVERT 16", b, One(take));
            var sum = c.Parts("ADDER 16", a, flipped, One(take));
            var logic = c.Parts("LOGIC 16", a, b);
            var shifted = c.Parts("SHIFTER", a, Slice(b, 0, 4), One(is_[Isa.FnDown]));
            var adding = c.Or(is_[Isa.FnSum], take);
            var shifting = c.Or(is_[Isa.FnUp], is_[Isa.FnDown]);
            c.Out(c.Parts("PICK 16", Slice(sum, 0, 16), logic, shifted,
                new[] { adding, is_[Isa.FnBoth], is_[Isa.FnEither], is_[Isa.FnDiffer], shifting }));
            // Taking away, the carry out is the opposite of the borrow
            c.Out(c.And(adding, c.Xor(sum[16], take)));
            c.Out(c.And(adding, c.Xor(sum[16], sum[17])));
            c.Done();
        }

        /// <summary>
        ///     The fixed-point multiply: bits 8 to 23 of the signed product. An array of partial products is added
        ///     column by column, then each negative operand takes the other one, eight places up, back off
        /// </summary>
        static void MultiplierBlock(ChipLibrary lib)
        {
            var c = new Chip(lib, "HOLD", Concat(Bus("a", 16), Bus("b", 16), Names("on")), Concat(Bus("x", 16), Bus("y", 16)));
            Sig[] a = c.In(16), b = c.In(16);
            var on = c.In();
            foreach (var bus in new[] { a, b })
                foreach (var s in bus) c.Out(c.And(s, on));
            c.Done();

            c = new Chip(lib, "MULTIPLIER", Concat(Bus("x", 16), Bus("y", 16)), Bus("p", 16));
            a = c.In(16);
            b = c.In(16);
            var column = new List<Sig>[25];
            for (int k = 0; k < column.Length; k++) column[k] = new List<Sig>();
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 16 && i + j < 24; j++)
                    column[i + j].Add(c.And(a[i], b[j]));
            var product = new Sig[24];
            for (int k = 0; k < 24; k++)
            {
                var bits = column[k];
                int at = 0;
                while (bits.Count - at > 1)
                {
                    bool full = bits.Count - at > 2;
                    var add = full ? c.Part("FULL ADDER", bits[at], bits[at + 1], bits[at + 2]) : c.Part("HALF ADDER", bits[at], bits[at + 1]);
                    at += full ? 3 : 2;
                    bits.Add(add);
                    column[k + 1].Add(add.Output(1));
                }
                product[k] = at < bits.Count ? bits[at] : c.Zero;
            }
            var high = Slice(product, 8, 16);
            for (int pass = 0; pass < 2; pass++)
            {
                var negative = pass == 0 ? a[15] : b[15];
                var other = pass == 0 ? b : a;
                var subtract = new Sig[16];
                for (int i = 0; i < 16; i++) subtract[i] = c.Not(c.And(i >= 8 ? other[i - 8] : c.Zero, negative));
                var sum = c.Parts("ADDER 16", high, subtract, One(c.One));
                high = Slice(sum, 0, 16);
            }
            c.Out(high);
            c.Done();
        }

        static void ControlBlocks(ChipLibrary lib)
        {
            // Outputs: the three phases, what the instruction is, and how the data path must be set for it
            var c = new Chip(lib, "DECODE", Concat(Bus("ir", 16), Names("execute", "memory", "halted")),
                Names("fetching", "executing", "accessing", "fn0", "fn1", "fn2", "use number", "d as b", "write", "link",
                      "flags", "scaling", "let", "high", "load", "store", "go", "visit", "back", "stop"));
            var ir = c.In(16);
            Sig execute = c.In(), memory = c.In(), halted = c.In();
            var running = c.Not(halted);
            var fetching = c.And(c.And(c.Not(execute), c.Not(memory)), running);
            var executing = c.And(execute, running);
            var accessing = c.And(memory, running);
            var group = c.Parts("ONE OF 8", Slice(ir, 12, 3));
            var lower = c.Not(ir[15]);
            var op = new Sig[13];
            for (int i = 0; i < 13; i++) op[i] = c.And(group[i & 7], i < 8 ? lower : ir[15]);
            var math = op[Isa.Math];
            var weigh = c.Or(op[Isa.Weigh], op[Isa.WeighNumber]);
            var access = c.Or(op[Isa.Fetch], op[Isa.Keep]);
            // The ALU's function: the instruction's own for MATH, take for WEIGH, up or down for SLIDE, else sum
            var fn0 = c.Or(c.And(ir[0], math), weigh, c.And(op[Isa.Slide], c.Not(ir[4])));
            var fn1 = c.Or(c.And(ir[1], math), c.And(op[Isa.Slide], ir[4]));
            var fn2 = c.Or(c.And(ir[2], math), op[Isa.Slide]);
            var scaling = c.And(math, c.And(c.And(ir[0], ir[1]), ir[2]));
            var useNumber = c.Or(op[Isa.SumNumber], op[Isa.WeighNumber], access, op[Isa.Slide]);
            var writes = c.Or(math, op[Isa.SumNumber], op[Isa.Let], op[Isa.High], op[Isa.Slide], op[Isa.Visit]);
            var write = c.Or(c.And(executing, writes), c.And(accessing, op[Isa.Fetch]));
            var flags = c.And(executing, c.Or(math, op[Isa.SumNumber], weigh, op[Isa.Slide]));
            c.Out(fetching, executing, accessing, fn0, fn1, fn2, useNumber, c.Or(op[Isa.Keep], op[Isa.High]), write,
                  op[Isa.Visit], flags, scaling, op[Isa.Let], op[Isa.High], op[Isa.Fetch], op[Isa.Keep], op[Isa.Go],
                  op[Isa.Visit], op[Isa.Back], op[Isa.Stop]);
            c.Done();

            c = new Chip(lib, "REGISTER READ", Concat(Bus("r", 128), Bus("a", 3), Bus("b", 3), Bus("d", 3), Names("d as b")),
                Concat(Bus("A", 16), Bus("B", 16)));
            var regs = c.In(128);
            Sig[] na = c.In(3), nb = c.In(3), nd = c.In(3);
            var dAsB = c.In();
            var second = new Sig[3];
            for (int i = 0; i < 3; i++) second[i] = c.Mux(nb[i], nd[i], dAsB);
            c.Out(c.Parts("SELECT 8", regs, na));
            c.Out(c.Parts("SELECT 8", regs, second));
            c.Done();

            // The second operand of the ALU: register B, or the six-bit number in the instruction, sign extended
            c = new Chip(lib, "OPERAND", Concat(Bus("B", 16), Bus("n", 6), Names("use number")), Bus("y", 16));
            var b = c.In(16);
            var number = c.In(6);
            var use = c.In();
            var extended = new Sig[16];
            for (int i = 0; i < 16; i++) extended[i] = number[Mathf.Min(i, 5)];
            c.Out(c.Mux16(b, extended, use));
            c.Done();

            // What goes to the registers, and whether it is zero or negative
            c = new Chip(lib, "RESULT", Concat(Bus("alu", 16), Bus("p", 16), Bus("ir", 8), Bus("B", 16), Bus("pc", 16), Bus("mem", 16),
                    Names("scaling", "let", "high", "link", "accessing")), Concat(Bus("value", 16), Names("zero", "negative")));
            Sig[] alu = c.In(16), p = c.In(16), low = c.In(8), old = c.In(16), pc = c.In(16), mem = c.In(16);
            Sig scale = c.In(), let = c.In(), high = c.In(), link = c.In(), loading = c.In();
            var computed = c.Mux16(alu, p, scale);
            var bytes = new Sig[16];
            for (int i = 0; i < 16; i++) bytes[i] = i < 8 ? c.Mux(low[i], old[i], high) : c.And(low[i - 8], high);
            var value = c.Mux16(computed, bytes, c.Or(let, high));
            value = c.Mux16(value, pc, link);
            value = c.Mux16(value, mem, loading);
            c.Out(value);
            c.Out(c.Not(c.Or(computed)), computed[15]);
            c.Done();

            // The next program counter, and the flags
            c = new Chip(lib, "BRANCH", Concat(Bus("pc", 16), Bus("ir", 12), Names("Z", "N", "C", "V", "zero", "negative", "carry", "overflow"),
                    Names("fetching", "executing", "flags", "go", "visit", "back"), Bus("A", 16)),
                Concat(Bus("next pc", 16), Names("Z", "N", "C", "V")));
            pc = c.In(16);
            ir = c.In(12);
            var flag = c.In(4);
            var fresh = c.In(4);
            Sig fetch = c.In(), exec = c.In(), setFlags = c.In(), go = c.In(), visit = c.In(), back = c.In();
            var a = c.In(16);
            var condition = c.Parts("ONE OF 8", Slice(ir, 9, 3));
            var less = c.Xor(flag[1], flag[3]);
            var holds = c.Or(condition[0], c.And(condition[1], flag[0]), c.And(condition[2], c.Not(flag[0])), c.And(condition[3], less),
                             c.And(condition[4], c.Not(less)), c.And(condition[5], flag[2]), c.And(condition[6], c.Not(flag[2])));
            var taken = c.And(c.And(exec, go), holds);
            var offset = new Sig[16];
            for (int i = 0; i < 16; i++) offset[i] = ir[Mathf.Min(i, 8)];
            var stepped = c.Parts("INC 16", pc);
            var target = Slice(c.Parts("ADDER 16", pc, offset, One(c.Zero)), 0, 16);
            var absolute = new Sig[16];
            for (int i = 0; i < 16; i++) absolute[i] = i < 12 ? ir[i] : c.Zero;
            var next = c.Mux16(pc, stepped, fetch);
            next = c.Mux16(next, target, taken);
            next = c.Mux16(next, absolute, c.And(exec, visit));
            next = c.Mux16(next, a, c.And(exec, back));
            c.Out(next);
            for (int i = 0; i < 4; i++) c.Out(c.Mux(flag[i], fresh[i], setFlags));
            c.Done();

            c = new Chip(lib, "REGISTER WRITE", Concat(Bus("r", 128), Bus("value", 16), Bus("d", 3), Names("link", "write")), Bus("next", 128));
            regs = c.In(128);
            var v = c.In(16);
            var d = c.In(3);
            Sig linking = c.In(), writing = c.In();
            var which = new Sig[3];
            for (int i = 0; i < 3; i++) which[i] = c.Or(d[i], linking); // the link register is R7: all ones
            var chosen = c.Parts("ONE OF 8", which);
            for (int r = 0; r < 8; r++) c.Out(c.Mux16(Slice(regs, r * 16, 16), v, c.And(chosen[r], writing)));
            c.Done();

            // Instruction and address registers, the phase of the next clock cycle and the memory bus
            c = new Chip(lib, "SEQUENCER", Concat(Bus("pc", 16), Bus("ir", 16), Bus("mar", 16), Bus("mem", 16), Bus("alu", 16), Bus("B", 16),
                    Names("fetching", "executing", "accessing", "load", "store", "stop", "halted")),
                Concat(Bus("ir", 16), Bus("mar", 16), Names("execute", "memory", "halted"), Bus("address", 16), Bus("data", 16), Names("write")));
            pc = c.In(16);
            ir = c.In(16);
            var mar = c.In(16);
            mem = c.In(16);
            alu = c.In(16);
            b = c.In(16);
            fetch = c.In();
            exec = c.In();
            accessing = c.In();
            Sig load = c.In(), store = c.In(), stop = c.In(), halt = c.In();
            var reaches = c.And(exec, c.Or(load, store));
            c.Out(c.Mux16(ir, mem, fetch));
            c.Out(c.Mux16(mar, alu, reaches));
            c.Out(fetch, reaches, c.Or(halt, c.And(exec, stop)));
            c.Out(c.Mux16(mar, pc, fetch));
            c.Out(b);
            c.Out(c.And(accessing, store));
            c.Done();
        }

        static void Top(ChipLibrary lib)
        {
            var c = new Chip(lib, Processor, Concat(Bus("state", StateBits), Bus("in", 16)),
                Concat(Bus("next", StateBits), Bus("address", 16), Bus("data", 16), Names("write")));
            var state = c.In(StateBits);
            var mem = c.In(16);
            var regs = Slice(state, StateR, 128);
            var pc = Slice(state, StatePC, 16);
            var ir = Slice(state, StateIR, 16);
            var mar = Slice(state, StateMAR, 16);
            var flags = Slice(state, StateZ, 4);
            var halted = state[StateHalted];

            var k = c.Parts("DECODE", ir, One(state[StateExecute]), One(state[StateMemory]), One(halted));
            Sig fetching = k[0], executing = k[1], accessing = k[2], useNumber = k[6], dAsB = k[7], write = k[8], link = k[9],
                setFlags = k[10], scaling = k[11], let = k[12], high = k[13], load = k[14], store = k[15], go = k[16], visit = k[17],
                back = k[18], stop = k[19];
            var fn = Slice(k, 3, 3);
            var read = c.Parts("REGISTER READ", regs, Slice(ir, 6, 3), Slice(ir, 3, 3), Slice(ir, 9, 3), One(dAsB));
            var a = Slice(read, 0, 16);
            var b = Slice(read, 16, 16);
            var y = c.Parts("OPERAND", b, Slice(ir, 0, 6), One(useNumber));
            var alu = c.Parts("ALU", a, y, fn);
            var held = c.Parts("HOLD", a, y, One(scaling));
            var product = c.Parts("MULTIPLIER", held);
            var result = c.Parts("RESULT", Slice(alu, 0, 16), product, Slice(ir, 0, 8), b, pc, mem,
                                 new[] { scaling, let, high, link, accessing });
            var branch = c.Parts("BRANCH", pc, Slice(ir, 0, 12), flags, new[] { result[16], result[17], alu[16], alu[17] },
                                 new[] { fetching, executing, setFlags, go, visit, back }, a);
            var nextRegs = c.Parts("REGISTER WRITE", regs, Slice(result, 0, 16), Slice(ir, 9, 3), new[] { link, write });
            var seq = c.Parts("SEQUENCER", pc, ir, mar, mem, Slice(alu, 0, 16), b,
                              new[] { fetching, executing, accessing, load, store, stop, halted });
            c.Out(nextRegs);
            c.Out(Slice(branch, 0, 16));
            c.Out(Slice(seq, 0, 32));
            c.Out(Slice(branch, 16, 4));
            c.Out(Slice(seq, 32, 3));
            c.Out(Slice(seq, 35, 33));
            c.Done();
        }
    }
}
