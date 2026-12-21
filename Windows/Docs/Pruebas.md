# Cómo se prueba el juego y qué cubre cada nivel

Todo en Windows x64, con Unity 6000.6.3f1 (ver [`Versiones.md`](Versiones.md)). El editor tiene que estar **cerrado** para correr Unity en modo batch sobre este proyecto.

| Nivel | Qué prueba | Cómo se corre | Qué NO prueba |
|---|---|---|---|
| **EditMode** (119 pruebas) | Lógica pura: vistas, modos de juego, preferencias, teclas y etiquetas, versión instalada, configuración del proyecto; equipo y bodycam (chaleco, base de carga, línea de tiempo de grabación), reloj y fecha del juego y las muestras de los pitidos; **equipo retirado (herramienta + arma, munición), decisiones de manejo (acelerar, frenar, marcha atrás, giro según velocidad), estado del vehículo y de la dashcam, artículos en español («al patrullero», «a la camioneta policial»), contenido de los baúles, lugares, sonidos del vehículo y ciclo de vistas; nombre del agente (limpieza, «B. ROLDÁN», tope de largo) y líneas del estampado** | `Unity -batchmode -nographics -projectPath Windows -runTests -testPlatform EditMode -testResults <xml>` | Escenas, cámaras, entrada |
| **PlayMode** (72 pruebas) | El menú y la comisaría reales: Jugar → Solitario → Iniciar turno, Esc, configuración, V, WASD, mouse, pausa, colisión de la cámara en tercera persona; **caminar de la recepción al casillero por la puerta del vestuario**, casillero, chaleco, base de carga, B y V (vista y grabación independientes), estampado de la bodycam, efecto de lente, estabilización y reloj; **caminar a la armería y al garaje, elegir y cambiar el equipo, abrir y cerrar el baúl y las puertas traseras, subir, arrancar, manejar con la física real de las ruedas (acelerar, girar, frenar, marcha atrás, patrullero más ágil que la camioneta), no bajar en marcha, bajar y dejar la dashcam grabando, las vistas del vehículo (una sola cámara virtual con prioridad), la dashcam fija al frente, la cámara externa con pared y órbita, balizas, sirena y bocina, la bodycam dentro del vehículo, pausa dentro del vehículo y un recorrido completo; nombre del agente en Configuración y en el estampado, y fecha que pasa al día siguiente** | Igual con `-testPlatform PlayMode` | Un teclado físico (se usa uno **simulado**), el cursor bloqueado (el editor sin foco no lo respeta), el aspecto visual |
| **Recorrido del `.exe`** | El jugador compilado: pasa por el menú con las mismas funciones que usan los botones, entra al turno, mira, cambia de vista, **camina hasta el vestuario**, abre el casillero, toma el chaleco, retira la bodycam, graba, pasa por las tres vistas a pie, **camina a la armería y retira el equipo, camina al garaje, revisa el baúl, sube al patrullero, arranca, recorre las cinco vistas del vehículo, maneja con balizas y sirena hasta la calle, frena y baja** (71 comprobaciones) y saca 30 capturas (incluida una desde el frente del agente, con una cámara temporal, para ver el equipo) | `Codigo4DistritoSur.exe --c4-selftest --c4-shots=<carpeta>` (con gráficos; deja el registro en `-logFile`) | Teclado físico y mouse reales |
| **Humo del `.exe`** | Que abra, llegue al menú y confirme la versión | `Codigo4DistritoSur.exe -batchmode -nographics --c4-autoquit` | Todo lo demás |

Argumentos de línea de comandos del juego (solo para pruebas): `--c4-autoquit` (cierra a los 2 s en el menú), `--c4-selftest` (recorrido automático) y `--c4-shots=<carpeta>` (dónde dejar las capturas). El recorrido usa una carpeta temporal para las preferencias: no toca el `settings.json` del jugador real.

Las pruebas de PlayMode y de EditMode nunca tocan los archivos del jugador real: redirigen `settings.json` y `controls.json` a una carpeta temporal (`LocalSettingsStore.PathOverride`, `ControlsStore.PathOverride`).

## Lo que todavía nadie probó

- **Cómo se siente manejar**: las pruebas comprueban que acelera, gira, frena, va marcha atrás y no vuelca; no se ajustó la sensación con un volante o un teclado en la mano. Los valores de suspensión, agarre y torque son un primer intento.
- **Escribir el nombre con un teclado real**: las pruebas llenan el campo por código. El campo de texto está pensado para que W A S D no muevan la selección, pero **nadie escribió en él con un teclado físico en el `.exe`**.
- **Que se oigan el motor, la sirena y la bocina**: se comprueba que existen (muestras no silenciosas, fuentes 3D en bucle) y que el `.exe` informa «sonando: True», pero nadie los escuchó por los parlantes. Son sonidos provisorios generados por código.
- Cómo se ve el estampado (logo, fuente, sombra) en otras resoluciones o relaciones de pantalla: se miró solo a 1920×1080.
- Que el logo y la marca ficticios sean del gusto del jugador: son un primer diseño.
- **Que el pitido se oiga**: las pruebas comprueban que el sonido existe (muestras no silenciosas, fuente 2D) y que se pide al grabar; el registro del `.exe` informa si la fuente de audio estaba sonando, pero nadie escuchó el resultado por los parlantes.
- Cómo se ve el efecto de lente con distintas resoluciones y tarjetas gráficas (solo se miró en una máquina).
- Teclado y mouse físicos en el `.exe` (solo simulados en el editor).
- Cursor bloqueado y liberado en el `.exe` real.
- Rendimiento y cuadros por segundo.
- Otras resoluciones, pantalla completa y más de un monitor.
