using System;
using Codigo4.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace Codigo4.Player
{
    /// <summary>
    /// Vistas del jugador local con Cinemachine: una cámara virtual por vista y una sola cámara real
    /// (la del Brain). Cambiar de vista solo cambia cuál cámara virtual tiene prioridad: no pausa el juego
    /// ni toca el movimiento ni la grabación. A pie existen primera persona, tercera persona y bodycam (solo si se la lleva
    /// puesta); dashcam y vistas del vehículo vienen con el patrullero.
    /// </summary>
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        private const int LivePriority = 20;
        private const int IdlePriority = 0;

        /// <summary>La bodycam está en el pecho y no mira donde mira la cabeza: sigue solo una parte del cabeceo, suavizado.</summary>
        public const float ChestPitchFollow = 0.3f;
        private const float ChestPitchSharpness = 6f;

        [SerializeField] private CinemachineCamera firstPersonCamera;
        [SerializeField] private CinemachineCamera thirdPersonCamera;
        [SerializeField] private CinemachineCamera bodycamCamera;
        [Tooltip("Pivote del pecho: de él cuelga la bodycam. Gira con el cuerpo y cabecea poco y suave (imagen estabilizada).")]
        [SerializeField] private Transform chest;
        [Tooltip("Mallas del personaje: se ocultan (solo proyectan sombra) en primera persona y en la bodycam.")]
        [SerializeField] private Renderer[] bodyRenderers = Array.Empty<Renderer>();

        private ViewState _state;
        private CinemachineThirdPersonFollow _thirdPerson;
        private PlayerController _controller;
        private AgentGear _gear;
        private BodycamLensEffects _lens;
        private float _chestPitch;

        public ViewContext Context { get; set; } = ViewContext.OnFoot;

        /// <summary>El agente lleva la bodycam enganchada: habilita la vista de bodycam.</summary>
        public bool BodycamWorn { get; private set; }

        public CameraView CurrentView { get; private set; } = CameraView.FirstPerson;

        public event Action<CameraView> ViewChanged;

        public CinemachineCamera FirstPersonCamera => firstPersonCamera;
        public CinemachineCamera ThirdPersonCamera => thirdPersonCamera;
        public CinemachineCamera BodycamCamera => bodycamCamera;
        public Transform Chest => chest;
        public float ChestPitch => _chestPitch;
        public BodycamLensEffects LensEffects => _lens;

        private void Awake()
        {
            _thirdPerson = thirdPersonCamera != null ? thirdPersonCamera.GetComponent<CinemachineThirdPersonFollow>() : null;
            _controller = GetComponent<PlayerController>();
            _gear = GetComponent<AgentGear>();
        }

        private void Start()
        {
            var settings = LocalSettingsStore.Current;
            _state = settings.ToViewState();
            ApplyThirdPersonDistance(settings.thirdPersonDistance);
            _lens = BodycamLensEffects.Create(transform);

            if (_gear != null)
            {
                BodycamWorn = _gear.Equipment.BodycamWorn;
                _gear.Changed += OnGearChanged;
            }

            Show(Resolve(_state.Current(Context, BodycamWorn)));
            SyncState();
        }

        private void OnDestroy()
        {
            if (_gear != null) _gear.Changed -= OnGearChanged;
        }

        private void LateUpdate()
        {
            if (chest == null || _controller == null) return;
            var target = _controller.Pitch * ChestPitchFollow;
            _chestPitch = Mathf.Lerp(_chestPitch, target, 1f - Mathf.Exp(-ChestPitchSharpness * Time.deltaTime));
            chest.localRotation = Quaternion.Euler(_chestPitch, 0f, 0f);
        }

        /// <summary>Tecla V: pasa a la siguiente vista disponible y recuerda la elección.</summary>
        public CameraView ToggleView()
        {
            _state ??= LocalSettingsStore.Current.ToViewState();
            var next = Resolve(_state.Next(Context, BodycamWorn));
            Show(next);
            SyncState();
            Persist();
            return next;
        }

        public void ApplyThirdPersonDistance(float distance)
        {
            if (_thirdPerson != null) _thirdPerson.CameraDistance = Mathf.Clamp(distance, LocalSettings.MinThirdPersonDistance, LocalSettings.MaxThirdPersonDistance);
        }

        private void OnGearChanged() => SetBodycamWorn(_gear.Equipment.BodycamWorn);

        private void SetBodycamWorn(bool worn)
        {
            if (BodycamWorn == worn) return;
            BodycamWorn = worn;
            if (_state == null) return;

            // Sin bodycam puesta no hay vista de bodycam: se vuelve a primera persona. Al ponérsela, la vista no cambia sola.
            var leavingBodycam = !worn && CurrentView == CameraView.Bodycam;
            if (leavingBodycam) Show(CameraView.FirstPerson);
            SyncState();
            if (leavingBodycam) Persist();
        }

        /// <summary>Vistas que todavía no tienen cámara propia (o no están disponibles) caen en la primera persona.</summary>
        private CameraView Resolve(CameraView view) => view switch
        {
            CameraView.ThirdPerson => CameraView.ThirdPerson,
            CameraView.Bodycam when BodycamWorn && bodycamCamera != null => CameraView.Bodycam,
            _ => CameraView.FirstPerson,
        };

        /// <summary>Que el estado recordado coincida con lo que realmente se está mostrando.</summary>
        private void SyncState()
        {
            if (_state == null) return;
            if (Context == ViewContext.OnFoot) _state.LastOnFoot = CurrentView;
            else _state.LastVehicle = CurrentView;
        }

        private void Persist()
        {
            LocalSettingsStore.Current.StoreViewState(_state);
            LocalSettingsStore.SaveCurrent();
        }

        private void Show(CameraView view)
        {
            CurrentView = view;
            Prioritize(firstPersonCamera, view == CameraView.FirstPerson);
            Prioritize(thirdPersonCamera, view == CameraView.ThirdPerson);
            Prioritize(bodycamCamera, view == CameraView.Bodycam);

            var shadowMode = view == CameraView.ThirdPerson ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            foreach (var body in bodyRenderers)
                if (body != null) body.shadowCastingMode = shadowMode;

            if (_lens != null) _lens.SetActive(view == CameraView.Bodycam && LocalSettingsStore.Current.bodycamLensEffects);

            ViewChanged?.Invoke(view);
        }

        private static void Prioritize(CinemachineCamera camera, bool live)
        {
            if (camera == null) return;
            camera.Priority.Enabled = true;
            camera.Priority.Value = live ? LivePriority : IdlePriority;
        }
    }
}
