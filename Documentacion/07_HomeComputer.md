# 07 · Ordenador doméstico

Escena `HC_HomeComputer` · código en `Project/Assets/07_HomeComputer`.

## Idea

Un ordenador pequeño de 16 bits, de diseño propio, que se puede mirar a todos los niveles: el programa en su
pantalla, el ensamblador que lo ha hecho, la instrucción en curso, los bloques del procesador encendiéndose con
los datos y, al acercarse, las puertas que hay dentro. El juego lo ejecutan puertas NAND.

## Qué es puerta y qué no

- **Puertas**: todo el procesador. La lógica es un chip de la librería de la 02, hecho solo de NAND (8.314). Lo que
  recuerda son 183 biestables: 8 registros de 16 bits, PC, IR, MAR, cuatro indicadores, dos de fase y uno de parada.
  El biestable se toma como segunda primitiva; la 04 lo construye con NAND.
- **No son puertas**: la memoria de 4.096 palabras (un array tras sus patillas de dirección y datos), la pantalla,
  las teclas y el reloj de 60 Hz.

## La máquina

- Registros R0–R7. `VISIT` guarda la vuelta en R7.
- Memoria de 4.096 palabras de 16 bits. Programa y datos comparten memoria.
- Imagen de 64 × 48 en 4 tonos en `0xE00`–`0xF7F`: 8 píxeles por palabra, el de la izquierda en los bits bajos.
- `0xFF0`: teclas (1 arriba, 2 abajo, 4 izquierda, 8 derecha, 16 espacio). `0xFF1`: cuenta sesentavos de segundo.
- Indicadores Z (cero), N (negativo), C (acarreo o préstamo) y V (desbordamiento).
- Cada instrucción son dos ciclos (buscar y ejecutar); `FETCH` y `KEEP` añaden un tercero de memoria.

## Instrucciones

Campos: `ddd`, `aaa`, `bbb` son registros; `n` un número.

| Ensamblador | Bits 15–0 | Hace |
|---|---|---|
| `SUM rd, ra, rb` | `0000 ddd aaa bbb 000` | rd = ra + rb |
| `TAKE rd, ra, rb` | `0000 ddd aaa bbb 001` | rd = ra − rb |
| `BOTH rd, ra, rb` | `0000 ddd aaa bbb 010` | Y bit a bit |
| `EITHER rd, ra, rb` | `0000 ddd aaa bbb 011` | O bit a bit |
| `DIFFER rd, ra, rb` | `0000 ddd aaa bbb 100` | O exclusiva |
| `UP rd, ra, rb` | `0000 ddd aaa bbb 101` | desplaza a la izquierda |
| `DOWN rd, ra, rb` | `0000 ddd aaa bbb 110` | desplaza a la derecha |
| `SCALE rd, ra, rb` | `0000 ddd aaa bbb 111` | (ra × rb) / 256, con signo (coma fija 8.8) |
| `SUM rd, ra, n` | `0001 ddd aaa nnnnnn` | rd = ra + n, n de −32 a 31 (`TAKE` con número usa −n) |
| `LET rd, n` | `0010 ddd 000 nnnnnnnn` (bit 8 = 0) | rd = n, de 0 a 255 |
| `HIGH rd, n` | `0011 ddd 000 nnnnnnnn` | byte alto de rd = n |
| `FETCH rd, [ra+n]` | `0100 ddd aaa nnnnnn` | rd = memoria |
| `KEEP rd, [ra+n]` | `0101 ddd aaa nnnnnn` | memoria = rd |
| `GO`, `GOSAME`, `GOOTHER`, `GOLESS`, `GOATLEAST`, `GOUNDER`, `GONOTUNDER` | `0110 ccc nnnnnnnnn` | salto relativo (−256 a 255): siempre, =, ≠, < y ≥ con signo, < y ≥ sin signo |
| `VISIT n` | `0111 nnnnnnnnnnnn` | R7 = PC, PC = n |
| `BACK ra` | `1000 000 aaa 000000` | PC = ra (sin operando, R7) |
| `WEIGH ra, rb` | `1001 000 aaa bbb 000` | indicadores de ra − rb |
| `WEIGH ra, n` | `1010 000 aaa nnnnnn` | indicadores de ra − n |
| `UP/DOWN rd, ra, n` | `1011 ddd aaa 0 s nnnn` | desplaza n; s = 1 hacia abajo |
| `STOP` | `1100 000000000000` | para |

