using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Vehicles
{
    /// <summary>
    /// El asiento del conductor. Une al agente con el vehículo: lo sienta, pasa los controles al mapa «Vehicle», lee sus teclas
    /// (motor, freno de mano, balizas, sirena, bocina, dashcam, bajar) y lo vuelve a poner a pie al bajar.
    /// Solo se puede bajar con el vehículo detenido. Al bajar el motor se apaga y se pone el freno de mano, pero la dashcam sigue
    /// grabando hasta que se la detenga con J.
    /// </summary>
    public sealed class VehicleSeat : MonoBehaviour
    {
        /// <summary>El asiento donde está sentado el jugador local, o null si va a pie.</summary>
        public static VehicleSeat Local { get; private set; }

        [SerializeField] private VehicleController vehicle;
        [SerializeField] private VehicleCameras cameras;
        [Tooltip("Punto del piso del vehículo donde se sienta el agente.")]
        [SerializeField] private Transform driverSeat;
        [Tooltip("Dónde queda parado al bajar, al costado de la puerta. Su frente mira hacia el vehículo.")]
        [SerializeField] private Transform exitPoint;

        private InputAction _move, _interact, _engine, _handbrake, _lights, _siren, _horn, _dashcam;
        private PlayerController _driver;
        private AgentGear _gear;
        private bool _exitArmed;
        private float _exitBlockedUntil;

        public VehicleController Vehicle => vehicle;
        public VehicleCameras Cameras => cameras;
        public Transform ExitPoint => exitPoint;
        public PlayerController Driver => _driver;
        public bool IsOccupied => _driver != null;
        public string LastMessage { get; private set; }

        /// <summary>Solo para el recorrido automático del .exe: manda este movimiento (x dirección, y marcha) en lugar de leer el teclado.</summary>
        public Vector2? MoveOverride { get; set; }

        /// <summary>Solo para el recorrido automático del .exe: fuerza el freno de mano apretado o suelto.</summary>
        public bool? HandbrakeOverride { get; set; }

        /// <summary>Se puede bajar: el vehículo está (casi) detenido.</summary>
        public bool CanExit => VehicleState.CanExit(vehicle.ForwardSpeed) && vehicle.Body.linearVelocity.magnitude <= VehicleState.MaxExitSpeed;

        public InteractionPrompt ExitPrompt => new(CanExit ? $"Bajar {vehicle.Definition.FromPhrase}" : "Detené el vehículo para bajar", CanExit);

        /// <summary>Tecla de bajar según los controles actuales (por ejemplo «E»).</summary>
        public string ExitKeyLabel => _interact != null ? ControlLabels.Keys(_interact) : "E";

        private void Bind()
        {
            var map = LocalControls.Map(ControlNames.Maps.Vehicle);
            _move = map.FindAction(ControlNames.Vehicle.Move, true);
            _interact = map.FindAction(ControlNames.Vehicle.Interact, true);
            _engine = map.FindAction(ControlNames.Vehicle.EngineToggle, true);
            _handbrake = map.FindAction(ControlNames.Vehicle.Handbrake, true);
            _lights = map.FindAction(ControlNames.Vehicle.Lights, true);
            _siren = map.FindAction(ControlNames.Vehicle.Siren, true);
            _horn = map.FindAction(ControlNames.Vehicle.Horn, true);
            _dashcam = map.FindAction(ControlNames.Vehicle.ToggleDashcam, true);
        }

        /// <summary>Sube al agente al asiento del conductor. Devuelve false si ya hay alguien.</summary>
        public bool TryBoard(PlayerController player)
        {
            if (player == null || IsOccupied || player.IsSeated) return false;
            Bind();

            _driver = player;
            _gear = player.GetComponent<AgentGear>();
            Local = this;
            _exitArmed = false;
            _exitBlockedUntil = Time.unscaledTime + 0.3f;

            player.Sit(driverSeat);
            player.OrbitReceiver = cameras != null ? cameras.Orbit : null;
            vehicle.Occupied = true;
            if (player.CameraRig != null)
                player.CameraRig.EnterVehicle(cameras != null ? cameras.Dashcam : null, cameras != null ? cameras.Chase : null, cameras != null ? cameras.Hood : null);
            LocalControls.SetContext(InputContext.Vehicle);

            // El freno de mano sigue puesto hasta que el conductor lo suelta (Espacio) o arranca.
            Say($"Subiste {vehicle.Definition.ToPhrase}. Apretá {Key(_engine)} para arrancar.");
            return true;
        }

        /// <summary>Baja al agente. Con el vehículo en movimiento no deja bajar y lo avisa.</summary>
        public bool TryExit()
        {
            if (!IsOccupied) return false;
            if (!CanExit)
            {
                Say("Detené el vehículo antes de bajar.");
                return false;
            }

            var player = _driver;
            vehicle.State.StopEngine();
            vehicle.State.Handbrake = true;
            vehicle.Occupied = false;
            vehicle.ThrottleInput = vehicle.SteerInput = 0f;
            StopEffects();

            _driver = null;
            Local = null;
            LocalControls.SetContext(InputContext.OnFoot);
            if (player.CameraRig != null) player.CameraRig.LeaveVehicle();
            player.Stand(exitPoint.position, exitPoint.eulerAngles.y);

            Say(vehicle.State.DashcamRecording
                ? $"Bajaste. Motor apagado y freno de mano puesto. La dashcam sigue grabando."
                : "Bajaste. Motor apagado y freno de mano puesto.");
            return true;
        }

        private void Update()
        {
            if (_driver == null || LocalControls.Context != InputContext.Vehicle) return;

            // La E que acaba de subir al agente sigue apretada unos cuadros: no debe volver a bajarlo.
            if (!_exitArmed)
            {
                if (!_interact.IsPressed()) _exitArmed = true;
            }
            else if (_interact.WasPressedThisFrame() && Time.unscaledTime >= _exitBlockedUntil)
            {
                TryExit();
                if (_driver == null) return;
            }

            var move = MoveOverride ?? _move.ReadValue<Vector2>();
            vehicle.SteerInput = move.x;
            vehicle.ThrottleInput = move.y;

            if (_engine.WasPressedThisFrame()) ToggleEngine();

            // Espacio (mantenido) frena a fondo; al soltarlo vuelve a rodar.
            if (vehicle.EngineOn) vehicle.State.Handbrake = HandbrakeOverride ?? _handbrake.IsPressed();

            if (_lights.WasPressedThisFrame()) ToggleLightbar();
            if (_siren.WasPressedThisFrame()) ToggleSiren();
            vehicle.Effects?.SetHorn(_horn.IsPressed());
            if (_dashcam.WasPressedThisFrame()) ToggleDashcam();
        }

        // Lo que hacen las teclas, como métodos: el recorrido automático del .exe llama a estos mismos.

        /// <summary>Tecla I: enciende o apaga el motor. Al arrancar se suelta el freno de mano y la dashcam empieza a grabar sola.</summary>
        public void ToggleEngine()
        {
            if (!IsOccupied) return;
            var wasRecording = vehicle.State.DashcamRecording;
            vehicle.ToggleEngine();
            if (vehicle.EngineOn)
            {
                Say(wasRecording ? "Motor encendido." : "Motor encendido. La dashcam empezó a grabar.");
                vehicle.State.Handbrake = false;
            }
            else
            {
                Say("Motor apagado.");
            }
        }

        /// <summary>Tecla L: balizas. Independientes de la sirena.</summary>
        public void ToggleLightbar()
        {
            var effects = vehicle.Effects;
            if (effects == null) return;
            effects.SetLightbar(!effects.LightbarOn);
            Say(effects.LightbarOn ? "Balizas encendidas." : "Balizas apagadas.");
        }

        /// <summary>Tecla K: sirena. Independiente de las balizas.</summary>
        public void ToggleSiren()
        {
            var effects = vehicle.Effects;
            if (effects == null) return;
            effects.SetSiren(!effects.SirenOn);
            Say(effects.SirenOn ? "Sirena encendida." : "Sirena apagada.");
        }

        /// <summary>Tecla J: la dashcam graba o se detiene, sin relación con el motor.</summary>
        public void ToggleDashcam()
        {
            var recording = vehicle.State.ToggleDashcam(GameClock.NowOrZero);
            Say(recording ? "Dashcam grabando." : "Dashcam detenida.");
        }

        private void StopEffects()
        {
            var effects = vehicle.Effects;
            if (effects == null) return;
            effects.SetHorn(false);
        }

        private string Key(InputAction action) => ControlLabels.Keys(action);

        /// <summary>Resumen de las teclas del vehículo con los controles actuales, para mostrar en pantalla.</summary>
        public string HintLine() =>
            $"{Key(_engine)} motor  ·  {Key(_handbrake)} freno de mano  ·  {Key(_lights)} balizas  ·  {Key(_siren)} sirena  ·  {Key(_horn)} bocina  ·  {Key(_dashcam)} dashcam  ·  V vista";

        private void Say(string text)
        {
            LastMessage = text;
            _gear?.Say(text);
        }

        private void OnDisable()
        {
            if (Local == this) Local = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Local = null;
    }
}
