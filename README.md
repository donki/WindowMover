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
  Windows**. Guía de configuración, novedades, español e inglés, tema claro y oscuro.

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
Windows, y las ventanas no se activan al abrirse.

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

Todavía **no hay banco de pruebas** (la primera versión se hizo sin pruebas por indicación de
Josep). Pendiente: `tests/WindowMover.Tests` (lógica del Core con el escritorio simulado, y las
ventanas en un hilo STA como en sOC Scanner) y `tests/WindowMover.UITests` (FlaUI en modo aislado),
según General §8.6-8.7.

## Licencia

MIT (`LICENSE`). Dependencias y su licencia en `THIRD-PARTY-NOTICES.md`; privacidad en `PRIVACY.md`.
