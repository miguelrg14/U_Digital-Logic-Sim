// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Debug = UnityEngine.Debug;
using P = LogicSim.HomeComputer.ProcessorChips;

namespace LogicSim.HomeComputer.Tests
{
    public class HomeComputerTests
    {
        static GateProcessor gates;
        static GateProcessor Gates => gates ??= new GateProcessor();

        static ushort RandomWord(System.Random random) => (ushort)random.Next(0x10000);

        static int RandomValue(System.Random random)
        {
            int[] edges = { 0, 1, 2, 0x7FFF, 0x8000, 0x8001, 0xFFFF, 0xFFFE, 0x00FF, 0x0100, 0xFF00, 0x5555, 0xAAAA };
            return random.Next(4) == 0 ? edges[random.Next(edges.Length)] : random.Next(0x10000);
        }

        static void Randomize(ProcessorState s, System.Random random)
        {
            for (int r = 0; r < Isa.Registers; r++) s.R[r] = (ushort)RandomValue(random);
            s.PC = RandomWord(random);
            s.IR = RandomWord(random);
            s.MAR = RandomWord(random);
            s.Z = random.Next(2) == 0;
            s.N = random.Next(2) == 0;
            s.C = random.Next(2) == 0;
            s.V = random.Next(2) == 0;
            s.Halted = false;
        }

        static string Difference(ProcessorState a, ProcessorState b)
        {
            for (int r = 0; r < Isa.Registers; r++)
                if (a.R[r] != b.R[r]) return $"R{r}: {a.R[r]} and {b.R[r]}";
            if (a.PC != b.PC) return $"PC: {a.PC} and {b.PC}";
            if (a.IR != b.IR) return $"IR: {a.IR} and {b.IR}";
            if (a.MAR != b.MAR) return $"MAR: {a.MAR} and {b.MAR}";
            if (a.Z != b.Z || a.N != b.N || a.C != b.C || a.V != b.V) return $"flags: {a.Z}{a.N}{a.C}{a.V} and {b.Z}{b.N}{b.C}{b.V}";
            return a.Halted != b.Halted ? "halted" : null;
        }

        [Test]
        public void GatesAndInterpreterAgreeOnOver100000RandomInstructions()
        {
            var random = new System.Random(1);
            const int Lanes = 64, Rounds = 2048;
            var memories = new List<ushort[]>();
            var mirrors = new ushort[Lanes][];
            var expected = new ProcessorState[Lanes];
            var got = new ProcessorState();
            for (int lane = 0; lane < Lanes; lane++)
            {
                var memory = new ushort[Isa.MemorySize];
                for (int i = 0; i < memory.Length; i++) memory[i] = RandomWord(random);
                memories.Add(memory);
                mirrors[lane] = (ushort[])memory.Clone();
                expected[lane] = new ProcessorState();
            }
            var operations = new int[16];
            for (int round = 0; round < Rounds; round++)
            {
                // Every few rounds the registers start afresh; in between, results feed the next instruction
                for (int lane = 0; lane < Lanes; lane++)
                {
                    var s = expected[lane];
                    if (round % 8 == 0) Randomize(s, random);
                    s.Halted = false;
                    ushort word = RandomWord(random);
                    operations[word >> 12]++;
                    memories[lane][s.PC & Isa.AddressMask] = word;
                    mirrors[lane][s.PC & Isa.AddressMask] = word;
                    Gates.Load(s, lane);
                }
                Gates.StepLanes(memories);
                for (int lane = 0; lane < Lanes; lane++)
                {
                    var s = expected[lane];
                    int word = mirrors[lane][s.PC & Isa.AddressMask];
                    int written = Interpreter.Step(s, mirrors[lane]);
                    Gates.Save(got, lane);
                    var difference = Difference(s, got);
                    if (difference != null) Assert.Fail($"round {round}, lane {lane}, {Isa.Disassemble((ushort)word)} ({word:X4}): {difference}");
                    if (written >= 0) Assert.AreEqual(mirrors[lane][written], memories[lane][written], "the word stored");
                }
            }
            for (int lane = 0; lane < Lanes; lane++) CollectionAssert.AreEqual(mirrors[lane], memories[lane], "all of memory");
            foreach (int n in operations) Assert.Greater(n, 7000, "every operation is tried thousands of times");
            Debug.Log($"[HC] {Rounds * Lanes:N0} random instructions agree");
        }

