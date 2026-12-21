# Controles iniciales de Windows

Las teclas viven en tres mapas separados del Input System (`Windows/Assets/Resources/Codigo4Controls.inputactions`): **a pie**, **vehículo** e **interfaz**. En cada momento hay un solo mapa activo (`LocalControls.SetContext`): en el menú, la interfaz; en el turno, a pie; en la pausa, la interfaz otra vez. Cerca de un objeto con el que se puede interactuar, el juego muestra abajo la acción disponible y su tecla (por ejemplo «E · Abrir casillero»); la tecla que se muestra es la efectiva, también si se reasignó. Hoy los objetos son el casillero 04, la base de carga de bodycams, la terminal de la armería, el baúl (o las puertas traseras) de cada vehículo, la puerta del conductor, las personas del caso (hablar, sacar a salvo, asistir, esposar), las pruebas del piso, la planilla de personal, la puerta de la cámara de frío y **la terminal de grabaciones y cierre de turno de la recepción**.

| Tecla | Acción | A pie | Vehículo |
|---|---|:-:|:-:|
| W A S D | Caminar / acelerar, frenar y girar | ✔ | ✔ |
| Mouse | Mirar | ✔ | ✔ |
| E | Interactuar, abrir el baúl; subir al vehículo; bajar (solo con el vehículo detenido) | ✔ | ✔ (bajar) |
| I | Encender o apagar el motor | | ✔ |
| Espacio | Freno de mano | | ✔ |
| L | Balizas policiales | | ✔ |
| K | Sirena (independiente de las balizas) | | ✔ |
| H | Bocina (**tecla provisoria**: el diseño pide bocina pero no fija la tecla) | | ✔ |
| V | Cambiar de vista | ✔ | ✔ |
| B | Iniciar o detener la bodycam | ✔ | ✔ |
| J | Controlar la dashcam (se enciende sola al arrancar el motor) | | ✔ |
| M | Mapa de Puerto Sur (calles, ruta del GPS, lugares y tu posición) | ✔ | ✔ |
| T | Radio: aceptar el aviso de la central, volver a pedirlo, pedir novedades y decir «Código 4» | ✔ | ✔ |
| G | Encender o apagar el GPS (se recuerda el destino) | ✔ | ✔ |
| Tab | Objetivos del caso (y el informe después de «Código 4») | ✔ | ✔ |
| Q | Rueda de órdenes (**todavía no hace nada**) | ✔ | ✔ |
| F | Dar la voz de alto | ✔ | |
| 1 | Sacar la herramienta menos letal (otra vez: guardarla) | ✔ | |
| 2 | Sacar el arma de fuego (otra vez: guardarla) | ✔ | |
| Clic izquierdo | Usar lo que llevás en la mano: disparar o descargar el electrochoque | ✔ | |
| R | Recargar | ✔ | |
| Esc | Pausa (**tecla provisoria**: el diseño no fija la de pausa) | ✔ | ✔ |

En la interfaz: flechas o W A S D para navegar, Enter para aceptar, Esc para volver (o cerrar la pausa), y el mouse para señalar y hacer clic.

## Qué hacen hoy las teclas

### A pie (comisaría, avenida Costanera y supermercado La Esquina)

