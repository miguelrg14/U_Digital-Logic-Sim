// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.CustomChips;
using P = LogicSim.HomeComputer.ProcessorChips;

namespace LogicSim.HomeComputer
{
    /// <summary>
    ///     The processor as gates: the compiled logic plus its flip-flops. A clock phase lets the logic settle,
    ///     gives it the word the address bus asks for, settles again, stores if the write line is up and then
    ///     copies every next-state bit into its flip-flop at once
    /// </summary>
    public sealed class GateProcessor
    {
        public readonly ChipLibrary Library;
        public readonly GateNet Net;
        public const int FlipFlops = P.StateBits;
        readonly ulong[] latched = new ulong[P.StateBits];

        public GateProcessor()
        {
            Library = P.Build();
            Net = new GateNet(Library, P.Processor);
            Net.Evaluate();
        }

        public int Nands => Net.Gates;

        ulong this[int stateBit]
        {
            get => Net.Values[Net.Inputs[stateBit]];
            set => Net.Values[Net.Inputs[stateBit]] = value;
        }

        /// <summary> Execute or memory flip-flop set: an instruction is half done </summary>
        public bool Between => ((this[P.StateExecute] | this[P.StateMemory]) & 1) != 0;
        public int Phase => (this[P.StateMemory] & 1) != 0 ? 2 : (this[P.StateExecute] & 1) != 0 ? 1 : 0;
        public bool Halted => (this[P.StateHalted] & 1) != 0;
        public int PC => Net.Read(Net.Inputs, P.StatePC, 16);
        public int Register(int r) => Net.Read(Net.Inputs, P.StateR + r * 16, 16);
        public int Field(int from, int bits) => Net.Read(Net.Inputs, from, bits);

        // The blocks whose outputs a fetch or a memory cycle latches. In the other blocks nothing is stored, so
        // there is no point in working them out: in a fetch not even the registers are clocked (no write is possible)
        const int FetchBlocks = 1 << P.Decode | 1 << P.Branch | 1 << P.Sequencer;
        const int MemoryBlocks = FetchBlocks | 1 << P.Result | 1 << P.RegisterWrite;

        /// <summary> Lets the logic settle on what the flip-flops hold now, with the memory word it asks for </summary>
        public int Settle(ushort[] memory, int blocks = -1)
        {
            Net.Evaluate(blocks);
            int address = Net.Read(Net.Outputs, P.OutAddress, 16) & Isa.AddressMask;
            ushort word = memory[address];
            var v = Net.Values;
            var inputs = Net.Inputs;
            for (int i = 0; i < 16; i++) v[inputs[P.InData + i]] = (word >> i & 1) != 0 ? ulong.MaxValue : 0;
            Net.Evaluate(blocks);
            return address;
        }

        /// <summary> One clock phase of a single machine; returns the address written, or -1 </summary>
        public int Clock(ushort[] memory)
        {
            int phase = Phase;
            int address = Settle(memory, phase == 0 ? FetchBlocks : phase == 2 ? MemoryBlocks : -1);
            int written = -1;
            if (Net.Bit(Net.Outputs[P.OutWrite]))
            {
                memory[address] = (ushort)Net.Read(Net.Outputs, P.OutData, 16);
                written = address;
            }
            // A fetch cannot write a register, so their clock is held
            Latch(phase == 0 ? P.StatePC : 0);
            return written;
        }

        void Latch(int from = 0)
        {
            var v = Net.Values;
            var inputs = Net.Inputs;
            var outputs = Net.Outputs;
            for (int i = from; i < latched.Length; i++) latched[i] = v[outputs[i]];
            for (int i = from; i < latched.Length; i++) v[inputs[i]] = latched[i];
        }

        /// <summary> The phases of one instruction; returns the address written, or -1 </summary>
        public int Step(ushort[] memory)
        {
            int written = -1;
            do
            {
                int w = Clock(memory);
                if (w >= 0) written = w;
            } while (Between);
            return written;
        }

        /// <summary> One instruction on each of the 64 lanes, each with a memory of its own </summary>
        public void StepLanes(IReadOnlyList<ushort[]> memories)
        {
            var v = Net.Values;
            var address = new int[64];
            // Three phases cover every instruction; a lane already done waits for the others
            var done = new bool[64];
            var keep = new ulong[P.StateBits];
            ulong finished = 0;
            for (int phase = 0; phase < 3; phase++)
            {
                Net.Evaluate();
                for (int lane = 0; lane < memories.Count; lane++) address[lane] = Net.Read(Net.Outputs, P.OutAddress, 16, lane) & Isa.AddressMask;
                for (int i = 0; i < 16; i++)
                {
                    ulong bits = 0;
                    for (int lane = 0; lane < memories.Count; lane++) bits |= (ulong)(memories[lane][address[lane]] >> i & 1) << lane;
                    v[Net.Inputs[P.InData + i]] = bits;
                }
                Net.Evaluate();
                ulong write = v[Net.Outputs[P.OutWrite]] & ~finished;
                for (int lane = 0; lane < memories.Count; lane++)
                    if ((write >> lane & 1) != 0)
                        memories[lane][address[lane]] = (ushort)Net.Read(Net.Outputs, P.OutData, 16, lane);
                for (int i = 0; i < keep.Length; i++) keep[i] = this[i];
                Latch();
                for (int i = 0; i < keep.Length; i++) this[i] = this[i] & ~finished | keep[i] & finished;
                finished |= ~(this[P.StateExecute] | this[P.StateMemory]);
            }
        }

        public void Load(ProcessorState s, int lane)
        {
            ulong bit = 1UL << lane;
            void Put(int at, int value, int bits)
            {
                for (int i = 0; i < bits; i++) this[at + i] = (value >> i & 1) != 0 ? this[at + i] | bit : this[at + i] & ~bit;
            }
            for (int r = 0; r < Isa.Registers; r++) Put(P.StateR + r * 16, s.R[r], 16);
            Put(P.StatePC, s.PC, 16);
            Put(P.StateIR, s.IR, 16);
            Put(P.StateMAR, s.MAR, 16);
            Put(P.StateZ, (s.Z ? 1 : 0) | (s.N ? 2 : 0) | (s.C ? 4 : 0) | (s.V ? 8 : 0), 4);
            Put(P.StateExecute, 0, 2);
            Put(P.StateHalted, s.Halted ? 1 : 0, 1);
        }

        /// <summary> The same state on all 64 lanes, as a single machine uses it </summary>
        public void Load(ProcessorState s)
        {
            Load(s, 0);
            for (int i = 0; i < P.StateBits; i++) this[i] = (this[i] & 1) != 0 ? ulong.MaxValue : 0;
        }

        public void Save(ProcessorState s, int lane = 0)
        {
            int Get(int at, int bits) => Net.Read(Net.Inputs, at, bits, lane);
            for (int r = 0; r < Isa.Registers; r++) s.R[r] = (ushort)Get(P.StateR + r * 16, 16);
            s.PC = (ushort)Get(P.StatePC, 16);
            s.IR = (ushort)Get(P.StateIR, 16);
            s.MAR = (ushort)Get(P.StateMAR, 16);
            int flags = Get(P.StateZ, 4);
            s.Z = (flags & 1) != 0;
            s.N = (flags & 2) != 0;
            s.C = (flags & 4) != 0;
            s.V = (flags & 8) != 0;
            s.Halted = Get(P.StateHalted, 1) != 0;
        }
    }
}
