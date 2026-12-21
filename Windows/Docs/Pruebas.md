# Cómo se prueba el juego y qué cubre cada nivel

Todo en Windows x64, con Unity 6000.6.3f1 (ver [`Versiones.md`](Versiones.md)). El editor tiene que estar **cerrado** para correr Unity en modo batch sobre este proyecto.

| Nivel | Qué prueba | Cómo se corre | Qué NO prueba |
|---|---|---|---|
| **EditMode** (38 pruebas) | Lógica pura: vistas, modos de juego, preferencias, teclas y etiquetas, versión instalada, configuración del proyecto | `Unity -batchmode -nographics -projectPath Windows -runTests -testPlatform EditMode -testResults <xml>` | Escenas, cámaras, entrada |
| **PlayMode** (16 pruebas) | El menú y la comisaría reales: Jugar → Solitario → Iniciar turno, Esc, configuración, V, WASD, mouse, pausa, colisión de la cámara en tercera persona | Igual con `-testPlatform PlayMode` | Un teclado físico (se usa uno **simulado**), el cursor bloqueado (el editor sin foco no lo respeta), el aspecto visual |
| **Recorrido del `.exe`** | El jugador compilado: pasa por el menú con las mismas funciones que usan los botones, entra al turno, mira, cambia de vista y saca capturas | `Codigo4DistritoSur.exe --c4-selftest --c4-shots=<carpeta>` (con gráficos; deja el registro en `-logFile`) | Teclado físico y mouse reales |
| **Humo del `.exe`** | Que abra, llegue al menú y confirme la versión | `Codigo4DistritoSur.exe -batchmode -nographics --c4-autoquit` | Todo lo demás |

Argumentos de línea de comandos del juego (solo para pruebas): `--c4-autoquit` (cierra a los 2 s en el menú), `--c4-selftest` (recorrido automático) y `--c4-shots=<carpeta>` (dónde dejar las capturas).

Las pruebas de PlayMode y de EditMode nunca tocan los archivos del jugador real: redirigen `settings.json` y `controls.json` a una carpeta temporal (`LocalSettingsStore.PathOverride`, `ControlsStore.PathOverride`).

## Lo que todavía nadie probó

- Teclado y mouse físicos en el `.exe` (solo simulados en el editor).
- Cursor bloqueado y liberado en el `.exe` real.
- Rendimiento y cuadros por segundo.
- Otras resoluciones, pantalla completa y más de un monitor.
