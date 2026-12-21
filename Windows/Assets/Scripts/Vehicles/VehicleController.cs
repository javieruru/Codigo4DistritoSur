using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Vehicles
{
    /// <summary>
    /// Física y manejo de un vehículo con cuatro WheelCollider: tracción trasera, dirección en las ruedas delanteras,
    /// frenos, freno de mano y motor encendido o apagado. Cada vehículo toma su manejo de una <see cref="VehicleDefinition"/>
    /// (masa, torque, frenos, dirección, suspensión y adherencia propios). Las decisiones de manejo viven en
    /// <see cref="DriveModel"/>, sin física, para poder probarlas solas.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleController : MonoBehaviour
    {
        [SerializeField] private VehicleDefinition definition;
        [SerializeField] private WheelCollider[] frontWheels = System.Array.Empty<WheelCollider>();
        [SerializeField] private WheelCollider[] rearWheels = System.Array.Empty<WheelCollider>();
        [Tooltip("Una malla por rueda, en el mismo orden: delanteras y luego traseras.")]
        [SerializeField] private Transform[] wheelVisuals = System.Array.Empty<Transform>();
        [SerializeField] private Vector3 centerOfMass = new(0f, 0.38f, 0f);

        private Rigidbody _body;
        private VehicleEffects _effects;
        private WheelCollider[] _all;

        /// <summary>Copia de la definición: el vehículo nunca modifica el asset.</summary>
        public VehicleDefinition Definition { get; private set; }

        public VehicleState State { get; } = new();

        /// <summary>Hay un conductor al volante (lo marca el asiento).</summary>
        public bool Occupied { get; set; }

        /// <summary>Entrada de manejo del conductor: −1 a 1 (A/D dirección, S/W marcha).</summary>
        public float SteerInput { get; set; }

        public float ThrottleInput { get; set; }

        public bool EngineOn => State.EngineOn;
        public bool Drivable => State.EngineOn && Occupied;
        public Rigidbody Body => _body;
        public VehicleEffects Effects => _effects;
        public float ForwardSpeed => _body != null ? Vector3.Dot(_body.linearVelocity, transform.forward) : 0f;
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public float MaxSpeedMetersPerSecond => Definition.maxSpeedKmh / 3.6f;

        /// <summary>Último comando enviado a las ruedas (para pruebas).</summary>
        public DriveCommand LastCommand { get; private set; }

        public float LastSteerAngle { get; private set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _effects = GetComponent<VehicleEffects>();
            Definition = definition != null ? Instantiate(definition) : ScriptableObject.CreateInstance<VehicleDefinition>();
            Definition.Sanitize();

            _all = new WheelCollider[frontWheels.Length + rearWheels.Length];
            frontWheels.CopyTo(_all, 0);
            rearWheels.CopyTo(_all, frontWheels.Length);
            ApplyDefinition();

            State.Handbrake = true; // estacionado
        }

        private void OnDestroy()
        {
            if (Definition != null) Destroy(Definition);
        }

        private void ApplyDefinition()
        {
            _body.mass = Definition.massKg;
            _body.centerOfMass = centerOfMass;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _body.angularDamping = 0.5f;

            foreach (var wheel in _all)
            {
                wheel.suspensionDistance = Definition.suspensionDistance;
                wheel.suspensionSpring = new JointSpring { spring = Definition.suspensionSpring, damper = Definition.suspensionDamper, targetPosition = 0.5f };

                var forward = wheel.forwardFriction;
                forward.stiffness = Definition.forwardStiffness;
                wheel.forwardFriction = forward;
                var sideways = wheel.sidewaysFriction;
                sideways.stiffness = Definition.sidewaysStiffness;
                wheel.sidewaysFriction = sideways;

                wheel.ConfigureVehicleSubsteps(5f, 12, 15);
            }
        }

        /// <summary>Tecla I: enciende o apaga el motor. Hace falta un conductor.</summary>
        public bool ToggleEngine()
        {
            if (!Occupied) return false;
            State.ToggleEngine(GameClock.NowOrZero);
            return true;
        }

        private void FixedUpdate()
        {
            var speed = ForwardSpeed;

            // Un cuerpo dormido (estuvo quieto un rato) no se despierta solo con el torque de las ruedas: hay que despertarlo.
            if (Occupied && State.EngineOn && !State.Handbrake && Mathf.Abs(ThrottleInput) > 0.01f && _body.IsSleeping()) _body.WakeUp();

            DriveCommand command;
            if (Drivable) command = DriveModel.Compute(ThrottleInput, speed, true, State.Handbrake, speed >= MaxSpeedMetersPerSecond);
            else if (Occupied && !State.Handbrake) command = new DriveCommand(0f, 0.04f); // motor apagado con alguien adentro: avanza por inercia
            else command = new DriveCommand(0f, 1f); // estacionado
            if (State.Handbrake) command = new DriveCommand(0f, 1f);
            LastCommand = command;

            var steer = Drivable ? DriveModel.SteerAngle(Definition.maxSteerDegrees, speed, SteerInput) : 0f;
            LastSteerAngle = steer;

            var brake = command.Brake * Definition.brakeTorque / Mathf.Max(1, _all.Length);
            var motor = rearWheels.Length > 0 ? command.Motor * Definition.motorTorque / rearWheels.Length : 0f;

            foreach (var wheel in frontWheels)
            {
                wheel.steerAngle = steer;
                wheel.brakeTorque = brake;
                wheel.motorTorque = 0f;
            }
            foreach (var wheel in rearWheels)
            {
                wheel.steerAngle = 0f;
                wheel.brakeTorque = brake;
                wheel.motorTorque = brake > 0f ? 0f : motor;
            }
        }

        private void Update()
        {
            _effects?.SetEngine(EngineOn, SpeedKmh);

            // Las mallas de las ruedas siguen a las físicas (giro, dirección y suspensión).
            for (var i = 0; i < _all.Length && i < wheelVisuals.Length; i++)
            {
                if (wheelVisuals[i] == null) continue;
                _all[i].GetWorldPose(out var position, out var rotation);
                wheelVisuals[i].SetPositionAndRotation(position, rotation);
            }
        }
    }
}
