# Prueba de concepto de la Biblioteca (DU19) — medición de `main`

*2026-12-12 · Jornada 1 de 4 · Claude Code para Juan*

Base de comparación de la prueba de concepto ([auditoría de interfaz §4.6–4.7](auditoria-ui-2026-12-06.md)). La piel nueva (`poc/refugio-minimalista`) se medirá exactamente igual y se comparará con estas cifras.

## Método

- **Código:** rama `poc/medicion` (no se fusiona). Es `main` más:
  - `EITOX --perf <csv>` (`src/ModLoader.App/PerfMode.cs`);
  - el generador `scripts/pruebas/generar-biblioteca.cs`;
  - `scripts/medicion/medir-biblioteca.ps1`.
  - El método completo está en el README de `scripts/medicion/` de esa rama.
- **Datos:** bibliotecas generadas de 100, 500 y 1 000 addons, siempre con la misma semilla, así que son los mismos addons en cada medida:
  - seis tipos de contenido;
  - títulos largos;
  - miniaturas de unos 50 KB;
  - uno de cada cinco en `workshop`.
  - Nada de terceros.
- **Condiciones:** edición Beta, ventana de 1400×860, monitor de 60 Hz, mismo equipo, PC sin uso durante la medida.
- **Repeticiones:** una pasada de calentamiento (llena la caché de miniaturas) y tres medidas; se toma la mediana. Cada medida va por separado.
- **Desplazamiento:** continuo durante 10 s, a 60 px por fotograma, rebotando entre los extremos.

## Resultados (mediana de 3)

| Medida | 100 | 500 | 1 000 |
|---|---|---|---|
| Lista: fotogramas de más de 33 ms | 4,2 % | 1,7 % | 1,2 % |
| Lista: CPU media al desplazar | 14,1 % | 14,7 % | 9,6 % |
| Cuadrícula: fotogramas de más de 33 ms | 0,3 % | 0,5 % | 0,7 % |
| Cuadrícula: CPU media al desplazar | 6,1 % | 3,7 % | 4,0 % |
| Percentil 95 del fotograma (lista y cuadrícula) | 16,7 ms | 16,7 ms | 16,7 ms |
| Memoria privada al abrir la Biblioteca | 256 MB | 534 MB | 862 MB |
| Memoria privada tras desplazar | 408 MB | 981 MB | 1 280 MB |
| Búsqueda («tank») | 53 ms | 82 ms | 132 ms |
| Borrar la búsqueda | 46 ms | 39 ms | 74 ms |
| «Seleccionar todos» | 14 ms | 25 ms | 53 ms |
| Deshacer «Seleccionar todos» | 4 ms | 18 ms | 46 ms |

Arranque, con `medir-arranque.ps1` (mediana de 3, en caliente). La app abre en Inicio, así que el tamaño de la biblioteca casi no influye:

| | 100 | 500 | 1 000 |
|---|---|---|---|
| Ventana visible | 1,77 s | 1,58 s | 1,53 s |
| Biblioteca escaneada | 2,14 s | 1,99 s | 2,11 s |
| Memoria privada en reposo (en Inicio) | 191 MB | 202 MB | 202 MB |

## Cómo leer estas cifras

- **El percentil 95 no discrimina:** sale 16,7 ms en todo porque el monitor va a 60 Hz y WPF no dibuja más rápido. Para comparar las dos ramas sirven los fotogramas de más de 33 ms y la CPU media. El criterio §4.7.2 («no empeorar más de un 10 %») se aplica a esas dos medidas y a la memoria.
- **Ruido:** los fotogramas lentos son pocos y varían mucho entre repeticiones. Una de las tres medidas de 100 en lista dio 35 %, frente a 0,8 % y 4,2 % las otras dos. Por eso se usa la mediana y, si una diferencia cae dentro de ese margen, se repite antes de concluir nada.
- **CPU en porcentaje del equipo completo:** se divide entre todos los núcleos.

## Hallazgo: la cuadrícula no se virtualiza

La Biblioteca se abre en cuadrícula (`IsGridView = true` por defecto) y la cuadrícula usa un `WrapPanel`, que crea **todas** las tarjetas, cada una con su miniatura decodificada a 400 px. La lista sí se virtualiza (`VirtualizingStackPanel`). Por eso la memoria crece con el tamaño de la biblioteca: unos 0,7 MB por addon solo con abrir la Biblioteca, y 1,28 GB tras desplazar con 1 000 addons.

- **Impacto hoy:** con unos 80 mods, una biblioteca habitual, son unos 250 MB y no se nota. Con 500 o más, ya pesa.
- **No es de la piel:** viene de `main` y la prueba de concepto no lo corrige, porque su diff no toca la lógica (§4.6). Si lo corrigiera, la comparación mezclaría dos cambios.
- **Opciones para corregirlo aparte:**
  1. Un panel en cuadrícula virtualizado. WPF no trae uno, así que habría que escribirlo (unas 200 líneas) o agrupar los mods en filas.
  2. Decodificar las miniaturas de las tarjetas al tamaño real de la tarjeta. Es barato, pero solo reduce el problema.
  3. Abrir en lista por defecto. Es una decisión de producto, de Eito.

## Siguiente paso

Punto de control con Juan antes de la jornada 2: la piel en `poc/refugio-minimalista`.
