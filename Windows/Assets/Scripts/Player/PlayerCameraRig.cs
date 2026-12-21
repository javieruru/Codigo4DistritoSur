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
    /// ni toca el movimiento. Hoy existen primera y tercera persona a pie; bodycam, dashcam y vehículo vienen después.
    /// </summary>
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        private const int LivePriority = 20;
        private const int IdlePriority = 0;

        [SerializeField] private CinemachineCamera firstPersonCamera;
        [SerializeField] private CinemachineCamera thirdPersonCamera;
        [Tooltip("Mallas del personaje: se ocultan (solo proyectan sombra) en primera persona.")]
        [SerializeField] private Renderer[] bodyRenderers = Array.Empty<Renderer>();

        private ViewState _state;
        private CinemachineThirdPersonFollow _thirdPerson;

        public ViewContext Context { get; set; } = ViewContext.OnFoot;

        /// <summary>La bodycam todavía no existe como objeto del juego: nunca se la lleva puesta.</summary>
        public bool BodycamWorn { get; set; }

        public CameraView CurrentView { get; private set; } = CameraView.FirstPerson;

        public event Action<CameraView> ViewChanged;

        public CinemachineCamera FirstPersonCamera => firstPersonCamera;
        public CinemachineCamera ThirdPersonCamera => thirdPersonCamera;

        private void Awake()
        {
            _thirdPerson = thirdPersonCamera != null ? thirdPersonCamera.GetComponent<CinemachineThirdPersonFollow>() : null;
        }

        private void Start()
        {
            var settings = LocalSettingsStore.Current;
            _state = settings.ToViewState();
            ApplyThirdPersonDistance(settings.thirdPersonDistance);
            Show(Resolve(_state.Current(Context, BodycamWorn)));
        }

        /// <summary>Tecla V: pasa a la siguiente vista disponible y recuerda la elección.</summary>
        public CameraView ToggleView()
        {
            _state ??= LocalSettingsStore.Current.ToViewState();
            var next = Resolve(_state.Next(Context, BodycamWorn));
            Show(next);

            var settings = LocalSettingsStore.Current;
            settings.StoreViewState(_state);
            LocalSettingsStore.SaveCurrent();
            return next;
        }

        public void ApplyThirdPersonDistance(float distance)
        {
            if (_thirdPerson != null) _thirdPerson.CameraDistance = Mathf.Clamp(distance, LocalSettings.MinThirdPersonDistance, LocalSettings.MaxThirdPersonDistance);
        }

        /// <summary>Vistas que todavía no tienen cámara propia caen en la primera persona.</summary>
        private static CameraView Resolve(CameraView view) =>
            view == CameraView.ThirdPerson ? CameraView.ThirdPerson : CameraView.FirstPerson;

        private void Show(CameraView view)
        {
            CurrentView = view;
            Prioritize(firstPersonCamera, view == CameraView.FirstPerson);
            Prioritize(thirdPersonCamera, view == CameraView.ThirdPerson);

            var shadowMode = view == CameraView.FirstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            foreach (var body in bodyRenderers)
                if (body != null) body.shadowCastingMode = shadowMode;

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
