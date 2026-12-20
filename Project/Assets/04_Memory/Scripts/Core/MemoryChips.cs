// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.Arithmetic;
using LogicSim.CustomChips;
using UnityEngine;

namespace LogicSim.Memory
{
    /// <summary>
    ///     Memory, from a loop of two NANDs to 64 bytes of RAM, each chip built from the ones before it. Feedback
    ///     is all it takes: a gate's output wired back into the gate that drives it. The library of 02 allows it
    ///     because every part's outputs get their nets before any part is built
    /// </summary>
    public static class MemoryChips
    {
        public const string SrLatch = "SR LATCH", SrLatchEven = "SR LATCH (EVEN)", DLatch = "D LATCH", FlipFlop = "D FLIP-FLOP",
            Register = "REGISTER", Dmux = "DMUX", Dmux8 = "DMUX8", Mux8 = "MUX8", Ram8 = "RAM8", Ram64 = "RAM64";

        public const int Bits = 8;

        public static ChipLibrary Build()
        {
            var lib = ArithmeticChips.Build();
            AddTo(lib);
            return lib;
        }

        static string[] Bus(string name, int n) => ArithmeticChips.Bus(name, n);
        static string[] Concat(params string[][] parts) => ArithmeticChips.Concat(parts);

        /// <summary> Two NANDs, each fed by the other. Inputs are active low: /S = 0 sets, /R = 0 resets, both 1 holds </summary>
        static ChipDefinition Sr(string name, int slowDelay)
        {
            var b = new Builder(name, new Color32(170, 70, 70, 255), new[] { "/S", "/R" }, new[] { "Q", "/Q" });
            var w = new Wiring(b);
            // The Q gate is one tick slower, the way no two real gates are exactly alike. Without that, letting go of
            // /S and /R on the same tick leaves both outputs chasing each other for ever (see SR LATCH (EVEN)). With
            // it, /Q always moves first: the latch powers up holding 0, and a release with both outputs high ends set
            var q = w.Slow(ChipLibrary.Nand, slowDelay, Sig.In(0));
            var nq = w.Part(ChipLibrary.Nand, Sig.In(1), q);
            w.Into(nq, q, 1);
            w.Out(q, 0);
            w.Out(nq, 1);
            return b.D;
        }

        public static void AddTo(ChipLibrary lib)
        {
            const string Nand = ChipLibrary.Nand;
            lib.Define(Sr(SrLatch, 2));
            lib.Define(Sr(SrLatchEven, 1));

            // D latch: while e is 1, Q follows d; when e drops, Q keeps the last value
            var dl = new Builder(DLatch, new Color32(190, 100, 70, 255), new[] { "d", "e" }, new[] { "Q", "/Q" });
            var w = new Wiring(dl);
            var set = w.Part(Nand, Sig.In(0), Sig.In(1));
            var reset = w.Part(Nand, set, Sig.In(1));
            var sr = w.Part(SrLatch, set, reset);
            w.Out(sr, 0);
            w.Out(sr.Output(1), 1);
            lib.Define(dl.D);

            // Flip-flop: a master latch open while the clock is low, a slave open while it is high. Q only changes
            // as the clock rises, to whatever d was just before
            var ff = new Builder(FlipFlop, new Color32(200, 120, 60, 255), new[] { "d", "clk" }, new[] { "Q" });
            w = new Wiring(ff);
            var master = w.Part(DLatch, Sig.In(0), w.Part("NOT", Sig.In(1)));
            w.Out(w.Part(DLatch, master, Sig.In(1)), 0);
            lib.Define(ff.D);

            // Register: on each rising clock edge every bit loads its input if load is 1, or itself if not
            var reg = new Builder(Register, new Color32(210, 140, 60, 255), Concat(Bus("in", Bits), new[] { "load", "clk" }), Bus("out", Bits));
            w = new Wiring(reg);
            for (int i = 0; i < Bits; i++)
            {
                var keep = w.Part(ArithmeticChips.Mux, Sig.In(i), Sig.In(i), Sig.In(Bits));
                var bit = w.Part(FlipFlop, keep, Sig.In(Bits + 1));
                w.Into(bit, keep, 0);
                w.Out(bit, i);
            }
            lib.Define(reg.D);

            // DMUX: sends in to a if sel is 0, to b if 1
            var dm = new Builder(Dmux, new Color32(90, 150, 160, 255), new[] { "in", "sel" }, new[] { "a", "b" });
            w = new Wiring(dm);
            w.Out(w.Part("AND", Sig.In(0), w.Part("NOT", Sig.In(1))), 0);
            w.Out(w.Part("AND", Sig.In(0), Sig.In(1)), 1);
            lib.Define(dm.D);

            // DMUX8: a tree of seven DMUX, the top one on the highest address bit
            var d8 = new Builder(Dmux8, new Color32(80, 140, 170, 255), new[] { "in", "s0", "s1", "s2" }, Bus("o", 8));
            w = new Wiring(d8);
            var level = new List<Sig> { Sig.In(0) };
            for (int s = 2; s >= 0; s--)
            {
                var next = new List<Sig>();
                foreach (var x in level)
                {
                    var split = w.Part(Dmux, x, Sig.In(1 + s));
                    next.Add(split);
                    next.Add(split.Output(1));
                }
                level = next;
            }
            // The tree comes out in address order when the top split is the highest bit and each split puts 0 first
            for (int i = 0; i < 8; i++) w.Out(level[i], i);
            lib.Define(d8.D);

            // MUX8: one of eight bits by a 3-bit address, a tree of seven MUX
            var m8 = new Builder(Mux8, new Color32(90, 150, 160, 255), Concat(Bus("i", 8), new[] { "s0", "s1", "s2" }), new[] { "out" });
            w = new Wiring(m8);
            level = new List<Sig>();
            for (int i = 0; i < 8; i++) level.Add(Sig.In(i));
            for (int s = 0; s < 3; s++)
            {
                var next = new List<Sig>();
                for (int i = 0; i < level.Count; i += 2) next.Add(w.Part(ArithmeticChips.Mux, level[i], level[i + 1], Sig.In(8 + s)));
                level = next;
            }
            w.Out(level[0], 0);
            lib.Define(m8.D);

            lib.Define(Ram(Ram8, Register, 3, new Color32(160, 110, 190, 255)));
            lib.Define(Ram(Ram64, Ram8, 6, new Color32(140, 100, 200, 255)));
        }

