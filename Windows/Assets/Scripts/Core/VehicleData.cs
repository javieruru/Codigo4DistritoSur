using System;
using System.Linq;
using UnityEngine;

namespace Codigo4.Core
{
    [Serializable]
    public struct TrunkItem
    {
        public string name;
        public int quantity;
    }

    /// <summary>Lo que ordena el motor a las ruedas: <see cref="Motor"/> de −1 (marcha atrás a fondo) a 1; <see cref="Brake"/> de 0 a 1.</summary>
    public readonly struct DriveCommand
    {
        public DriveCommand(float motor, float brake)
        {
            Motor = motor;
            Brake = brake;
        }

        public float Motor { get; }
        public float Brake { get; }
    }

    /// <summary>Decisiones de manejo sin física de Unity, para poder probarlas solas.</summary>
    public static class DriveModel
    {
        /// <summary>Por debajo de esta velocidad (m/s) el auto se considera detenido: S pasa a marcha atrás y W a avanzar.</summary>
        public const float StopThreshold = 0.5f;

        /// <summary>
        /// W acelera; S frena si el auto avanza y, ya detenido, pone marcha atrás. Sin motor encendido o sin conductor el auto
        /// no acelera y queda frenado. El freno de mano (Espacio) frena a fondo.
        /// </summary>
        /// <param name="throttleInput">−1 (S) a 1 (W).</param>
        /// <param name="forwardSpeed">Velocidad sobre el eje del auto, m/s (negativa = va marcha atrás).</param>
        /// <param name="drivable">Motor encendido y alguien al volante.</param>
        /// <param name="overSpeedLimit">Ya llegó a la velocidad máxima: se corta el motor.</param>
        public static DriveCommand Compute(float throttleInput, float forwardSpeed, bool drivable, bool handbrake, bool overSpeedLimit = false)
        {
            if (!drivable) return new DriveCommand(0f, 1f);
            if (handbrake) return new DriveCommand(0f, 1f);

            var input = Mathf.Clamp(throttleInput, -1f, 1f);
            if (Mathf.Abs(input) < 0.01f)
            {
                // Sin pisar nada: el motor frena un poco y, casi parado, queda quieto.
                return new DriveCommand(0f, Mathf.Abs(forwardSpeed) < StopThreshold ? 0.6f : 0.08f);
            }

            if (input > 0f)
            {
                if (forwardSpeed < -StopThreshold) return new DriveCommand(0f, input); // va marcha atrás: primero frena
                return new DriveCommand(overSpeedLimit ? 0f : input, 0f);
            }

            if (forwardSpeed > StopThreshold) return new DriveCommand(0f, -input); // va hacia adelante: frena
            return new DriveCommand(overSpeedLimit ? 0f : input * 0.5f, 0f); // marcha atrás, más suave
        }

        /// <summary>Ángulo de las ruedas delanteras: a más velocidad, menos giro, para que no vuelque ni se vaya de cola.</summary>
        public static float SteerAngle(float maxSteerDegrees, float speedMetersPerSecond, float input)
        {
            var factor = Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(Mathf.Abs(speedMetersPerSecond) / 35f));
            return Mathf.Clamp(input, -1f, 1f) * maxSteerDegrees * factor;
        }
    }

    /// <summary>
    /// Estado de partida de un vehículo: motor, freno de mano, baúl y grabación de la dashcam. La dashcam se activa sola
    /// al arrancar el motor, se controla con J y sigue grabando aunque el agente baje.
    /// </summary>
    public sealed class VehicleState
    {
        /// <summary>Por encima de esta velocidad (m/s) no se puede bajar: hay que detener el vehículo.</summary>
        public const float MaxExitSpeed = 1.0f;

        public bool EngineOn { get; private set; }
        public bool Handbrake { get; set; }
        public bool TrunkOpen { get; set; }
        public RecordingTimeline DashcamTimeline { get; } = new();
        public bool DashcamRecording => DashcamTimeline.IsRecording;

        public void StartEngine(double now)
        {
            if (EngineOn) return;
            EngineOn = true;
            DashcamTimeline.Start(now); // la dashcam arranca con el motor
        }

        public void StopEngine() => EngineOn = false; // la dashcam sigue hasta que se la detenga con J

        public void ToggleEngine(double now)
        {
            if (EngineOn) StopEngine();
            else StartEngine(now);
        }

        /// <summary>Tecla J. Devuelve si quedó grabando.</summary>
        public bool ToggleDashcam(double now)
        {
            if (DashcamTimeline.IsRecording) DashcamTimeline.Stop(now);
            else DashcamTimeline.Start(now);
            return DashcamTimeline.IsRecording;
        }

        public static bool CanExit(float speedMetersPerSecond) => Mathf.Abs(speedMetersPerSecond) <= MaxExitSpeed;
    }
}
