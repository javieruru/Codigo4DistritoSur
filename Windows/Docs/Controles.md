# Controles iniciales de Windows

Las teclas viven en tres mapas separados del Input System (`Windows/Assets/Resources/Codigo4Controls.inputactions`): **a pie**, **vehículo** e **interfaz**. En cada momento hay un solo mapa activo (`LocalControls.SetContext`): en el menú, la interfaz; en el turno, a pie; en la pausa, la interfaz otra vez. El juego mostrará siempre la acción disponible cerca de puertas, asientos y objetos (todavía no hay puertas ni asientos).

| Tecla | Acción | A pie | Vehículo |
|---|---|:-:|:-:|
| W A S D | Caminar / acelerar, frenar y girar | ✔ | ✔ |
| Mouse | Mirar | ✔ | ✔ |
| E | Interactuar, abrir el baúl; subir o bajar con el vehículo detenido | ✔ | ✔ |
| I | Encender o apagar el motor | | ✔ |
| Espacio | Freno de mano | | ✔ |
| L | Balizas policiales | | ✔ |
| K | Sirena (independiente de las balizas) | | ✔ |
| H | Bocina (**tecla provisoria**: el diseño pide bocina pero no fija la tecla) | | ✔ |
| V | Cambiar de vista | ✔ | ✔ |
| B | Iniciar o detener la bodycam | ✔ | ✔ |
| J | Controlar la dashcam | | ✔ |
| M | Mapa | ✔ | ✔ |
| T | Radio y avisos | ✔ | ✔ |
| Tab | Objetivos | ✔ | ✔ |
| Q | Rueda de órdenes | ✔ | ✔ |
| F | Dar la voz de alto | ✔ | |
| Esc | Pausa (**tecla provisoria**: el diseño no fija la de pausa) | ✔ | ✔ |

En la interfaz: flechas o W A S D para navegar, Enter para aceptar, Esc para volver (o cerrar la pausa), y el mouse para señalar y hacer clic.

## Qué hacen hoy las teclas

Solo las del agente a pie, y solo en la maqueta de la recepción:

- **W A S D** caminan (3,2 m/s, con gravedad y colisión) y el **mouse** gira el cuerpo y la cabeza, con tope vertical de ±80°.
- **V** alterna primera y tercera persona sin pausar el juego. La última vista a pie se guarda en `settings.json` y se recupera al volver a entrar.
- **Esc** pausa (en solitario detiene el mundo) y libera el cursor.

Las demás teclas (E, B, M, T, Tab, Q, F y todas las del vehículo) existen en el mapa pero **todavía no hacen nada**: no hay puertas, bodycam, mapa, radio, objetivos ni vehículo.

## Reasignar teclas

- Se guardan en `controls.json` dentro de `Application.persistentDataPath`, **fuera de los archivos administrados por el actualizador**: un parche nunca pisa los controles del jugador. Las preferencias del menú (sensibilidad, distancia de cámara, eje invertido, última vista) van en `settings.json`, en la misma carpeta.
- Dos acciones del mismo mapa no deberían compartir tecla; `RebindConflicts` detecta el choque. En cambio, la misma tecla puede repetirse entre mapas (a pie y vehículo) porque nunca están activos a la vez.
- Si `controls.json` falta o está dañado, el juego usa las teclas de fábrica y deja una advertencia en el registro.
- Esc cancela una reasignación en curso.
- La pantalla «Controles» del menú ya muestra las teclas **efectivas** (incluidas las reasignadas) en español.
- Si se regenera el asset de acciones con «Código 4 → Regenerar controles», cambian los identificadores internos y las teclas reasignadas se pierden (no hay jugadores con teclas guardadas todavía).

## Estado

| Parte | Estado |
|---|---|
| Acciones y teclas iniciales, tres mapas, un contexto activo a la vez | Hecho. Probado en el editor (EditMode y PlayMode) |
| Guardar, recuperar y restablecer teclas | Hecho. Probado en el editor |
| Detección de teclas repetidas en un mismo mapa | Hecho. Probado en el editor |
| Mostrar las teclas efectivas en el menú | Hecho. Probado en el editor y visto en el `.exe` |
| WASD, mouse, V y Esc en el turno | Hecho. Probado en el editor con teclado y mouse **simulados**; no con un teclado físico |
| Reasignación interactiva («pulsá la nueva tecla») | Código escrito, **sin prueba automática**: necesita un teclado real |
| Pantalla para reasignar | **Próximamente** (la pantalla de controles solo muestra) |
| Teclas del vehículo y resto de las de a pie | **Todavía no hacen nada** |
