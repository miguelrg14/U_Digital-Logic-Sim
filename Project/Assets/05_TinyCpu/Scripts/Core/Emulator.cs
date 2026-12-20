// Miguel Rodríguez Gallego
using LogicSim.Arithmetic;

namespace LogicSim.TinyCpu
{
    /// <summary> The same computer as a few lines of C#: what the gates are checked against, cycle by cycle </summary>
    public sealed class Emulator
    {
        public int A, D, Pc;
        public readonly int[] Ram = new int[Assembler.RamSize];
        public long Cycles;

        public void Step(ushort instruction)
        {
            Cycles++;
            if ((instruction & 0x8000) == 0)
            {
                A = instruction & 0xFF;
                Pc = (Pc + 1) & 0xFF;
                return;
            }
            int controls = 0;
            for (int i = 0; i < 6; i++)
                if ((instruction >> (11 - i) & 1) != 0)
                    controls |= 1 << i;
            int y = (instruction & 1 << 12) != 0 ? Ram[A % Assembler.RamSize] : A;
            var (result, zero, negative) = AluReference.Compute(D, y, controls);
            bool jump = (instruction & 4) != 0 && negative || (instruction & 2) != 0 && zero || (instruction & 1) != 0 && !negative && !zero;
            int address = A;
            if ((instruction & 1 << 3) != 0) Ram[address % Assembler.RamSize] = result;
            if ((instruction & 1 << 5) != 0) A = result;
            if ((instruction & 1 << 4) != 0) D = result;
            Pc = jump ? address : (Pc + 1) & 0xFF;
        }
    }
}
