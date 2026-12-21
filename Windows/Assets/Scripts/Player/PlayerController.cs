using System;
using Codigo4.Core;
using Codigo4.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Player
{
    /// <summary>
    /// Agente a pie del jugador local: WASD camina, el mouse mira, V cambia de vista. Lee solo el mapa «OnFoot»
    /// y solo mientras ese es el contexto activo. Para un jugador remoto (cooperativo) se desactiva
    /// <see cref="IsLocal"/> y no lee ninguna entrada.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        /// <summary>Grados de giro por píxel de mouse con sensibilidad 1.</summary>
        public const float DegreesPerPixel = 0.1f;
        public const float MaxPitch = 80f;

        /// <summary>Sentado en un vehículo se puede girar la cabeza hasta este ángulo hacia cada lado, y mirar hacia arriba y abajo hasta MaxSeatPitch.</summary>
        public const float MaxSeatYaw = 130f;
        public const float MaxSeatPitch = 60f;

        /// <summary>Alturas (sobre el piso del asiento) de ojos y pecho de una persona sentada.</summary>
        public const float SeatedHeadHeight = 0.78f;
        public const float SeatedChestHeight = 0.45f;

        [SerializeField] private Transform head;
        [SerializeField] private PlayerCameraRig cameraRig;
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float gravity = -20f;

        private CharacterController _body;
        private float _verticalSpeed;
        private InputAction _move, _look, _toggleView;
        private InputAction _vehicleLook, _vehicleToggleView;
        private Vector3 _standingHead, _standingChest;

        public bool IsLocal { get; set; } = true;
        public float Yaw => transform.eulerAngles.y;
        public float Pitch { get; private set; }
        public Transform Head => head;
        public PlayerCameraRig CameraRig => cameraRig;

        /// <summary>El agente está sentado en un vehículo: no camina, y el mouse mueve la cabeza (o la cámara externa).</summary>
        public bool IsSeated { get; private set; }

        /// <summary>Giro de la cabeza hacia los lados mientras está sentado (grados, 0 = mirando al frente del vehículo).</summary>
        public float SeatYaw { get; private set; }

        /// <summary>
        /// Con la vista externa del vehículo el mouse orbita la cámara en vez de girar la cabeza: el vehículo registra acá
        /// quién recibe ese movimiento (grados de yaw y pitch).
        /// </summary>
        public Action<Vector2> OrbitReceiver { get; set; }

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
        }

        private void OnEnable() => BindActions();

        private void BindActions()
        {
            var map = LocalControls.Map(ControlNames.Maps.OnFoot);
            _move = map.FindAction(ControlNames.OnFoot.Move, true);
            _look = map.FindAction(ControlNames.OnFoot.Look, true);
            _toggleView = map.FindAction(ControlNames.OnFoot.ToggleView, true);

            var vehicle = LocalControls.Map(ControlNames.Maps.Vehicle);
            _vehicleLook = vehicle.FindAction(ControlNames.Vehicle.Look, true);
            _vehicleToggleView = vehicle.FindAction(ControlNames.Vehicle.ToggleView, true);
        }

        private void Update()
        {
            if (!IsLocal) return;

            if (IsSeated)
            {
                if (LocalControls.Context == InputContext.Vehicle)
                {
                    ApplySeatedLook(_vehicleLook.ReadValue<Vector2>());
                    if (_vehicleToggleView.WasPressedThisFrame() && cameraRig != null) cameraRig.ToggleView();
                }
                return;
            }

            // Con un menú abierto no se camina ni se mira, pero la gravedad sigue.
            var active = LocalControls.Context == InputContext.OnFoot && _move.enabled;
            if (active)
            {
                ApplyLook(_look.ReadValue<Vector2>());
                if (_toggleView.WasPressedThisFrame() && cameraRig != null) cameraRig.ToggleView();
            }
            ApplyMove(active ? _move.ReadValue<Vector2>() : Vector2.zero, Time.deltaTime);
        }

        /// <summary>Gira el cuerpo (horizontal) y la cabeza (vertical). Entrada en píxeles de mouse.</summary>
        public void ApplyLook(Vector2 pixels)
        {
            var settings = LocalSettingsStore.Current;
            var scale = DegreesPerPixel * settings.mouseSensitivity;
            var yawDelta = pixels.x * scale;
            var pitchDelta = pixels.y * scale * (settings.invertY ? 1f : -1f);

            transform.Rotate(0f, yawDelta, 0f, Space.World);
            Pitch = Mathf.Clamp(Pitch + pitchDelta, -MaxPitch, MaxPitch);
            if (head != null) head.localRotation = Quaternion.Euler(Pitch, 0f, 0f);
        }

        /// <summary>
        /// Sentado, el cuerpo no gira: gira la cabeza (y con ella la vista en primera persona). En la vista externa del vehículo,
        /// el mismo movimiento orbita la cámara. Entrada en píxeles de mouse.
        /// </summary>
        public void ApplySeatedLook(Vector2 pixels)
        {
            var settings = LocalSettingsStore.Current;
            var scale = DegreesPerPixel * settings.mouseSensitivity;
            var yawDelta = pixels.x * scale;
            var pitchDelta = pixels.y * scale * (settings.invertY ? 1f : -1f);

            if (cameraRig != null && cameraRig.CurrentView == CameraView.ThirdPerson && OrbitReceiver != null)
            {
                OrbitReceiver(new Vector2(yawDelta, -pitchDelta));
                return;
            }

            SeatYaw = Mathf.Clamp(SeatYaw + yawDelta, -MaxSeatYaw, MaxSeatYaw);
            Pitch = Mathf.Clamp(Pitch + pitchDelta, -MaxSeatPitch, MaxSeatPitch);
            if (head != null) head.localRotation = Quaternion.Euler(Pitch, SeatYaw, 0f);
        }

        /// <summary>Se sienta en un asiento (el punto del piso bajo el agente): deja de caminar y baja los ojos y el pecho a altura de sentado.</summary>
        public void Sit(Transform seat)
        {
            _body ??= GetComponent<CharacterController>();
            _body.enabled = false;
            transform.SetParent(seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            var chest = cameraRig != null ? cameraRig.Chest : null;
            _standingHead = head != null ? head.localPosition : Vector3.zero;
            _standingChest = chest != null ? chest.localPosition : Vector3.zero;
            if (head != null) head.localPosition = new Vector3(_standingHead.x, SeatedHeadHeight, _standingHead.z);
            if (chest != null) chest.localPosition = new Vector3(_standingChest.x, SeatedChestHeight, _standingChest.z);

            IsSeated = true;
            Pitch = 0f;
            SeatYaw = 0f;
            if (head != null) head.localRotation = Quaternion.identity;
            _verticalSpeed = 0f;
        }

        /// <summary>Se baja en un punto del mundo (a pie, parado y mirando hacia <paramref name="yawDegrees"/>).</summary>
        public void Stand(Vector3 position, float yawDegrees)
        {
            var chest = cameraRig != null ? cameraRig.Chest : null;
            if (head != null) head.localPosition = _standingHead;
            if (chest != null) chest.localPosition = _standingChest;

            transform.SetParent(null, true);
            GetComponent<InteractionSensor>()?.Suppress(0.3f); // la E que lo bajó no debe contar también acá
            IsSeated = false;
            OrbitReceiver = null;
            Pitch = 0f;
            SeatYaw = 0f;
            if (head != null) head.localRotation = Quaternion.identity;
            Teleport(position, yawDegrees);
        }

        /// <summary>Orienta el cuerpo en grados (0 = norte, 90 = este), sin pasar por la sensibilidad del mouse.</summary>
        public void SetYaw(float degrees) => transform.rotation = Quaternion.Euler(0f, degrees, 0f);

        /// <summary>Coloca al agente en un punto sin que el CharacterController lo frene en el camino.</summary>
        public void Teleport(Vector3 position, float yawDegrees = 0f)
        {
            _body ??= GetComponent<CharacterController>();
            _body.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            _body.enabled = true;
            _verticalSpeed = 0f;
        }

        /// <summary>Camina según la dirección pedida (x: lateral, y: adelante) y aplica la gravedad.</summary>
        public void ApplyMove(Vector2 input, float deltaTime)
        {
            var planar = Vector2.ClampMagnitude(input, 1f);
            var velocity = (transform.right * planar.x + transform.forward * planar.y) * walkSpeed;

            _verticalSpeed = _body.isGrounded ? -1f : _verticalSpeed + gravity * deltaTime;
            velocity.y = _verticalSpeed;
            _body.Move(velocity * deltaTime);
        }
    }
}
