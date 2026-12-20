// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.CustomChips;
using UnityEngine;

namespace LogicSim.Arithmetic
{
    /// <summary> A signal inside a chip being built: a part's output pin, or one of the chip's inputs (part -1) </summary>
    public readonly struct Sig
    {
        public readonly int Part, Pin;
        public Sig(int part, int pin)
        {
            Part = part;
            Pin = pin;
        }
        public static Sig In(int i) => new Sig(-1, i);
    }

    /// <summary>
    ///     The arithmetic chips, added on top of the starter library of 02 and built the same way, from chips
    ///     already in the library. Two 8-bit adders: a ripple-carry one, two ADD4 in a row, and a parallel-prefix
    ///     (Kogge–Stone) one that works out every carry in three levels instead of passing it bit by bit. Each
    ///     goes into a Hack-style ALU (Nand2Tetris): six control bits choose among x+y, x−y, x&amp;y, x|y, −x, x+1...
    /// </summary>
    public static class ArithmeticChips
    {
        public const string Mux = "MUX", Prefix = "PREFIX", Ripple = "ADD8", Lookahead = "ADD8 LOOKAHEAD", AluRipple = "ALU8", AluLookahead = "ALU8 LOOKAHEAD";
        public const int Bits = 8;

        /// <summary> The ALUs' inputs, in order: x0–x7, y0–y7, then these six control bits </summary>
        public static readonly string[] Controls = { "zx", "nx", "zy", "ny", "f", "no" };

        /// <summary> The ALUs' outputs, in order: out0–out7, then zero and negative </summary>
        public const int Zero = Bits, Negative = Bits + 1;

        sealed class Wiring
        {
            readonly Builder b;
            int column;
            public Wiring(Builder builder) => b = builder;

            public Sig Part(string chip, params Sig[] inputs)
            {
                int id = b.Part(chip, column % 12 * 2.6f - 14f, column / 12 * -1.6f + 8f);
                column++;
                for (int i = 0; i < inputs.Length; i++) b.W(inputs[i].Part, inputs[i].Pin, id, i);
                return new Sig(id, 0);
            }

            public void Out(Sig s, int output) => b.W(s.Part, s.Pin, -1, output);
        }

        static string[] Bus(string name, int n)
        {
            var names = new string[n];
            for (int i = 0; i < n; i++) names[i] = name + i;
            return names;
        }

        static string[] Concat(params string[][] parts)
        {
            var all = new List<string>();
            foreach (var p in parts) all.AddRange(p);
            return all.ToArray();
        }

        public static ChipLibrary Build()
        {
            var lib = StandardChips.Build();
            AddTo(lib);
            return lib;
        }

        public static void AddTo(ChipLibrary lib)
        {
            const string Nand = ChipLibrary.Nand;

            // MUX: sel ? b : a, four NANDs
            var mux = new Builder(Mux, new Color32(90, 150, 160, 255), new[] { "a", "b", "sel" }, new[] { "out" });
            var m = new Wiring(mux);
            var notSel = m.Part(Nand, Sig.In(2), Sig.In(2));
            var keepA = m.Part(Nand, Sig.In(0), notSel);
            var keepB = m.Part(Nand, Sig.In(1), Sig.In(2));
            m.Out(m.Part(Nand, keepA, keepB), 0);
            lib.Define(mux.D);

            // PREFIX: combines (generate, propagate) of a high span with the span just below it.
            // g = gh + ph·gl as NAND(NOT gh, NAND(ph, gl)); p = ph·pl
            var prefix = new Builder(Prefix, new Color32(120, 160, 90, 255), new[] { "g hi", "p hi", "g lo", "p lo" }, new[] { "g", "p" });
            var w = new Wiring(prefix);
            var notG = w.Part(Nand, Sig.In(0), Sig.In(0));
            var through = w.Part(Nand, Sig.In(1), Sig.In(2));
            w.Out(w.Part(Nand, notG, through), 0);
            w.Out(w.Part("AND", Sig.In(1), Sig.In(3)), 1);
            lib.Define(prefix.D);

            var adderInputs = Concat(Bus("a", Bits), Bus("b", Bits), new[] { "carry in" });
            var adderOutputs = Concat(Bus("s", Bits), new[] { "carry" });

            // Ripple: two ADD4, the first one's carry into the second
            var ripple = new Builder(Ripple, new Color32(200, 90, 80, 255), adderInputs, adderOutputs);
            var r = new Wiring(ripple);
            var low = new List<Sig>();
            for (int i = 0; i < 4; i++) low.Add(Sig.In(i));
            for (int i = 0; i < 4; i++) low.Add(Sig.In(Bits + i));
            low.Add(Sig.In(2 * Bits));
            var lo = r.Part("ADD4", low.ToArray());
            var high = new List<Sig>();
            for (int i = 4; i < 8; i++) high.Add(Sig.In(i));
            for (int i = 4; i < 8; i++) high.Add(Sig.In(Bits + i));
            high.Add(new Sig(lo.Part, 4));
            var hi = r.Part("ADD4", high.ToArray());
            for (int i = 0; i < 4; i++)
            {
                r.Out(new Sig(lo.Part, i), i);
                r.Out(new Sig(hi.Part, i), 4 + i);
            }
            r.Out(new Sig(hi.Part, 4), Bits);
            lib.Define(ripple.D);

            // Kogge–Stone: each bit generates (a·b) or propagates (a⊕b) a carry. Bit 0 first absorbs the carry in;
            // then levels at distance 1, 2 and 4 merge each bit's span with the one below, until every bit's
            // generate says whether a carry leaves it. Sum i = propagate i ⊕ carry into i
            var look = new Builder(Lookahead, new Color32(220, 140, 70, 255), adderInputs, adderOutputs);
            var k = new Wiring(look);
            var g = new Sig[Bits];
            var p = new Sig[Bits];
            var propagate = new Sig[Bits];
            for (int i = 0; i < Bits; i++)
            {
                g[i] = k.Part("AND", Sig.In(i), Sig.In(Bits + i));
                propagate[i] = p[i] = k.Part("XOR", Sig.In(i), Sig.In(Bits + i));
            }
            var withCarry = k.Part(Prefix, g[0], p[0], Sig.In(2 * Bits));
            g[0] = withCarry;
            for (int d = 1; d < Bits; d *= 2)
            {
                var ng = (Sig[])g.Clone();
                var np = (Sig[])p.Clone();
                for (int i = d; i < Bits; i++)
                {
                    var op = k.Part(Prefix, g[i], p[i], g[i - d], p[i - d]);
                    ng[i] = op;
                    np[i] = new Sig(op.Part, 1);
                }
                g = ng;
                p = np;
            }
            for (int i = 0; i < Bits; i++) k.Out(k.Part("XOR", propagate[i], i == 0 ? Sig.In(2 * Bits) : g[i - 1]), i);
            k.Out(g[Bits - 1], Bits);
            lib.Define(look.D);

            lib.Define(Alu(AluRipple, Ripple, new Color32(150, 80, 140, 255)));
            lib.Define(Alu(AluLookahead, Lookahead, new Color32(170, 100, 160, 255)));
        }

