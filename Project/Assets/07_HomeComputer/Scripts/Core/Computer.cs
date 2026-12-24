// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;

namespace LogicSim.HomeComputer
{
    /// <summary>
    ///     The whole machine: memory, the processor and what runs it. It runs on the gates; in turbo the plain
    ///     interpreter takes the processor's state over, and hands it back afterwards
    /// </summary>
    public sealed class Computer
    {
        public readonly ushort[] Memory = new ushort[Isa.MemorySize];
        public readonly GateProcessor Gates;
        public readonly HashSet<int> Breakpoints = new HashSet<int>();
        readonly ProcessorState state = new ProcessorState();
        readonly Stopwatch watch = new Stopwatch();

        public Assembly Program { get; private set; }
        public bool Turbo { get; private set; }
        public long Instructions { get; private set; }
        public int LastWrite { get; private set; } = -1;
        public bool AtBreakpoint { get; private set; }

        public Computer(GateProcessor gates = null) => Gates = gates ?? new GateProcessor();

        public void Load(Assembly program)
        {
            Program = program;
            Breakpoints.Clear();
            Reset();
        }

        /// <summary> Memory back to the program alone and every flip-flop at zero </summary>
        public void Reset()
        {
            System.Array.Clear(Memory, 0, Memory.Length);
            for (int i = 0; i < Program.Words.Count; i++) Memory[i] = Program.Words[i];
            state.Clear();
            Gates.Load(state);
            Instructions = 0;
            LastWrite = -1;
            AtBreakpoint = false;
        }

        public void SetTurbo(bool turbo)
        {
            if (turbo == Turbo) return;
            if (turbo)
            {
                FinishInstruction();
                Gates.Save(state);
            }
            else Gates.Load(state);
            Turbo = turbo;
        }

        /// <summary> In turbo the gates stand still: this shows them what the interpreter has </summary>
        public void ShowOnGates()
        {
            if (!Turbo) return;
            Gates.Load(state);
            Gates.Settle(Memory);
        }

        public int PC => Turbo ? state.PC : Gates.PC;
        public bool Halted => Turbo ? state.Halted : Gates.Halted;
        public int Register(int r) => Turbo ? state.R[r] : Gates.Register(r);
        public int Phase => Turbo ? 0 : Gates.Phase;

        public void Snapshot(ProcessorState into)
        {
            if (Turbo) into.CopyFrom(state);
            else Gates.Save(into);
        }

        /// <summary> One clock phase, on the gates </summary>
        public void StepPhase()
        {
            SetTurbo(false);
            if (Gates.Halted) return;
            int w = Gates.Clock(Memory);
            if (w >= 0) LastWrite = w;
            if (!Gates.Between) Instructions++;
        }

        void FinishInstruction()
        {
            while (!Turbo && Gates.Between) StepPhase();
        }

        public void StepInstruction()
        {
            if (Halted) return;
            int w;
            if (Turbo) w = Interpreter.Step(state, Memory);
            else if (Gates.Between)
            {
                FinishInstruction();
                return;
            }
            else w = Gates.Step(Memory);
            if (w >= 0) LastWrite = w;
            Instructions++;
        }

        /// <summary>
        ///     Runs up to <paramref name="instructions"/> of them, giving up after <paramref name="seconds"/>: a slow
        ///     computer makes the machine slow, not the picture. Returns how many ran
        /// </summary>
        public int Run(int instructions, double seconds)
        {
            AtBreakpoint = false;
            watch.Restart();
            long limit = (long)(seconds * Stopwatch.Frequency);
            int batch = Turbo ? 1024 : 16;
            int done = 0;
            while (done < instructions && !Halted)
            {
                StepInstruction();
                done++;
                if (Breakpoints.Count > 0 && Breakpoints.Contains(PC))
                {
                    AtBreakpoint = true;
                    break;
                }
                if (done % batch == 0 && watch.ElapsedTicks > limit) break;
            }
            return done;
        }

        public void Tick() => Memory[Isa.Timer]++;

        public int Pixel(int x, int y) => Memory[Isa.Picture + y * (Isa.Width / 8) + x / 8] >> (x % 8 * 2) & 3;
    }
}
