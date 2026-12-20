// Miguel Rodríguez Gallego
using LogicSim.Arithmetic;
using LogicSim.CustomChips;
using LogicSim.Memory;
using UnityEngine;

namespace LogicSim.TinyCpu
{
    /// <summary>
    ///     An 8-bit computer in the spirit of Nand2Tetris's Hack, all of it chips from the earlier demos down to
    ///     NAND. Instructions are 16 bits and come from a ROM outside the chip; data is 8 bits. Registers A and D,
    ///     a program counter, the lookahead ALU of 03 and the RAM64 of 04
    /// </summary>
    public static class CpuChips
    {
        public const string Inc8 = "INC8", Mux8Bus = "MUX8 BUS", Counter = "PC", Cpu = "CPU", Computer = "COMPUTER";
        const int Bits = 8;

        // CPU pins
        public const int InstructionBits = 16;
        /// <summary> CPU inputs: inM0–7, i0–i15, reset, clk. Outputs: outM0–7, writeM, addressM0–7, pc0–7, d0–7 </summary>
        public const int CpuOutM = 0, CpuWriteM = 8, CpuAddress = 9, CpuPc = 17, CpuD = 25;

        /// <summary> COMPUTER inputs: i0–i15, reset, clk. Outputs: pc0–7, a0–7, d0–7 </summary>
        public const int Reset = 16, Clock = 17, OutPc = 0, OutA = 8, OutD = 16;

        static string[] Bus(string name, int n) => ArithmeticChips.Bus(name, n);
        static string[] Concat(params string[][] parts) => ArithmeticChips.Concat(parts);

        public static ChipLibrary Build()
        {
            var lib = MemoryChips.Build();
            AddTo(lib);
            return lib;
        }

        public static void AddTo(ChipLibrary lib)
        {
            // INC8: eight half adders in a chain, the first one adding a constant 1 (a NOT with nothing wired in)
            var inc = new Builder(Inc8, new Color32(200, 120, 80, 255), Bus("in", Bits), Bus("out", Bits));
            var w = new Wiring(inc);
            var carry = w.Part("NOT");
            for (int i = 0; i < Bits; i++)
            {
                var half = w.Part("HALF ADDER", Sig.In(i), carry);
                w.Out(half, i);
                carry = half.Output(1);
            }
            lib.Define(inc.D);

            // MUX8 BUS: sel ? b : a, eight bits wide
            var mux = new Builder(Mux8Bus, new Color32(90, 150, 160, 255), Concat(Bus("a", Bits), Bus("b", Bits), new[] { "sel" }), Bus("out", Bits));
            w = new Wiring(mux);
            for (int i = 0; i < Bits; i++) w.Out(w.Part(ArithmeticChips.Mux, Sig.In(i), Sig.In(Bits + i), Sig.In(2 * Bits)), i);
            lib.Define(mux.D);

            // PC: next = reset ? 0 : load ? in : inc ? pc + 1 : pc, taken on the rising clock edge
            var pc = new Builder(Counter, new Color32(210, 160, 70, 255), Concat(Bus("in", Bits), new[] { "load", "inc", "reset", "clk" }), Bus("out", Bits));
            w = new Wiring(pc);
            var keep = w.Part("NOT", Sig.In(Bits + 2));
            var flipFlops = new Sig[Bits];
            var plusOne = w.Part(Inc8);
            var stepped = w.Part(Mux8Bus);
            var loaded = w.Part(Mux8Bus);
            for (int i = 0; i < Bits; i++)
            {
                flipFlops[i] = w.Part(MemoryChips.FlipFlop, w.Part("AND", loaded.Output(i), keep), Sig.In(Bits + 3));
                w.Out(flipFlops[i], i);
                w.Into(flipFlops[i], plusOne, i);
                w.Into(flipFlops[i], stepped, i);
                w.Into(plusOne.Output(i), stepped, Bits + i);
                w.Into(stepped.Output(i), loaded, i);
                w.Into(Sig.In(i), loaded, Bits + i);
            }
            w.Into(Sig.In(Bits + 1), stepped, 2 * Bits);
            w.Into(Sig.In(Bits), loaded, 2 * Bits);
            lib.Define(pc.D);

            lib.Define(BuildCpu());

            // COMPUTER: the CPU and 64 bytes of RAM; instructions come in from outside, the ROM
            var computer = new Builder(Computer, new Color32(120, 90, 200, 255), Concat(Bus("i", InstructionBits), new[] { "reset", "clk" }),
                Concat(Bus("pc", Bits), Bus("a", Bits), Bus("d", Bits)));
            w = new Wiring(computer);
            var cpu = w.Part(Cpu);
            var ram = w.Part(MemoryChips.Ram64);
            for (int i = 0; i < Bits; i++)
            {
                w.Into(ram.Output(i), cpu, i);
                w.Into(cpu.Output(CpuOutM + i), ram, i);
            }
            for (int i = 0; i < InstructionBits; i++) w.Into(Sig.In(i), cpu, Bits + i);
            w.Into(Sig.In(Reset), cpu, Bits + InstructionBits);
            w.Into(Sig.In(Clock), cpu, Bits + InstructionBits + 1);
            for (int a = 0; a < 6; a++) w.Into(cpu.Output(CpuAddress + a), ram, Bits + a);
            w.Into(cpu.Output(CpuWriteM), ram, Bits + 6);
            w.Into(Sig.In(Clock), ram, Bits + 7);
            for (int i = 0; i < Bits; i++)
            {
                w.Out(cpu.Output(CpuPc + i), OutPc + i);
                w.Out(cpu.Output(CpuAddress + i), OutA + i);
                w.Out(cpu.Output(CpuD + i), OutD + i);
            }
            lib.Define(computer.D);
        }

