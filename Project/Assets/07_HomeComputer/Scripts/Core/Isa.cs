// Miguel Rodríguez Gallego
namespace LogicSim.HomeComputer
{
    /// <summary>
    ///     The instruction set of the home computer. Sixteen bits: the top four name the operation, the rest are
    ///     fields. d, a, b are registers R0–R7 in bits 11–9, 8–6 and 5–3
    /// </summary>
    public static class Isa
    {
        public const int Math = 0, SumNumber = 1, Let = 2, High = 3, Fetch = 4, Keep = 5, Go = 6, Visit = 7,
                         Back = 8, Weigh = 9, WeighNumber = 10, Slide = 11, Stop = 12;

        /// <summary> The functions of a MATH instruction, bits 2–0 </summary>
        public static readonly string[] Functions = { "SUM", "TAKE", "BOTH", "EITHER", "DIFFER", "UP", "DOWN", "SCALE" };
        public const int FnSum = 0, FnTake = 1, FnBoth = 2, FnEither = 3, FnDiffer = 4, FnUp = 5, FnDown = 6, FnScale = 7;

        /// <summary> The conditions of a GO, bits 11–9; the eighth never jumps </summary>
        public static readonly string[] Conditions = { "GO", "GOSAME", "GOOTHER", "GOLESS", "GOATLEAST", "GOUNDER", "GONOTUNDER" };

        public const int Registers = 8, Link = 7;
        public const int MemorySize = 4096, AddressMask = MemorySize - 1;

        /// <summary> The picture: 64×48, two bits a pixel, eight pixels a word, the leftmost in the lowest bits </summary>
        public const int Picture = 0xE00, Width = 64, Height = 48, PictureWords = Width / 8 * Height;
        /// <summary> Keys held: 1 up, 2 down, 4 left, 8 right, 16 fire </summary>
        public const int Keys = 0xFF0;
        /// <summary> Counts sixtieths of a second </summary>
        public const int Timer = 0xFF1;

        public static int SignExtend(int value, int bits) => value << (32 - bits) >> (32 - bits);

        static int Encode(int op, int d, int a, int low) => op << 12 | d << 9 | a << 6 | low;

        public static ushort MathWord(int fn, int d, int a, int b) => (ushort)Encode(Math, d, a, b << 3 | fn);
        public static ushort NumberWord(int op, int d, int a, int n) => (ushort)Encode(op, d, a, n & 63);
        public static ushort ByteWord(int op, int d, int n) => (ushort)Encode(op, d, 0, n & 255);
        public static ushort GoWord(int condition, int offset) => (ushort)(Go << 12 | condition << 9 | (offset & 511));
        public static ushort VisitWord(int address) => (ushort)(Visit << 12 | (address & 0xFFF));
        public static ushort SlideWord(int d, int a, bool down, int n) => (ushort)Encode(Slide, d, a, (down ? 16 : 0) | (n & 15));

        static string R(int r) => "R" + r;
        static string Signed(int n) => n < 0 ? n.ToString() : "+" + n;
        static string Address(int a, int n) => n == 0 ? $"[{R(a)}]" : $"[{R(a)}{Signed(n)}]";

        /// <summary>
        ///     The source line that assembles back to <paramref name="word"/>. Words no instruction would produce
        ///     (unused bits set, or an unused operation) come out as data
        /// </summary>
        public static string Disassemble(ushort word)
        {
            int op = word >> 12, d = word >> 9 & 7, a = word >> 6 & 7, b = word >> 3 & 7;
            int n6 = SignExtend(word & 63, 6);
            switch (op)
            {
                case Math: return $"{Functions[word & 7]} {R(d)}, {R(a)}, {R(b)}";
                case SumNumber: return $"SUM {R(d)}, {R(a)}, {n6}";
                case Let when (word & 256) == 0: return $"LET {R(d)}, {word & 255}";
                case High when (word & 256) == 0: return $"HIGH {R(d)}, {word & 255}";
                case Fetch: return $"FETCH {R(d)}, {Address(a, n6)}";
                case Keep: return $"KEEP {R(d)}, {Address(a, n6)}";
                case Go when d < 7: return $"{Conditions[d]} {Signed(SignExtend(word & 511, 9))}";
                case Visit: return $"VISIT {word & 0xFFF}";
                case Back when (word & 0x0E3F) == 0: return $"BACK {R(a)}";
                case Weigh when d == 0 && (word & 7) == 0: return $"WEIGH {R(a)}, {R(b)}";
                case WeighNumber when d == 0: return $"WEIGH {R(a)}, {n6}";
                case Slide when (word & 32) == 0: return $"{((word & 16) != 0 ? "DOWN" : "UP")} {R(d)}, {R(a)}, {word & 15}";
                case Stop when (word & 0xFFF) == 0: return "STOP";
                default: return $".data 0x{word:X4}";
            }
        }
    }
}