        /// <summary>
        ///     x and y are each zeroed (zx, zy) then inverted (nx, ny); f chooses x+y or x&amp;y; no inverts the
        ///     result. Zero and negative flags come from the result. Every Hack function falls out of those six bits:
        ///     x−y, for one, is ~(~x + y)
        /// </summary>
        static ChipDefinition Alu(string name, string adder, Color32 colour)
        {
            int c = 2 * Bits;
            var alu = new Builder(name, colour, Concat(Bus("x", Bits), Bus("y", Bits), Controls), Concat(Bus("out", Bits), new[] { "zr", "ng" }));
            var a = new Wiring(alu);
            var keepX = a.Part("NOT", Sig.In(c + 0));
            var keepY = a.Part("NOT", Sig.In(c + 2));
            var x = new Sig[Bits];
            var y = new Sig[Bits];
            for (int i = 0; i < Bits; i++)
            {
                x[i] = a.Part("XOR", a.Part("AND", Sig.In(i), keepX), Sig.In(c + 1));
                y[i] = a.Part("XOR", a.Part("AND", Sig.In(Bits + i), keepY), Sig.In(c + 3));
            }
            var sumInputs = new List<Sig>(x);
            sumInputs.AddRange(y);
            var sum = a.Part(adder, sumInputs.ToArray());
            var result = new Sig[Bits];
            for (int i = 0; i < Bits; i++)
            {
                var and = a.Part("AND", x[i], y[i]);
                var chosen = a.Part(Mux, and, new Sig(sum.Part, i), Sig.In(c + 4));
                result[i] = a.Part("XOR", chosen, Sig.In(c + 5));
                a.Out(result[i], i);
            }
            // Zero: NOT of an OR tree over the result
            var level = new List<Sig>(result);
            while (level.Count > 1)
            {
                var next = new List<Sig>();
                for (int i = 0; i + 1 < level.Count; i += 2) next.Add(a.Part("OR", level[i], level[i + 1]));
                if (level.Count % 2 == 1) next.Add(level[level.Count - 1]);
                level = next;
            }
            a.Out(a.Part("NOT", level[0]), Zero);
            a.Out(result[Bits - 1], Negative);
            return alu.D;
        }
    }

    /// <summary> What the ALU should give, straight from its definition, to test the gates against </summary>
    public static class AluReference
    {
        public static (int result, bool zero, bool negative) Compute(int x, int y, int controls)
        {
            bool Bit(int i) => (controls >> i & 1) != 0;
            if (Bit(0)) x = 0;
            if (Bit(1)) x = ~x;
            if (Bit(2)) y = 0;
            if (Bit(3)) y = ~y;
            int r = Bit(4) ? x + y : x & y;
            if (Bit(5)) r = ~r;
            r &= 0xFF;
            return (r, r == 0, (r & 0x80) != 0);
        }

        /// <summary> The 18 functions Hack names, by their control bits written zx nx zy ny f no </summary>
        public static readonly (string name, string bits)[] Functions =
        {
            ("0", "101010"), ("1", "111111"), ("-1", "111010"), ("x", "001100"), ("y", "110000"), ("!x", "001101"),
            ("!y", "110001"), ("-x", "001111"), ("-y", "110011"), ("x+1", "011111"), ("y+1", "110111"), ("x-1", "001110"),
            ("y-1", "110010"), ("x+y", "000010"), ("x-y", "010011"), ("y-x", "000111"), ("x&y", "000000"), ("x|y", "010101"),
        };

        /// <summary> Control bits as a number, zx lowest, the way they are wired to the ALU </summary>
        public static int Controls(string bits)
        {
            int c = 0;
            for (int i = 0; i < bits.Length; i++)
                if (bits[i] == '1')
                    c |= 1 << i;
            return c;
        }
    }
}