        /// <summary>
        ///     Instruction bit 15 tells an A-instruction (0: load the low 8 bits into A) from a C-instruction (1).
        ///     A C-instruction computes x = D and y = A, or RAM[A] if bit 12 is set, through the ALU with control
        ///     bits 11–6, stores the result in A, D and/or RAM[A] (bits 5, 4, 3) and jumps to A if the result is
        ///     negative, zero or positive (bits 2, 1, 0) as asked
        /// </summary>
        static ChipDefinition BuildCpu()
        {
            int inM = 0, instr = Bits, reset = Bits + InstructionBits, clk = reset + 1;
            Sig I(int bit) => Sig.In(instr + bit);
            var cpu = new Builder(Cpu, new Color32(150, 80, 170, 255), Concat(Bus("inM", Bits), Bus("i", InstructionBits), new[] { "reset", "clk" }),
                Concat(Bus("outM", Bits), new[] { "writeM" }, Bus("addressM", Bits), Bus("pc", Bits), Bus("d", Bits)));
            var w = new Wiring(cpu);
            var isA = w.Part("NOT", I(15));
            var alu = w.Part(ArithmeticChips.AluLookahead);
            var aIn = w.Part(Mux8Bus);
            var aReg = w.Part(MemoryChips.Register);
            var dReg = w.Part(MemoryChips.Register);
            var y = w.Part(Mux8Bus);
            for (int i = 0; i < Bits; i++)
            {
                // A takes the instruction's constant, or the ALU's result for a C-instruction
                w.Into(I(i), aIn, i);
                w.Into(alu.Output(i), aIn, Bits + i);
                w.Into(aIn.Output(i), aReg, i);
                // The ALU: x = D, y = A or M
                w.Into(dReg.Output(i), alu, i);
                w.Into(aReg.Output(i), y, i);
                w.Into(Sig.In(inM + i), y, Bits + i);
                w.Into(y.Output(i), alu, Bits + i);
                w.Into(alu.Output(i), dReg, i);
                w.Out(alu.Output(i), CpuOutM + i);
                w.Out(aReg.Output(i), CpuAddress + i);
                w.Out(dReg.Output(i), CpuD + i);
            }
            w.Into(I(15), aIn, 2 * Bits);
            w.Into(I(12), y, 2 * Bits);
            for (int c = 0; c < 6; c++) w.Into(I(11 - c), alu, 2 * Bits + c);

            var isC = I(15);
            w.Into(w.Part("OR", isA, w.Part("AND", isC, I(5))), aReg, Bits);
            w.Into(Sig.In(clk), aReg, Bits + 1);
            w.Into(w.Part("AND", isC, I(4)), dReg, Bits);
            w.Into(Sig.In(clk), dReg, Bits + 1);
            w.Out(w.Part("AND", isC, I(3)), CpuWriteM);

            // Jump if the result is < 0 and bit 2 is set, = 0 and bit 1, > 0 and bit 0
            var negative = alu.Output(ArithmeticChips.Negative);
            var zero = alu.Output(ArithmeticChips.Zero);
            var below = w.Part("AND", I(2), negative);
            var equal = w.Part("AND", I(1), zero);
            var above = w.Part("AND", I(0), w.Part("NOT", w.Part("OR", negative, zero)));
            var jump = w.Part("AND", isC, w.Part("OR", w.Part("OR", below, equal), above));

            var pc = w.Part(Counter);
            for (int i = 0; i < Bits; i++)
            {
                w.Into(aReg.Output(i), pc, i);
                w.Out(pc.Output(i), CpuPc + i);
            }
            w.Into(jump, pc, Bits);
            w.Into(w.Part("NOT"), pc, Bits + 1); // always count
            w.Into(Sig.In(reset), pc, Bits + 2);
            w.Into(Sig.In(clk), pc, Bits + 3);
            return cpu.D;
        }
    }
}
