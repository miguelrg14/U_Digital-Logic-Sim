# Documentación · Digital Logic Sim

Apuntes de estudio de cada demo: qué técnica es, de dónde sale, qué he hecho distinto y qué queda por hacer.

## Método de trabajo

1. Ver el vídeo o leer el artículo de referencia.
2. Leer el código original **solo como referencia** (los repos de Sebastian Lague están en
   <https://github.com/SebLague>).
3. Cerrar el original y escribir la demo desde cero en este repo: núcleo en C# puro (`Scripts/Core`), un
   MonoBehaviour con `[DemoScene("Nombre")]` y tests EditMode que **midan** algo.
4. Añadir algo que el original no tenga y contarlo en el README.
5. Registrar la demo en `_Menu/Scripts/DemoCatalog.cs` y ejecutar **Lab → Rebuild scenes and build settings**.

## Hoja de ruta

| # | Demo | Referencia | Qué aporto yo |
|---|------|------------|---------------|
| 01 | Puertas y cables | Lague, *Digital-Logic-Sim* (`R10`), *Exploring How Computers Work* | Simulación por eventos con tests |
| 02 | Chips propios | Lague, *Digital-Logic-Sim* (`R10`) | Guardado y carga de librerías |
| 03 | Aritmética | Nand2Tetris | ALU de 8 bits verificada en tests |
| 04 | Memoria | Nand2Tetris | De latch a RAM |
| 05 | CPU | Lague; Ben Eater | Programas propios en ensamblador |
| 06 | Minimizador | Karnaugh (1953); McCluskey (1956) | Búsqueda exacta, circuitos sin glitches comprobados puerta a puerta |
| 07 | Ordenador doméstico | Nand2Tetris | Máquina propia de 16 bits, juegos que corren sobre NAND, acercamiento hasta las puertas |

## Demos

- [01 · Puertas y cables](01_GatesAndWires.md)
- [02 · Chips propios](02_CustomChips.md)
- [03 · Aritmética](03_Arithmetic.md)
- [04 · Memoria](04_Memory.md)
- [05 · CPU](05_TinyCpu.md)
- [06 · Minimizador](06_Minimiser.md)
- [07 · Ordenador doméstico](07_HomeComputer.md)
