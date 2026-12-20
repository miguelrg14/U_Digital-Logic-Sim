// Miguel Rodríguez Gallego
using System.Collections.Generic;
using LogicSim.CustomChips;

namespace LogicSim.Arithmetic
{
    /// <summary>
    ///     The outputs of a compiled chip tick by tick after its inputs change, until it settles: what a logic
    ///     analyser would show. Glitches, outputs that flip and flip back while a carry is still on its way, show up
    ///     here and nowhere in a truth table
    /// </summary>
    public sealed class SettleTrace
    {
        public readonly List<ulong> Outputs = new List<ulong>();
        public int Events;

        /// <summary> The last tick on which any output changed: how long the result took to be right </summary>
        public int SettledAt
        {
            get
            {
                for (int t = Outputs.Count - 1; t > 0; t--)
                    if (Outputs[t] != Outputs[t - 1])
                        return t;
                return 0;
            }
        }

        public ulong Final => Outputs[Outputs.Count - 1];

        /// <summary> How many times output <paramref name="bit"/> changed: more than once means a glitch </summary>
        public int Flips(int bit)
        {
            int n = 0;
            for (int t = 1; t < Outputs.Count; t++)
                if (((Outputs[t] ^ Outputs[t - 1]) >> bit & 1) != 0)
                    n++;
            return n;
        }

        /// <summary> Applies new inputs to a settled chip and records its outputs every tick until nothing is pending </summary>
        public static SettleTrace Record(Compiled chip, ulong inputs, int limit = 500)
        {
            var c = chip.Circuit;
            var trace = new SettleTrace();
            long before = c.EventsApplied;
            trace.Outputs.Add(c.Read(chip.Outputs));
            c.Write(chip.Inputs, inputs);
            for (int t = 0; t < limit && c.Pending > 0; t++)
            {
                c.Tick();
                trace.Outputs.Add(c.Read(chip.Outputs));
            }
            trace.Events = (int)(c.EventsApplied - before);
            return trace;
        }
    }
}