        /// <summary>
        ///     A single machine holds the clock of what a cycle cannot change and works out only the blocks it needs,
        ///     so it is checked on its own as well, one instruction feeding the next
        /// </summary>
        [Test]
        public void TheSingleMachineAgreesOn100000RandomInstructions()
        {
            var random = new System.Random(4);
            var memory = new ushort[Isa.MemorySize];
            for (int i = 0; i < memory.Length; i++) memory[i] = RandomWord(random);
            var mirror = (ushort[])memory.Clone();
            var expected = new ProcessorState();
            var got = new ProcessorState();
            Gates.Load(expected);
            for (int n = 0; n < 100_000; n++)
            {
                if (n % 64 == 0 || expected.Halted)
                {
                    Randomize(expected, random);
                    Gates.Load(expected);
                }
                ushort word = RandomWord(random);
                memory[expected.PC & Isa.AddressMask] = word;
                mirror[expected.PC & Isa.AddressMask] = word;
                int written = Interpreter.Step(expected, mirror);
                Assert.AreEqual(written, Gates.Step(memory), "the address written");
                Gates.Save(got);
                var difference = Difference(expected, got);
                if (difference != null) Assert.Fail($"instruction {n}, {Isa.Disassemble(word)}: {difference}");
                if (written >= 0) Assert.AreEqual(mirror[written], memory[written]);
            }
            CollectionAssert.AreEqual(mirror, memory);
        }

        [Test]
        public void AluGatesMatchCSharpOnRandomAndEdgeOperands()
        {
            var library = P.Build();
            var alu = new GateNet(library, "ALU");
            var hold = new GateNet(library, "MULTIPLIER");
            var random = new System.Random(2);
            var s = new ProcessorState();
            var a = new int[64];
            var b = new int[64];
            var fn = new int[64];
            void Put(GateNet net, int at, int[] values, int bits)
            {
                for (int i = 0; i < bits; i++)
                {
                    ulong word = 0;
                    for (int lane = 0; lane < 64; lane++) word |= (ulong)(values[lane] >> i & 1) << lane;
                    net.Values[net.Inputs[at + i]] = word;
                }
            }
            const int Rounds = 1000;
            for (int round = 0; round < Rounds; round++)
            {
                for (int lane = 0; lane < 64; lane++)
                {
                    a[lane] = RandomValue(random);
                    b[lane] = RandomValue(random);
                    fn[lane] = random.Next(8);
                }
                Put(alu, 0, a, 16);
                Put(alu, 16, b, 16);
                Put(alu, 32, fn, 3);
                alu.Evaluate();
                Put(hold, 0, a, 16);
                Put(hold, 16, b, 16);
                hold.Evaluate();
                for (int lane = 0; lane < 64; lane++)
                {
                    bool scale = fn[lane] == Isa.FnScale;
                    int want = Interpreter.Alu(s, fn[lane], a[lane], b[lane]);
                    string what = $"{Isa.Functions[fn[lane]]} {a[lane]:X4} {b[lane]:X4}";
                    if (scale)
                    {
                        Assert.AreEqual((short)a[lane] * (short)b[lane] >> 8 & 0xFFFF, hold.Read(hold.Outputs, 0, 16, lane), what);
                        continue;
                    }
                    Assert.AreEqual(want, alu.Read(alu.Outputs, 0, 16, lane), what);
                    Assert.AreEqual(s.C ? 1 : 0, alu.Read(alu.Outputs, 16, 1, lane), what + " carry");
                    Assert.AreEqual(s.V ? 1 : 0, alu.Read(alu.Outputs, 17, 1, lane), what + " overflow");
                }
            }
        }

        [Test]
        public void CompiledEvaluatorAgreesWithTheEventDrivenSimulatorOf01()
        {
            var circuit = Gates.Library.Compile(P.Processor);
            var net = new GateNet(Gates.Library, P.Processor);
            var random = new System.Random(3);
            for (int round = 0; round < 40; round++)
            {
                for (int i = 0; i < P.Inputs; i++)
                {
                    bool bit = random.Next(2) == 0;
                    // Now and then a real instruction state: fetching, executing or accessing, not halted
                    if (i == P.StateHalted && round % 4 != 0) bit = false;
                    circuit.Circuit.Set(circuit.Inputs[i], bit);
                    net.Values[net.Inputs[i]] = bit ? ulong.MaxValue : 0;
                }
                Assert.GreaterOrEqual(circuit.Circuit.Settle(5000), 0, "settles");
                net.Evaluate();
                for (int o = 0; o < P.Outputs; o++)
                    Assert.AreEqual(circuit.Circuit[circuit.Outputs[o]], net.Bit(net.Outputs[o]), $"output {o}, round {round}");
            }
        }

