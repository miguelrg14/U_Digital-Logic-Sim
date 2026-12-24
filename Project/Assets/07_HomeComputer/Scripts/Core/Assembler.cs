// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Globalization;

namespace LogicSim.HomeComputer
{
    /// <summary> What the assembler makes of a source text </summary>
    public sealed class Assembly
    {
        public readonly List<ushort> Words = new List<ushort>();
        /// <summary> For each word, the source line it came from, counting from 1 </summary>
        public readonly List<int> Lines = new List<int>();
        public readonly Dictionary<string, int> Symbols = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary> "line 12: ...", empty when the text assembled </summary>
        public readonly List<string> Errors = new List<string>();
        public int ErrorLine;
        public bool Ok => Errors.Count == 0;

        public int AddressOfLine(int line) => Lines.IndexOf(line);
    }

    /// <summary>
    ///     Two passes. The first gives every label its address, which means deciding how many words each line
    ///     takes; the second writes them. A line is "label: OPERATION operands ; comment", "NAME = value",
    ///     ".data values" or ".space count"
    /// </summary>
    public static class Assembler
    {
        sealed class Problem : Exception
        {
            public Problem(string message) : base(message) { }
        }

        struct Line
        {
            public int Number, Address, Size;
            public string Op;
            public List<string> Args;
        }

        static readonly char[] Spaces = { ' ', '\t' };

        public static Assembly Assemble(string source)
        {
            var result = new Assembly();
            var lines = new List<Line>();
            var texts = source.Replace("\r", "").Split('\n');
            int address = 0;
            for (int i = 0; i < texts.Length && result.Errors.Count < 5; i++)
            {
                try
                {
                    string text = StripComment(texts[i]).Trim();
                    int colon;
                    while ((colon = text.IndexOf(':')) > 0 && IsName(text.Substring(0, colon).Trim()))
                    {
                        Define(result, text.Substring(0, colon).Trim(), address);
                        text = text.Substring(colon + 1).Trim();
                    }
                    if (text.Length == 0) continue;
                    int equals = text.IndexOf('=');
                    if (equals > 0 && IsName(text.Substring(0, equals).Trim()))
                    {
                        Define(result, text.Substring(0, equals).Trim(), Value(text.Substring(equals + 1), result));
                        continue;
                    }
                    int space = text.IndexOfAny(Spaces);
                    var line = new Line { Number = i + 1, Address = address, Op = (space < 0 ? text : text.Substring(0, space)).ToUpperInvariant() };
                    line.Args = SplitArguments(space < 0 ? "" : text.Substring(space + 1));
                    line.Size = SizeOf(line, result);
                    address += line.Size;
                    if (address > Isa.Picture) throw new Problem("the program does not fit below the picture");
                    lines.Add(line);
                }
                catch (Problem p) { Fail(result, i + 1, p.Message); }
            }
            if (!result.Ok) return result;

            foreach (var line in lines)
            {
                try
                {
                    int before = result.Words.Count;
                    Emit(line, result);
                    for (int w = before; w < result.Words.Count; w++) result.Lines.Add(line.Number);
                }
                catch (Problem p)
                {
                    Fail(result, line.Number, p.Message);
                    if (result.Errors.Count >= 5) break;
                    while (result.Words.Count < line.Address + line.Size) { result.Words.Add(0); result.Lines.Add(line.Number); }
                }
            }
            return result;
        }

        static void Fail(Assembly a, int line, string message)
        {
            if (a.Errors.Count == 0) a.ErrorLine = line;
            a.Errors.Add($"line {line}: {message}");
        }

