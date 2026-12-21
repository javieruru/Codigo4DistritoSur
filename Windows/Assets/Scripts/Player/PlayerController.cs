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

        [SerializeField] private Transform head;
        [SerializeField] private PlayerCameraRig cameraRig;
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float gravity = -20f;

        private CharacterController _body;
        private float _verticalSpeed;
        private InputAction _move, _look, _toggleView;

        public bool IsLocal { get; set; } = true;
        public float Yaw => transform.eulerAngles.y;
        public float Pitch { get; private set; }
        public Transform Head => head;
        public PlayerCameraRig CameraRig => cameraRig;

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
        }

        private void Update()
        {
            if (!IsLocal) return;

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
