# Código 4 — Distrito Sur

**Juego policial 3D de patrulla e intervención en mundo abierto, para Windows.**

Salís a recorrer Puerto Sur —una ciudad ficticia inspirada en Montevideo— con tu equipo de hasta cuatro agentes: recibís llamadas de la central, conducís hasta cada lugar y resolvés lo que pase ahí. Todo en español rioplatense. En esta historia, «Código 4» significa que la situación está bajo control.

Hecho en **Unity 3D con C#** (URP, Input System, Cinemachine, Addressables y Netcode for GameObjects).

> **Estado: desarrollo inicial.** Se está construyendo la **entrega A** (primer turno completo y actualizador). Hoy se puede: abrir el menú, entrar a un turno en solitario, caminar por una maqueta de la comisaría (recepción, pasillo, vestuario, armería y garaje), abrir el casillero, ponerse el chaleco, retirar una bodycam y grabar con ella, **retirar el equipo en la armería** (herramienta menos letal y arma), **revisar el baúl del patrullero o las puertas traseras de la camioneta policial**, **subir, arrancar, manejar y bajar** (balizas, sirena, bocina, dashcam) por una calle de prueba y alternar las vistas a pie y del vehículo (primera persona, tercera/externa, bodycam, dashcam, capó). Todavía **no hay** radio, GPS, ciudad ni el caso de La Esquina; el equipo retirado todavía no se puede usar; y todo es una maqueta de bloques con sonidos provisorios. Esta fase es **solo Windows 10 y 11 de 64 bits**. Android: *Próximamente*.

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
