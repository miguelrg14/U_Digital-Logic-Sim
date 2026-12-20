// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Globalization;

namespace LogicSim.TinyCpu
{
    /// <summary> An assembled program: the ROM words, and for each one the source line it came from </summary>
    public sealed class Program
    {
        public readonly List<ushort> Code = new List<ushort>();
        public readonly List<string> Text = new List<string>();
        public readonly List<int> SourceLine = new List<int>();
        public readonly Dictionary<string, int> Symbols = new Dictionary<string, int>();
    }

    public sealed class AssemblyException : Exception
    {
        public readonly int Line;
        public AssemblyException(int line, string message) : base($"line {line + 1}: {message}") => Line = line;
    }

    /// <summary>
    ///     Hack-style assembly for the 8-bit computer. <c>@value</c>, <c>@label</c> or <c>@variable</c> loads A;
    ///     <c>dest=comp;jump</c> computes. Labels are declared as <c>(NAME)</c>; R0–R15 name the first sixteen
    ///     bytes, and new variables are given the bytes from 16 up. Comments start with <c>//</c>
    /// </summary>
    public static class Assembler
    {
        public const int FirstVariable = 16, RamSize = 64;

        /// <summary> ALU control bits for each computation, written zx nx zy ny f no, with x = D and y = A (or M) </summary>
        static readonly Dictionary<string, string> Comp = new Dictionary<string, string>
        {
            { "0", "101010" }, { "1", "111111" }, { "-1", "111010" }, { "D", "001100" }, { "A", "110000" }, { "!D", "001101" },
            { "!A", "110001" }, { "-D", "001111" }, { "-A", "110011" }, { "D+1", "011111" }, { "A+1", "110111" }, { "D-1", "001110" },
            { "A-1", "110010" }, { "D+A", "000010" }, { "D-A", "010011" }, { "A-D", "000111" }, { "D&A", "000000" }, { "D|A", "010101" },
        };

        static readonly string[] Jumps = { "", "JGT", "JEQ", "JGE", "JLT", "JNE", "JLE", "JMP" };

        static string Clean(string line)
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            if (comment >= 0) line = line.Substring(0, comment);
            return line.Replace(" ", "").Replace("\t", "");
        }

        public static Program Assemble(string source)
        {
            var program = new Program();
            var lines = source.Replace("\r", "").Split('\n');
            for (int r = 0; r < 16; r++) program.Symbols["R" + r] = r;

            // First pass: labels are the address of the next instruction
            int address = 0;
            for (int n = 0; n < lines.Length; n++)
            {
                string s = Clean(lines[n]);
                if (s.Length == 0) continue;
                if (s.StartsWith("("))
                {
                    if (!s.EndsWith(")") || s.Length < 3) throw new AssemblyException(n, $"bad label {s}");
                    string label = s.Substring(1, s.Length - 2);
                    if (program.Symbols.ContainsKey(label)) throw new AssemblyException(n, $"{label} is declared twice");
                    program.Symbols[label] = address;
                }
                else address++;
            }
            if (address > 256) throw new AssemblyException(lines.Length - 1, $"{address} instructions: the ROM holds 256");

            int nextVariable = FirstVariable;
            for (int n = 0; n < lines.Length; n++)
            {
                string s = Clean(lines[n]);
                if (s.Length == 0 || s.StartsWith("(")) continue;
                ushort word;
                if (s.StartsWith("@"))
                {
                    string operand = s.Substring(1);
                    if (int.TryParse(operand, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    {
                        if (value < 0 || value > 255) throw new AssemblyException(n, $"{value} does not fit in a byte");
                    }
                    else if (!program.Symbols.TryGetValue(operand, out value))
                    {
                        if (nextVariable >= RamSize) throw new AssemblyException(n, "out of RAM for variables");
                        value = program.Symbols[operand] = nextVariable++;
                    }
                    word = (ushort)value;
                }
                else word = Compute(s, n);
                program.Code.Add(word);
                program.Text.Add(lines[n].Trim());
                program.SourceLine.Add(n);
            }
            return program;
        }

        static ushort Compute(string s, int n)
        {
            string dest = "", jump = "";
            int eq = s.IndexOf('=');
            if (eq >= 0)
            {
                dest = s.Substring(0, eq);
                s = s.Substring(eq + 1);
            }
            int semi = s.IndexOf(';');
            if (semi >= 0)
            {
                jump = s.Substring(semi + 1);
                s = s.Substring(0, semi);
            }
            bool memory = s.Contains("M");
            string key = s.Replace("M", "A");
            if (!Comp.TryGetValue(key, out string bits))
            {
                // The ALU is symmetric in x and y for these: A+D is D+A
                string swapped = key switch { "A+D" => "D+A", "A&D" => "D&A", "A|D" => "D|A", _ => null };
                if (swapped == null || !Comp.TryGetValue(swapped, out bits)) throw new AssemblyException(n, $"the ALU cannot compute {s}");
            }
            int word = 0b111 << 13 | (memory ? 1 << 12 : 0);
            for (int i = 0; i < 6; i++)
                if (bits[i] == '1')
                    word |= 1 << (11 - i);
            foreach (char c in dest)
                word |= c switch
                {
                    'A' => 1 << 5, 'D' => 1 << 4, 'M' => 1 << 3,
                    _ => throw new AssemblyException(n, $"cannot store in {c}"),
                };
            int j = Array.IndexOf(Jumps, jump);
            if (j < 0) throw new AssemblyException(n, $"unknown jump {jump}");
            return (ushort)(word | j);
        }

        /// <summary> The instruction back as text, for listings </summary>
        public static string Disassemble(ushort word)
        {
            if ((word & 0x8000) == 0) return "@" + (word & 0xFF);
            int controls = (word >> 6) & 63;
            string comp = "?";
            foreach (var kv in Comp)
            {
                int c = 0;
                for (int i = 0; i < 6; i++)
                    if (kv.Value[i] == '1')
                        c |= 1 << (5 - i);
                if (c == controls) comp = kv.Key;
            }
            if ((word & 1 << 12) != 0) comp = comp.Replace("A", "M");
            string dest = ((word & 1 << 5) != 0 ? "A" : "") + ((word & 1 << 4) != 0 ? "D" : "") + ((word & 1 << 3) != 0 ? "M" : "");
            string jump = Jumps[word & 7];
            return (dest.Length > 0 ? dest + "=" : "") + comp + (jump.Length > 0 ? ";" + jump : "");
        }
    }
}
