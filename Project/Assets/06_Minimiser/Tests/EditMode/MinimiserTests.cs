// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace LogicSim.Minimiser.Tests
{
    public class MinimiserTests
    {
        static Cell[] FromBits(int inputs, int bits) => Tables.Of(inputs, row => (bits >> row & 1) != 0);

        static void AssertRight(Cell[] table, Minimised sum)
        {
            for (int row = 0; row < table.Length; row++)
                if (table[row] != Cell.Any) Assert.AreEqual(table[row] == Cell.One, sum[row], $"row {row} of {sum.Text}");
        }

        [Test]
        public void EveryFunctionOfThreeInputs_IsRight_AndNoSmallerSumExists()
        {
            // Every product of three inputs, and the rows each one reaches
            var products = new List<(int rows, int literals)>();
            for (int free = 0; free < 8; free++)
                for (int value = 0; value < 8; value++)
                    if ((value & free) == 0)
                    {
                        var cube = new Cube(value, free);
                        int rows = 0;
                        for (int row = 0; row < 8; row++)
                            if (cube.Holds(row)) rows |= 1 << row;
                        products.Add((rows, cube.Literals(3)));
                    }
            // The cheapest way to each function, adding one product at a time until nothing gets cheaper
            var cost = Enumerable.Repeat(int.MaxValue, 256).ToArray();
            cost[0] = 0;
            for (bool better = true; better;)
            {
                better = false;
                for (int f = 0; f < 256; f++)
                    if (cost[f] < int.MaxValue)
                        foreach (var (rows, literals) in products)
                            if (cost[f] + 1000 + literals < cost[f | rows])
                            {
                                cost[f | rows] = cost[f] + 1000 + literals;
                                better = true;
                            }
            }
            for (int f = 0; f < 256; f++)
            {
                var sum = QuineMcCluskey.Solve(FromBits(3, f));
                AssertRight(FromBits(3, f), sum);
                Assert.AreEqual(cost[f], sum.Cover.Count * 1000 + sum.Literals, $"function {f}: {sum.Text}");
            }
        }

        [Test]
        public void RandomTables_AreRight_WithAndWithoutHazards([Values(4, 5, 6)] int inputs, [Values] bool noHazards)
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var table = Tables.Random(inputs, seed);
                var sum = QuineMcCluskey.Solve(table, noHazards);
                AssertRight(table, sum);
                foreach (var cube in sum.Cover) Assert.Contains(cube, sum.Primes);
                foreach (var cube in sum.Essential) Assert.Contains(cube, sum.Cover);
            }
        }

        [Test]
        public void Primes_CannotGrow()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var table = Tables.Random(4, seed);
                foreach (var prime in QuineMcCluskey.Solve(table).Primes)
                {
                    Assert.IsTrue(Enumerable.Range(0, 16).Where(prime.Holds).All(row => table[row] != Cell.Zero));
                    for (int bit = 0; bit < 4; bit++)
                    {
                        if ((prime.Free >> bit & 1) != 0) continue;
                        var bigger = new Cube(prime.Value, prime.Free | 1 << bit);
                        Assert.IsTrue(Enumerable.Range(0, 16).Where(bigger.Holds).Any(row => table[row] == Cell.Zero));
                    }
                }
            }
        }

        [Test]
        public void KnownAnswers()
        {
            Assert.AreEqual("A·B + ¬A·C", QuineMcCluskey.Solve(Tables.Multiplexer()).Text);
            Assert.AreEqual(4, QuineMcCluskey.Solve(Tables.Majority()).Cover.Count);
            Assert.AreEqual(8, QuineMcCluskey.Solve(Tables.Odd()).Cover.Count, "nothing to join in parity");
            Assert.AreEqual("0", QuineMcCluskey.Solve(FromBits(4, 0)).Text);
            Assert.AreEqual("1", QuineMcCluskey.Solve(FromBits(4, 0xFFFF)).Text);
            // A ring of six 1s where nothing is forced: every 1 is in two groups, and three groups do
            var ring = QuineMcCluskey.Solve(Tables.Of(3, row => row != 0 && row != 7));
            Assert.AreEqual(6, ring.Primes.Count);
            Assert.AreEqual(0, ring.Essential.Count);
            Assert.AreEqual(3, ring.Cover.Count);
        }

        [Test]
        public void CellsNobodyAsksFor_SaveGates()
        {
            int with = 0, without = 0;
            for (int s = 0; s < 7; s++)
            {
                var table = Tables.Segment(s);
                with += new TwoLevel(QuineMcCluskey.Solve(table)).Transistors;
                without += new TwoLevel(QuineMcCluskey.Solve(table.Select(c => c == Cell.Any ? Cell.Zero : c).ToArray())).Transistors;
            }
            Assert.Less(with, without * 0.75f);
        }

        [Test]
        public void Gates_DoWhatTheTableSays()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var table = seed < 7 ? Tables.Segment(seed) : Tables.Random(2 + seed % 4, seed);
                foreach (var sum in new[] { QuineMcCluskey.Solve(table), QuineMcCluskey.Solve(table, true), QuineMcCluskey.Unminimised(table) })
                {
                    var gates = new TwoLevel(sum);
                    for (int row = 0; row < table.Length; row++)
                    {
                        gates.Set(row);
                        Assert.LessOrEqual(gates.Circuit.Settle(100), 4);
                        Assert.AreEqual(sum[row], gates.Circuit[gates.Output]);
                        if (table[row] != Cell.Any) Assert.AreEqual(table[row] == Cell.One, sum[row]);
                    }
                }
            }
        }

        [Test]
        public void Multiplexer_Glitches_UntilTheSpareGroupIsAdded()
        {
            var table = Tables.Multiplexer();
            Assert.AreEqual(1, new TwoLevel(QuineMcCluskey.Solve(table)).Hazards(table).glitches);
            var safe = QuineMcCluskey.Solve(table, true);
            Assert.Contains(new Cube(0b011, 0b100), safe.Cover);
            Assert.AreEqual(0, new TwoLevel(safe).Hazards(table).glitches);
        }

        [Test]
        public void NoHazards_MeansNoGlitches()
        {
            int before = 0;
            for (int seed = 0; seed < 150; seed++)
            {
                var table = Tables.Random(4, seed);
                before += new TwoLevel(QuineMcCluskey.Solve(table)).Hazards(table).glitches;
                Assert.AreEqual(0, new TwoLevel(QuineMcCluskey.Solve(table, true)).Hazards(table).glitches, $"seed {seed}");
            }
            Assert.Greater(before, 100);
        }

        [Test]
        public void Map_NeighboursDifferInOneInput_AcrossTheEdgesToo([Values(2, 3, 4)] int inputs)
        {
            int lines = 1 << Map.RowBits(inputs), columns = 1 << Map.ColumnBits(inputs);
            for (int l = 0; l < lines; l++)
                for (int c = 0; c < columns; c++)
                {
                    int here = Map.At(inputs, l, c);
                    Assert.AreEqual((l, c), Map.Place(inputs, here));
                    Assert.AreEqual(1, Cube.Count(here ^ Map.At(inputs, l, (c + 1) % columns)));
                    Assert.AreEqual(1, Cube.Count(here ^ Map.At(inputs, (l + 1) % lines, c)));
                }
        }

        [Test]
        public void EveryGroup_IsARectangleOnTheMap()
        {
            for (int free = 0; free < 16; free++)
                for (int value = 0; value < 16; value++)
                {
                    if ((value & free) != 0) continue;
                    var cube = new Cube(value, free);
                    var (line, lines) = Map.Span(value >> 2, free >> 2, 2);
                    var (column, columns) = Map.Span(value & 3, free & 3, 2);
                    var cells = new HashSet<int>();
                    for (int l = 0; l < lines; l++)
                        for (int c = 0; c < columns; c++) cells.Add(Map.At(4, (line + l) % 4, (column + c) % 4));
                    CollectionAssert.AreEquivalent(Enumerable.Range(0, 16).Where(cube.Holds), cells);
                }
        }
    }
}
