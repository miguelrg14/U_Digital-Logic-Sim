// Miguel Rodríguez Gallego
namespace LogicSim.HomeComputer
{
    /// <summary> Everything the processor remembers: what its flip-flops hold </summary>
    public sealed class ProcessorState
    {
        public readonly ushort[] R = new ushort[Isa.Registers];
        public ushort PC, IR, MAR;
        public bool Z, N, C, V, Halted;

        public void Clear()
        {
            System.Array.Clear(R, 0, R.Length);
            PC = IR = MAR = 0;
            Z = N = C = V = Halted = false;
        }

        public void CopyFrom(ProcessorState o)
        {
            System.Array.Copy(o.R, R, R.Length);
            PC = o.PC; IR = o.IR; MAR = o.MAR;
            Z = o.Z; N = o.N; C = o.C; V = o.V; Halted = o.Halted;
        }
    }

    /// <summary> The processor as a few lines of C#: what the gates must do, one whole instruction at a time </summary>
    public static class Interpreter
    {
        public static int Alu(ProcessorState s, int fn, int a, int b)
        {
            int r;
            bool c = false, v = false;
            switch (fn)
            {
                case Isa.FnSum:
                    r = a + b;
                    c = r > 0xFFFF;
                    v = (~(a ^ b) & (a ^ r) & 0x8000) != 0;
                    break;
                case Isa.FnTake:
                    r = a - b;
                    c = a < b;
                    v = ((a ^ b) & (a ^ r) & 0x8000) != 0;
                    break;
                case Isa.FnBoth: r = a & b; break;
                case Isa.FnEither: r = a | b; break;
                case Isa.FnDiffer: r = a ^ b; break;
                case Isa.FnUp: r = a << (b & 15); break;
                case Isa.FnDown: r = a >> (b & 15); break;
                default: r = (short)a * (short)b >> 8; break;
            }
            r &= 0xFFFF;
            s.Z = r == 0;
            s.N = (r & 0x8000) != 0;
            s.C = c;
            s.V = v;
            return r;
        }

        static bool Holds(ProcessorState s, int condition)
        {
            switch (condition)
            {
                case 0: return true;
                case 1: return s.Z;
                case 2: return !s.Z;
                case 3: return s.N != s.V;
                case 4: return s.N == s.V;
                case 5: return s.C;
                case 6: return !s.C;
                default: return false;
            }
        }

        /// <summary> Runs the instruction at PC; returns the address written, or -1 </summary>
        public static int Step(ProcessorState s, ushort[] memory)
        {
            if (s.Halted) return -1;
            int word = memory[s.PC & Isa.AddressMask];
            s.IR = (ushort)word;
            s.PC++;
            var r = s.R;
            int op = word >> 12, d = word >> 9 & 7, a = word >> 6 & 7, b = word >> 3 & 7;
            int n = Isa.SignExtend(word & 63, 6) & 0xFFFF;
            switch (op)
            {
                case Isa.Math: r[d] = (ushort)Alu(s, word & 7, r[a], r[b]); break;
                case Isa.SumNumber: r[d] = (ushort)Alu(s, Isa.FnSum, r[a], n); break;
                case Isa.Let: r[d] = (ushort)(word & 255); break;
                case Isa.High: r[d] = (ushort)((word & 255) << 8 | (r[d] & 255)); break;
                case Isa.Fetch:
                    s.MAR = (ushort)(r[a] + n);
                    r[d] = memory[s.MAR & Isa.AddressMask];
                    break;
                case Isa.Keep:
                    s.MAR = (ushort)(r[a] + n);
                    memory[s.MAR & Isa.AddressMask] = r[d];
                    return s.MAR & Isa.AddressMask;
                case Isa.Go:
                    if (Holds(s, d)) s.PC = (ushort)(s.PC + Isa.SignExtend(word & 511, 9));
                    break;
                case Isa.Visit:
                    r[Isa.Link] = s.PC;
                    s.PC = (ushort)(word & 0xFFF);
                    break;
                case Isa.Back: s.PC = r[a]; break;
                case Isa.Weigh: Alu(s, Isa.FnTake, r[a], r[b]); break;
                case Isa.WeighNumber: Alu(s, Isa.FnTake, r[a], n); break;
                case Isa.Slide: r[d] = (ushort)Alu(s, (word & 16) != 0 ? Isa.FnDown : Isa.FnUp, r[a], word & 15); break;
                case Isa.Stop: s.Halted = true; break;
            }
            return -1;
        }
    }
}
