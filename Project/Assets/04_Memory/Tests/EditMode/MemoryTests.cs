// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.CustomChips;
using NUnit.Framework;
using UnityEngine;

namespace LogicSim.Memory.Tests
{
    public class MemoryTests
    {
        static ChipLibrary lib;
        static ChipLibrary Lib => lib ??= MemoryChips.Build();

        static ulong Apply(Compiled chip, ulong inputs, out int ticks)
        {
            chip.Circuit.Write(chip.Inputs, inputs);
            ticks = chip.Circuit.Settle(2000);
            return chip.Circuit.Read(chip.Outputs);
        }

        static ulong Apply(Compiled chip, ulong inputs)
        {
            var result = Apply(chip, inputs, out int ticks);
            Assert.GreaterOrEqual(ticks, 0, "settles");
            return result;
        }

        [Test]
        public void TheSrLatchSetsResetsAndHolds()
        {
            var sr = Lib.Compile(MemoryChips.SrLatch);
            Assert.GreaterOrEqual(sr.Circuit.Settle(100), 0, "powers up into a stable state");
            Assert.AreEqual(0b01UL, Apply(sr, 0b10), "/S low sets: Q = 1");
            Assert.AreEqual(0b01UL, Apply(sr, 0b11), "and it holds");
            Assert.AreEqual(0b10UL, Apply(sr, 0b01), "/R low resets: Q = 0");
            Assert.AreEqual(0b10UL, Apply(sr, 0b11), "and it holds");
        }

        [Test]
        public void TwoIdenticalGatesReleasedTogetherNeverSettle()
        {
            var even = Lib.Compile(MemoryChips.SrLatchEven);
            even.Circuit.Settle(100);
            Apply(even, 0b00); // both low: Q = /Q = 1, a state with no right answer
            even.Circuit.Write(even.Inputs, 0b11); // let go of both on the same tick
            Assert.AreEqual(-1, even.Circuit.Settle(1000), "both outputs flip together for ever");

            var real = Lib.Compile(MemoryChips.SrLatch);
            real.Circuit.Settle(100);
            Apply(real, 0b00);
            Assert.AreEqual(0b01UL, Apply(real, 0b11), "one slower gate: /Q falls first, cancels Q's fall, and it settles set");

            var fresh = Lib.Compile(MemoryChips.Register);
            Assert.AreEqual(0UL, fresh.Circuit.Read(fresh.Outputs), "a register powers up holding 0");
        }

        [Test]
        public void TheDLatchIsTransparentWhileEnabled()
        {
            var d = Lib.Compile(MemoryChips.DLatch);
            Assert.AreEqual(1UL, Apply(d, 0b11) & 1, "e = 1: Q follows d = 1");
            Assert.AreEqual(0UL, Apply(d, 0b10) & 1, "e = 1: Q follows d = 0");
            Assert.AreEqual(0UL, Apply(d, 0b01) & 1, "e = 0: d changes, Q keeps 0");
            Apply(d, 0b11);
            Assert.AreEqual(1UL, Apply(d, 0b00) & 1, "e drops with d: Q keeps 1");
        }

        [Test]
        public void TheFlipFlopOnlyChangesOnTheRisingEdge()
        {
            var ff = Lib.Compile(MemoryChips.FlipFlop);
            Apply(ff, 0b00);
            Apply(ff, 0b10);
            Assert.AreEqual(0UL, Apply(ff, 0b01), "d = 1 with the clock low: nothing yet");
            Assert.AreEqual(1UL, Apply(ff, 0b11), "the clock rises: Q takes d");
            Assert.AreEqual(1UL, Apply(ff, 0b10), "d drops while the clock is high: Q keeps 1");
            Assert.AreEqual(1UL, Apply(ff, 0b00), "the clock falls: still 1");
            Assert.AreEqual(0UL, Apply(ff, 0b10), "next rising edge: Q takes d = 0");
        }