`LET` con un valor mayor que 255, negativo o aún no conocido ocupa dos palabras (`LET` y `HIGH`). `COPY rd, ra` es
`SUM rd, ra, 0`. Las operaciones 13–15 no hacen nada.

## Ensamblador

Dos pasadas. Admite etiquetas, constantes (`NOMBRE = valor`), `.data` (números, `'A'`, `"texto"`, etiquetas),
`.space n` y sumas de valores. Los errores dicen la línea: `line 12: unknown instruction 'JUMP'`. El desensamblador
escribe de cada una de las 65.536 palabras una línea que se ensambla en la misma palabra.

## Las puertas, compiladas

El simulador de la 01 es por eventos: bueno para ver retardos, lento para ejecutar un juego. Aquí el mismo chip se
aplana a NAND, se ordena por niveles (cada puerta después de las que la alimentan) y se evalúa una vez en ese orden.
Cada red guarda 64 bits, así que salen 64 máquinas por el precio de una: los tests las usan para probar 64
instrucciones a la vez. Un bloque del nivel superior solo se vuelve a evaluar si cambia algo de lo que lee; el
multiplicador, con las entradas retenidas a cero, casi nunca.

| Bloque | NAND |
|---|---|
| DECODE | 153 |
| REGISTER READ | 908 |
| OPERAND | 64 |
| ALU (con su sumador de 240) | 1.237 |
| HOLD + MULTIPLIER | 4.134 |
| RESULT | 353 |
| BRANCH | 689 |
| REGISTER WRITE | 572 |
| SEQUENCER | 204 |
| **Total** | **8.314** |

Comprobaciones: 131.072 instrucciones al azar dan lo mismo en las puertas que en el intérprete (registros,
indicadores, PC y memoria); la ALU y el multiplicador coinciden con C# en 64.000 parejas; y la evaluación compilada
coincide con el simulador por eventos de la 01.

## Programas

Todos en el ensamblador propio (`Programs.cs`).

| Programa | Qué hace | Instrucciones |
|---|---|---|
| Serpent | juego de la serpiente; juega solo hasta que se pulsa una tecla | sin fin |
| Rally | pala, bola y ladrillos; también juega solo | sin fin |
| Fractal | conjunto de Mandelbrot en coma fija 8.8 | 506.833 |
| Sorting | ordenación de burbuja de 64 barras | 297.455 |
| Hello | texto con una fuente de 3 × 5 | 29.212 |

## Velocidad

Medido en la build de Windows (Mono) con la gráfica Intel UHD integrada a 1280 × 720:

| | Instrucciones por segundo mientras ejecuta |
|---|---|
| Puertas | 27.000 a 40.000 |
| Intérprete (turbo) | unos 35 millones |

Con el límite de 60 fotogramas y 5 ms de cada uno para la máquina, las puertas dan entre 8.500 y 12.500
instrucciones por segundo a 57-60 fps (medido con otros procesos cargando el equipo). En una fase de
búsqueda no se puede escribir un registro, así que no se evalúan los bloques cuyo resultado no se guarda: unas 6.700
puertas evaluadas por instrucción de las 8.314.

Si las puertas no llegan a la velocidad pedida, va más despacio la máquina, no la imagen: la simulación tiene 5 ms
por fotograma. En turbo pasa al intérprete, que se queda con el estado y luego lo devuelve.

## La vista

La pantalla arriba y el diagrama debajo. Los buses se encienden según las líneas de control de la fase. Con la
rueda, cada bloque se abre en sus chips y estos en los suyos: ALU → sumador → sumador completo → XOR → NAND, con el
bit de cada patilla. Los botones de «Look inside» van directamente a cada nivel.

## Pendiente

- La versión web no está medida.
- La memoria no es de puertas.
- El diagrama de los bloques grandes (multiplicador, decodificador) es una rejilla sin cables.

## Referencias

Nisan y Schocken, *The Elements of Computing Systems* (Nand2Tetris). El juego de instrucciones, el ensamblador y
los programas son propios.
