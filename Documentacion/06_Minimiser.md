# 06 · Minimizador

Escena `MN_Minimiser` · código en `Project/Assets/06_Minimiser`.

## Idea

Las demos anteriores montan circuitos a mano. Esta hace el camino contrario: se rellena la tabla de verdad y sale el
circuito más pequeño de dos niveles que la cumple. Después funciona de verdad, sobre el simulador de la 01.

## El mapa

Filas y columnas van en código Gray (00, 01, 11, 10): dos celdas vecinas se diferencian en una sola entrada. Los bordes
también son vecinos, porque el mapa es un toro. Un producto como A·¬C es un rectángulo de 1, 2, 4 u 8 celdas, y cuantas
más celdas cubre, menos entradas necesita. Los grupos que pasan de un borde al otro se dibujan abiertos por ese lado.

Una celda × es una combinación que nunca llega: puede valer lo que más convenga.

## Quine–McCluskey

1. **Primos.** Se empieza con grupos de una celda y se unen los que difieren en una entrada. Los que ya no crecen son primos.
2. **Elección.** Hay que llegar a todos los 1 con los menos primos posibles. Se toma el 1 con menos opciones y se prueba
   cada una. La cota: las necesidades que no comparten ninguna opción cuestan al menos un grupo cada una. Si con eso ya
   no se mejora lo mejor encontrado, se abandona la rama.

El coste es primero el número de productos y después el de entradas. La solución es exacta, no aproximada.

## Puertas

Un AND que va a un OR equivale a un NAND que va a un NAND: las dos inversiones se anulan. Un producto de una sola entrada
no necesita puerta. En CMOS, un NAND gasta dos transistores por entrada, y un inversor dos.

## Glitches

En el multiplexor, F = A·B + ¬A·C. Con B = C = 1 la salida debería quedarse en 1 al cambiar A. Pero cuando A baja, A·B se
suelta un tick antes de que ¬A·C agarre, porque ¬A pasa por un inversor. La salida cae un tick.

Se arregla con el grupo que sobra, B·C, que sujeta la salida durante el cambio. En general: **cada pareja de 1 vecinos
tiene que caber en un mismo grupo**. Es el mismo problema de elección con otras necesidades, así que lo resuelve la misma
búsqueda (*No glitches*).

## Medidas

Las 65.536 funciones de cuatro entradas:

| | Tabla directa | Mínimo | Sin glitches |
|---|---|---|---|
| Productos (media) | 8,00 | 4,13 | 5,21 |
| Transistores (media) | 88,0 | 38,8 | 47,1 |
| Funciones con algún glitch | — | 63 % | 0 |

- La paridad es el peor caso: ocho productos, no hay dos 1 vecinos.
- Los siete segmentos de un dígito: 546 transistores directos, 252 minimizados y 158 aprovechando las seis × (10–15).

Solo se miran cambios de una entrada. Si cambian dos a la vez puede haber glitches que ningún grupo evita.

## Qué queda por hacer

- Compartir productos entre salidas: en el dígito, 25 productos y solo 15 distintos.
- Más de dos niveles, que con frecuencia gasta menos.

## Referencias

- M. Karnaugh, *The Map Method for Synthesis of Combinational Logic Circuits*, 1953.
- E. J. McCluskey, *Minimization of Boolean Functions*, 1956.
- E. B. Eichelberger, *Hazard Detection in Combinational and Sequential Switching Circuits*, 1965.