        [Test]
        public void GateCounts()
        {
            var lib = Gates.Library;
            Assert.AreEqual(15, lib.NandCount("FULL ADDER"));
            Assert.AreEqual(240, lib.NandCount("ADDER 16"));
            Assert.AreEqual(lib.NandCount(P.Processor), Gates.Nands, "flattening adds no gates");
            var text = "";
            var top = lib.Get(P.Processor);
            Assert.AreEqual(P.Blocks, top.Parts.Count);
            foreach (var part in top.Parts) text += $"{part.Chip} {lib.NandCount(part.Chip)}, ";
            Debug.Log($"[HC] {Gates.Nands} NAND, {GateProcessor.FlipFlops} flip-flops, depth {Gates.Net.Depth}: {text}ALU adder {lib.NandCount("ADDER 16")}");
        }

        static string Errors(Assembly a) => string.Join("; ", a.Errors);

        [Test]
        public void DisassemblyAssemblesBackToTheSameWords()
        {
            for (int word = 0; word < 0x10000; word++)
            {
                string line = Isa.Disassemble((ushort)word);
                var a = Assembler.Assemble(line);
                if (!a.Ok || a.Words.Count != 1 || a.Words[0] != word)
                    Assert.Fail($"{word:X4} -> '{line}' -> {(a.Words.Count > 0 ? a.Words[0].ToString("X4") : "nothing")} {Errors(a)}");
            }
        }

        [Test]
        public void EveryProgramRoundTripsThroughTheDisassembler()
        {
            foreach (var program in Programs.All)
            {
                var a = Assembler.Assemble(program.Source);
                Assert.IsTrue(a.Ok, program.Name + ": " + Errors(a));
                var text = new System.Text.StringBuilder();
                foreach (var w in a.Words) text.AppendLine(Isa.Disassemble(w));
                var b = Assembler.Assemble(text.ToString());
                Assert.IsTrue(b.Ok, program.Name + ": " + Errors(b));
                CollectionAssert.AreEqual(a.Words, b.Words, program.Name);
            }
        }

        [Test]
        public void LabelsConstantsAndData()
        {
            var a = Assembler.Assemble("N = 3\nstart: LET R1, N\n LET R2, table ; comment\n GO start\n LET R3, -1\ntable: .data 7, 'A', \"hi\", table+1\n .space 2");
            Assert.IsTrue(a.Ok, Errors(a));
            Assert.AreEqual(6, a.Symbols["table"]);
            CollectionAssert.AreEqual(new ushort[]
            {
                Isa.ByteWord(Isa.Let, 1, 3), Isa.ByteWord(Isa.Let, 2, 6), Isa.ByteWord(Isa.High, 2, 0), Isa.GoWord(0, -4),
                Isa.ByteWord(Isa.Let, 3, 0xFF), Isa.ByteWord(Isa.High, 3, 0xFF), 7, 'A', 'h', 'i', 7, 0, 0,
            }, a.Words);
        }

        [TestCase("LET R1, 1\n\n  JUMP away", 3, "unknown instruction")]
        [TestCase("LET R1, 1\nGO nowhere", 2, "unknown name")]
        [TestCase("SUM R1, R9, 1", 1, "not a register")]
        [TestCase("; a\nSUM R1, R2, 99", 2, "out of range")]
        [TestCase("a: STOP\na: STOP", 2, "defined twice")]
        [TestCase("STOP\nFETCH R1, R2", 2, "brackets")]
        [TestCase("STOP\nSTOP\nLET R1", 3, "takes 2 operands")]
        [TestCase("BOTH R1, R2, 3", 1, "register as its last")]
        [TestCase("LET R1, 0xZZ", 1, "not a number")]
        public void ErrorsNameTheirLine(string source, int line, string message)
        {
            var a = Assembler.Assemble(source);
            Assert.IsFalse(a.Ok);
            Assert.AreEqual(line, a.ErrorLine, Errors(a));
            StringAssert.StartsWith($"line {line}: ", a.Errors[0]);
            StringAssert.Contains(message, a.Errors[0]);
        }

        // ------------------------------------------------------------------ programs

        static Computer Load(string source, bool turbo)
        {
            var a = Assembler.Assemble(source);
            Assert.IsTrue(a.Ok, Errors(a));
            var computer = new Computer(Gates);
            computer.Load(a);
            computer.SetTurbo(turbo);
            return computer;
        }

        /// <summary> Runs with the timer ticking every so many instructions until the condition or the limit </summary>
        static bool Until(Computer c, System.Func<bool> done, int limit, int perTick = 700)
        {
            for (int i = 0; i < limit; i++)
            {
                if (i % perTick == 0) c.Tick();
                if (i % 64 == 0 && done()) return true;
                c.StepInstruction();
                if (c.Halted) break;
            }
            return done();
        }

