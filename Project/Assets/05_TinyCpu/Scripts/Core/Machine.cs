// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.CustomChips;
using LogicSim.Memory;

namespace LogicSim.TinyCpu
{
    /// <summary>
    ///     Runs a program on the gate-level COMPUTER: each cycle puts ROM[pc] on the instruction pins, lets the
    ///     logic settle, then clocks it. The reference emulator runs alongside, and every register and every byte
    ///     of RAM is compared after every cycle
    /// </summary>
    public sealed class Machine
    {
        const int Settling = 5000;
        public readonly Compiled Chip;
        public readonly Program Program;
        public readonly Emulator Reference = new Emulator();
        readonly string[] wordPaths = new string[Assembler.RamSize];

        public long Cycles;
        public int LastCycleTicks, MaxCycleTicks, LastWrite = -1;
        public long LastCycleEvents;
        public bool Halted;
        public string Mismatch;

        public Machine(ChipLibrary library, Program program)
        {
            Program = program;
            Chip = library.Compile(CpuChips.Computer);
            var computer = library.Get(CpuChips.Computer);
            int ram = computer.Parts.Find(p => p.Chip == MemoryChips.Ram64).Id;
            var banks = new List<int>();
            foreach (var p in library.Get(MemoryChips.Ram64).Parts)
                if (p.Chip == MemoryChips.Ram8)
                    banks.Add(p.Id);
            var registers = new List<int>();
            foreach (var p in library.Get(MemoryChips.Ram8).Parts)
                if (p.Chip == MemoryChips.Register)
                    registers.Add(p.Id);
            for (int w = 0; w < Assembler.RamSize; w++) wordPaths[w] = $"{ram}/{banks[w >> 3]}/{registers[w & 7]}";
            Reset();
        }

        int Read(int first) => (int)Chip.Circuit.Read(new System.ArraySegment<int>(Chip.Outputs, first, 8));
        public int Pc => Read(CpuChips.OutPc);
        public int A => Read(CpuChips.OutA);
        public int D => Read(CpuChips.OutD);

        public int Ram(int address)
        {
            var nets = Chip.Nested[wordPaths[address]];
            int v = 0;
            for (int i = 0; i < nets.Length; i++)
                if (Chip.Circuit[nets[i]])
                    v |= 1 << i;
            return v;
        }

        public ushort Instruction => Pc < Program.Code.Count ? Program.Code[Pc] : (ushort)0;

        void Pin(int input, bool value) => Chip.Circuit.Set(Chip.Inputs[input], value);

        void Clock()
        {
            Pin(CpuChips.Clock, true);
            Chip.Circuit.Settle(Settling);
            Pin(CpuChips.Clock, false);
            Chip.Circuit.Settle(Settling);
        }

        /// <summary> PC back to 0. A, D and RAM keep whatever they held, as in Hack; the emulator copies them </summary>
        public void Reset()
        {
            Pin(CpuChips.Reset, true);
            // Let reset reach the counter's flip-flops before the clock rises: set on the same tick, the edge
            // would still catch pc + 1 in the master latches (a setup-time violation)
            Chip.Circuit.Settle(Settling);
            Clock();
            Pin(CpuChips.Reset, false);
            Chip.Circuit.Settle(Settling);
            Reference.A = A;
            Reference.D = D;
            Reference.Pc = Pc;
            for (int a = 0; a < Assembler.RamSize; a++) Reference.Ram[a] = Ram(a);
            Cycles = 0;
            Halted = false;
            Mismatch = null;
            LastWrite = -1;
        }

        /// <summary> One instruction: fetch, settle, clock. Returns false once the program has halted </summary>
        public bool Step()
        {
            if (Halted) return false;
            var c = Chip.Circuit;
            long t0 = c.Time, e0 = c.EventsApplied;
            int pc = Pc;
            ushort instruction = Instruction;
            Chip.Circuit.Write(new System.ArraySegment<int>(Chip.Inputs, 0, CpuChips.InstructionBits), instruction);
            c.Settle(Settling);
            Clock();
            LastCycleTicks = (int)(c.Time - t0);
            if (LastCycleTicks > MaxCycleTicks) MaxCycleTicks = LastCycleTicks;
            LastCycleEvents = c.EventsApplied - e0;
            Cycles++;

            int writeTo = (instruction & 0x8000) != 0 && (instruction & 1 << 3) != 0 ? Reference.A % Assembler.RamSize : -1;
            Reference.Step(instruction);
            LastWrite = writeTo;
            if (Mismatch == null)
            {
                if (A != Reference.A || D != Reference.D || Pc != Reference.Pc)
                    Mismatch = $"cycle {Cycles}: gates A={A} D={D} PC={Pc}, emulator A={Reference.A} D={Reference.D} PC={Reference.Pc}";
                else
                    for (int a = 0; a < Assembler.RamSize; a++)
                        if (Ram(a) != Reference.Ram[a])
                        {
                            Mismatch = $"cycle {Cycles}: RAM[{a}] is {Ram(a)} in gates, {Reference.Ram[a]} in the emulator";
                            break;
                        }
            }
            // These programs stop in a loop of two: @END, then a jump back to it
            if (Pc >= Program.Code.Count || Pc == pc - 1 && Program.Code[Pc] == Pc && (instruction & 7) == 7) Halted = true;
            return !Halted;
        }
    }
}
