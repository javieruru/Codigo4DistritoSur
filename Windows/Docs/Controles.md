# Controles iniciales de Windows

Las teclas viven en tres mapas separados del Input System (`Windows/Assets/Resources/Codigo4Controls.inputactions`): **a pie**, **vehículo** e **interfaz**. Habilitar uno no habilita los otros. El juego mostrará siempre la acción disponible cerca de puertas, asientos y objetos.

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

En la interfaz: flechas o W A S D para navegar, Enter para aceptar, Esc para volver, y el mouse para señalar y hacer clic.

## Reasignar teclas

- Se guardan en `controls.json` dentro de `Application.persistentDataPath`, **fuera de los archivos administrados por el actualizador**: un parche nunca pisa los controles del jugador.
- Dos acciones del mismo mapa no deberían compartir tecla; `RebindConflicts` detecta el choque. En cambio, la misma tecla puede repetirse entre mapas (a pie y vehículo) porque nunca están activos a la vez.
- Si `controls.json` falta o está dañado, el juego usa las teclas de fábrica y deja una advertencia en el registro.
- Esc cancela una reasignación en curso.

## Estado

| Parte | Estado |
|---|---|
| Acciones y teclas iniciales, tres mapas | Hecho y probado en el editor (pruebas de EditMode) |
| Guardar, recuperar y restablecer teclas | Hecho y probado en el editor |
| Detección de teclas repetidas en un mismo mapa | Hecho y probado en el editor |
| Reasignación interactiva («pulsá la nueva tecla») | Código escrito, **sin prueba automática**: necesita una sesión con teclado real |
| Pantalla de Configuración para reasignar | **Próximamente** |
| Que el personaje o el vehículo respondan a estas teclas | **Todavía no**: no hay personaje ni vehículo en el juego |