- **W A S D** caminan (3,2 m/s, con gravedad y colisión) y el **mouse** gira el cuerpo y la cabeza, con tope vertical de ±80°.
- **V** alterna las vistas sin pausar el juego: primera persona, tercera persona y, **solo con la bodycam puesta**, la vista de bodycam. La última vista a pie se guarda en `settings.json` y se recupera al volver a entrar (si era la bodycam y todavía no la llevás puesta, se arranca en primera persona; ponerse la bodycam no cambia la cámara sola).
- **E** interactúa con lo que mirás a menos de 2,4 m (una pared en medio lo tapa; las zonas de las puertas de los vehículos quedan a la altura de la cintura: **mirá un poco hacia abajo**):
  - *Casillero 04*: abrir → tomar el chaleco (una sola vez) → cerrar.
  - *Base de carga de bodycams*: retirar una (hace falta llevar el chaleco puesto: se engancha en el pecho) o, con una puesta, devolverla. Devolverla corta la grabación y, si estabas mirando por ella, vuelve a primera persona.
  - *Terminal de la armería*: abre la pantalla de retiro de equipo. Hay que elegir **una herramienta menos letal** (electrochoque, gas pimienta o bastón) **y un arma** (la pistola reglamentaria o «sin arma de fuego»); recién entonces se habilita «Confirmar y retirar». **Esc** cancela sin retirar nada. Se puede volver a la terminal y cambiar el equipo. El equipo queda a nombre del agente y se usa con las teclas de abajo (1, 2, clic, R).
  - *Baúl del patrullero / puertas traseras de la camioneta*: abrir muestra lo que llevan (soportes para armas, chalecos, escudo, botiquines, linternas, esposas y la tableta con el plano y los datos de la central; la camioneta lleva más y una camilla) y cerrar lo esconde. No se abre con el vehículo en movimiento. Lo que hay adentro **no se puede tomar todavía**.
  - *Puerta del conductor*: «Subir al patrullero» / «Subir a la camioneta policial».
  - *Personas del caso* (solo después del primer aviso): a alguien escondido o encerrado le **hablás**; a quien está tranquilo lo **sacás a salvo** (te sigue hasta la vereda) o le pedís que espere; a un herido le **prestás asistencia**; a un sospechoso rendido, reducido o asistido lo **esposás**. Siempre se muestra la acción que corresponde («E · Esposar a Sospechoso A»). A un sospechoso armado la E no le hace nada: primero hay que darle la voz de alto.
  - *Pruebas*: el arma que suelta un sospechoso queda en el piso; E la recoge. *Planilla de personal* (escritorio de la oficina): se lee y da una pista. *Cámara de frío*: E abre la puerta.
- **B** inicia o detiene la grabación de la bodycam. Suena un pitido (dos tonos cortos al empezar, uno largo y grave al parar), se enciende la luz roja del chasis y, mirando por la bodycam, el estampado muestra —como una cámara corporal real— la fecha, la hora y el huso (`2026-03-14 22:15:00 -0300`), tu nombre de agente con el equipo y la serie (`B. ROLDÁN   CENTINELA BODY 1 U4-0412`), el logo de la marca en la esquina y **REC solo si graba**. El nombre sale de lo que escribas en *Configuración → Tu nombre de agente* (nombre y apellido; se muestra la inicial y el apellido en mayúsculas; sin nombre cargado dice «AGENTE»). Se guarda **solo en tu `settings.json` local**: no viaja con el juego ni con el repositorio. La marca («CENTINELA»), el logo y la fecha (14/03/2026, ficticia) son inventados: no se usan nombres ni logos de fabricantes reales. Sin bodycam puesta, avisa y no hace nada. **La vista y la grabación son independientes**: cambiar de vista no corta la grabación y grabar no cambia la vista.
- **Esc** pausa (en solitario detiene el mundo, incluido el reloj del juego) y libera el cursor. Con la pausa abierta, E y B no hacen nada.

### Al volante (patrullero y camioneta policial)

- **I** enciende o apaga el motor. Al arrancar se suelta el freno de mano y **la dashcam empieza a grabar sola**; apagar el motor **no** la corta.
- **W / S** aceleran y frenan; **S** con el vehículo casi detenido pone marcha atrás (más suave). **A / D** giran (a más velocidad, menos giro). **Espacio** (mantenido) es el freno de mano. Con el motor apagado el vehículo no acelera.
- **L** enciende o apaga las balizas, **K** la sirena (independientes entre sí) y **H** (mantenida) suena la bocina. Los sonidos del vehículo se generan por código (son provisorios).
- **J** inicia o detiene la dashcam, sin relación con el motor ni con la bodycam. **B** sigue controlando la bodycam también adentro.
- **V** recorre las vistas del vehículo sin pausar: primera persona, **dashcam** (cámara fija cerca del centro del parabrisas, mirando al frente del vehículo aunque gires la cabeza), **externa** (detrás del vehículo, con **mouse para orbitar**: si no lo movés, vuelve sola a su lugar; se acerca si hay una pared y recupera la distancia al salir), **bodycam** (solo si la llevás puesta) y **capó**. La última vista de vehículo se guarda **aparte** de la de a pie.
- En primera persona el **mouse** mueve solo la cabeza (±130° a los costados, ±60° arriba y abajo); el cuerpo y el vehículo no giran.
- Mirando por la dashcam se muestra el mismo estampado, con el móvil y tu nombre en la segunda línea (por ejemplo «MÓVIL 4   B. ROLDÁN   CENTINELA DASH 1»), y **REC solo si esa cámara graba**.
- **E** baja, pero **solo con el vehículo detenido** (hasta 1 m/s): en marcha avisa «Detené el vehículo antes de bajar.». Al bajar, el motor queda apagado y con freno de mano, y **la dashcam sigue grabando la calle**.
- **Esc** pausa también acá; al continuar se vuelve a los controles del vehículo.
- El HUD de abajo muestra el estado del vehículo (motor, freno de mano, balizas, sirena, dashcam), el velocímetro (km/h) y las teclas útiles.

