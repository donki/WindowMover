# sOC Window Mover (sOCWindowMover)

Mueve ventanas **entre pantallas** con un clic o con un **atajo de teclado**, y dice **en qué
pantalla está** cada ventana.

## Dónde conseguirla

- **GitHub**: el exe autocontenido de cada versión en
  [Releases](https://github.com/donki/WindowMover/releases) (sin instalar: doble clic).
- **Microsoft Store**: todavía no.

## Qué hace

- **Lista de ventanas** (las mismas que Alt+Tab, con buscador por título o programa). Al elegir una
  dice en qué pantalla está —número, nombre del monitor, resolución, escala y si es la principal— y
  la marca en el **mapa de las pantallas**, dibujado a escala y colocado como en Configuración →
  Pantalla.
- **Moverla con el ratón**: se pulsa otra pantalla en el mapa, su número o anterior/siguiente.
- **Atajos de teclado** en cualquier aplicación, sobre la ventana activa (se pueden cambiar):

  | Atajo | Qué hace |
  |---|---|
  | Ctrl+Alt+Mayús+→ / ← | A la pantalla siguiente / anterior (da la vuelta) |
  | Ctrl+Alt+Mayús+1 … 9 | A esa pantalla |
  | Ctrl+Alt+Mayús+M | Abre la aplicación con la ventana activa ya elegida |

- Las pantallas se numeran **de izquierda a derecha**; «Identificar las pantallas» enseña el número
  en cada una, y al mover con un atajo sale un momento en la de destino.
- Las **maximizadas** siguen maximizadas en la pantalla nueva y las **minimizadas** salen allí al
  restaurarlas. El tamaño se adapta a la pantalla nueva (ocupa la misma parte; opción) y nunca queda
  debajo de la barra de tareas.
- Sigue **junto al reloj** al cerrar la ventana (los atajos siguen activos) y puede **arrancar con
  Windows**. Guía de configuración, novedades, español e inglés, tema claro y oscuro, y respeta el
  tamaño del texto de Windows (Accesibilidad → Tamaño del texto).

## Cómo se ejecuta

```
dotnet build WindowMover.slnx
dotnet run --project src\WindowMover.App
```

Necesita Windows 10 (19041) o posterior y el SDK de .NET 10. El exe publicado es autocontenido
(`tools\entregar.ps1 -Version <v> -SoloCompilar` lo deja en `publish\app`). Con `--tray` arranca
junto al reloj sin abrir la ventana (es lo que usa «Arrancar con Windows»).

**Modo aislado** (solo Debug, General §8.4): con `SOC_SANDBOX=<carpeta>` los ajustes y el registro
van a esa carpeta y las pantallas y ventanas son de un **escritorio simulado** (no se mueve ninguna
ventana de verdad); no hay atajos globales, icono junto al reloj, instancia única ni arranque con
Windows, las ventanas no se activan al abrirse y cerrar la ventana cierra la aplicación.
`SOC_SANDBOX_THEME=dark|light` fija el tema. Con `SOC_SANDBOX_REAL_PIDS=<procesos>` además, las
pantallas son las de verdad y hay icono, atajos y avisos en pantalla, pero la aplicación **solo ve y
solo mueve las ventanas de esos procesos** (lo usa la prueba de primer arranque).

## A qué accede y qué puede romper

- **Lee** el título, el programa y la posición de las ventanas abiertas y la disposición de las
  pantallas, solo para listarlas y moverlas. **Mueve** únicamente la ventana que eliges (o la activa,
  con un atajo); no la cierra ni toca su contenido. Las de programas abiertos como administrador no
  se pueden mover sin abrir esta también como administrador (se avisa).
- **Atajos globales** con `RegisterHotKey`: mientras corre, esas combinaciones son suyas; las que ya
  tenga otro programa no se cogen y se dice cuáles.
- Sus ajustes en `%AppData%\sOCWindowMover\settings.json`, un registro de errores en
  `%LocalAppData%\sOCWindowMover\errors.log` (1 MB como mucho) y, si se activa, la entrada
  `sOCWindowMover` en `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **No se conecta a internet** ni sube nada.

## Estructura

- `src/WindowMover.Core`: la lógica (pantallas y su número, en qué pantalla está una ventana, dónde
  cae al moverla, atajos, ajustes, textos, novedades y el escritorio simulado).
- `src/WindowMover.Engine`: Win32 (pantallas con su nombre por `QueryDisplayConfig`, ventanas como
  Alt+Tab, mover normales/maximizadas/minimizadas y entre escalas distintas).
- `src/WindowMover.App`: la interfaz WPF, el icono junto al reloj y los atajos globales.

## Pruebas

`tests/WindowMover.Tests` (xUnit): **89 pruebas** (2026-12-06), todas en verde. Prueban la lógica
del Core con el escritorio simulado y también **las ventanas** (principal, ajustes, guía, novedades,
«Acerca de», avisos en pantalla, letra grande) en un hilo STA propio y fuera de la pantalla. Cuatro
son de integración y solo corren con `SOC_WM_INTEGRATION=1`: abren una ventana **propia** y la mueven
de verdad entre las pantallas (normal, maximizada y minimizada).

`tests/WindowMover.UITests` (FlaUI, General §8.7): **6 pruebas** de interfaz en ≈ 3 min, entre ellas
el **primer arranque de verdad** con una ventana de prueba propia (ver su
[README](tests/WindowMover.UITests/README.md)).

- Cobertura de **toda la aplicación** (General §8.6, solo líneas ejecutables, medida común
  `Mobile/Shared/cobertura-app.py`): **92,4 %** (2229 de 2412 líneas) con las de integración y las de
  interfaz (2026-12-06). Lo que falta es sobre todo la instancia única y el arranque con Windows
  (`Platform.cs`, que no se ejercitan en modo aislado) y caminos de error de Win32.
- Tiempo del banco: **≈ 11 s** de pruebas.

```
dotnet test tests\WindowMover.Tests
.\tools\cobertura.ps1 -Integracion -Interfaz   # banco + integración + interfaz, con la cobertura
```

## Licencia

MIT (`LICENSE`). Dependencias y su licencia en `THIRD-PARTY-NOTICES.md`; privacidad en `PRIVACY.md`.