        static string StripComment(string s)
        {
            bool quoted = false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '"' || s[i] == '\'') quoted = !quoted;
                else if (s[i] == ';' && !quoted) return s.Substring(0, i);
            }
            return s;
        }

        static List<string> SplitArguments(string s)
        {
            var list = new List<string>();
            bool quoted = false;
            int start = 0;
            for (int i = 0; i <= s.Length; i++)
            {
                if (i < s.Length && (s[i] == '"' || s[i] == '\'')) quoted = !quoted;
                if (i == s.Length || (s[i] == ',' && !quoted))
                {
                    string part = s.Substring(start, i - start).Trim();
                    if (part.Length > 0 || i < s.Length || list.Count > 0) list.Add(part);
                    start = i + 1;
                }
            }
            return list;
        }

        static bool IsName(string s)
        {
            if (s.Length == 0 || !(char.IsLetter(s[0]) || s[0] == '_')) return false;
            foreach (char c in s)
                if (!(char.IsLetterOrDigit(c) || c == '_'))
                    return false;
            return true;
        }

        static void Define(Assembly a, string name, int value)
        {
            if (Register(name) >= 0) throw new Problem($"{name} is a register");
            if (a.Symbols.ContainsKey(name)) throw new Problem($"{name} is defined twice");
            a.Symbols[name] = value;
        }

        static int Register(string s) => s.Length == 2 && (s[0] == 'R' || s[0] == 'r') && s[1] >= '0' && s[1] <= '7' ? s[1] - '0' : -1;

        /// <summary> A number (12, -3, 0x1F, 0b101, 'A'), a name, or a sum of them </summary>
        static int Value(string text, Assembly a)
        {
            text = text.Trim();
            if (text.Length == 0) throw new Problem("a value is missing");
            if (text.Length == 3 && text[0] == '\'' && text[2] == '\'') return text[1];
            int total = 0, sign = 1, start = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != '+' && text[i] != '-') continue;
                string term = text.Substring(start, i - start).Trim();
                if (term.Length > 0) total += sign * Term(term, a);
                else if (i > 0 && i == text.Length) throw new Problem($"'{text}' ends too soon");
                if (i < text.Length) sign = term.Length > 0 ? (text[i] == '-' ? -1 : 1) : (text[i] == '-' ? -sign : sign);
                start = i + 1;
            }
            return total;
        }

        static int Term(string s, Assembly a)
        {
            if (char.IsDigit(s[0]))
            {
                string t = s.Replace("_", "").ToLowerInvariant();
                try
                {
                    if (t.StartsWith("0x")) return Convert.ToInt32(t.Substring(2), 16);
                    if (t.StartsWith("0b")) return Convert.ToInt32(t.Substring(2), 2);
                    return int.Parse(t, CultureInfo.InvariantCulture);
                }
                catch (Exception e) when (e is FormatException || e is OverflowException || e is ArgumentException)
                {
                    throw new Problem($"'{s}' is not a number");
                }
            }
            if (Register(s) >= 0) throw new Problem($"{s} is a register, a number is needed here");
            if (a.Symbols.TryGetValue(s, out int v)) return v;
            throw new Problem($"unknown name '{s}'");
        }

        static int SizeOf(Line line, Assembly a)
        {
            switch (line.Op)
            {
                case ".DATA":
                    int n = 0;
                    foreach (var arg in line.Args)
                        n += arg.Length >= 2 && arg[0] == '"' && arg[arg.Length - 1] == '"' ? arg.Length - 2 : 1;
                    if (n == 0) throw new Problem(".data needs at least one value");
                    return n;
                case ".SPACE":
                    Count(line, 1);
                    int size = Value(line.Args[0], a);
                    if (size < 0 || size > Isa.MemorySize) throw new Problem("impossible size");
                    return size;
                case "LET":
                    // One word if the value is already known and fits in a byte, two if not
                    Count(line, 2);
                    try
                    {
                        int v = Value(line.Args[1], a);
                        return v >= 0 && v <= 255 ? 1 : 2;
                    }
                    catch (Problem) { return 2; }
                default: return 1;
            }
        }

        static void Count(Line line, int n)
        {
            if (line.Args.Count != n) throw new Problem($"{line.Op} takes {n} operand{(n == 1 ? "" : "s")}, not {line.Args.Count}");
        }

        static int Reg(string s)
        {
            int r = Register(s);
            if (r < 0) throw new Problem($"'{s}' is not a register (R0 to R7)");
            return r;
        }

        static int Range(int v, int min, int max)
        {
            if (v < min || v > max) throw new Problem($"{v} is out of range ({min} to {max})");
            return v;
        }

        static void Emit(Line line, Assembly a)
        {
            var args = line.Args;
            var words = a.Words;
            int fn = Array.IndexOf(Isa.Functions, line.Op);
            int condition = Array.IndexOf(Isa.Conditions, line.Op);
            if (condition >= 0)
            {
                Count(line, 1);
                // A sign means a distance from the next instruction, anything else a place to go to
                bool relative = args[0].StartsWith("+") || args[0].StartsWith("-");
                int offset = relative ? Value(args[0], a) : Value(args[0], a) - (line.Address + 1);
                words.Add(Isa.GoWord(condition, Range(offset, -256, 255)));
                return;
            }
            if (fn >= 0)
            {
                Count(line, 3);
                int d = Reg(args[0]), s = Reg(args[1]);
                if (Register(args[2]) >= 0) words.Add(Isa.MathWord(fn, d, s, Register(args[2])));
                else if (fn == Isa.FnSum) words.Add(Isa.NumberWord(Isa.SumNumber, d, s, Range(Value(args[2], a), -32, 31)));
                else if (fn == Isa.FnTake) words.Add(Isa.NumberWord(Isa.SumNumber, d, s, -Range(Value(args[2], a), -31, 32)));
                else if (fn == Isa.FnUp || fn == Isa.FnDown) words.Add(Isa.SlideWord(d, s, fn == Isa.FnDown, Range(Value(args[2], a), 0, 15)));
                else throw new Problem($"{line.Op} needs a register as its last operand");
                return;
            }
            switch (line.Op)
            {
                case ".DATA":
                    foreach (var arg in args)
                    {
                        if (arg.Length >= 2 && arg[0] == '"' && arg[arg.Length - 1] == '"')
                            for (int i = 1; i < arg.Length - 1; i++) words.Add(arg[i]);
                        else words.Add((ushort)Range(Value(arg, a), -32768, 65535));
                    }
                    break;
                case ".SPACE":
                    for (int i = 0; i < line.Size; i++) words.Add(0);
                    break;
                case "LET":
                {
                    int d = Reg(args[0]), v = Range(Value(args[1], a), -32768, 65535) & 0xFFFF;
                    words.Add(Isa.ByteWord(Isa.Let, d, v));
                    if (line.Size == 2) words.Add(Isa.ByteWord(Isa.High, d, v >> 8));
                    break;
                }
                case "HIGH":
                    Count(line, 2);
                    words.Add(Isa.ByteWord(Isa.High, Reg(args[0]), Range(Value(args[1], a), 0, 255)));
                    break;
                case "COPY":
                    Count(line, 2);
                    words.Add(Isa.NumberWord(Isa.SumNumber, Reg(args[0]), Reg(args[1]), 0));
                    break;
                case "FETCH":
                case "KEEP":
                {
                    Count(line, 2);
                    int d = Reg(args[0]);
                    string place = args[1];
                    if (place.Length < 3 || place[0] != '[' || place[place.Length - 1] != ']') throw new Problem($"{line.Op} needs an address in brackets, such as [R1+2]");
                    place = place.Substring(1, place.Length - 2).Trim();
                    int at = place.IndexOfAny(new[] { '+', '-' });
                    int b = Reg((at < 0 ? place : place.Substring(0, at)).Trim());
                    int n = at < 0 ? 0 : Value(place.Substring(at), a);
                    words.Add(Isa.NumberWord(line.Op == "FETCH" ? Isa.Fetch : Isa.Keep, d, b, Range(n, -32, 31)));
                    break;
                }
                case "WEIGH":
                    Count(line, 2);
                    if (Register(args[1]) >= 0) words.Add((ushort)(Isa.Weigh << 12 | Reg(args[0]) << 6 | Register(args[1]) << 3));
                    else words.Add(Isa.NumberWord(Isa.WeighNumber, 0, Reg(args[0]), Range(Value(args[1], a), -32, 31)));
                    break;
                case "VISIT":
                    Count(line, 1);
                    words.Add(Isa.VisitWord(Range(Value(args[0], a), 0, 0xFFF)));
                    break;
                case "BACK":
                    if (args.Count > 1) Count(line, 1);
                    words.Add((ushort)(Isa.Back << 12 | (args.Count == 0 ? Isa.Link : Reg(args[0])) << 6));
                    break;
                case "STOP":
                    Count(line, 0);
                    words.Add(Isa.Stop << 12);
                    break;
                default:
                    throw new Problem($"unknown instruction '{line.Op}'");
            }
        }
    }
}
