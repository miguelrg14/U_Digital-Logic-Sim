# 03 · Aritmética

Escena `AR_Arithmetic` · código en `Project/Assets/03_Arithmetic`.

## Idea

Una ALU de 8 bits como la del ordenador Hack de *Nand2Tetris*, construida con la biblioteca de chips de la 02
hasta llegar a NAND. Hay dos ALU idénticas salvo por el sumador, para comparar cuánto tarda cada una en dar
el resultado correcto.

## Chips nuevos

| Chip | Cómo | NAND |
|---|---|---|
| MUX | `sel ? b : a` con 4 NAND | 4 |
| PREFIX | combina (g, p) de un tramo con el de debajo: g = NAND(NOT g_hi, NAND(p_hi, g_lo)), p = p_hi AND p_lo | 5 |
| ADD8 | dos ADD4 en serie: el acarreo pasa bit a bit | 120 |
| ADD8 LOOKAHEAD | Kogge–Stone: cada bit genera (a·b) o propaga (a⊕b); el bit 0 absorbe el acarreo de entrada; tres niveles a distancia 1, 2 y 4 | 170 |
| ALU8 / ALU8 LOOKAHEAD | zx, nx, zy, ny, f, no + banderas zr y ng | 320 / 370 |

Los seis bits de control ponen x a cero o lo invierten (y igual), eligen entre x+y y x&y, e invierten el
resultado. De ahí salen las 18 funciones de Hack: x−y, por ejemplo, es NOT(NOT x + y).

## Medidas (tests)

- Los dos sumadores, comprobados con los 131.072 pares de entrada, con y sin acarreo.
- En 4.000 cambios aleatorios y el caso 255 + 1, el peor tiempo de asentamiento es de 35 ticks con rizado y 13
  con lookahead.
- Glitches: en 3.000 cambios aleatorios, el sumador con rizado da 8.710 bits de salida que cambian más veces de
  las necesarias. Uno llega a 10 cambios de más. La tabla de verdad, que solo mira valores asentados, no ve
  ninguno.
- Las dos ALU coinciden con una referencia escrita a partir de su definición en las 64 combinaciones de control.

## Demo

- Arriba, los bits de x, y y los seis de control, que se pueden pulsar. El panel elige entre las 18 funciones.
- Debajo, una traza tipo analizador lógico de cada ALU: out0–out7, zr y ng tick a tick desde el último cambio,
  reproducida a la velocidad elegida.
- La línea amarilla marca cuándo se asentó la salida. Un carril marcado `+n` cambió n veces de más: un glitch.
- "Carry ripple" hace 255 + 0 y luego 255 + 1, el peor caso para el rizado.

## Referencias

Nisan y Schocken, *The Elements of Computing Systems* (Nand2Tetris), cap. 2. Kogge y Stone (1973) para el
sumador de prefijos. No se usa código de nadie.
