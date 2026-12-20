// Miguel Rodríguez Gallego
using System;
using LogicSim.CustomChips;
using NUnit.Framework;
using UnityEngine;

namespace LogicSim.Arithmetic.Tests
{
    public class ArithmeticTests
    {
        static ChipLibrary lib;
        static ChipLibrary Lib => lib ??= ArithmeticChips.Build();

        static ulong AluInputs(int x, int y, int controls) => (ulong)(x & 0xFF) | (ulong)(y & 0xFF) << 8 | (ulong)controls << 16;

        [Test]
        public void MuxAndPrefixMatchTheirTruthTables()
        {
            foreach (var (inputs, outputs, _) in TruthTable.Of(Lib, ArithmeticChips.Mux))
                Assert.AreEqual((inputs >> 2 & 1) != 0 ? inputs >> 1 & 1 : inputs & 1, outputs, $"MUX {inputs}");
            foreach (var (inputs, outputs, _) in TruthTable.Of(Lib, ArithmeticChips.Prefix))
            {
                bool gh = (inputs & 1) != 0, ph = (inputs & 2) != 0, gl = (inputs & 4) != 0, pl = (inputs & 8) != 0;
                ulong expected = (gh || ph && gl ? 1UL : 0) | (ph && pl ? 2UL : 0);
                Assert.AreEqual(expected, outputs, $"PREFIX {inputs}");
            }
        }

        [Test]
        public void BothAddersAddEveryPairWithAndWithoutCarry([Values(ArithmeticChips.Ripple, ArithmeticChips.Lookahead)] string adder)
        {
            var chip = Lib.Compile(adder);
            for (ulong v = 0; v < 1UL << 17; v++)
            {
                chip.Circuit.Write(chip.Inputs, v);
                Assert.GreaterOrEqual(chip.Circuit.Settle(1000), 0);
                ulong expected = (v & 0xFF) + (v >> 8 & 0xFF) + (v >> 16);
                ulong got = chip.Circuit.Read(chip.Outputs);
                if (got != expected) Assert.Fail($"{adder}: {v & 0xFF} + {v >> 8 & 0xFF} + {v >> 16} gave {got}");
            }
        }

        [Test]
        public void NandCounts()
        {
            Assert.AreEqual(4, Lib.NandCount(ArithmeticChips.Mux));
            Assert.AreEqual(5, Lib.NandCount(ArithmeticChips.Prefix));
            Assert.AreEqual(120, Lib.NandCount(ArithmeticChips.Ripple));
            // 8 AND + 8 XOR to generate and propagate, 18 prefix cells, 8 XOR for the sums
            Assert.AreEqual(8 * 2 + 8 * 4 + 18 * 5 + 8 * 4, Lib.NandCount(ArithmeticChips.Lookahead));
            int aluWithoutAdder = 2 + 8 * 12 + 8 * 2 + 8 * 4 + 8 * 4 + 7 * 3 + 1;
            Assert.AreEqual(aluWithoutAdder + 120, Lib.NandCount(ArithmeticChips.AluRipple));
            Assert.AreEqual(aluWithoutAdder + 170, Lib.NandCount(ArithmeticChips.AluLookahead));
        }

        [Test]
        public void TheLookaheadAdderSettlesFasterInTheWorstCase()
        {
            int Worst(string adder)
            {
                var chip = Lib.Compile(adder);
                var random = new System.Random(3);
                int worst = 0;
                for (int i = 0; i < 4000; i++)
                    worst = Math.Max(worst, SettleTrace.Record(chip, (ulong)random.Next(1 << 17)).SettledAt);
                // A carry made at bit 0 that has to reach the top: 0xFF + 0x00, then + 0x01
                SettleTrace.Record(chip, 0xFF);
                var carry = SettleTrace.Record(chip, 0x1FF);
                Assert.AreEqual(0x100UL, carry.Final);
                return Math.Max(worst, carry.SettledAt);
            }
            int ripple = Worst(ArithmeticChips.Ripple), lookahead = Worst(ArithmeticChips.Lookahead);
            Debug.Log($"Worst settling: ripple {ripple} ticks, lookahead {lookahead} ticks");
            Assert.Less(lookahead * 3, ripple * 2, "at least a third faster at 8 bits");
        }

