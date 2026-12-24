# Digital Logic Sim

[![CI](https://github.com/miguelrg14/U_Digital-Logic-Sim/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_Digital-Logic-Sim/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A digital logic simulator written from scratch in Unity (C#, URP): from a single NAND gate to adders, memory, a small working CPU and a computer that runs games. All in one project, all started from one menu.

Each demo starts from an idea I studied elsewhere, often one of Sebastian Lague's Coding Adventures. I write it again from zero with my own architecture, tests and measurements, and add something the original does not have.

## Demos

| # | Technique | Demo |
|---|-----------|------|
| 01 | Event-driven simulation · gate delays · timing diagram | Gates and wires |
| 02 | Hierarchical chips · flattening to NAND · JSON library | Custom chips |
| 03 | Ripple vs lookahead adders · Hack ALU · settle traces | Arithmetic |
| 04 | SR and D latches · flip-flop · register · RAM8 and RAM64 | Memory |
| 05 | 8-bit Hack-style computer · own assembler · four programs | Tiny CPU |
| 06 | Karnaugh map · Quine–McCluskey · hazard-free covers | Minimiser |
| 07 | 16-bit computer of NAND gates · own assembler · games · zoom to the gate | Home Computer |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Gates and wires** | **02 · Custom chips** |
|---|---|
| ![A switch feeding an AND gate directly and through three inverters; the timing diagram shows a three-tick pulse on the output that logic says cannot happen](docs/media/01_gates_and_wires.png) | ![A full adder opened in the chip editor: two half adders and an OR, with its truth table in the panel](docs/media/02_custom_chips.png) |
| **02 · ADD4: four full adders, 60 NAND gates** | **03 · Arithmetic** |
| ![ADD4 adding 15 and 0 with a carry in: the carry runs through all four full adders](docs/media/02_custom_chips_add4.png) | ![Two 8-bit ALUs adding 30 and 160: the ripple-carry one glitches for 35 ticks, the lookahead one settles in 21](docs/media/03_arithmetic.png) |
| **04 · Memory** | **05 · Tiny CPU** |
| ![Timing diagram of a D latch and a flip-flop on the same clock and data, two SR latches let go at once (one oscillates for ever), and eight bytes of RAM](docs/media/04_memory.png) | ![The 8-bit computer halfway through a bubble sort: program listing, registers, instruction pins and the 64 bytes of RAM](docs/media/05_tiny_cpu.png) |
| **06 · Minimiser (glitch)** | **06 · Minimiser (digit display)** |
| ![A multiplexer on the map and as three NANDs; the timing diagram shows the output drop for one tick as A falls](docs/media/06_minimiser_glitch.png) | ![Segment a of a digit display: four coloured groups on the map, one of them made of its four corners, and the circuit they give](docs/media/06_minimiser_digit.png) |
| **07 · Home Computer** | **07 · Inside one full adder** |
| ![A screen playing a snake game above the block diagram of the processor, with the buses of the instruction in progress lit](docs/media/07_home_computer.png) | ![The NAND gates of an XOR inside a full adder of the ALU, with the bit on every wire](docs/media/07_home_computer_nand.png) |

## Highlights

- **Gates and wires (01).** A gate-level simulator written from scratch, which every later demo runs on. Wires are nets holding one bit. A gate is evaluated only when one of its inputs changed, and it drives its output one tick later through a time-ordered event queue (a binary heap). The delay makes feedback well defined: a NAND latch remembers its bit, a ring of five inverters oscillates with a period of exactly 10 ticks, and a glitch shows up where logic says none can be: A AND NOT A lets a 3-tick pulse through when A rises, because NOT A arrives late. In a 64-bit ripple adder, single-bit changes cost 230 times fewer gate evaluations than evaluating every gate every tick; a carry through 32 bits takes 65 ticks, two gate delays per bit. The editor keeps each output's value when the circuit is rebuilt, so adding a wire does not wipe a latch.
- **Custom chips (02).** Chips are made of chips, down to NAND, the one primitive: NOT is 1 NAND, AND 2, OR 3, XOR 4, a half adder 6, a full adder 15, a 4-bit adder 60. A chip may only use chips defined before it; containing itself, directly or deep inside, is refused, as is deleting a chip another one uses. To run, a chip is flattened into NAND gates on the simulator of 01. Each part's outputs get their nets before any part is built, so chips can be wired in loops. A part that drives one of the chip's outputs drives that net itself, so crossing a chip boundary costs no time: an AND settles in the same ticks as its two NANDs would. The library saves to and loads from JSON with the positions and colours of everything, and its truth tables come back identical. A bug found by the tests: `AddGate(kind, output, a, b)` picked the overload whose third argument was the delay. Inputs now always go as an array.
- **Arithmetic (03).** Two 8-bit ALUs in the style of the Hack ALU of Nand2Tetris, built from the chip library of 02 and identical except for their adder. The ripple-carry adder is two ADD4 in a row, 120 NAND. The lookahead one is a Kogge–Stone prefix tree, 170 NAND: each bit generates or propagates a carry, bit 0 absorbs the carry in, and three levels at distance 1, 2 and 4 combine spans until every carry is known. Its prefix cell is 5 NAND: g = NAND(NOT g_hi, NAND(p_hi, g_lo)), p = p_hi AND p_lo. Six control bits (zx, nx, zy, ny, f, no) pick the function; x−y, for one, is NOT(NOT x + y). Every change is replayed as a tick-by-tick trace of both ALUs. Across 4,000 random changes the ripple adder's worst settling time is 35 ticks and the lookahead's 13. Over 3,000 random changes the ripple adder shows 8,710 glitching output bits, one of them flipping 10 more times than it had to.
- **Memory (04).** Feedback does it: two NANDs wired into each other hold a bit. From that SR latch come a D latch (4 NAND), a master–slave flip-flop (9), an 8-bit register with load (104), RAM8 (1,091) and RAM64 (8,987), each from the one before. Two identical gates let go of /S and /R on the same tick chase each other for ever; real gates are never alike, so the SR latch gives one NAND a second tick of delay and settles. That needed inertial delays in the simulator of 01: a change that is undone before it lands is cancelled, so a pulse shorter than a gate never gets through it. Gates of one tick behave exactly as before. A RAM64 clock cycle applies 3,346 events, almost all of them the clock reaching its 512 flip-flops; the write itself adds 141. The slower gate is Q's, so /Q always moves first and every flip-flop powers up holding 0. The timing diagram also shows the latch's setup time: about five ticks, because its reset path runs through the slower gate.
- **Tiny CPU (05).** An 8-bit computer in the spirit of Hack from Nand2Tetris, made only of the chips of 01–04: registers A and D, an 8-bit program counter (8 flip-flops, an incrementer of half adders, two bus multiplexers), the lookahead ALU and RAM64. The CPU is 873 NAND and the whole computer 9,860. Instructions are 16 bits from a ROM outside the chip; data is 8 bits. Its own assembler handles labels, variables and Hack's dest=comp;jump syntax, and a reference emulator in plain C# runs alongside. Every register and every byte of RAM are compared after every cycle of four programs (sum, multiply, Fibonacci, bubble sort), 2,177 cycles in all, and they always agree. A cycle takes up to 84 ticks to settle and about 4,600 events. The tests caught a setup-time violation of the simulator's own making: reset and the clock edge set on the same tick let the flip-flops catch pc + 1, so the program started at 1.
- **Minimiser (06).** From a truth table to the smallest two-level circuit. Quine–McCluskey finds every group that cannot grow; an exact search then picks the fewest that reach every 1, giving up on a branch once groups that share nothing already cost too much. Run on all 65,536 functions of four inputs, it goes from 8.0 products to 4.13 on average, and from 88 transistors to 39. The smallest circuit is not always the best: 63 % of those functions glitch, dropping for a tick when a single input changes, because one group lets go before another takes hold. Asking that every two neighbouring 1s share a group, with the same search, removes all of them for 8 more transistors on average, checked by simulating every change on the simulator of 01. Leaving free the six codes that are not digits takes a seven-segment decoder from 252 transistors to 158.
- **Home Computer (07).** A 16-bit computer of my own design whose whole processor is 8,314 NAND gates and 183 flip-flops: the snake-like game on its screen is run by them. Memory, screen, keys and timer are plain C# behind the processor's pins. The chip of the library of 02 is flattened and sorted so each gate is evaluated after those that feed it; a net holds 64 bits, so the tests run 64 machines at once, and 131,072 random instructions give the same registers, flags and memory as a plain interpreter. Measured on the integrated Intel UHD chip at 1280×720, the gates run 27,000 to 40,000 instructions a second while they run and the interpreter about 35 million; with 5 ms of each frame for the machine that is some 8,500 to 12,500 a second on the gates, at 57 to 60 fps, enough for the games. The assembler names the line of every mistake, and all 65,536 words disassemble to a line that assembles back. Zoom into any block and it opens into its chips, down to NAND, with the bit on every wire.
- **Modular project.** Every demo has its own folder and assembly, and the plain C# core runs without a scene, so EditMode tests cover it.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `LogicSim.GatesAndWires.Tests` | Every gate follows its truth table; XOR from four NANDs is correct and settles in three gate delays; a 32-bit ripple adder adds 200 random pairs and its longest carry takes two ticks per bit; events cost over 20 times fewer evaluations than evaluating every gate every tick; a ring of five inverters flips every 5 ticks and never settles; the NAND latch remembers after its inputs are released, and across a rebuild; A AND NOT A glitches for exactly three ticks rising and not at all falling; the heap returns items in order |
| `LogicSim.CustomChips.Tests` | NOT, AND, OR, XOR, half adder, full adder and ADD4, built only from NAND, match their truth tables; NAND counts add up through the hierarchy and flattening adds no gates; chip boundaries add no delay (ADD4 settles within 20 ticks); a chip cannot contain itself, an unknown chip or a wire to a missing pin, and a chip in use cannot be removed; the library saves and loads back with the same truth tables, colours and positions; a new chip built from library chips behaves as one; an output wired straight from an input gets a buffer |
| `LogicSim.Arithmetic.Tests` | MUX and PREFIX truth tables; both 8-bit adders checked on all 131,072 input pairs with carry; NAND counts (MUX 4, PREFIX 5, ADD8 120, lookahead 170, ALU 320 and 370); the lookahead adder settles at least a third faster in the worst case; the ripple adder glitches while its carry travels; both ALUs match a reference on all 64 control combinations; the 18 Hack functions do what their names say; the ALUs survive the library file |
| `LogicSim.Memory.Tests` | The SR latch sets, resets and holds; two identical gates released together never settle while a slower gate settles; the D latch is transparent while enabled; the flip-flop only changes on the rising edge; a register loads only when asked; RAM8 and RAM64 remember every word through 400 random reads and writes; the clock costs far more events than the write; NAND counts; gate delays survive the library file |
| `LogicSim.TinyCpu.Tests` | The assembler produces Hack's encodings and disassembles back; INC8 on all 256 inputs; the counter resets, loads, counts and wraps; the emulator runs all four programs to their results; the gate-level computer matches the emulator on every register and RAM byte after every cycle of every program; NAND counts |
| `LogicSim.Minimiser.Tests` | All 256 functions of three inputs are right and cost the same as the cheapest found by brute force; random tables of 4, 5 and 6 inputs are right with and without the glitch-free option; primes cannot grow; known answers, with a ring where nothing is forced; free cells save over a quarter of the transistors; the gates do what the table says and settle in time; the multiplexer glitches until the spare group is added, and no glitch-free circuit ever does; cells side by side on the map differ in one input, across the edges too, and every group is a rectangle |
| `LogicSim.HomeComputer.Tests` | Gates and interpreter agree over 131,072 random instructions on 64 lanes and 100,000 more on the single machine; ALU and multiplier gates match C# on random and edge operands; the compiled evaluator agrees with the event-driven simulator of 01; NAND counts; every word disassembles and assembles back; errors name their line; each program does what it says (bars sorted, fractal equal to C# fixed point, text dot for dot, the snake eats alone and dies biting itself, the paddle game misses when nobody moves); breakpoints and clock phases; running allocates nothing |

## How to run

1. Open the `Project/` folder with Unity Hub (Unity 6000.7.0f1).
2. Open `Assets/_Menu/Scenes/MainMenu.unity` and press Play.

## Adding a demo

1. Create `Assets/NN_Name/` with its own `.asmdef` that references `LogicSim.Shared`.
2. Put the logic in plain C# under `Scripts/Core`, so EditMode tests can run it without a scene.
3. Mark the MonoBehaviour that runs the demo with `[DemoScene("SceneName")]`.
4. Fill in its entry in `Assets/_Menu/Scripts/DemoCatalog.cs` with the scene name.
5. Run **Lab → Rebuild scenes and build settings**: it creates the scene and adds it to the build profile.

## Project structure

```
Project/                        Unity project
  Assets/
    _Menu/                      Main menu, demo catalog, help panel, navigation and editor setup
    _Shared/                    Code reused by every demo: skin, settings panel, charts, shape drawing, cameras, input
    01_GatesAndWires/           Event-driven simulator, board editor model, presets, editor demo
    02_CustomChips/             Chip library, flattening to NAND, truth tables, JSON, chip editor
    03_Arithmetic/              Adders, prefix tree, Hack-style ALU, settle traces
    04_Memory/                  Latches, flip-flop, register, RAM8 and RAM64, live timing diagram
    05_TinyCpu/                 CPU and computer chips, assembler, emulator, programs, machine view
    06_Minimiser/               Quine–McCluskey, Karnaugh map, two-level NAND circuits, glitch check
    07_HomeComputer/            Processor chips, levelised gate evaluator, interpreter, assembler, programs, zoomable diagram
Documentacion/                  Study notes for each demo (Spanish)
docs/media/                     Screenshots for this README
```

## References

- Maurice Karnaugh, "The Map Method for Synthesis of Combinational Logic Circuits" (1953); Edward McCluskey, "Minimization of Boolean Functions" (1956): demo 06.
- Noam Nisan and Shimon Schocken, [The Elements of Computing Systems](https://www.nand2tetris.org/): the idea of building a computer up from NAND, demos 03 to 05 and 07. The instruction set of 07 is my own.
- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
