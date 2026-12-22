// Miguel Rodríguez Gallego
using System.Collections.Generic;

namespace LogicSim.Minimiser
{
    public enum Cell : byte { Zero, One, Any }

    /// <summary> What the search found on the way, for the panel </summary>
    public sealed class Minimised
    {
        public int Inputs;
        /// <summary> Groups found in each round: of 1 cell, of 2, of 4… </summary>
        public readonly List<int> Rounds = new List<int>();
        public readonly List<Cube> Primes = new List<Cube>(), Essential = new List<Cube>();
        /// <summary> The answer: any of these gives a 1 </summary>
        public List<Cube> Cover = new List<Cube>();
        /// <summary> Choices the search had to try after taking what was forced </summary>
        public int Tried;

        public int Literals
        {
            get
            {
                int sum = 0;
                foreach (var cube in Cover) sum += cube.Literals(Inputs);
                return sum;
            }
        }

        public bool this[int row]
        {
            get
            {
                foreach (var cube in Cover)
                    if (cube.Holds(row)) return true;
                return false;
            }
        }

        public string Text
        {
            get
            {
                if (Cover.Count == 0) return "0";
                var parts = new List<string>();
                foreach (var cube in Cover) parts.Add(cube.Text(Inputs));
                return string.Join(" + ", parts);
            }
        }
    }

    /// <summary>
    ///     The smallest sum of products for a truth table. First every group that cannot grow any more (a prime), by
    ///     joining groups that differ in one input. Then the fewest primes that reach every 1: exactly the fewest, by
    ///     trying what is not forced and giving up on a branch once it cannot beat the best so far
    /// </summary>
    public static class QuineMcCluskey
    {
        public static Minimised Solve(Cell[] table, bool noHazards = false)
        {
            int inputs = 0;
            while (1 << inputs < table.Length) inputs++;
            var result = new Minimised { Inputs = inputs };
            FindPrimes(table, inputs, result);

            // What has to be reached. A 1 by itself is a group of one cell. Against glitches, each pair of 1s side by
            // side must be inside one group: while the input between them changes, that group holds the output up
            var needs = new List<Cube>();
            for (int row = 0; row < table.Length; row++)
            {
                if (table[row] != Cell.One) continue;
                bool paired = false;
                for (int bit = 0; noHazards && bit < inputs; bit++)
                {
                    int other = row ^ 1 << bit;
                    if (table[other] != Cell.One) continue;
                    paired = true;
                    if (other > row) needs.Add(new Cube(row, 1 << bit));
                }
                if (!paired) needs.Add(new Cube(row, 0));
            }
            Choose(needs, result);
            return result;
        }

        static void FindPrimes(Cell[] table, int inputs, Minimised result)
        {
            var round = new HashSet<Cube>();
            for (int row = 0; row < table.Length; row++)
                if (table[row] != Cell.Zero) round.Add(new Cube(row, 0));
            while (round.Count > 0)
            {
                result.Rounds.Add(round.Count);
                var next = new HashSet<Cube>();
                foreach (var cube in round)
                {
                    bool grew = false;
                    for (int bit = 0; bit < inputs; bit++)
                    {
                        if ((cube.Free >> bit & 1) != 0 || !round.Contains(new Cube(cube.Value ^ 1 << bit, cube.Free))) continue;
                        grew = true;
                        next.Add(new Cube(cube.Value, cube.Free | 1 << bit));
                    }
                    if (grew) continue;
                    // One that only holds cells nobody asked for is of no use
                    for (int row = 0; row < table.Length; row++)
                        if (table[row] == Cell.One && cube.Holds(row))
                        {
                            result.Primes.Add(cube);
                            break;
                        }
                }
                round = next;
            }
        }

        sealed class Search
        {
            public List<int[]> Options;
            public int[] Cost;
            public int[] Taken;
            public readonly List<int> Now = new List<int>();
            public List<int> Best;
            public int BestCost = int.MaxValue, Tried;

            public void Go(int cost)
            {
                // The need with the fewest ways left to meet it. Needs that share no option each cost at least one
                // more group: that many are still to come, whatever is chosen
                int[] tight = null;
                int least = cost;
                var used = new HashSet<int>();
                foreach (var need in Options)
                {
                    bool met = false, apart = true;
                    int cheapest = int.MaxValue;
                    foreach (int option in need)
                    {
                        met |= Taken[option] > 0;
                        apart &= !used.Contains(option);
                        if (Cost[option] < cheapest) cheapest = Cost[option];
                    }
                    if (met) continue;
                    if (tight == null || need.Length < tight.Length) tight = need;
                    if (!apart) continue;
                    least += cheapest;
                    foreach (int option in need) used.Add(option);
                }
                if (least >= BestCost) return;
                if (tight == null)
                {
                    BestCost = cost;
                    Best = new List<int>(Now);
                    return;
                }
                foreach (int option in tight)
                {
                    if (tight.Length > 1) Tried++;
                    Taken[option]++;
                    Now.Add(option);
                    Go(cost + Cost[option]);
                    Now.RemoveAt(Now.Count - 1);
                    Taken[option]--;
                }
            }
        }

        static void Choose(List<Cube> needs, Minimised result)
        {
            var search = new Search { Options = new List<int[]>(), Cost = new int[result.Primes.Count], Taken = new int[result.Primes.Count] };
            // Fewer groups first (each is a gate), then fewer inputs on them
            for (int i = 0; i < search.Cost.Length; i++) search.Cost[i] = 1000 + result.Primes[i].Literals(result.Inputs);
            foreach (var need in needs)
            {
                var options = new List<int>();
                for (int i = 0; i < result.Primes.Count; i++)
                    if (result.Primes[i].Holds(need)) options.Add(i);
                options.Sort((a, b) => search.Cost[a].CompareTo(search.Cost[b]));
                search.Options.Add(options.ToArray());
                if (options.Count == 1 && !result.Essential.Contains(result.Primes[options[0]])) result.Essential.Add(result.Primes[options[0]]);
            }
            search.Go(0);
            result.Tried = search.Tried;
            foreach (int i in search.Best) result.Cover.Add(result.Primes[i]);
            // Biggest first, so the same table always reads the same
            result.Cover.Sort((a, b) => a.Free != b.Free && Cube.Count(a.Free) != Cube.Count(b.Free) ? Cube.Count(b.Free).CompareTo(Cube.Count(a.Free)) : b.Value.CompareTo(a.Value));
        }

        /// <summary> The table read straight off: one product per 1, all the inputs in each </summary>
        public static Minimised Unminimised(Cell[] table)
        {
            int inputs = 0;
            while (1 << inputs < table.Length) inputs++;
            var result = new Minimised { Inputs = inputs };
            for (int row = 0; row < table.Length; row++)
                if (table[row] == Cell.One) result.Cover.Add(new Cube(row, 0));
            return result;
        }
    }
}