### La patrulla (radio, GPS, mapa y caso)

- **T (radio)** hace lo que corresponde al momento: con un **aviso pendiente** lo acepta (la central confirma y el GPS marca la ruta); si **dejaste pasar el aviso** lo vuelve a pedir; durante el caso **pide novedades** (la central dice qué falta); con la **situación controlada** dice «Código 4» y cierra el caso (con el informe). Sin nada pendiente, la central responde «sin novedades». Funciona a pie y manejando. Los subtítulos de la radio se ven abajo a la izquierda.
- **El primer aviso** llega solo después de patrullar unos segundos la avenida Costanera, **a las 22:47** de la historia: «Unidad Cuatro, alarma silenciosa en el supermercado La Esquina…». Si no lo aceptás en 30 s, queda como «dejaste pasar el aviso» y T lo repite.
- **G (GPS)**: línea celeste sobre el asfalto con una baliza en el destino, e indicación en español con la distancia y el tiempo estimado («En 120 m, girá a la derecha en Calle Jacarandá»). Si tomás otra calle **recalcula**; si lo apagás, el destino se recuerda. **M (mapa)** dibuja las calles, la ruta, los lugares (banco, La Parada y la estación de servicio dicen «Próximamente») y tu flecha; **Tab** muestra los objetivos del caso y, tras «Código 4», el informe. Mapa y objetivos se abren a la derecha, no pausan y uno cierra al otro.
- **1 / 2 / clic / R**: 1 saca la herramienta menos letal, 2 el arma de fuego (la misma tecla la guarda); el clic izquierdo dispara o descarga con lo que tenés en la mano; R recarga con un cargador de repuesto. Sentado, el agente guarda lo que lleva. Sin pasar por la armería no hay nada que sacar.
- **F (voz de alto)** se oye hasta 30 m y **no atraviesa paredes** (más cerca de 6 m, sí). Cada sospechoso decide si se rinde según su carácter, **cuántas veces se lo repitas** y **lo que ve en tu mano** (con el arma afuera se rinde antes que con la herramienta menos letal). Si no se rinde, se pone hostil. Un sospechoso que te ve y no recibe la voz de alto termina disparando.
- **Fuerza**: un disparo contra un sospechoso hostil se considera justificado; contra uno que no te atacó, uno rendido o ya reducido, o contra un civil, **no** (descuenta puntos y el informe lo explica). Nadie muere: un sospechoso baleado queda herido y se lo puede asistir y esposar. **No se suman puntos por bajas.**
- **Salud**: abajo a la derecha. El chaleco puesto frena parte de cada impacto. Si caés, aparece «Agente caído» con *Reintentar el turno* y *Volver al menú*.

La **rueda de órdenes (Q)** todavía no hace nada (llega con los bots, en la entrega B).

### Volver a la comisaría, revisar las grabaciones y cerrar el turno

- Al decir «Código 4», la central manda **volver a la comisaría** y el GPS marca el garaje («Comisaría · garaje»). Tab muestra, debajo del informe, la lista **«Cierre del turno»**.
- **Para cerrar hace falta**: caso cerrado con «Código 4»; **patrullero en el garaje, quieto (≤ 0,3 m/s) y con el motor apagado**; **bodycam devuelta a su base** (E en la base de carga); y **las dos grabaciones revisadas** (al menos 3 s mirando cada cámara con imagen; si una cámara nunca grabó, alcanza con mirar sus 3 s de «Sin grabación»).
- **E en la terminal «Grabaciones y cierre de turno»** (recepción, contra la pared del fondo) abre una pantalla con la lista, qué falta y los botones **«Revisar las grabaciones»** (habilitado solo con la bodycam ya devuelta: las grabaciones se suben desde la base), **«Cerrar el turno»** (habilitado cuando no falta nada) y **«Seguir en la comisaría»**. Esc también la cierra.
- **La revisión** es una pantalla completa con la repetición del turno, vista por la bodycam o por la dashcam **en el mismo instante**. El mundo queda quieto mientras se mira. Teclas (fijas, **no** se reasignan):