        [Test]
        public void ARegisterLoadsOnlyWhenAsked()
        {
            var reg = Lib.Compile(MemoryChips.Register);
            ulong Clock(int value, bool load)
            {
                ulong pins = (ulong)value | (load ? 1UL << 8 : 0);
                Apply(reg, pins);
                Apply(reg, pins | 1UL << 9);
                return Apply(reg, pins);
            }
            Assert.AreEqual(0xA5UL, Clock(0xA5, true));
            Assert.AreEqual(0xA5UL, Clock(0x3C, false), "load = 0: keeps its value");
            Assert.AreEqual(0x3CUL, Clock(0x3C, true));
        }

        [Test]
        public void RamRemembersEveryWord([Values(MemoryChips.Ram8, MemoryChips.Ram64)] string chip)
        {
            int bits = chip == MemoryChips.Ram8 ? 3 : 6, words = 1 << bits;
            var ram = new MemoryPort(Lib.Compile(chip), bits);
            var reference = new int[words];
            var random = new System.Random(9);
            for (int a = 0; a < words; a++)
            {
                reference[a] = random.Next(256);
                ram.Write(a, reference[a]);
            }
            for (int a = 0; a < words; a++) Assert.AreEqual(reference[a], ram.Read(a), $"{chip}[{a}]");
            for (int op = 0; op < 400; op++)
            {
                int a = random.Next(words);
                if (random.Next(2) == 0)
                {
                    reference[a] = random.Next(256);
                    ram.Write(a, reference[a]);
                }
                else Assert.AreEqual(reference[a], ram.Read(a), $"{chip}[{a}] after {op} operations");
            }
        }

        [Test]
        public void TheClockCostsMoreThanTheWrite()
        {
            // Every flip-flop sees the clock, so a cycle applies thousands of events even when nothing is written;
            // the write itself, one word of eight, adds only a few dozen
            var ram = new MemoryPort(Lib.Compile(MemoryChips.Ram64), 6);
            long Events(bool load, int i)
            {
                int address = i * 7 % 64, value = i * 37 & 0xFF;
                ram.Prepare(address, value, load); // only the clock moves from here on
                long before = ram.Events;
                ram.Cycle(address, value, load);
                return ram.Events - before;
            }
            var idle = new List<long>();
            var write = new List<long>();
            for (int i = 0; i < 21; i++)
            {
                idle.Add(Events(false, i));
                write.Add(Events(true, i));
            }
            idle.Sort();
            write.Sort();
            long clock = idle[10], extra = write[10] - idle[10];
            int flipFlops = 64 * 8;
            Debug.Log($"RAM64: {ram.Chip.Circuit.GateCount} gates, {flipFlops} flip-flops; a clock cycle applies {clock} events, a write {extra} more (medians)");
            Assert.Greater(clock, flipFlops * 5, "the clock reaches every flip-flop, both latches, on both edges");
            Assert.Less(extra * 20, clock, "the write itself is a small part of a cycle");
        }

        [Test]
        public void NandCounts()
        {
            Assert.AreEqual(2, Lib.NandCount(MemoryChips.SrLatch));
            Assert.AreEqual(4, Lib.NandCount(MemoryChips.DLatch));
            Assert.AreEqual(9, Lib.NandCount(MemoryChips.FlipFlop));
            Assert.AreEqual(8 * (4 + 9), Lib.NandCount(MemoryChips.Register));
            Assert.AreEqual(5, Lib.NandCount(MemoryChips.Dmux));
            Assert.AreEqual(35, Lib.NandCount(MemoryChips.Dmux8));
            Assert.AreEqual(28, Lib.NandCount(MemoryChips.Mux8));
            Assert.AreEqual(8 * 104 + 35 + 8 * 28, Lib.NandCount(MemoryChips.Ram8));
            Assert.AreEqual(8 * 1091 + 35 + 8 * 28, Lib.NandCount(MemoryChips.Ram64));
        }

        [Test]
        public void TheMemoryChipsSurviveTheLibraryFile()
        {
            var copy = ChipLibrary.FromJson(Lib.ToJson());
            Assert.AreEqual(2, copy.Get(MemoryChips.SrLatch).Parts.Find(p => p.Delay > 0).Delay, "gate delays are saved");
            var ram = new MemoryPort(copy.Compile(MemoryChips.Ram8), 3);
            ram.Write(5, 200);
            ram.Write(2, 17);
            Assert.AreEqual(200, ram.Read(5));
            Assert.AreEqual(17, ram.Read(2));
        }
    }
}