        static int Variable(Computer c, string name) => c.Memory[c.Program.Symbols["vars"] + c.Program.Symbols[name]];

        [Test]
        public void EveryProgramRunsTheSameOnGatesAndInterpreter()
        {
            var other = new ushort[Isa.MemorySize];
            var s = new ProcessorState();
            var t = new ProcessorState();
            foreach (var program in Programs.All)
            {
                var c = Load(program.Source, false);
                System.Array.Copy(c.Memory, other, other.Length);
                s.Clear();
                for (int i = 0; i < 60000 && !s.Halted; i++)
                {
                    if (i % 300 == 0) { c.Tick(); other[Isa.Timer]++; }
                    c.StepInstruction();
                    Interpreter.Step(s, other);
                    if (i % 16 != 0) continue;
                    Gates.Save(t);
                    var difference = Difference(s, t);
                    if (difference != null) Assert.Fail($"{program.Name}, instruction {i}: {difference}");
                }
                CollectionAssert.AreEqual(other, c.Memory, program.Name);
            }
        }

        [Test]
        public void SortingSortsAndDrawsItsBars()
        {
            var c = Load(Programs.Sorting, true);
            Assert.IsTrue(Until(c, () => c.Halted, 2_000_000), "finishes");
            var values = new List<int>();
            for (int i = 0; i < 64; i++) values.Add(c.Memory[0x800 + i]);
            CollectionAssert.IsOrdered(values);
            Assert.Greater(values[63] - values[0], 30);
            for (int x = 0; x < 64; x++)
            for (int y = 0; y < 48; y++)
                Assert.AreEqual(y >= 48 - values[x] ? 3 : 0, c.Pixel(x, y), $"pixel {x},{y}");
            Debug.Log($"[HC] Sorting: {c.Instructions:N0} instructions");
        }

        [Test]
        public void FractalMatchesTheSameArithmeticInCSharp()
        {
            var c = Load(Programs.Fractal, true);
            Assert.IsTrue(Until(c, () => c.Halted, 5_000_000), "finishes");
            var shades = new int[4];
            for (int y = 0; y < 48; y++)
            for (int x = 0; x < 64; x++)
            {
                int cx = -563 + 12 * x, cy = -282 + 12 * y, a = 0, b = 0, turns = 0;
                for (; turns < 24; turns++)
                {
                    int aa = a * a >> 8, bb = b * b >> 8;
                    if (aa + bb > 1024) break;
                    b = (a * b >> 8) * 2 + cy;
                    a = aa - bb + cx;
                }
                int shade = turns == 24 ? 0 : turns < 3 ? 1 : turns < 5 ? 2 : 3;
                shades[shade]++;
                Assert.AreEqual(shade, c.Pixel(x, y), $"pixel {x},{y}");
            }
            foreach (int n in shades) Assert.Greater(n, 100, "all four shades show");
            Debug.Log($"[HC] Fractal: {c.Instructions:N0} instructions");
        }

        [Test]
        public void HelloWritesItsWords()
        {
            var c = Load(Programs.Hello, true);
            Assert.IsTrue(Until(c, () => c.Halted, 500_000), "finishes");
            var want = new int[64, 48];
            int font = c.Program.Symbols["font"];
            void Write(string text, int left, int top, int size, int ink)
            {
                foreach (char letter in text)
                {
                    int glyph = c.Memory[font + letter - 'A'];
                    for (int gy = 0; gy < 5; gy++)
                    for (int gx = 0; gx < 3; gx++)
                        if ((glyph >> (14 - gy * 3 - gx) & 1) != 0)
                            for (int y = 0; y < size; y++)
                            for (int x = 0; x < size; x++)
                                want[left + gx * size + x, top + gy * size + y] = ink;
                    left += 4 * size;
                }
            }
            Write("HELLO", 4, 4, 3, 3);
            Write("FROM", 17, 24, 2, 1);
            Write("NAND", 17, 36, 2, 2);
            for (int y = 0; y < 48; y++)
            for (int x = 0; x < 64; x++)
                Assert.AreEqual(want[x, y], c.Pixel(x, y), $"pixel {x},{y}");
            Debug.Log($"[HC] Hello: {c.Instructions:N0} instructions");
        }

