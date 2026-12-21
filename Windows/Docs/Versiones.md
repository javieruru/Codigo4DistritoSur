# Versiones registradas

## Editor

| | |
|---|---|
| Editor del proyecto | **Unity 6000.6.3f1** (revisión `45d8eee7de74`) |
| Plantilla | Universal 3D (URP) |
| Canal de Unity | **Supported** (no es LTS), según la API de versiones de Unity (consultada el 2026-12-21) |
| LTS disponible | **6000.7.1f1** (canal LTS). Está instalada en el equipo de desarrollo; el proyecto todavía no se migró. |
| Objetivo de compilación | Windows x86-64 (Mono), perfil Standalone |

> **Decisión (2026-12-21): el proyecto se queda en 6000.6.3f1.** El prompt pedía una versión LTS de Unity 6 para un proyecto nuevo, pero el proyecto ya existía con 6000.6.3f1 y se conserva. La 6000.7.1f1 (LTS) queda sin usar. Consecuencia: Netcode for GameObjects no pasa de 2.14.0, porque la serie 3.x exige 6000.7 o superior.

## Paquetes (resueltos en `Windows/Packages/packages-lock.json`)

| Paquete | Pedido en `manifest.json` | Resuelto | Fuente |
|---|---|---|---|
| Input System (`com.unity.inputsystem`) | 1.20.0 | 1.20.0 | registro |
| Universal RP (`com.unity.render-pipelines.universal`) | 17.6.0 | 17.6.0 | incluido en el editor |
| Test Framework (`com.unity.test-framework`) | 1.8.0 | 1.8.0 | incluido en el editor |
| Cinemachine (`com.unity.cinemachine`) | 3.1.8 | **6.6.0** | incluido en el editor (el editor ignora el 3.1.8 pedido) |
| Addressables (`com.unity.addressables`) | 2.10.4 | 2.10.4 | registro |
| Netcode for GameObjects (`com.unity.netcode.gameobjects`) | 2.14.0 | 2.14.0 | registro |
| Unity Transport (`com.unity.transport`) | (dependencia) | 6.6.0 | incluido en el editor |

Netcode 2.14.0 es la versión más nueva del registro compatible con 6000.6 (la serie 3.x requiere 6000.7).

## Actualizador (fuera de Unity)

.NET SDK 10.0.401 · destino `net10.0` · iniciador publicado como `win-x64` autocontenido en un solo `.exe`. Detalle en `Windows/Tools/Updater/README.md`.

## Versión del juego

Una sola fuente: `PlayerSettings.bundleVersion` (hoy **0.1.0**, `Windows/ProjectSettings/ProjectSettings.asset`). La misma versión va a la etiqueta de GitHub (`v0.1.0`) y al manifiesto de distribución. `BuildScript` acepta `-c4Version X.Y.Z` para fijarla al compilar.
