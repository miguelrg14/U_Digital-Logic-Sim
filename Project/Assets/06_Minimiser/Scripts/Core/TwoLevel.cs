// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.GatesAndWires;

namespace LogicSim.Minimiser
{
    /// <summary>
    ///     A sum of products as gates, on the simulator of 01. AND into OR is the same as NAND into NAND: the two
    ///     inversions in the middle cancel out. One inverter per input that is needed the other way round
    /// </summary>
    public sealed class TwoLevel
    {
        public readonly Circuit Circuit = new Circuit();
        public readonly int[] Inputs, Inverted;
        /// <summary> What each product sends to the last gate; a product of one input is just a wire </summary>
        public readonly List<int> Terms = new List<int>();
        public readonly int Output;
        public int Gates { get; private set; }
        /// <summary> In CMOS a NAND takes two transistors for each input, and so does an inverter </summary>
        public int Transistors { get; private set; }

        public TwoLevel(Minimised sum)
        {
            int n = sum.Inputs;
            Inputs = new int[n];
            Inverted = new int[n];
            for (int i = 0; i < n; i++)
            {
                Inputs[i] = Circuit.AddNet();
                Inverted[i] = -1;
            }
            bool always = false;
            foreach (var cube in sum.Cover) always |= cube.Literals(n) == 0;
            if (always || sum.Cover.Count == 0)
            {
                Output = Circuit.AddNet(always);
                return;
            }
            foreach (var cube in sum.Cover)
            {
                bool alone = cube.Literals(n) == 1;
                var pins = new List<int>();
                for (int bit = n - 1; bit >= 0; bit--)
                    if ((cube.Free >> bit & 1) == 0) pins.Add(Literal(bit, (cube.Value >> bit & 1) != 0 != alone));
                Terms.Add(alone ? pins[0] : Add(GateKind.Nand, pins.ToArray()));
            }
            Output = Add(GateKind.Nand, Terms.ToArray());
            Circuit.Settle();
        }

        int Add(GateKind kind, params int[] pins)
        {
            Gates++;
            Transistors += pins.Length * 2;
            return Circuit.Gate(kind, pins);
        }

        int Literal(int bit, bool straight)
        {
            if (straight) return Inputs[bit];
            if (Inverted[bit] < 0) Inverted[bit] = Add(GateKind.Not, Inputs[bit]);
            return Inverted[bit];
        }

        public void Set(int row) => Circuit.Write(Inputs, (ulong)row);

        /// <summary>
        ///     Changes one input at a time, every way there is, and counts how often the output moves when it should
        ///     have stayed where it was
        /// </summary>
        public (int glitches, int changes) Hazards(Cell[] table)
        {
            int glitches = 0, changes = 0;
            for (int row = 0; row < table.Length; row++)
                for (int bit = 0; bit < Inputs.Length; bit++)
                {
                    int to = row ^ 1 << bit;
                    if (table[row] == Cell.Any || table[to] != table[row]) continue;
                    Set(row);
                    Circuit.Settle();
                    int before = Circuit.Changes(Output);
                    Set(to);
                    Circuit.Settle();
                    changes++;
                    if (Circuit.Changes(Output) != before) glitches++;
                }
            return (glitches, changes);
        }
    }
}
