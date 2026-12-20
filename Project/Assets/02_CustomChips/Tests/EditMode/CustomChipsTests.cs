// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LogicSim.CustomChips.Tests
{
    public class CustomChipsTests
    {
        static void Check(ChipLibrary lib, string chip, Func<ulong, ulong> expected)
        {
            foreach (var (inputs, outputs, ticks) in TruthTable.Of(lib, chip))
            {
                Assert.GreaterOrEqual(ticks, 0, $"{chip} settles for {inputs}");
                Assert.AreEqual(expected(inputs), outputs, $"{chip} with inputs {Convert.ToString((long)inputs, 2)}");
            }
        }

        [Test]
        public void EveryStandardChipBuiltFromNandOnlyDoesItsJob()
        {
            var lib = StandardChips.Build();
            Check(lib, "NOT", x => ~x & 1);
            Check(lib, "AND", x => x == 3 ? 1UL : 0);
            Check(lib, "OR", x => x != 0 ? 1UL : 0);
            Check(lib, "XOR", x => (x ^ (x >> 1)) & 1);
            Check(lib, "HALF ADDER", x => (x & 1) + (x >> 1));
            Check(lib, "FULL ADDER", x => (x & 1) + ((x >> 1) & 1) + (x >> 2));
            Check(lib, "ADD4", x => (x & 15) + ((x >> 4) & 15) + (x >> 8));
        }

        [Test]
        public void NandCountsAddUpThroughTheHierarchy()
        {
            var lib = StandardChips.Build();
            var expected = new Dictionary<string, int> { { "NOT", 1 }, { "AND", 2 }, { "OR", 3 }, { "XOR", 4 }, { "HALF ADDER", 6 }, { "FULL ADDER", 15 }, { "ADD4", 60 } };
            foreach (var (chip, nands) in expected)
            {
                Assert.AreEqual(nands, lib.NandCount(chip), chip);
                var compiled = lib.Compile(chip);
                Assert.AreEqual(nands, compiled.Circuit.GateCount, $"{chip}: flattening adds no gates when every output comes from a part");
            }
        }

        [Test]
        public void CrossingChipBoundariesCostsNoDelay()
        {
            var lib = StandardChips.Build();
            int worst = 0;
            foreach (var (_, _, ticks) in TruthTable.Of(lib, "ADD4")) worst = Math.Max(worst, ticks);
            // A carry through four full adders: each passes it through a half adder's AND (2 NAND) and an OR (2 NAND on that path)
            Debug.Log($"ADD4 settles in at most {worst} ticks");
            Assert.LessOrEqual(worst, 1 + 4 * 6);
            var and = TruthTable.Of(lib, "AND");
            Assert.AreEqual(3, and[3].ticks, "the input, then NAND, then NOT's NAND: no extra tick for being inside chips");
        }

        [Test]
        public void ChipsCannotContainThemselvesOrUnknownChips()
        {
            var lib = StandardChips.Build();
            var loop = lib.Get("XOR").Clone("XOR");
            loop.Parts.Add(new PartInstance { Id = 99, Chip = "FULL ADDER" });
            StringAssert.Contains("already contains", lib.Problem(loop));
            Assert.Throws<InvalidOperationException>(() => lib.Define(loop));

            var self = new ChipDefinition { Name = "LOOP" };
            self.Parts.Add(new PartInstance { Id = 1, Chip = "LOOP" });
            StringAssert.Contains("itself", lib.Problem(self));

            var unknown = new ChipDefinition { Name = "MYSTERY" };
            unknown.Parts.Add(new PartInstance { Id = 1, Chip = "FLUX CAPACITOR" });
            StringAssert.Contains("not in the library", lib.Problem(unknown));

            var badPin = lib.Get("AND").Clone("BAD");
            badPin.Connections.Add(new Connection { FromPart = -1, FromPin = 7, ToPart = -1, ToPin = 0 });
            StringAssert.Contains("does not exist", lib.Problem(badPin));

            StringAssert.Contains("uses", lib.Remove("XOR"), "XOR is used by HALF ADDER");
            Assert.IsNull(lib.Remove("ADD4"), "nothing uses ADD4");
        }

        [Test]
        public void TheLibrarySavesAndLoadsBackTheSameChips()
        {
            var lib = StandardChips.Build();
            var copy = ChipLibrary.FromJson(lib.ToJson());
            Assert.AreEqual(lib.Chips.Count, copy.Chips.Count);
            foreach (var chip in lib.Chips)
            {
                CollectionAssert.AreEqual(TruthTable.Of(lib, chip.Name), TruthTable.Of(copy, chip.Name), chip.Name);
                Assert.AreEqual(chip.Colour, copy.Get(chip.Name).Colour);
                Assert.AreEqual(chip.Parts[0].Position, copy.Get(chip.Name).Parts[0].Position);
            }
            Assert.Throws<InvalidOperationException>(() => ChipLibrary.FromJson("{\"Chips\":[{\"Name\":\"X\",\"Parts\":[{\"Id\":1,\"Chip\":\"Y\"}]}]}"));
        }

        [Test]
        public void ANewChipCanBeMadeFromOthersAndBehavesAsOne()
        {
            // A 2-bit equality comparator from two XORs, an OR and a NOT
            var lib = StandardChips.Build();
            var eq = new ChipDefinition { Name = "EQUAL2" };
            eq.Inputs.AddRange(new[] { "a0", "a1", "b0", "b1" });
            eq.Outputs.Add("equal");
            eq.Parts.Add(new PartInstance { Id = 1, Chip = "XOR" });
            eq.Parts.Add(new PartInstance { Id = 2, Chip = "XOR" });
            eq.Parts.Add(new PartInstance { Id = 3, Chip = "OR" });
            eq.Parts.Add(new PartInstance { Id = 4, Chip = "NOT" });
            eq.Connect(-1, 0, 1, 0);
            eq.Connect(-1, 2, 1, 1);
            eq.Connect(-1, 1, 2, 0);
            eq.Connect(-1, 3, 2, 1);
            eq.Connect(1, 0, 3, 0);
            eq.Connect(2, 0, 3, 1);
            eq.Connect(3, 0, 4, 0);
            eq.Connect(4, 0, -1, 0);
            lib.Define(eq);
            Check(lib, "EQUAL2", x => (x & 3) == (x >> 2) ? 1UL : 0);
            Assert.AreEqual(4 + 4 + 3 + 1, lib.NandCount("EQUAL2"));
        }

        [Test]
        public void AnOutputWiredStraightFromAnInputGetsABuffer()
        {
            var lib = new ChipLibrary();
            var wire = new ChipDefinition { Name = "WIRE" };
            wire.Inputs.Add("in");
            wire.Outputs.Add("out");
            wire.Connect(-1, 0, -1, 0);
            lib.Define(wire);
            Check(lib, "WIRE", x => x);
            Assert.AreEqual(0, lib.NandCount("WIRE"));
        }
    }
}
