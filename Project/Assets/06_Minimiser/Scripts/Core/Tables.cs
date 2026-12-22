// Miguel Rodríguez Gallego
using System;

namespace LogicSim.Minimiser
{
    /// <summary> Truth tables worth minimising </summary>
    public static class Tables
    {
        /// <summary> Which segments, a to g from the lowest bit, each digit lights </summary>
        static readonly int[] Digits = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

        public static Cell[] Of(int inputs, Func<int, bool> on, Func<int, bool> any = null)
        {
            var table = new Cell[1 << inputs];
            for (int row = 0; row < table.Length; row++) table[row] = any != null && any(row) ? Cell.Any : on(row) ? Cell.One : Cell.Zero;
            return table;
        }

        /// <summary> One segment of a digit display: 10 to 15 never come, so they may do as they like </summary>
        public static Cell[] Segment(int segment) => Of(4, row => (Digits[row] >> segment & 1) != 0, row => row > 9);
        /// <summary> A chooses between B and C: the smallest circuit that glitches </summary>
        public static Cell[] Multiplexer() => Of(3, row => (row >> 2 & 1) != 0 ? (row >> 1 & 1) != 0 : (row & 1) != 0);
        public static Cell[] Greater() => Of(4, row => row >> 2 > (row & 3));
        public static Cell[] PrimeDigits() => Of(4, row => row == 2 || row == 3 || row == 5 || row == 7, row => row > 9);
        public static Cell[] Majority() => Of(4, row => Cube.Count(row) >= 3);
        /// <summary> No two 1s are side by side: nothing to join </summary>
        public static Cell[] Odd() => Of(4, row => Cube.Count(row) % 2 == 1);

        public static Cell[] Random(int inputs, int seed)
        {
            var random = new System.Random(seed);
            var table = new Cell[1 << inputs];
            for (int row = 0; row < table.Length; row++)
            {
                double r = random.NextDouble();
                table[row] = r < 0.45 ? Cell.One : r < 0.88 ? Cell.Zero : Cell.Any;
            }
            return table;
        }
    }

    /// <summary>
    ///     The Karnaugh map: rows and columns in Gray code, so that cells side by side differ in one input. The edges
    ///     are side by side too: the map is a doughnut
    /// </summary>
    public static class Map
    {
        static readonly int[] Gray = { 0, 1, 3, 2 };

        public static int RowBits(int inputs) => inputs / 2;
        public static int ColumnBits(int inputs) => inputs - inputs / 2;
        public static int At(int inputs, int line, int column) => Gray[line] << ColumnBits(inputs) | Gray[column];

        public static (int line, int column) Place(int inputs, int row)
        {
            int columns = ColumnBits(inputs);
            return (Array.IndexOf(Gray, row >> columns), Array.IndexOf(Gray, row & (1 << columns) - 1));
        }

        /// <summary> Where a group starts and how many cells it takes in one direction, going round the edge if need be </summary>
        public static (int start, int length) Span(int value, int free, int bits)
        {
            int size = 1 << bits, length = 1 << Cube.Count(free);
            if (length == size) return (0, size);
            if (length == 1) return (Array.IndexOf(Gray, value), 1);
            for (int start = 0; start < size; start++)
                if (((Gray[start] ^ value) & ~free) == 0 && ((Gray[(start + 1) % size] ^ value) & ~free) == 0) return (start, 2);
            throw new ArgumentException("not a group");
        }
    }
}
