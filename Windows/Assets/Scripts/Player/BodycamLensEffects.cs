using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Codigo4.Player
{
    /// <summary>
    /// Look de lente de la bodycam: viñeta y una leve distorsión de gran angular, con un volumen global de URP que solo pesa
    /// mientras se mira por la bodycam. Es opcional (Configuración). El post-proceso de la cámara solo se enciende mientras
    /// hace falta, para que las demás vistas se vean exactamente igual que antes.
    /// </summary>
    public sealed class BodycamLensEffects : MonoBehaviour
    {
        private const float FadePerSecond = 6f;

        private Volume _volume;
        private VolumeProfile _profile;
        private UniversalAdditionalCameraData _cameraData;
        private float _target;

        public float Weight => _volume != null ? _volume.weight : 0f;
        public float Target => _target;

        public static BodycamLensEffects Create(Transform parent)
        {
            var go = new GameObject("EfectoLenteBodycam");
            go.transform.SetParent(parent, false);
            return go.AddComponent<BodycamLensEffects>();
        }

        private void Awake()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "EfectoLenteBodycam";

            var vignette = _profile.Add<Vignette>(false);
            vignette.intensity.Override(0.38f);
            vignette.smoothness.Override(0.55f);

            var lens = _profile.Add<LensDistortion>(false);
            lens.intensity.Override(-0.30f);
            lens.scale.Override(1.08f); // un poco de zoom para que la distorsión no deje bordes vacíos

            // Que el post-proceso por defecto del proyecto no cambie los colores de esta vista.
            _profile.Add<Tonemapping>(false).mode.Override(TonemappingMode.None);
            _profile.Add<Bloom>(false).intensity.Override(0f);

            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 100f;
            _volume.sharedProfile = _profile;
            _volume.weight = 0f;
        }

        public void SetActive(bool on) => _target = on ? 1f : 0f;

        private void Update()
        {
            _volume.weight = Mathf.MoveTowards(_volume.weight, _target, FadePerSecond * Time.unscaledDeltaTime);

            if (_cameraData == null)
            {
                var brain = FindAnyObjectByType<CinemachineBrain>();
                if (brain != null) _cameraData = brain.GetComponent<Camera>().GetUniversalAdditionalCameraData();
            }
            if (_cameraData != null) _cameraData.renderPostProcessing = _target > 0f || _volume.weight > 0.001f;
        }

        private void OnDestroy()
        {
            if (_cameraData != null) _cameraData.renderPostProcessing = false;
            if (_profile != null) Destroy(_profile);
        }
    }
}
