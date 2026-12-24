// Miguel Rodríguez Gallego
using UnityEngine;

namespace LogicSim.Menu
{
    /// <summary>
    ///     Single place to register the demos. Scene names must match the scenes in the build profile
    ///     (menu <c>Lab/Rebuild scenes and build settings</c> adds them).
    /// </summary>
    public static class DemoCatalog
    {
        public const string MenuScene = "MainMenu";
        public const string AppTitle = "Digital Logic Sim";
        public const string AppSubtitle = "From a NAND gate to a working computer, built from scratch in Unity";
        public const string Author = "Miguel Rodríguez Gallego";

        public const string Gates = "Gates";
        public const string Memory = "Memory";
        public const string Computer = "Computer";

        public static readonly string[] Categories = { Gates, Memory, Computer };

        public static string CategoryBlurb(string category) => category switch
        {
            Gates => "Wires, gates and chips made from other chips",
            Memory => "Circuits that remember",
            _ => "Putting it all together",
        };

        public static Color CategoryColor(string category) => category switch
        {
            Gates => new Color32(110, 205, 165, 255),
            Memory => new Color32(96, 190, 235, 255),
            _ => new Color32(235, 100, 90, 255),
        };

        public static readonly DemoInfo[] Demos =
        {
            new DemoInfo("01", "Gates & Wires", "Event-Driven Simulation", Gates,
                "A circuit editor on an event-driven simulator written from scratch: wires are nets, gates react only when an input changes and drive their output one tick later. Feedback is well defined, so latches remember and inverter rings oscillate; the timing diagram shows glitches that pure logic says cannot happen.",
                "GW_GatesAndWires",
                new[] { "Click a switch: flip it", "Drag a part: move it", "Drag from an output pin to an input pin: wire", "Right-click a part or an input pin: delete", "Wheel / middle drag: zoom and pan" },
                "Load the glitch circuit and flip A: the lamp should stay dark, as A AND NOT A is always 0, but NOT A arrives " +
                "three ticks late and a pulse slips through. The ring oscillator never settles: one edge runs round it every 10 ticks.",
                "Sebastian Lague, \"Exploring How Computers Work\" and \"Digital Logic Sim\""),

            new DemoInfo("02", "Custom Chips", "Hierarchical Circuits", Gates,
                "A chip editor on top of the event-driven simulator: chips are made of chips, all the way down to NAND. Open a library chip to see how it is built, build a new one on the board and save it, and it joins the palette for the next chip. A chip is flattened into NAND gates to run, so crossing a chip boundary costs no time, and the library saves to JSON.",
                "CC_CustomChips",
                new[] { "Click an input on the left: flip it", "Drag from an output pin to an input pin: wire", "Drag a chip: move it", "Right-click a chip or an input pin: delete", "Panel: add, open, save chips; save and load the library" },
                "Open ADD4 and follow a carry through the full adders. The panel counts the NAND gates each chip flattens to: " +
                "NOT is 1, XOR 4, a full adder 15, ADD4 60. Build something new from them, save it, and it can be used inside the next chip.",
                "Sebastian Lague, \"Digital Logic Sim\""),

            new DemoInfo("03", "Arithmetic", "Adders · ALU", Gates,
                "Two 8-bit ALUs in the style of Nand2Tetris's Hack, built from the chip library of 02 down to NAND and identical except for their adder: one ripples its carry bit by bit, the other works out every carry at once with a Kogge–Stone prefix tree. Six control bits pick among x+y, x−y, −x, x+1, x&y, x|y and the rest. Every change is replayed tick by tick as a logic-analyser trace of both.",
                "AR_Arithmetic",
                new[] { "Click a bit of x or y, or a control bit: flip it", "Panel: pick one of the 18 Hack functions", "Carry ripple: 255 + 1, the slowest change", "Replay, pause and speed of the trace" },
                "Press Carry ripple: in the top trace the sum bits fall one after another as the carry climbs. Press Random a few times: " +
                "lanes marked +n flicker before they settle, glitches a truth table never shows. The lookahead ALU settles in about half the ticks for 50 more NAND gates.",
                "Nisan & Schocken, \"The Elements of Computing Systems\" (Nand2Tetris)"),

            new DemoInfo("04", "Memory", "Latches · Registers · RAM", Memory,
                "Memory from feedback: two NANDs wired into each other hold a bit. From that SR latch come a D latch, an edge-triggered flip-flop, an 8-bit register and RAM of 8 and 64 bytes, each built from the one before, all down to NAND. A live timing diagram shows the latch following its input while the clock is high and the flip-flop sampling it only as the clock rises, and why two perfectly identical gates can oscillate for ever.",
                "ME_Memory",
                new[] { "Click d: flip the data line yourself", "Release SR latches: let go of /S and /R at once", "Panel: address and value, then Write: one clock cycle", "Click a word of the RAM: select it" },
                "Compare latch Q and flip-flop Q: the latch copies d whenever the clock is high, the flip-flop only at each rising edge. " +
                "Release the SR latches: the latch of identical gates oscillates for ever, the one with a slower gate settles at once.",
                "Nisan & Schocken, \"The Elements of Computing Systems\" (Nand2Tetris)"),

            new DemoInfo("05", "Tiny CPU", "Fetch · Decode · Execute", Computer,
                "An 8-bit computer in the spirit of Nand2Tetris's Hack, built only from the chips of the earlier demos: registers A and D, a program counter, the lookahead ALU of 03 and the RAM64 of 04, 9,860 NAND gates in all. Programs are written in its own Hack-style assembly and every instruction is simulated gate by gate, checked against a plain emulator after every cycle.",
                "TC_TinyCpu",
                new[] { "Panel: pick a program, then Run, Step or Reset", "Cycles per second: how fast the gates are clocked" },
                "Run Bubble sort and watch RAM[32..39] fall into order. Each cycle takes about 80 ticks for the gates to settle and some 4,600 events, " +
                "most of them the clock reaching the RAM's 512 flip-flops. The emulator check never disagrees.",
                "Sebastian Lague, \"Digital Logic Sim\"; Ben Eater, 8-bit computer"),

            new DemoInfo("06", "Minimiser", "Karnaugh Map · Quine–McCluskey", Gates,
                "From a truth table to the smallest two-level circuit that does it. Fill in the map; the groups, the formula and the gates follow, and the circuit runs on the simulator of 01, slowly enough to watch a glitch go through it.",
                "MN_Minimiser",
                new[] { "Click a cell of the map: 0, 1 or × (never comes)", "Click an input: flip it", "Space: stop or go on changing the inputs", "Panel: ready-made tables, No glitches, speed" },
                "On the multiplexer, F should stay at 1 while A changes, yet it drops for a tick whenever A falls: one group lets go before the " +
                "other takes hold. Turn on No glitches: a group that is not needed for the result bridges the two. On the digit display, the × cells are digits that never come, free to be whatever makes the circuit smaller.",
                "Karnaugh (1953); McCluskey, \"Minimization of Boolean Functions\" (1956)"),

            new DemoInfo("07", "Home Computer", "A Game from NAND Gates", Computer,
                "A small 16-bit computer to see at every level: the program on its screen, the assembler that made it, the instruction running and the blocks of the processor lighting up as data moves. Zoom into a block and it opens into the chips it is made of, down to the NAND gates, which is what runs the game.",
                "HC_HomeComputer",
                new[] { "Arrows or WASD: play; let go and it plays itself", "Wheel: zoom into the processor, down to NAND", "Middle or right drag: move; Shift+R: see it all", "Panel: programs, speed, step, source and listing", "Listing: click a line to stop there" },
                "Pause and press Phase: fetch, execute and, for a load or a store, a third phase, each lighting its own buses. " +
                "Zoom into the ALU, then the adder, then one full adder: the bits on those NANDs are the ones adding up the snake's next position.",
                "Nisan & Schocken, \"The Elements of Computing Systems\" (Nand2Tetris)"),
        };

        public static bool TryGet(string scene, out DemoInfo demo)
        {
            foreach (var d in Demos)
            {
                if (d.Playable && d.Scene == scene)
                {
                    demo = d;
                    return true;
                }
            }
            demo = default;
            return false;
        }
    }
}