        /// <summary>
        ///     Eight banks (registers, or smaller RAMs) side by side. The top three address bits pick the bank: a
        ///     DMUX8 sends load to it alone and a MUX8 per bit reads it out. The other address bits go to every bank
        /// </summary>
        static ChipDefinition Ram(string name, string bank, int addressBits, Color32 colour)
        {
            int load = Bits + addressBits, clk = load + 1, inner = addressBits - 3;
            var b = new Builder(name, colour, Concat(Bus("in", Bits), Bus("a", addressBits), new[] { "load", "clk" }), Bus("out", Bits));
            var w = new Wiring(b);
            var select = w.Part(Dmux8, Sig.In(load), Sig.In(Bits + inner), Sig.In(Bits + inner + 1), Sig.In(Bits + inner + 2));
            var banks = new Sig[8];
            for (int k = 0; k < 8; k++)
            {
                var pins = new List<Sig>();
                for (int i = 0; i < Bits; i++) pins.Add(Sig.In(i));
                for (int a = 0; a < inner; a++) pins.Add(Sig.In(Bits + a));
                pins.Add(select.Output(k));
                pins.Add(Sig.In(clk));
                banks[k] = w.Part(bank, pins.ToArray());
            }
            for (int i = 0; i < Bits; i++)
            {
                var pins = new List<Sig>();
                for (int k = 0; k < 8; k++) pins.Add(banks[k].Output(i));
                for (int s = 0; s < 3; s++) pins.Add(Sig.In(Bits + inner + s));
                w.Out(w.Part(Mux8, pins.ToArray()), i);
            }
            return b.D;
        }
    }

    /// <summary> Drives a compiled memory chip the way a CPU would: set the pins, then a full clock cycle </summary>
    public sealed class MemoryPort
    {
        readonly Compiled chip;
        readonly int addressBits;
        public long Events => chip.Circuit.EventsApplied;
        public Compiled Chip => chip;

        public MemoryPort(Compiled chip, int addressBits)
        {
            this.chip = chip;
            this.addressBits = addressBits;
        }

        /// <summary> Sets the pins with the clock low and lets the chip settle </summary>
        public void Prepare(int address, int value, bool load) => Pins(value, address, load, false);

        void Pins(int value, int address, bool load, bool clock)
        {
            var c = chip.Circuit;
            for (int i = 0; i < MemoryChips.Bits; i++) c.Set(chip.Inputs[i], (value >> i & 1) != 0);
            for (int a = 0; a < addressBits; a++) c.Set(chip.Inputs[MemoryChips.Bits + a], (address >> a & 1) != 0);
            c.Set(chip.Inputs[MemoryChips.Bits + addressBits], load);
            c.Set(chip.Inputs[MemoryChips.Bits + addressBits + 1], clock);
            c.Settle(5000);
        }

        /// <summary> One clock cycle with load set: returns the ticks the rising edge took to settle </summary>
        public int Write(int address, int value) => Cycle(address, value, true);

        /// <summary> A clock cycle with load set or not: returns the ticks the rising edge took to settle </summary>
        public int Cycle(int address, int value, bool load)
        {
            Pins(value, address, load, false);
            long before = chip.Circuit.Time;
            Pins(value, address, load, true);
            int ticks = (int)(chip.Circuit.Time - before);
            Pins(value, address, false, false);
            return ticks;
        }

        public int Read(int address)
        {
            Pins(0, address, false, false);
            return (int)chip.Circuit.Read(chip.Outputs);
        }
    }
}
