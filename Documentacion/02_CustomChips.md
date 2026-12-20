# 02 · Chips propios

Escena `CC_CustomChips` · código en `Project/Assets/02_CustomChips`.

## Idea

En *Digital Logic Sim*, Lague empaqueta un circuito como chip y lo reutiliza dentro de otros. Lo planteo desde
cero sobre el simulador por eventos de la 01, con NAND como única primitiva.

## Modelo

- **`ChipDefinition`**: nombre, color, entradas, salidas, instancias de otros chips (con posición) y conexiones.
  La parte `-1` es la propia frontera del chip: sus entradas en el lado de origen y sus salidas en el de
  destino.
- **`ChipLibrary`**:
  - Un chip solo puede usar chips que ya existen.
  - Se rechaza que se contenga a sí mismo, directamente o en el fondo de la jerarquía; se busca recorriendo
    lo que usa cada chip.
  - Se rechazan cables a pines inexistentes y borrar un chip que otro usa.
  - Se guarda y carga en JSON (`JsonUtility`).

## Aplanado a NAND

Para simular, cada instancia se expande recursivamente en puertas NAND sobre un único `Circuit`:

1. Antes de construir ninguna parte, se reservan las redes de todas sus salidas. Así se pueden cablear en
   cualquier orden, también en bucle.
2. Si una parte conduce una salida del chip, conduce **esa misma red**. Cruzar la frontera de un chip no cuesta
   tiempo: un AND tarda lo mismo que sus dos NAND sueltas.
3. Solo una salida conectada directamente a una entrada, o a nada, necesita un buffer.

## Cuentas (tests)

| Chip | NAND |
|---|---|
| NOT | 1 |
| AND | 2 |
| OR | 3 |
| XOR | 4 |
| HALF ADDER | 6 |
| FULL ADDER | 15 |
| ADD4 | 60 |

ADD4 se asienta en 20 ticks como mucho.

## Un error que encontraron los tests

`AddGate(tipo, salida, a, b)` elegía la sobrecarga `AddGate(tipo, salida, retardo, params entradas)`: `a` se
tomaba como retardo y la puerta tenía una sola entrada. El AND daba 1 con a = 0 y b = 1. Ahora las entradas
van siempre como array y el retardo es un parámetro opcional al final.

## Editor

- Las entradas del chip son interruptores a la izquierda y las salidas, lámparas a la derecha.
- Desde la biblioteca se puede **añadir** cualquier chip o **abrirlo** para ver cómo está hecho.
- "Save as chip" lo mete en la biblioteca y aparece en la paleta.
- Para chips de hasta 4 entradas, se muestra la tabla de verdad con los ticks que tarda cada fila.
- Guardar y cargar en `persistentDataPath/chip-library.json`.

## Tests (`LogicSim.CustomChips.Tests`)

- Tablas de verdad de toda la biblioteca y cuentas de NAND.
- Sin retardo en las fronteras.
- Chips imposibles rechazados.
- JSON de ida y vuelta.
- Un chip nuevo (EQUAL2) que se comporta como uno.
- Buffer en una salida conectada directamente a una entrada.

## Idea tomada

Sebastian Lague, *Digital Logic Sim* (`R10`). No se usa su código.
