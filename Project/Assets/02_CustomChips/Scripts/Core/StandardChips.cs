// Miguel Rodríguez Gallego
using UnityEngine;

namespace LogicSim.CustomChips
{
    /// <summary> Builds a chip definition from code: parts placed by position, wires by part and pin </summary>
    public sealed class Builder
    {
        public readonly ChipDefinition D;
        public Builder(string name, Color32 colour, string[] inputs, string[] outputs)
        {
            D = new ChipDefinition { Name = name, Colour = colour };
            D.Inputs.AddRange(inputs);
            D.Outputs.AddRange(outputs);
        }

        public int Part(string chip, float x, float y, int delay = 0)
        {
            int id = D.NextId;
            D.Parts.Add(new PartInstance { Id = id, Chip = chip, Position = new Vector2(x, y), Delay = delay });
            return id;
        }

        /// <summary> From part (or -1, the chip's inputs) pin, to part (or -1, the chip's outputs) pin </summary>
        public Builder W(int fromPart, int fromPin, int toPart, int toPin)
        {
            D.Connect(fromPart, fromPin, toPart, toPin);
            return this;
        }
    }

    /// <summary> A signal inside a chip being built: a part's output pin, or one of the chip's inputs (part -1) </summary>
    public readonly struct Sig
    {
        public readonly int Part, Pin;
        public Sig(int part, int pin)
        {
            Part = part;
            Pin = pin;
        }
        public static Sig In(int i) => new Sig(-1, i);
        public Sig Output(int pin) => new Sig(Part, pin);
    }

    /// <summary> Builds a chip by plugging signals into parts; parts are laid out on a grid as they come </summary>
    public sealed class Wiring
    {
        readonly Builder b;
        int column;
        public Wiring(Builder builder) => b = builder;

        public Sig Part(string chip, params Sig[] inputs) => Slow(chip, 0, inputs);

        /// <summary> A part with a delay of its own (NAND only), see <see cref="PartInstance.Delay"/> </summary>
        public Sig Slow(string chip, int delay, params Sig[] inputs)
        {
            int id = b.Part(chip, column % 12 * 2.6f - 14f, column / 12 * -1.6f + 8f, delay);
            column++;
            for (int i = 0; i < inputs.Length; i++) b.W(inputs[i].Part, inputs[i].Pin, id, i);
            return new Sig(id, 0);
        }

        /// <summary> Wires a part's input after the part exists, for feedback loops </summary>
        public void Into(Sig from, Sig part, int input) => b.W(from.Part, from.Pin, part.Part, input);

        public void Out(Sig s, int output) => b.W(s.Part, s.Pin, -1, output);
    }

    /// <summary> The starter library: everything from NAND, each chip built only from the ones before it </summary>
    public static class StandardChips
    {
        public static ChipLibrary Build()
        {
            var lib = new ChipLibrary();
            const string Nand = ChipLibrary.Nand;

            var not = new Builder("NOT", new Color32(150, 90, 70, 255), new[] { "in" }, new[] { "out" });
            int n = not.Part(Nand, 0f, 0f);
            not.W(-1, 0, n, 0).W(-1, 0, n, 1).W(n, 0, -1, 0);
            lib.Define(not.D);

            var and = new Builder("AND", new Color32(70, 130, 90, 255), new[] { "a", "b" }, new[] { "out" });
            int a1 = and.Part(Nand, -1.5f, 0f), a2 = and.Part("NOT", 1.5f, 0f);
            and.W(-1, 0, a1, 0).W(-1, 1, a1, 1).W(a1, 0, a2, 0).W(a2, 0, -1, 0);
            lib.Define(and.D);

            var or = new Builder("OR", new Color32(70, 110, 170, 255), new[] { "a", "b" }, new[] { "out" });
            int o1 = or.Part("NOT", -1.5f, 1.2f), o2 = or.Part("NOT", -1.5f, -1.2f), o3 = or.Part(Nand, 1.5f, 0f);
            or.W(-1, 0, o1, 0).W(-1, 1, o2, 0).W(o1, 0, o3, 0).W(o2, 0, o3, 1).W(o3, 0, -1, 0);
            lib.Define(or.D);

            var xor = new Builder("XOR", new Color32(140, 90, 160, 255), new[] { "a", "b" }, new[] { "out" });
            int x1 = xor.Part(Nand, -2.5f, 0f), x2 = xor.Part(Nand, 0f, 1.6f), x3 = xor.Part(Nand, 0f, -1.6f), x4 = xor.Part(Nand, 2.5f, 0f);
            xor.W(-1, 0, x1, 0).W(-1, 1, x1, 1).W(-1, 0, x2, 0).W(x1, 0, x2, 1).W(x1, 0, x3, 0).W(-1, 1, x3, 1)
               .W(x2, 0, x4, 0).W(x3, 0, x4, 1).W(x4, 0, -1, 0);
            lib.Define(xor.D);

            var half = new Builder("HALF ADDER", new Color32(180, 130, 60, 255), new[] { "a", "b" }, new[] { "sum", "carry" });
            int h1 = half.Part("XOR", 0f, 1.4f), h2 = half.Part("AND", 0f, -1.4f);
            half.W(-1, 0, h1, 0).W(-1, 1, h1, 1).W(-1, 0, h2, 0).W(-1, 1, h2, 1).W(h1, 0, -1, 0).W(h2, 0, -1, 1);
            lib.Define(half.D);

            var full = new Builder("FULL ADDER", new Color32(190, 110, 60, 255), new[] { "a", "b", "carry in" }, new[] { "sum", "carry" });
            int f1 = full.Part("HALF ADDER", -2.2f, 1f), f2 = full.Part("HALF ADDER", 0.6f, -0.4f), f3 = full.Part("OR", 3f, -2f);
            full.W(-1, 0, f1, 0).W(-1, 1, f1, 1).W(f1, 0, f2, 0).W(-1, 2, f2, 1).W(f1, 1, f3, 0).W(f2, 1, f3, 1)
            .W(f2, 0, -1, 0).W(f3, 0, -1, 1);
            lib.Define(full.D);

            var add = new Builder("ADD4", new Color32(200, 90, 80, 255),
                new[] { "a0", "a1", "a2", "a3", "b0", "b1", "b2", "b3", "carry in" }, new[] { "s0", "s1", "s2", "s3", "carry" });
            int previous = -1;
            for (int i = 0; i < 4; i++)
            {
                int f = add.Part("FULL ADDER", -3f + i * 2f, 3f - i * 2f);
                add.W(-1, i, f, 0).W(-1, 4 + i, f, 1).W(f, 0, -1, i);
                if (previous < 0) add.W(-1, 8, f, 2);
                else add.W(previous, 1, f, 2);
                previous = f;
            }
            add.W(previous, 1, -1, 4);
            lib.Define(add.D);
            return lib;
        }
    }
}
