// Miguel Rodríguez Gallego
using System;

namespace LogicSim.Minimiser
{
    /// <summary>
    ///     A product of inputs, such as A·¬C: the ones it does not mention are free. On the map it is a group of 1, 2,
    ///     4, 8… cells
    /// </summary>
    public readonly struct Cube : IEquatable<Cube>
    {
        public readonly int Value, Free;

        public Cube(int value, int free)
        {
            Value = value & ~free;
            Free = free;
        }

        public bool Holds(int row) => ((row ^ Value) & ~Free) == 0;
        public bool Holds(Cube other) => (other.Free & ~Free) == 0 && Holds(other.Value);
        public int Literals(int inputs) => inputs - Count(Free);

        public static int Count(int bits)
        {
            int n = 0;
            for (; bits != 0; bits &= bits - 1) n++;
            return n;
        }

        /// <summary> The highest bit is A, as rows are usually written </summary>
        public static string Name(int bit, int inputs) => ((char)('A' + inputs - 1 - bit)).ToString();

        public string Text(int inputs)
        {
            string text = "";
            for (int bit = inputs - 1; bit >= 0; bit--)
            {
                if ((Free >> bit & 1) != 0) continue;
                if (text != "") text += "·";
                text += ((Value >> bit & 1) != 0 ? "" : "¬") + Name(bit, inputs);
            }
            return text == "" ? "1" : text;
        }

        public bool Equals(Cube other) => Value == other.Value && Free == other.Free;
        public override bool Equals(object other) => other is Cube cube && Equals(cube);
        public override int GetHashCode() => Value * 65537 + Free;
    }
}
