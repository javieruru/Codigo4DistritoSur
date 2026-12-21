# Código 4 — Distrito Sur

**Juego policial 3D de patrulla e intervención en mundo abierto, para Windows.**

Salís a recorrer Puerto Sur —una ciudad ficticia inspirada en Montevideo— con tu equipo de hasta cuatro agentes: recibís llamadas de la central, conducís hasta cada lugar y resolvés lo que pase ahí. Todo en español rioplatense. En esta historia, «Código 4» significa que la situación está bajo control.

Hecho en **Unity 3D con C#** (URP, Input System, Cinemachine, Addressables y Netcode for GameObjects).

> **Estado: desarrollo inicial.** Se está construyendo la **entrega A** (primer turno completo y actualizador). Hoy se puede: abrir el menú, entrar a un turno en solitario, preparar al agente en la comisaría (casillero, chaleco, bodycam, armería, garaje), **salir a patrullar la avenida Costanera de noche y con lluvia, recibir el aviso de la central por radio (a las 22:47), aceptarlo, seguir la ruta del GPS manejando hasta el supermercado La Esquina, entrar, dar la voz de alto, reducir y esposar a los dos sospechosos, ubicar a la cajera y a Martín (encerrado en la cámara de frío), sacar a todos a salvo, y cerrar con «Código 4» y un informe** (con mapa, objetivos, salud y armas); después **volver a la comisaría con el GPS, estacionar, devolver la bodycam, revisar las grabaciones de la bodycam y la dashcam (pausa, adelantar y cambiar de cámara en el mismo instante; «Sin grabación» si una estaba apagada) y cerrar el turno**, con un resumen y la repetición guardada en tu equipo. Es **un solo caso** (una de las tres variantes previstas), la repetición es un tramo breve que se vuelve a dibujar desde lo que guardó la simulación (no es video ni tiene audio) y todo es una maqueta de bloques con sonidos provisorios generados por código. Todavía **no hay** bots, rueda de órdenes, el banco ni las otras variantes de La Esquina. Esta fase es **solo Windows 10 y 11 de 64 bits**. Android: *Próximamente*.

## Qué va a tener

- Turno completo: comisaría, vestuario, bodycam, armería, garaje, patrullero, radio, GPS y aviso en el supermercado La Esquina.
- Cámaras independientes de la grabación: primera persona, tercera persona, bodycam y dashcam, con revisión sincronizada al volver a la base.
- Cuatro modos: solitario, solitario con bots, cooperativo online y cooperativo online con bots (hasta cuatro agentes).
- Una ciudad continua (referencia: 8 × 8 km) con tránsito, peatones, semáforos, lluvia y ciclo día/noche, que se arma por barrios.
- Actualizador incremental: un único acceso directo, comprobación de versión al abrir y descarga solo de los archivos que cambiaron.

Las funciones que todavía no existen se marcan como «Próximamente».

## Estructura del repositorio

```
README.md                  Presentación del juego e instrucciones
.gitignore                 Exclusiones de Unity y compilaciones
.gitattributes             Fin de línea y archivos binarios
.github/workflows/         Automatización (se agrega en las etapas de publicación)

Windows/                   Raíz del proyecto de Unity (se agrega a Unity Hub)
  Assets/                  Escenas, prefabs, scripts, arte, audio y pruebas
  Packages/                Dependencias de Unity y sus versiones
  ProjectSettings/         Configuración y versión del editor
  Tools/Updater/           Iniciador y actualizador de Windows
  Tools/Release/           Compilación, empaquetado, firma y publicación
  Docs/                    Controles, licencias y guías
  Builds/x64/              Salida local de la compilación (excluida de Git)
```

## Cómo abrirlo

1. Instalá Unity Hub y el editor de la versión indicada en `Windows/ProjectSettings/ProjectVersion.txt` (hoy **6000.6.3f1**, plantilla Universal 3D / URP).
2. En Unity Hub: **Add → Add project from disk** y elegí la carpeta `Windows/`.
3. La escena inicial `Windows/Assets/Scenes/Bootstrap.unity` se agrega en la entrega A.

## Documentación

- [`Windows/Docs/Controles.md`](Windows/Docs/Controles.md): controles iniciales de Windows.
- [`Windows/Docs/Licencias.md`](Windows/Docs/Licencias.md): recursos de terceros, autores y atribuciones.
- [`Windows/Docs/Versiones.md`](Windows/Docs/Versiones.md): versión exacta del editor y de los paquetes.
- [`Windows/Docs/Pruebas.md`](Windows/Docs/Pruebas.md): cómo se prueba y qué cubre (y qué no) cada nivel.
- [`Windows/Tools/Updater/README.md`](Windows/Tools/Updater/README.md): actualizador incremental, publicación y pruebas.

## Seguridad

Las credenciales de GitHub, las claves de firma, las partidas y las grabaciones **nunca** se versionan.
