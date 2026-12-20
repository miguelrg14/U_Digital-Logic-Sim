// Miguel Rodríguez Gallego
using System;
using System.Linq;
using LogicSim.CustomChips;
using NUnit.Framework;
using UnityEngine;

namespace LogicSim.TinyCpu.Tests
{
    public class TinyCpuTests
    {
        static ChipLibrary lib;
        static ChipLibrary Lib => lib ??= CpuChips.Build();

        static string Source(string name) => Programs.All.First(p => p.name == name).source;

        [Test]
        public void TheAssemblerProducesHackEncodings()
        {
            var p = Assembler.Assemble("@21\nD=A\nD=D+M;JGT\nAM=M-1\n0;JMP\n@x\n@y\n@x\n(LOOP)\n@LOOP");
            Assert.AreEqual(new ushort[]
            {
                21, 0b1110110000010000, 0b1111000010010001, 0b1111110010101000, 0b1110101010000111, 16, 17, 16, 8,
            }, p.Code.ToArray());
            foreach (var word in p.Code.Skip(1).Take(4)) Assert.AreEqual(word, Assembler.Assemble(Assembler.Disassemble(word)).Code[0], Assembler.Disassemble(word));
            Assert.Throws<AssemblyException>(() => Assembler.Assemble("D=D*A"));
            Assert.Throws<AssemblyException>(() => Assembler.Assemble("@300"));
            Assert.AreEqual(Assembler.Assemble("D=D+A").Code[0], Assembler.Assemble("D=A+D").Code[0]);
        }

        [Test]
        public void TheIncrementerAndCounterWork()
        {
            foreach (var (inputs, outputs, _) in TruthTable.Of(Lib, CpuChips.Inc8))
                Assert.AreEqual((inputs + 1) & 0xFF, outputs, $"INC8 {inputs}");
            var pc = Lib.Compile(CpuChips.Counter);
            ulong Clock(int value, bool load, bool inc, bool reset)
            {
                ulong pins = (ulong)value | (load ? 1UL << 8 : 0) | (inc ? 1UL << 9 : 0) | (reset ? 1UL << 10 : 0);
                pc.Circuit.Write(pc.Inputs, pins);
                pc.Circuit.Settle(1000);
                pc.Circuit.Write(pc.Inputs, pins | 1UL << 11);
                pc.Circuit.Settle(1000);
                pc.Circuit.Write(pc.Inputs, pins);
                pc.Circuit.Settle(1000);
                return pc.Circuit.Read(pc.Outputs);
            }
            Assert.AreEqual(0UL, Clock(77, true, true, true), "reset wins");
            Assert.AreEqual(1UL, Clock(0, false, true, false));
            Assert.AreEqual(2UL, Clock(0, false, true, false));
            Assert.AreEqual(2UL, Clock(0, false, false, false), "no inc: holds");
            Assert.AreEqual(200UL, Clock(200, true, true, false), "load wins over inc");
            for (int i = 0; i < 55; i++) Clock(0, false, true, false);
            Assert.AreEqual(0UL, Clock(0, false, true, false), "wraps at 256");
        }

        [Test]
        public void TheEmulatorRunsEveryProgram()
        {
            foreach (var (name, _, source) in Programs.All)
            {
                var program = Assembler.Assemble(source);
                var e = new Emulator();
                for (int i = 0; i < 20000 && !(e.Pc < program.Code.Count && program.Code[e.Pc] == e.Pc && e.Cycles > 0 && e.Pc + 1 < program.Code.Count && (program.Code[e.Pc + 1] & 7) == 7); i++)
                    e.Step(program.Code[e.Pc]);
                switch (name)
                {
                    case "Sum": Assert.AreEqual(210, e.Ram[0]); break;
                    case "Multiply": Assert.AreEqual(221, e.Ram[2]); break;
                    case "Fibonacci": CollectionAssert.AreEqual(new[] { 1, 1, 2, 3, 5, 8, 13, 21, 34, 55, 89, 144, 233 }, e.Ram.Skip(32).Take(13)); break;
                    case "Bubble sort": CollectionAssert.AreEqual(new[] { 1, 5, 13, 42, 77, 90, 99, 120 }, e.Ram.Skip(32).Take(8)); break;
                    default: Assert.Fail(name); break;
                }
            }
        }

        [Test]
        public void TheGateComputerMatchesTheEmulatorEveryCycle([Values("Sum", "Multiply", "Fibonacci", "Bubble sort")] string name)
        {
            var machine = new Machine(Lib, Assembler.Assemble(Source(name)));
            Assert.AreEqual(0, machine.Pc, "reset leaves the program counter at 0");
            int guard = 0;
            while (machine.Step() && guard++ < 5000)
                if (machine.Mismatch != null)
                    Assert.Fail(machine.Mismatch);
            Assert.IsNull(machine.Mismatch);
            Assert.IsTrue(machine.Halted, "reaches its end");
            Debug.Log($"{name}: {machine.Cycles} cycles, slowest {machine.MaxCycleTicks} ticks, {machine.Chip.Circuit.EventsApplied} events");
            if (name == "Bubble sort") CollectionAssert.AreEqual(new[] { 1, 5, 13, 42, 77, 90, 99, 120 }, Enumerable.Range(32, 8).Select(machine.Ram).ToArray());
            if (name == "Sum") Assert.AreEqual(210, machine.Ram(0));
            if (name == "Multiply") Assert.AreEqual(221, machine.Ram(2));
            if (name == "Fibonacci") CollectionAssert.AreEqual(new[] { 1, 1, 2, 3, 5, 8, 13, 21, 34, 55, 89, 144, 233 }, Enumerable.Range(32, 13).Select(machine.Ram));
        }

        [Test]
        public void NandCounts()
        {
            int cpu = Lib.NandCount(CpuChips.Cpu), computer = Lib.NandCount(CpuChips.Computer);
            Debug.Log($"CPU {cpu} NAND, COMPUTER {computer} NAND");
            Assert.AreEqual(1 + 8 * 6, Lib.NandCount(CpuChips.Inc8));
            Assert.AreEqual(cpu + Lib.NandCount("RAM64"), computer);
            Assert.Less(cpu, 1500);
        }
    }
}
