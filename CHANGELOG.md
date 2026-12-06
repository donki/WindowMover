# Changelog — sOC Window Mover

## 2026.12.6.0 — Primer arranque de verdad, banco de pruebas y letra grande

- **Minimizadas de programas que se guardan su sitio**: algunos programas (los de Windows Forms, por
  ejemplo) volvían a salir en la pantalla de antes al restaurarlos, porque solo se cambiaba dónde
  debían reaparecer. Ahora la ventana se saca un instante sin activarla, se lleva y se vuelve a
  minimizar. Encontrado en el primer arranque automatizado.
- **Minimizadas que estaban maximizadas**: al moverlas se perdía «al restaurar, maximizada» y volvían
  sin maximizar; ahora vuelven maximizadas en la pantalla nueva.
- **Letra grande de Windows** (General §6.5): WPF no hace caso de «Tamaño del texto»; cada ventana,
  menú del reloj y desplegable se amplía con ese factor y la ventana crece lo mismo sin salirse de la
  pantalla (el aviso grande en pantalla no, que ya va a su tamaño).
- **Banco de pruebas** (`tests/WindowMover.Tests`, General §8.6): la lógica con el escritorio
  simulado, las ventanas en un hilo STA fuera de la pantalla y, detrás de `SOC_WM_INTEGRATION=1`, el
  motor de Win32 de verdad moviendo solo una ventana que abre la propia prueba.
- **Pruebas de interfaz** (`tests/WindowMover.UITests`, FlaUI, General §8.7) en modo aislado y el
  **primer arranque de verdad automatizado**: con `SOC_SANDBOX_REAL_PIDS` la aplicación usa las
  pantallas reales pero solo ve y solo mueve una ventana que abre la prueba; mueve una normal, una
  maximizada y una minimizada entre las pantallas, prueba los atajos, identificar, el aviso en
  destino, cerrar a la bandeja, abrir desde el icono del reloj y salir. `SOC_SANDBOX_THEME` fija el
  tema en modo aislado para probar el oscuro sin tocar el de Windows.
- En modo aislado, cerrar la ventana cierra la aplicación (no hay icono junto al reloj); el menú del
  reloj lleva identificadores para las pruebas.
## 2026.12.3.0 — Primera versión

- **Mover ventanas entre pantallas con el ratón**: la lista enseña las ventanas que se pueden mover
  (como las de Alt+Tab, con buscador); al elegir una se dice **en qué pantalla está** (número, nombre
  del monitor, resolución, escala y si es la principal) y se marca en un **mapa de las pantallas a
  escala**, colocadas como en Configuración → Pantalla. Pulsar otra pantalla del mapa, su número o
  anterior/siguiente la lleva allí.
- **Atajos de teclado globales** sobre la ventana activa: Ctrl+Alt+Mayús+→ / ← (pantalla siguiente o
  anterior, dando la vuelta), Ctrl+Alt+Mayús+1…9 (a esa pantalla) y Ctrl+Alt+Mayús+M (abre la
  aplicación con la ventana activa ya elegida). Se cambian en «Atajos y opciones»; si otro programa
  ya tiene uno, se dice cuál.
- Las pantallas se numeran de izquierda a derecha. Las **maximizadas** se vuelven a maximizar en la
  pantalla nueva y las **minimizadas** siguen minimizadas y salen allí al restaurarlas. El tamaño se
  adapta a la pantalla (opción) y nunca queda debajo de la barra de tareas; entre pantallas con
  distinta escala se recoloca dos veces para que quede bien.
- **Identificar las pantallas**: cada una enseña su número en grande; al mover con un atajo sale un
  momento en la pantalla de destino (opción).
- Sigue **junto al reloj** al cerrar la ventana (menú de bandeja de §6.14) y puede **arrancar con
  Windows** sin abrir la ventana. Instancia única, guía de configuración, novedades, español e
  inglés, tema claro y oscuro, gestor global de excepciones.
- Avisos con la razón y qué hacer: ventana de un programa abierto como administrador, programa que
  no se deja mover, una sola pantalla, número de pantalla que no existe, ventana cerrada.
- **Sin banco de pruebas todavía** (por decisión del autor en esta primera versión): queda
  pendiente según General §8.6-8.7.
