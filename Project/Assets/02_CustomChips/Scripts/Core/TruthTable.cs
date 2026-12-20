// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace LogicSim.CustomChips
{
    public static class TruthTable
    {
        /// <summary>
        ///     Every input combination (inputs are bits of the row number, first input lowest) and the outputs once
        ///     the chip settles, with the ticks it took; -1 ticks means it never settled. For chips with memory the
        ///     result depends on the order rows are tried, which is counting order
        /// </summary>
        public static List<(ulong inputs, ulong outputs, int ticks)> Of(ChipLibrary library, string chip, int maxInputs = 12)
        {
            int n = library.InputCount(chip);
            if (n > maxInputs) throw new ArgumentException($"{chip} has {n} inputs: {1 << n} rows is too many");
            var compiled = library.Compile(chip);
            var rows = new List<(ulong, ulong, int)>();
            for (ulong row = 0; row < 1UL << n; row++)
            {
                compiled.Circuit.Write(compiled.Inputs, row);
                int ticks = compiled.Circuit.Settle(1000);
                rows.Add((row, compiled.Circuit.Read(compiled.Outputs), ticks));
            }
            return rows;
        }
    }
}
