# Digital Logic Sim

[![CI](https://github.com/miguelrg14/U_Digital-Logic-Sim/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_Digital-Logic-Sim/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A digital logic simulator written from scratch in Unity (C#, URP): from a single NAND gate to adders, memory and a small working CPU. All in one project, all started from one menu.

Each demo starts from an idea I studied elsewhere, often one of Sebastian Lague's Coding Adventures. I write it again from zero with my own architecture, tests and measurements, and add something the original does not have.

## Demos

| # | Technique | Demo | Status |
|---|-----------|------|--------|
| 01 | Event-driven simulation · gate delays · timing diagram | Gates and wires | ✅ |
| 02 | Hierarchical circuits | Custom chips | Planned |
| 03 | Adders · ALU | Arithmetic | Planned |
| 04 | Latches · registers · RAM | Memory | Planned |
| 05 | Fetch · decode · execute | Tiny CPU | Planned |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Gates and wires** | |
|---|---|
| ![A switch feeding an AND gate directly and through three inverters; the timing diagram shows a three-tick pulse on the output that logic says cannot happen](docs/media/01_gates_and_wires.png) | |

## Highlights

- **Gates and wires (01).** A gate-level simulator written from scratch, which every later demo runs on. Wires are nets holding one bit. A gate is evaluated only when one of its inputs changed, and it drives its output one tick later through a time-ordered event queue (a binary heap). The delay makes feedback well defined: a NAND latch remembers its bit, a ring of five inverters oscillates with a period of exactly 10 ticks, and a glitch shows up where logic says none can be: A AND NOT A lets a 3-tick pulse through when A rises, because NOT A arrives late. In a 64-bit ripple adder, single-bit changes cost 230 times fewer gate evaluations than evaluating every gate every tick; a carry through 32 bits takes 65 ticks, two gate delays per bit. The editor keeps each output's value when the circuit is rebuilt, so adding a wire does not wipe a latch.
- **Modular project.** Every demo has its own folder and assembly, and the plain C# core runs without a scene, so EditMode tests cover it.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `LogicSim.GatesAndWires.Tests` | Every gate follows its truth table; XOR from four NANDs is correct and settles in three gate delays; a 32-bit ripple adder adds 200 random pairs and its longest carry takes two ticks per bit; events cost over 20 times fewer evaluations than evaluating every gate every tick; a ring of five inverters flips every 5 ticks and never settles; the NAND latch remembers after its inputs are released, and across a rebuild; A AND NOT A glitches for exactly three ticks rising and not at all falling; the heap returns items in order |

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
Documentacion/                  Study notes for each demo (Spanish)
docs/media/                     Screenshots for this README
```

## References

- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