        [Test]
        public void SerpentPlaysAloneAndEats()
        {
            var c = Load(Programs.Serpent, true);
            Assert.IsTrue(Until(c, () => Variable(c, "SCORE") >= 8, 4_000_000), "the attract mode finds food");
            Assert.AreEqual(0, Variable(c, "MANUAL"));
            Assert.AreEqual(0, Variable(c, "DEATHS"));
            int body = 0;
            for (int i = 0; i < 768; i++) if (c.Memory[0x800 + i] == 1) body++;
            Assert.AreEqual(5 + Variable(c, "SCORE"), body, "one cell longer per bite");
        }

        [Test]
        public void SerpentDiesWhenItBitesItself()
        {
            var c = Load(Programs.Serpent, false);
            Assert.IsTrue(Until(c, () => c.PC == c.Program.Symbols["main"], 100_000), "starts");
            int Moves() => Variable(c, "X") * 100 + Variable(c, "Y");
            // Down, left, up: the fourth cell of a five-cell body is in the way
            foreach (int key in new[] { 2, 4, 1 })
            {
                Assert.AreEqual(0, Variable(c, "DEATHS"), "still alive");
                int before = Moves();
                c.Memory[Isa.Keys] = (ushort)key;
                Until(c, () => Moves() != before || Variable(c, "DEATHS") > 0, 100_000, 100);
            }
            Assert.IsTrue(Until(c, () => Variable(c, "DEATHS") == 1, 20_000, 100));
            Assert.AreEqual(1, Variable(c, "MANUAL"));
        }

        [Test]
        public void RallyBreaksBricksAloneAndMissesWhenNobodyMoves()
        {
            var c = Load(Programs.Rally, true);
            Assert.IsTrue(Until(c, () => Variable(c, "SCORE") >= 20, 4_000_000), "breaks bricks");
            Assert.AreEqual(0, Variable(c, "MISSES"), "the attract mode does not miss");
            // Counts are only in step between one move and the next
            while (c.PC != c.Program.Symbols["main"]) c.StepInstruction();
            int alive = 0;
            for (int i = 0; i < 32; i++) alive += c.Memory[0xA00 + i];
            Assert.AreEqual(Variable(c, "LEFT"), alive);

            // Taking over and then leaving the paddle at one side loses balls
            c.Memory[Isa.Keys] = 4;
            Assert.IsTrue(Until(c, () => Variable(c, "MANUAL") == 1 && Variable(c, "PX") == 0, 100_000));
            Assert.AreEqual(1, Variable(c, "MANUAL"));
            c.Memory[Isa.Keys] = 0;
            Assert.IsTrue(Until(c, () => Variable(c, "MISSES") >= 1, 2_000_000), "a ball gets past");
        }

        [Test]
        public void BreakpointsStopAndPhasesAddUpToAnInstruction()
        {
            var c = Load("LET R1, 100\nKEEP R1, [R1]\nFETCH R2, [R1]\nSTOP", false);
            c.Breakpoints.Add(2);
            c.Run(100, 1);
            Assert.IsTrue(c.AtBreakpoint);
            Assert.AreEqual(2, c.PC);
            c.StepPhase();
            Assert.AreEqual(1, c.Phase);
            c.StepPhase();
            Assert.AreEqual(2, c.Phase, "a load has a third phase");
            c.StepPhase();
            Assert.AreEqual(0, c.Phase);
            Assert.AreEqual(100, c.Register(2));
            c.Run(100, 1);
            Assert.IsTrue(c.Halted);
            Assert.AreEqual(4, c.Instructions);
        }

        [Test]
        public void RunningMakesNoGarbage()
        {
            foreach (bool turbo in new[] { false, true })
            {
                var c = Load(Programs.Serpent, turbo);
                c.Breakpoints.Add(4000);
                c.Run(2000, 1);
                System.Action run = () =>
                {
                    c.Tick();
                    c.Run(2000, 1);
                };
                run();
                Assert.That(() => run(), Is.Not.AllocatingGCMemory(), turbo ? "interpreter" : "gates");
            }
        }

        [Test]
        public void MeasuredSpeed()
        {
            foreach (bool turbo in new[] { false, true })
            {
                var c = Load(Programs.Serpent, turbo);
                Until(c, () => false, 20000);
                long before = c.Instructions, evaluated = Gates.Net.Evaluated;
                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 500)
                {
                    c.Tick();
                    c.Run(turbo ? 100000 : 700, 1);
                }
                long n = c.Instructions - before;
                double rate = n / watch.Elapsed.TotalSeconds;
                Debug.Log($"[HC] editor {(turbo ? "interpreter" : "gates")}: {rate:N0} instructions per second" +
                          (turbo ? "" : $", {(Gates.Net.Evaluated - evaluated) / (double)n:N0} gates evaluated per instruction"));
                Assert.Greater(rate, turbo ? 1_000_000 : 3_000);
            }
        }
    }
}
