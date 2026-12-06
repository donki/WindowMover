# Pruebas de interfaz — sOC Window Mover

Con FlaUI (UIA3, MIT) sobre el exe Debug ya compilado (General §8.7). Cada prueba arranca su propia
instancia en **modo aislado** (`SOC_SANDBOX=<carpeta temporal>`): ajustes y registro en esa carpeta,
sin instancia única ni arranque con Windows.

```
dotnet build WindowMover.slnx
dotnet test tests\WindowMover.UITests
```

- `SandboxTests`: la tanda mínima contra el **escritorio simulado** (no se toca ninguna ventana de
  verdad): lista y mapa, mover con el mapa y las flechas, aviso de una ventana de administrador,
  buscador, ajustes, guía, «Acerca de», cambio de idioma, la guía la primera vez y el tema oscuro y
  claro (`SOC_SANDBOX_THEME=dark|light`, sin tocar el de Windows).
- `FirstRunTests`: el **primer arranque de verdad**. Abre una ventana propia (un formulario en un
  proceso de PowerShell que lanza la prueba) y arranca la aplicación con
  `SOC_SANDBOX_REAL_PIDS=<ese proceso>`: pantallas reales, icono junto al reloj, atajos y avisos en
  pantalla, pero la aplicación **solo ve y solo mueve esa ventana**. Mueve la ventana normal,
  maximizada y minimizada entre las pantallas, identifica las pantallas, prueba los atajos (otros que
  los de fábrica: Ctrl+Alt+Mayús+F5/F6/F8/F9/F11, para no chocar con una instancia abierta), el aviso
  en destino, cerrar a la bandeja, abrir con el icono y salir con su menú. Hacen falta dos pantallas.

Las dos tandas sacan ventanas y la del primer arranque teclea y activa ventanas: toman el **cerrojo
del escritorio** `D:\dev\tmp\escritorio.lock` (esperan si lo tiene otro). Si alguien usa el teclado a
la vez, el atajo puede no llegar: la prueba comprueba antes que la ventana de prueba está delante.

Cada paso guarda una captura en `artifacts/` (fuera de git). La cobertura de estas pruebas se mide
con `tools\cobertura.ps1 -Interfaz`.
