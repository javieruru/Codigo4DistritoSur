using Codigo4.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Codigo4.Vehicles
{
    /// <summary>
    /// Las cámaras que pone el propio vehículo (Cinemachine, una cámara virtual por vista; la cámara real sigue siendo una sola):
    /// la dashcam fija cerca del centro del parabrisas, la del capó y la externa que sigue al vehículo. La primera persona y la
    /// bodycam son las del agente sentado. Ninguna cambia el movimiento ni la grabación.
    /// </summary>
    [DefaultExecutionOrder(-50)] // antes que el CinemachineBrain: la cámara externa ya está colocada cuando se la lee
    public sealed class VehicleCameras : MonoBehaviour
    {
        public const float ChasePitchDegrees = 14f;
        public const float DistancePerSettingUnit = 2f; // la distancia de tercera persona del jugador (3 m) vale 6 m detrás de un auto
        private const float YawFollowSharpness = 3.2f;
        private const float OrbitReturnDelay = 2.5f;
        private const float OrbitReturnSharpness = 2.2f;
        private const float DistanceRecoverPerSecond = 5f;

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        [SerializeField] private Vector3 dashcamPosition = new(0f, 1.52f, 0.5f);
        [SerializeField] private Vector3 hoodPosition = new(0f, 1.15f, 1.75f);
        [SerializeField] private float lookHeight = 1.4f;

        private CinemachineCamera _dash, _hood, _chase;
        private float _smoothYaw, _orbitYaw, _orbitPitch, _lastOrbitTime = float.NegativeInfinity, _distance;

        public CinemachineCamera Dashcam => _dash;
        public CinemachineCamera Hood => _hood;
        public CinemachineCamera Chase => _chase;

        /// <summary>Distancia actual de la cámara externa al punto que mira (puede ser menor que la pedida si hay una pared).</summary>
        public float CurrentDistance => _distance;

        /// <summary>Distancia pedida por el jugador (Configuración).</summary>
        public float WantedDistance => LocalSettingsStore.Current.thirdPersonDistance * DistancePerSettingUnit;

        public float OrbitYaw => _orbitYaw;
        public float OrbitPitch => _orbitPitch;

        private void Awake()
        {
            _dash = NewCamera("Vista_Dashcam", transform, 72f, 0.1f);
            _dash.transform.SetLocalPositionAndRotation(dashcamPosition, Quaternion.identity);
            _hood = NewCamera("Vista_Capo", transform, 78f, 0.1f);
            _hood.transform.SetLocalPositionAndRotation(hoodPosition, Quaternion.Euler(4f, 0f, 0f));

            // La externa no cuelga del vehículo: lo sigue con suavidad y no hereda sus cabeceos.
            _chase = NewCamera($"Vista_Externa_{name}", null, 62f, 0.15f);
            _smoothYaw = transform.eulerAngles.y;
            _distance = WantedDistance;
            PlaceChase(0f);
        }

        private void OnDestroy()
        {
            if (_chase != null) Destroy(_chase.gameObject);
        }

        private static CinemachineCamera NewCamera(string name, Transform parent, float fieldOfView, float nearClip)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var cam = go.AddComponent<CinemachineCamera>();
            var lens = cam.Lens;
            lens.FieldOfView = fieldOfView;
            lens.NearClipPlane = nearClip;
            lens.FarClipPlane = 300f;
            cam.Lens = lens;
            cam.Priority.Enabled = true;
            cam.Priority.Value = 0;
            return cam;
        }

        /// <summary>El mouse orbita la cámara externa (grados). Pasados unos segundos sin moverlo, vuelve sola a su lugar detrás del vehículo.</summary>
        public void Orbit(Vector2 degrees)
        {
            if (degrees.sqrMagnitude < 1e-6f) return; // un mouse quieto no cuenta: si no, la cámara nunca volvería sola
            _orbitYaw = Mathf.Repeat(_orbitYaw + degrees.x + 180f, 360f) - 180f;
            _orbitPitch = Mathf.Clamp(_orbitPitch + degrees.y, -10f, 55f);
            _lastOrbitTime = Time.unscaledTime;
        }

        private void LateUpdate() => PlaceChase(Time.deltaTime);

        private void PlaceChase(float deltaTime)
        {
            if (_chase == null) return;

            // Sigue la dirección del vehículo con suavidad, sin copiar sus cabeceos ni sus vuelcos.
            _smoothYaw = Mathf.LerpAngle(_smoothYaw, transform.eulerAngles.y, 1f - Mathf.Exp(-YawFollowSharpness * deltaTime));

            if (Time.unscaledTime - _lastOrbitTime > OrbitReturnDelay)
            {
                var back = 1f - Mathf.Exp(-OrbitReturnSharpness * deltaTime);
                _orbitYaw = Mathf.Lerp(_orbitYaw, 0f, back);
                _orbitPitch = Mathf.Lerp(_orbitPitch, 0f, back);
            }

            var pivot = transform.position + Vector3.up * lookHeight;
            var direction = Quaternion.Euler(ChasePitchDegrees + _orbitPitch, _smoothYaw + _orbitYaw, 0f) * Vector3.back;
            var wanted = WantedDistance;

            // Si hay una pared o el techo de un garaje en el medio, la cámara se acerca; al salir se aleja de a poco.
            var allowed = ClearDistance(pivot, direction, wanted);
            _distance = allowed < _distance ? allowed : Mathf.MoveTowards(_distance, allowed, DistanceRecoverPerSecond * deltaTime);

            var position = pivot + direction * _distance;
            _chase.transform.SetPositionAndRotation(position, Quaternion.LookRotation(pivot - position, Vector3.up));
        }

        private float ClearDistance(Vector3 pivot, Vector3 direction, float wanted)
        {
            var count = Physics.SphereCastNonAlloc(pivot, 0.25f, direction, Hits, wanted, ~0, QueryTriggerInteraction.Ignore);
            var best = wanted;
            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.collider.transform.IsChildOf(transform)) continue; // el propio vehículo no tapa
                if (hit.collider.GetComponentInParent<Codigo4.Player.PlayerController>() != null) continue; // ni el agente
                if (hit.distance > 0f && hit.distance < best) best = hit.distance;
            }
            return Mathf.Max(1.2f, best - 0.1f);
        }
    }
}
