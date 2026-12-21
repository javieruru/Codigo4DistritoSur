# Actualizador de Código 4 — Distrito Sur (Windows x64)

Iniciador externo en C# (.NET 10) que comprueba la versión, actualiza **solo lo que cambió** y abre el juego. Es el único responsable de tocar la instalación; Unity solo lee lo que ya está en disco.

```
src/Codigo4.Updater.Core/    Biblioteca: SemVer, manifiesto, firma, rutas seguras, motor de actualización
src/Codigo4.Launcher/        Iniciador (Codigo4Launcher.exe)
src/Codigo4.ReleaseTool/     Herramienta de publicación: keygen · package · verify
tests/Codigo4.Updater.Tests/ Pruebas (xUnit): unitarias y de aceptación, sin red
```

## Cómo funciona

1. **Al abrir** consulta solo los metadatos mínimos de la última edición **estable de Windows** (`vX.Y.Z`). Ignora borradores, versiones de prueba, otras plataformas y ediciones sin manifiesto firmado. Compara con SemVer (1.0.10 > 1.0.9).
2. **Misma versión:** abre el menú en silencio. No recorre el disco, no baja el manifiesto ni paquetes.
3. **Versión nueva:** baja el `manifest.json` firmado de *esa* versión (salta directo, sin pasar por las intermedias), revisa **todos** los archivos administrados contra él y descarga solo los nuevos, modificados, dañados o ausentes. Los que coinciden no se reescriben.
4. **Versión instalada más nueva que la publicada:** conserva lo instalado. Sin regresión automática.
5. **Sin conexión o sin respuesta (8 s):** se juega con lo instalado.
6. **Durante el juego** no se actualiza nada.

### Instalación transaccional

Descarga a `.c4/staging`, valida tamaño y SHA-256 de cada archivo, comprueba el espacio libre y recién ahí instala: mueve lo reemplazado a `.c4/backup`, copia lo nuevo y retira únicamente los obsoletos que figuraban en el **inventario anterior validado** (los archivos desconocidos del jugador no se tocan). Un diario permite deshacer o completar una operación cortada. La versión nueva queda **«a confirmar»** hasta que el juego llega al menú (`UpdateConfirmation.Confirm`); si falla antes del menú dos veces, se vuelve a la anterior y esa versión no se reintenta sola (sí desde «Buscar actualizaciones»).

Partidas, ajustes y repeticiones viven en `Application.persistentDataPath`, fuera de los archivos administrados.

## Seguridad

- Firma **ECDSA P-256 / SHA-256** (`System.Security.Cryptography`) sobre los bytes exactos de `manifest.json`. La clave pública va en `src/Codigo4.Launcher/TrustedKey.cs`; la privada nunca sale del equipo de publicación.
- Rutas solo relativas y dentro de la instalación: se rechazan `..`, rutas absolutas, `\`, unidades, flujos alternativos, nombres reservados de Windows, repetidas sin importar mayúsculas y la carpeta interna `.c4`.
- Solo HTTPS (HTTP únicamente hacia la propia máquina, para pruebas). Un token opcional (`C4_UPDATE_TOKEN`) viaja solo hacia el host de la API y no se guarda.
- Con la clave de confianza vacía el iniciador **rechaza toda actualización** (pero abre el juego instalado).
- No toca una carpeta que parezca un proyecto de Unity (`Assets/` + `ProjectSettings/ProjectVersion.txt`).

## Comandos

```powershell
# Pruebas (68)
dotnet test Windows/Tools/Updater/tests/Codigo4.Updater.Tests

# Par de claves de firma (guardalas FUERA del repositorio)
dotnet run --project Windows/Tools/Updater/src/Codigo4.ReleaseTool -- keygen --out C:\claves\codigo4

# Armar un paquete a partir de una compilación de Windows ya generada
dotnet run --project Windows/Tools/Updater/src/Codigo4.ReleaseTool -- package `
  --build Windows/Builds/x64 --version 1.0.3 --key C:\claves\codigo4\signing-key.private.b64 --out salida\v1.0.3

# Verificar firma, inventario y hashes de un paquete
dotnet run --project Windows/Tools/Updater/src/Codigo4.ReleaseTool -- verify --release salida\v1.0.3 --pub C:\claves\codigo4\signing-key.public.b64
```

Un paquete es: `manifest.json`, `manifest.json.sig` y un `blob-<sha256>` por contenido distinto (los archivos idénticos se suben una sola vez). Los tres se publican como *assets* de la edición `vX.Y.Z`.

Variables del iniciador: `C4_UPDATE_API` (por defecto `https://api.github.com`), `C4_UPDATE_OWNER`, `C4_UPDATE_REPO`, `C4_UPDATE_TOKEN`. Opciones: `--install-dir`, `--repair`, `--manual`, `--check-only`, `--no-update`.

## Estado de las pruebas de aceptación

Comprobado con paquetes ficticios y sin red (`UpdateEngineTests`, `GitHubReleaseSourceTests`):

| # | Prueba | Resultado |
|---|---|---|
| 1 | Misma versión: 0 archivos analizados, 0 paquetes, sin bajar el manifiesto | ✅ |
| 2 | 1.0.1 → 1.0.3 con 100 archivos (97 iguales, 1 modificado, 1 dañado, 1 nuevo): se verifican los 100, se bajan 3, los 97 no se reescriben, se retira el obsoleto registrado y se conserva el personal | ✅ |
| 3 | Segunda apertura directa al menú, reparación manual, 1.0.10 > 1.0.9 | ✅ |
| 4 | Descarga interrumpida (y reanudada), sin espacio, firma incorrecta, paquete corrupto, ruta peligrosa firmada, archivo en uso, corte a mitad de instalación, fallo antes del menú, sin conexión | ✅ |
| 5 | Dos compilaciones reales de Unity que difieren en la sirena | ⏳ Necesita la compilación de Windows |

## Pendiente (todavía no hecho)

- **Ventana de progreso** (hoy el iniciador informa por consola): versión actual y nueva, archivos analizados, MB, velocidad, reintentar y «seguir con la instalación anterior».
- **Servicio local de pruebas** con variables de entorno y un *script* que publique el borrador privado en GitHub Releases y verifique antes de promoverlo.
- **Publicar el iniciador** como ejecutable único (`dotnet publish -r win-x64 --self-contained`) y generar el ZIP de la primera instalación y el acceso directo.
- **Reemplazo del propio iniciador** en uso: se apoya en que NTFS permite renombrar un ejecutable en marcha; **no está probado** todavía con un `.exe` real.
- Clave de confianza real en `TrustedKey.cs` (hoy vacía) y primera edición real en GitHub Releases: la actualización real desde GitHub **no se probó**.
