using System.Collections.Generic;
using Codigo4.Core;
using Codigo4.Player;
using Codigo4.Vehicles;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Codigo4.Patrol
{
    /// <summary>
    /// El «escenario» de la repetición: una cámara temporal que dibuja en una textura (la pantalla de revisión la muestra) y que se coloca donde
    /// estaba la bodycam o la dashcam en el instante revisado, con las personas y los vehículos puestos como estaban en ese momento.
    /// Mueve los objetos reales de la escena mientras dura la revisión y, al terminar, los deja exactamente como estaban.
    /// No usa la cámara ni el micrófono de la computadora y no agrega ningún AudioListener.
    /// </summary>
    public sealed class ReplayStage : MonoBehaviour
    {
        public const int Width = 1280;
        public const int Height = 720;

        private struct VehiclePuppet
        {
            public string Track;
            public VehicleController Vehicle;
            public Rigidbody Body;
            public Vector3 Position;
            public Quaternion Rotation;
            public bool Kinematic;
            public RigidbodyInterpolation Interpolation;
        }

        private readonly List<(Person person, Person.ReplaySnapshot snapshot)> _people = new();
        private readonly List<VehiclePuppet> _vehicles = new();
        private readonly List<(EvidenceItem item, bool active)> _evidence = new();
        private ShiftDirector _shift;
        private Camera _camera;        private UniversalAdditionalCameraData _cameraData;
        private RenderTexture _target;
        private GameObject _ghost;
        private BodycamLensEffects _lens;
        private float _lensTargetBefore;
        private bool _lensWanted;
        private bool _ended;

        public Camera ViewCamera => _camera;
        public RenderTexture Target => _target;

        /// <summary>Hay imagen en ese instante: la cámara que se mira estaba grabando y la repetición tiene su pose.</summary>
        public bool Rendering { get; private set; }

        /// <summary>La cámara de la repetición está dibujando en la textura. Sin placa de video (las pruebas en consola, sin gráficos) no se dibuja.</summary>
        public bool CameraDrawing => _camera != null && _camera.enabled;

        private static bool CanDraw => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public bool GhostVisible => _ghost != null && _ghost.activeSelf;
        public int PeopleShown { get; private set; }

        public static ReplayStage Begin(ShiftDirector shift)
        {
            var go = new GameObject("Escenario_Repeticion");
            var stage = go.AddComponent<ReplayStage>();
            stage.Setup(shift);
            return stage;
        }

        private void Setup(ShiftDirector shift)
        {
            _shift = shift;

            _target = new RenderTexture(Width, Height, 24) { name = "Repeticion", antiAliasing = 1 };
            _target.Create();

            var cameraObject = new GameObject("Camara_Repeticion");
            cameraObject.transform.SetParent(transform, false);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.07f, 0.09f, 0.14f);
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 300f;
            _camera.targetTexture = _target;
            _camera.enabled = false;
            _cameraData = _camera.GetUniversalAdditionalCameraData();
            _cameraData.renderPostProcessing = false;

            var director = shift.Director;
            if (director != null && director.CaseLive)
            {
                foreach (var person in director.People)
                    if (person != null) _people.Add((person, person.CaptureForReplay()));
                foreach (var item in director.Evidence)
                {
                    if (item == null) continue;
                    _evidence.Add((item, item.gameObject.activeSelf));
                    item.gameObject.SetActive(false); // las armas caídas aparecen cuando las sueltan, no antes
                }
            }

            foreach (var info in shift.Vehicles)
            {
                var vehicle = info.Vehicle;
                var body = vehicle.Body;
                _vehicles.Add(new VehiclePuppet
                {
                    Track = info.TrackName,
                    Vehicle = vehicle,
                    Body = body,
                    Position = vehicle.transform.position,
                    Rotation = vehicle.transform.rotation,
                    Kinematic = body != null && body.isKinematic,
                    Interpolation = body != null ? body.interpolation : RigidbodyInterpolation.None,
                });
                if (body != null)
                {
                    body.isKinematic = true;
                    body.interpolation = RigidbodyInterpolation.None;
                }
            }

            _ghost = BuildGhost(shift.Player != null ? shift.Player.transform : null);
            _ghost.SetActive(false);

            var rig = shift.Player != null ? shift.Player.CameraRig : null;
            _lens = rig != null ? rig.LensEffects : null;
            _lensTargetBefore = _lens != null ? _lens.Target : 0f;
            RainEffect.ViewOverride = _camera.transform;
        }

        private static GameObject BuildGhost(Transform player)
        {
            var root = new GameObject("Agente_Repeticion");
            if (player == null) return root;
            foreach (var part in new[] { "Cuerpo", "Visor" })
            {
                var source = player.Find(part);
                if (source == null) continue;
                var copy = Instantiate(source.gameObject, root.transform);
                copy.name = part;
                copy.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
                copy.transform.localScale = source.localScale;
                copy.SetActive(true);
                foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.shadowCastingMode = ShadowCastingMode.On;
                foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            }
            return root;
        }

        /// <summary>Coloca todo como estaba en el instante de la sesión y la cámara donde estaba la cámara elegida. Sin imagen, apaga el dibujo.</summary>
        public void Show(ReviewSession session)
        {
            if (_ended) return;
            var clock = session.Clock;
            var wantsBodycam = session.Camera == ReviewCamera.Bodycam;
            var track = _shift.Log.Track(wantsBodycam ? ShiftDirector.BodycamTrack : ShiftDirector.DashcamTrack);

            ReplayPose cameraPose = default;
            var image = session.ShowsImage && track != null && track.TrySample(clock, out cameraPose);
            Rendering = image;
            _camera.enabled = image && CanDraw;

            var lensOn = image && LocalSettingsStore.Current.bodycamLensEffects;
            if (lensOn != _lensWanted)
            {
                _lensWanted = lensOn;
                if (_lens != null) _lens.SetActive(lensOn);
                _cameraData.renderPostProcessing = lensOn;
            }

            if (!image)
            {
                if (_ghost != null) _ghost.SetActive(false);
                return;
            }

            _camera.fieldOfView = FieldOfViewOf(wantsBodycam);
            _camera.transform.SetPositionAndRotation(cameraPose.Position, cameraPose.Rotation);

            PeopleShown = 0;
            foreach (var (person, _) in _people)
            {
                var personTrack = _shift.Log.Track(ShiftDirector.PersonPrefix + person.Id);
                if (personTrack != null && personTrack.TrySample(clock, out var pose))
                {
                    person.ShowReplay(pose.Position, pose.Rotation, ShiftDirector.DecodeState(pose.Code), ShiftDirector.DecodeWeapon(pose.Code));
                    PeopleShown++;
                }
                else
                {
                    person.HideForReplay();
                }
            }

            foreach (var puppet in _vehicles)
            {
                var vehicleTrack = _shift.Log.Track(puppet.Track);
                if (vehicleTrack != null && vehicleTrack.TrySample(clock, out var pose))
                    puppet.Vehicle.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            }

            // El agente se ve (de afuera) solo en la dashcam y solo si no va sentado: la bodycam es él mismo.
            var agentTrack = _shift.Log.Track(ShiftDirector.AgentTrack);
            var showGhost = !wantsBodycam && agentTrack != null && agentTrack.TrySample(clock, out var agentPose) && agentPose.Code != ShiftDirector.SeatedCode;
            if (_ghost != null)
            {
                _ghost.SetActive(showGhost);
                if (showGhost)
                {
                    agentTrack.TrySample(clock, out var agent);
                    _ghost.transform.SetPositionAndRotation(agent.Position, agent.Rotation);
                }
            }

            Physics.SyncTransforms();
        }

        private float FieldOfViewOf(bool bodycam)
        {
            CinemachineCamera source = null;
            if (bodycam)
            {
                var rig = _shift.Player != null ? _shift.Player.CameraRig : null;
                source = rig != null ? rig.BodycamCamera : null;
            }
            else
            {
                var seat = _shift.PatrolSeat;
                source = seat != null && seat.Cameras != null ? seat.Cameras.Dashcam : null;
            }
            return source != null ? source.Lens.FieldOfView : (bodycam ? 88f : 72f);
        }

        /// <summary>Deja todo como estaba. Se puede llamar más de una vez.</summary>
        public void End()
        {
            if (_ended) return;
            _ended = true;

            foreach (var (person, snapshot) in _people)
                if (person != null) person.RestoreAfterReplay(snapshot);
            foreach (var (item, active) in _evidence)
                if (item != null) item.gameObject.SetActive(active);

            foreach (var puppet in _vehicles)
            {
                if (puppet.Vehicle == null) continue;
                puppet.Vehicle.transform.SetPositionAndRotation(puppet.Position, puppet.Rotation);
                if (puppet.Body == null) continue;
                puppet.Body.isKinematic = puppet.Kinematic;
                puppet.Body.interpolation = puppet.Interpolation;
                if (!puppet.Kinematic)
                {
                    puppet.Body.linearVelocity = Vector3.zero;
                    puppet.Body.angularVelocity = Vector3.zero;
                }
            }
            Physics.SyncTransforms();

            if (_lens != null) _lens.SetActive(_lensTargetBefore > 0f);
            if (RainEffect.ViewOverride == (_camera != null ? _camera.transform : null)) RainEffect.ViewOverride = null;

            if (_camera != null) _camera.targetTexture = null;
            if (_target != null)
            {
                _target.Release();
                Destroy(_target);
                _target = null;
            }
            if (_ghost != null) Destroy(_ghost);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (!_ended) End();
        }
    }
}
