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
                "Pack a circuit into a chip, reuse it inside other chips, and save and load the library.",
                null, null, null, "Sebastian Lague, \"Digital Logic Sim\""),

            new DemoInfo("03", "Arithmetic", "Adders · ALU", Gates,
                "From a half adder to an 8-bit ALU, with buses and displays.",
                null, null, null, "Nisan & Schocken, \"The Elements of Computing Systems\" (Nand2Tetris)"),

            new DemoInfo("04", "Memory", "Latches · Registers · RAM", Memory,
                "Feedback loops that remember a bit, grown into registers and RAM.",
                null, null, null, "Nisan & Schocken, \"The Elements of Computing Systems\" (Nand2Tetris)"),

            new DemoInfo("05", "Tiny CPU", "Fetch · Decode · Execute", Computer,
                "A small processor built only from the chips of the earlier demos, running its own programs.",
                null, null, null, "Sebastian Lague, \"Digital Logic Sim\"; Ben Eater, 8-bit computer"),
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