| Tecla | Acción |
|---|---|
| Espacio | Pausa / reanudar (al llegar al final, «Repetir») |
| ← / → | Retroceder / adelantar 5 s (con Shift, 30 s) |
| ↑ / ↓ | Velocidad: 1×, 2×, 4×, 8× |
| Tab o C | Cambiar entre bodycam y dashcam **en el mismo instante** |
| Re Pág / Av Pág | Evento anterior / siguiente (radio, voces y acciones) |
| Esc | Volver a la terminal |

  También hay botones para todo eso y una barra de tiempo con los tramos que grabó cada cámara (clic o arrastre para ir a un instante). Si la cámara elegida **estaba apagada** en ese instante, no hay imagen: dice **«Sin grabación»** y aclara cuál estaba apagada; el estampado (fecha, hora, nombre, equipo, logo) y **REC** aparecen solo cuando esa cámara grababa. Abajo se leen la radio y los eventos de cada momento.
- **Cerrar el turno** corta lo que siga grabando, muestra un **resumen** (caso, rango, personas, cuánto grabó cada cámara) y guarda la repetición **en tu equipo** (`Application.persistentDataPath/Grabaciones/turno-AAAA-MM-DD-HHMM.c4replay.json`): nunca en el repositorio ni en el actualizador. Desde el resumen se vuelve al menú principal o se sigue en la comisaría.
- La repetición **no usa la cámara ni el micrófono del dispositivo**: es la simulación guardada (posiciones, estados y eventos) y se vuelve a dibujar desde el punto de vista de cada cámara.

## Reasignar teclas

- Se guardan en `controls.json` dentro de `Application.persistentDataPath`, **fuera de los archivos administrados por el actualizador**: un parche nunca pisa los controles del jugador. Las preferencias del menú (sensibilidad, distancia de cámara, eje invertido, efecto de lente de la bodycam, última vista) van en `settings.json`, en la misma carpeta.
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
| E (casillero y base de carga) y B (bodycam) | Hecho. Probado en el editor con teclado **simulado** y recorrido en el `.exe` con las mismas funciones que usan las teclas (no con teclado físico) |
| Nombre del agente en Configuración y estampado de la bodycam y la dashcam con fecha, hora, nombre y logo | Hecho. Probado en el editor (el campo se llena por código, **no escribiendo con un teclado físico**) y visto en capturas del `.exe` |
| Reasignación interactiva («pulsá la nueva tecla») | Código escrito, **sin prueba automática**: necesita un teclado real |
| Pantalla para reasignar | **Próximamente** (la pantalla de controles solo muestra) |
| Armería (elegir equipo), baúl, subir, I, W A S D, Espacio, L, K, H, J, V en el vehículo y E para bajar | Hecho. Probado en el editor con teclado y mouse **simulados** (física real de las ruedas); el `.exe` se recorre con las mismas funciones que usan las teclas. **Nunca probado con teclado físico ni a mano** |
| T, G, M, Tab, F, 1, 2, clic izquierdo y R (patrulla: radio, GPS, mapa, objetivos, voz de alto, armas) | Hecho. Probado en el editor con teclado y mouse **simulados**; el `.exe` se recorre con las mismas funciones que usan las teclas. **Nunca probado con teclado físico** |
| Terminal de grabaciones, revisión (Espacio, flechas, Shift, Tab/C, Re Pág/Av Pág, Esc) y cierre del turno | Hecho. Probado en el editor con teclado y mouse **simulados**; el `.exe` se recorre con las mismas funciones. **Nunca probado con teclado físico**. Las teclas de la revisión son fijas (no se reasignan) |
| Q (rueda de órdenes) | **Todavía no hace nada** |
