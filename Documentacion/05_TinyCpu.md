# 05 · CPU

Escena `TC_TinyCpu` · código en `Project/Assets/05_TinyCpu`.

## Idea

Un ordenador de 8 bits al estilo del Hack de *Nand2Tetris*, hecho solo con los chips de las demos anteriores
hasta NAND, que ejecuta programas escritos en su propio ensamblador. Como en el *Digital Logic Sim* de Lague, todo
se simula puerta a puerta. Aquí, además, cada ciclo se compara con un emulador.

## Arquitectura

- **Instrucciones de 16 bits**, que vienen de una ROM fuera del chip.
  - Bit 15 = 0: carga los 8 bits bajos en A.
  - Bit 15 = 1: x = D e y = A, o RAM[A] si el bit 12 está activo. Los bits 11–6 controlan la ALU de la 03, los
    bits 5–3 guardan el resultado en A, D o RAM[A], y los bits 2–0 saltan a A si el resultado es < 0, = 0 o > 0.
- **Datos de 8 bits.** La RAM64 de la 04 se direcciona con los 6 bits bajos de A.
- **PC**: 8 flip-flops, un incrementador de medios sumadores y dos multiplexores de bus. Reset tiene prioridad
  sobre load, y load sobre inc.

| Chip | NAND |
|---|---|
| INC8 | 49 |
| CPU | 873 |
| COMPUTER (CPU + RAM64) | 9.860 |

## Ensamblador y emulador

- `Assembler`: la sintaxis de Hack (`@valor`, `@etiqueta`, `@variable`, `dest=comp;jump`). R0–R15 son las primeras
  direcciones y las variables se asignan desde la 16. También desensambla.
- `Emulator`: la misma máquina en unas líneas de C#, para comparar.
- `Machine`: en cada ciclo pone ROM[pc] en los 16 pines de instrucción, deja que la lógica se asiente y da un
  flanco de reloj. Después compara A, D, PC y los 64 bytes de RAM con el emulador. La RAM se lee directamente de
  las redes de cada registro (`Compiled.Nested`), sin tocar sus pines.

## Programas

| Programa | Resultado | Ciclos |
|---|---|---|
| Sum | R0 = 1 + … + 20 = 210 | 296 |
| Multiply | R2 = 13 × 17 = 221 | 220 |
| Fibonacci | RAM[32..44] = 1, 1, 2, … 233 | 227 |
| Bubble sort | RAM[32..39] ordenados | 1.434 |

Un ciclo tarda como mucho 84 ticks en asentarse y aplica unos 4.600 eventos, casi todos del reloj llegando a los
flip-flops de la RAM.

## Un fallo de setup que encontraron los tests

`Reset()` activaba el reset y el flanco de reloj en el mismo tick. Los maestros de los flip-flops del PC aún
tenían pc + 1, y el programa empezaba en la instrucción 1. Antes no se veía porque los flip-flops arrancaban a 1
(PC = 255, y 255 + 1 = 0). Ahora el reset se asienta antes del flanco.

## Demo

- **Izquierda**: el listado con la instrucción actual resaltada.
- **Centro**: los pines de instrucción, PC, A y D en LEDs, y la RAM byte a byte. RAM[A] aparece recuadrada y la
  última escritura destella.
- **Panel**: programa, ciclos por segundo, paso a paso, reset, ticks y eventos del último ciclo, el ciclo más
  lento y el resultado de la comparación con el emulador.

## Referencias

Nisan y Schocken, *The Elements of Computing Systems* (Nand2Tetris), caps. 4–6. Sebastian Lague, *Digital Logic
Sim* (`R10`). No se usa código de nadie.
