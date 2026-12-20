# 04 · Memoria

Escena `ME_Memory` · código en `Project/Assets/04_Memory`.

## Idea

La memoria sale de la realimentación: dos NAND conectadas la una a la otra guardan un bit. Desde ahí, como en
*Nand2Tetris*, cada chip se construye con el anterior.

| Chip | Cómo | NAND |
|---|---|---|
| SR LATCH | dos NAND cruzadas, entradas activas a nivel bajo (/S, /R) | 2 |
| D LATCH | 2 NAND + SR LATCH: con e = 1, Q sigue a d | 4 |
| D FLIP-FLOP | maestro abierto con el reloj bajo y esclavo con el reloj alto: Q solo cambia en el flanco de subida | 9 |
| REGISTER | 8 × (MUX de carga + flip-flop) | 104 |
| DMUX / DMUX8 / MUX8 | árboles para seleccionar la palabra | 5 / 35 / 28 |
| RAM8 | 8 registros, DMUX8 para la carga, un MUX8 por bit para leer | 1.091 |
| RAM64 | 8 RAM8 con la misma estructura | 8.987 |

## Puertas idénticas que no se deciden

Si se sueltan /S y /R en el mismo tick, dos puertas exactamente iguales pasan a la vez a 0, luego a 1, y así
para siempre. Las puertas reales nunca son iguales, así que el SR LATCH da a una de sus NAND un tick más de
retardo (`PartInstance.Delay`, que se guarda en el JSON) y se asienta. `SR LATCH (EVEN)` mantiene la versión
simétrica para enseñarlo. La lenta es la de Q: /Q se mueve siempre antes, así que todos los flip-flops se
encienden guardando 0 y la RAM arranca a cero.

## Retardo inercial

Con retardo de transporte, el latch de puerta lenta también oscilaba: el pulso de un tick seguía viajando
aunque la puerta ya hubiera cambiado de opinión. Las puertas reales tienen retardo inercial, y así queda ahora
el simulador de la 01:

- Cada red tiene un número de generación.
- Si una puerta vuelve a su valor actual antes de que llegue el cambio pendiente, ese cambio se cancela.
- Un pulso más corto que el retardo de una puerta no la atraviesa.

Con puertas de un tick no hay diferencia, porque nada puede cambiar en medio, y los tests de la 01 siguen
dando lo mismo.

## Tiempos

- Por la puerta lenta, el camino de reset del latch tarda unos 5 ticks. Ese es su tiempo de *setup*: si el dato
  cambia menos de 5 ticks antes del flanco, el maestro no se ha asentado y la salida del flip-flop da un glitch.
- La demo cambia el dato 2 ticks después de cada cambio de reloj, para que se vea el comportamiento canónico.
- Un ciclo de reloj de la RAM64 aplica 3.346 eventos, casi todos del reloj llegando a sus 512 flip-flops. La
  escritura en sí añade 141. En un chip real, el reloj es también lo que más consume.

## Demo

- **Arriba**: un diagrama de tiempos en vivo. El mismo reloj y dato van a un latch y a un flip-flop. Debajo hay
  dos latch SR que se sueltan a la vez: el simétrico oscila sin fin y el de puerta lenta se asienta.
- **Abajo**: la RAM8 bit a bit. Se elige la dirección y el valor, y "Write" hace un ciclo de reloj con carga.
  Los valores se leen directamente de las redes de cada registro.

## Tests (`LogicSim.Memory.Tests`)

- Latch SR, D latch y flip-flop paso a paso.
- Oscilación del latch simétrico.
- Registro con y sin carga.
- RAM8 y RAM64 frente a una referencia con 400 operaciones aleatorias.
- Coste del reloj frente al de la escritura.
- Recuento de NAND y paso por el JSON.

## Referencias

Nisan y Schocken, *The Elements of Computing Systems* (Nand2Tetris), cap. 3. No se usa código de nadie.
