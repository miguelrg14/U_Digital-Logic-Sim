// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LogicSim.GatesAndWires.Tests
{
    public class GatesAndWiresTests
    {
        [Test]
        public void EveryGateFollowsItsTruthTable()
        {
            var expected = new Dictionary<GateKind, Func<bool, bool, bool>>
            {
                { GateKind.Nand, (a, b) => !(a && b) }, { GateKind.And, (a, b) => a && b }, { GateKind.Or, (a, b) => a || b },
                { GateKind.Nor, (a, b) => !(a || b) }, { GateKind.Xor, (a, b) => a ^ b }, { GateKind.Xnor, (a, b) => !(a ^ b) }
            };
            foreach (var (kind, f) in expected)
            {
                var c = new Circuit();
                int a = c.AddNet(), b = c.AddNet();
                int y = c.Gate(kind, a, b);
                for (int i = 0; i < 4; i++)
                {
                    c.Set(a, (i & 1) != 0);
                    c.Set(b, (i & 2) != 0);
                    c.Settle();
                    Assert.AreEqual(f((i & 1) != 0, (i & 2) != 0), c[y], $"{kind} {i & 1}{i >> 1}");
                }
            }
            var n = new Circuit();
            int x = n.AddNet();
            int nx = n.Gate(GateKind.Not, x);
            n.Settle();
            Assert.IsTrue(n[nx]);
        }

        [Test]
        public void XorFromFourNandsIsCorrectAndTakesThreeGateDelays()
        {
            var board = Board.Preset(0);
            var a = board.Parts.Find(p => p.Label == "A");
            var b = board.Parts.Find(p => p.Label == "B");
            var y = board.Parts.Find(p => p.Kind == PartKind.Lamp);
            int slowest = 0;
            for (int i = 0; i < 4; i++)
            {
                if (a.On != ((i & 1) != 0)) board.Toggle(a);
                if (b.On != ((i & 2) != 0)) board.Toggle(b);
                slowest = Math.Max(slowest, board.Circuit.Settle());
                Assert.AreEqual(a.On ^ b.On, board.Value(y));
            }
            // The longest path is NAND → NAND → NAND; one more tick applies the switch itself
            Assert.AreEqual(4, slowest);
        }

        /// <summary> A ripple-carry adder: each bit's full adder waits for the carry from the bit below </summary>
        static (Circuit c, int[] a, int[] b, int[] sum) Adder(int bits)
        {
            var c = new Circuit();
            var a = new int[bits];
            var b = new int[bits];
            var sum = new int[bits + 1];
            for (int i = 0; i < bits; i++)
            {
                a[i] = c.AddNet();
                b[i] = c.AddNet();
            }
            int carry = c.AddNet();
            for (int i = 0; i < bits; i++)
            {
                int x = c.Gate(GateKind.Xor, a[i], b[i]);
                sum[i] = c.Gate(GateKind.Xor, x, carry);
                carry = c.Gate(GateKind.Or, c.Gate(GateKind.And, a[i], b[i]), c.Gate(GateKind.And, x, carry));
            }
            sum[bits] = carry;
            c.Settle();
            return (c, a, b, sum);
        }

        [Test]
        public void ARippleAdderAddsAndItsCarryTakesTwoTicksPerBit()
        {
            var (c, a, b, sum) = Adder(32);
            var random = new System.Random(3);
            for (int n = 0; n < 200; n++)
            {
                ulong x = (ulong)(uint)random.Next() << 1 ^ (ulong)random.Next(2), y = (ulong)(uint)random.Next() << 1 ^ (ulong)random.Next(2);
                x &= 0xFFFFFFFF;
                y &= 0xFFFFFFFF;
                c.Write(a, x);
                c.Write(b, y);
                c.Settle();
                Assert.AreEqual(x + y, c.Read(sum), $"{x} + {y}");
            }
            // The worst case: a carry born at bit 0 runs through all 32 bits
            c.Write(a, 0xFFFFFFFF);
            c.Write(b, 0);
            c.Settle();
            c.Set(b[0], true);
            int ticks = c.Settle();
            Debug.Log($"32-bit ripple carry: {ticks} ticks for a carry through every bit");
            Assert.AreEqual(0x100000000UL, c.Read(sum));
            Assert.AreEqual(1 + 2 * 32, ticks, "the switch, then AND and OR at every bit");
        }

        [Test]
        public void EventsDoFarLessWorkThanEvaluatingEveryGateEveryTick()
        {
            var (c, a, b, sum) = Adder(64);
            var random = new System.Random(8);
            long before = c.Evaluations, ticks = 0;
            for (int n = 0; n < 100; n++)
            {
                // A typical change: one input bit somewhere
                int bit = random.Next(64);
                c.Set(random.Next(2) == 0 ? a[bit] : b[bit], random.Next(2) == 0);
                ticks += c.Settle();
            }
            long events = c.Evaluations - before, full = Circuit.FullEvaluationCost(c.GateCount, (int)ticks);
            Debug.Log($"64-bit adder, 100 single-bit changes: {events} evaluations with events, {full} evaluating every gate every tick ({full / (double)events:0}×)");
            Assert.Less(events * 20, full);
        }

        [Test]
        public void ARingOfFiveInvertersOscillatesWithAPeriodOfTenTicks()
        {
            var board = Board.Preset(3);
            var lamp = board.Parts.Find(p => p.Kind == PartKind.Lamp);
            var last = board.Parts.FindAll(p => p.Kind == PartKind.Gate)[4];
            int net = board.OutputNet(last);
            int before = board.Circuit.Changes(net);
            for (int t = 0; t < 1000; t++) board.Tick();
            int flips = board.Circuit.Changes(net) - before;
            Assert.AreEqual(200, flips, "one flip every 5 ticks: a period of 2 × 5 gate delays");
            Assert.AreEqual(-1, board.Circuit.Settle(50), "it never settles");
            Assert.IsNotNull(lamp);
        }

        [Test]
        public void TheSrLatchRemembersAfterItsInputsAreReleased()
        {
            var board = Board.Preset(2);
            var set = board.Parts.Find(p => p.Label == "¬Set");
            var reset = board.Parts.Find(p => p.Label == "¬Reset");
            var q = board.Parts.Find(p => p.Label == "Q");
            var nq = board.Parts.Find(p => p.Label == "¬Q");
            Assert.IsTrue(board.Value(q));
            void Pulse(Part p)
            {
                board.Toggle(p);
                board.Circuit.Settle();
                board.Toggle(p);
                Assert.GreaterOrEqual(board.Circuit.Settle(), 0, "the latch settles");
            }
            Pulse(reset);
            Assert.IsFalse(board.Value(q));
            Assert.IsTrue(board.Value(nq));
            Pulse(reset);
            Assert.IsFalse(board.Value(q), "resetting again changes nothing");
            Pulse(set);
            Assert.IsTrue(board.Value(q));
            Assert.IsFalse(board.Value(nq));

            // Editing elsewhere rebuilds the circuit; the stored bit survives
            Pulse(reset);
            board.Add(PartKind.Gate, new Vector2(0f, 6f), GateKind.Or);
            board.Rebuild();
            board.Circuit.Settle();
            Assert.IsFalse(board.Value(q), "the bit survives a rebuild");
        }

        [Test]
        public void ANotGateArrivingLateLetsAGlitchThrough()
        {
            var board = Board.Preset(4);
            var a = board.Parts.Find(p => p.Label == "A");
            var and = board.Parts.Find(p => p.Kind == PartKind.Gate && p.Gate == GateKind.And);
            int net = board.OutputNet(and);
            var highs = new List<long>();
            board.Circuit.NetChanged += (n, v, t) =>
            {
                if (n == net) highs.Add(v ? t : -t);
            };
            board.Toggle(a);
            board.Circuit.Settle();
            Assert.AreEqual(2, highs.Count, "one pulse: up, then down");
            long width = -highs[1] - highs[0];
            Assert.AreEqual(3, width, "as wide as the three inverters' delay");
            Assert.IsFalse(board.Value(and), "and logically it is 0 again");
            highs.Clear();
            board.Toggle(a);
            board.Circuit.Settle();
            Assert.AreEqual(0, highs.Count, "falling, ¬A rises only after A has fallen: no glitch");
        }

        [Test]
        public void HeapReturnsItemsInOrder()
        {
            var heap = new MinHeap<int>();
            var random = new System.Random(2);
            var list = new List<int>();
            for (int i = 0; i < 1000; i++)
            {
                int v = random.Next(10000);
                heap.Push(v);
                list.Add(v);
            }
            list.Sort();
            foreach (int v in list) Assert.AreEqual(v, heap.Pop());
        }
    }
}
