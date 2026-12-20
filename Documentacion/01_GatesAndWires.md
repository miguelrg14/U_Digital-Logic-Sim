# 01 · Puertas y cables

Escena `GW_GatesAndWires` · código en `Project/Assets/01_GatesAndWires`.

## Idea

En *Exploring How Computers Work* y *Digital Logic Sim*, Lague parte de la puerta NAND y conecta cables a mano.
Reescribo desde cero el simulador, que será el núcleo de todas las demos de este repo, y le añado lo que el
original no muestra: el **tiempo**. Cada puerta tarda un tick, y eso se ve.

## Simulación por eventos

- **Redes y puertas.** Una red (cable) guarda un bit. Una puerta lee redes y conduce una red con un retardo de
  ≥ 1 tick.
- **Eventos.** Cambiar una red encola un evento `(tiempo, red, valor)` en un montículo binario, ordenado por
  tiempo y orden de llegada. En cada tick:
  1. Se aplican los eventos que tocan.
  2. Se marcan (una sola vez) las puertas alimentadas por redes que **de verdad** cambiaron.
  3. Se evalúan y se encola su salida en `t + retardo`, pero solo si difiere del valor *proyectado* de esa red.
- **Retardo de transporte.** Los pulsos cortos no se pierden, así se ven los glitches.
- **Realimentación.** Con retardo ≥ 1, los bucles están bien definidos: un latch recuerda y un anillo de
  inversores oscila.

## Resultados (tests)

| Medida | Valor |
|---|---|
| XOR con 4 NAND | 3 retardos de puerta (+1 del interruptor) |
| Acarreo a través de un sumador de 32 bits | 65 ticks (2 por bit + 1) |
| Sumador de 64 bits, 100 cambios de un bit | 235 evaluaciones frente a 54 080 evaluando todo en cada tick (230×) |
| Anillo de 5 inversores | Periodo de 10 ticks; nunca se estabiliza |
| A AND NOT A al subir A | Pulso de 3 ticks (el retardo de los 3 NOT); al bajar, ninguno |

## Estados iniciales

- **Latch SR de NAND.** Si las dos salidas empiezan iguales, dos puertas idénticas oscilarían para siempre
  (metaestabilidad en versión digital). El preset arranca con Q = 1.
- **Anillo.** Empieza con valores alternos, de modo que solo un inversor está en desacuerdo y un único flanco
  da la vuelta (periodo 2·5). Si todo empieza a 0, los 5 cambian a la vez y el periodo es 2.

## Editor

- Interruptores, lámparas, reloj y puertas NAND, AND, OR, XOR y NOT.
- Cables arrastrando de una salida a una entrada; clic derecho para borrar.
- El circuito se recompila tras cada edición, conservando el valor de cada salida: añadir un cable no borra
  lo que guarda un latch.
- Un cable brilla un instante al cambiar, para seguir el frente de onda.
- El diagrama de tiempos muestra interruptores y lámparas tick a tick.

## Tests (`LogicSim.GatesAndWires.Tests`)

Tablas de verdad, XOR con NAND, sumador de 32 bits (200 sumas aleatorias y el acarreo más largo), coste de
los eventos frente a evaluarlo todo, anillo oscilador, latch (también tras recompilar), glitch y montículo.

## Ideas tomadas

Sebastian Lague, *Exploring How Computers Work* y *Digital Logic Sim* (`R10`). No se usa su código.