        [Test]
        public void TheRippleAdderGlitchesWhileTheCarryTravels()
        {
            // A glitch: a sum bit that ends where it started, or flips more often than once, while the carry passes.
            // Random changes find plenty; a truth table, which only looks at settled values, finds none
            var chip = Lib.Compile(ArithmeticChips.Ripple);
            var random = new System.Random(7);
            int glitches = 0, worst = 0;
            ulong before = 0, example = 0;
            for (int i = 0; i < 3000; i++)
            {
                ulong from = (ulong)random.Next(1 << 16), to = (ulong)random.Next(1 << 16);
                SettleTrace.Record(chip, from);
                var trace = SettleTrace.Record(chip, to);
                for (int bit = 0; bit < 9; bit++)
                {
                    int changed = (int)((trace.Outputs[0] ^ trace.Final) >> bit & 1);
                    int extra = trace.Flips(bit) - changed;
                    if (extra > 0) glitches++;
                    if (extra > worst)
                    {
                        worst = extra;
                        before = from;
                        example = to;
                    }
                }
            }
            Debug.Log($"{glitches} glitching bits in 3000 random changes; worst {worst} extra flips, from {before:X4} to {example:X4}");
            Assert.Greater(glitches, 100);
            Assert.GreaterOrEqual(worst, 2);
        }

        [Test]
        public void BothAlusComputeAllSixtyFourControlCombinations([Values(ArithmeticChips.AluRipple, ArithmeticChips.AluLookahead)] string alu)
        {
            var chip = Lib.Compile(alu);
            var random = new System.Random(11);
            for (int controls = 0; controls < 64; controls++)
                for (int i = 0; i < 120; i++)
                {
                    int x = i < 4 ? new[] { 0, 0xFF, 0x80, 1 }[i] : random.Next(256), y = random.Next(256);
                    chip.Circuit.Write(chip.Inputs, AluInputs(x, y, controls));
                    Assert.GreaterOrEqual(chip.Circuit.Settle(2000), 0);
                    ulong got = chip.Circuit.Read(chip.Outputs);
                    var (r, zero, negative) = AluReference.Compute(x, y, controls);
                    ulong expected = (ulong)r | (zero ? 1UL << ArithmeticChips.Zero : 0) | (negative ? 1UL << ArithmeticChips.Negative : 0);
                    if (got != expected) Assert.Fail($"{alu} x={x} y={y} controls={Convert.ToString(controls, 2)}: {got} instead of {expected}");
                }
        }

        [Test]
        public void TheEighteenHackFunctionsDoWhatTheirNamesSay()
        {
            var random = new System.Random(5);
            for (int i = 0; i < 500; i++)
            {
                int x = random.Next(256), y = random.Next(256);
                foreach (var (name, bits) in AluReference.Functions)
                {
                    int expected = name switch
                    {
                        "0" => 0, "1" => 1, "-1" => -1, "x" => x, "y" => y, "!x" => ~x, "!y" => ~y, "-x" => -x, "-y" => -y,
                        "x+1" => x + 1, "y+1" => y + 1, "x-1" => x - 1, "y-1" => y - 1, "x+y" => x + y, "x-y" => x - y,
                        "y-x" => y - x, "x&y" => x & y, "x|y" => x | y, _ => throw new ArgumentException(name),
                    };
                    Assert.AreEqual(expected & 0xFF, AluReference.Compute(x, y, AluReference.Controls(bits)).result, $"{name} with x={x} y={y}");
                }
            }
        }

        [Test]
        public void TheArithmeticChipsSurviveTheLibraryFile()
        {
            var copy = ChipLibrary.FromJson(Lib.ToJson());
            var a = copy.Compile(ArithmeticChips.AluLookahead);
            a.Circuit.Write(a.Inputs, AluInputs(100, 37, AluReference.Controls("010011")));
            a.Circuit.Settle(2000);
            Assert.AreEqual(63UL, a.Circuit.Read(a.Outputs) & 0xFF, "x-y");
        }
    }
}
