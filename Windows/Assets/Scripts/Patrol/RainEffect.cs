using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>
    /// La lluvia de la noche: una nube de gotas que sigue a la cámara y el ruido de lluvia. Adentro (la comisaría, el supermercado)
    /// deja de llover y el ruido se apaga. Las gotas no hacen falta para jugar: es ambiente.
    /// </summary>
    public sealed class RainEffect : MonoBehaviour
    {
        private const float DropsPerSecond = 1500f;

        [SerializeField] private ParticleSystem drops;
        [SerializeField] private Bounds indoor = new(new Vector3(165f, 2f, 33.75f), new Vector3(36f, 8f, 34f)); // el supermercado, con techo

        private AudioSource _sound;

        public bool Indoors { get; private set; }
        public bool Raining => !Indoors;
        public float SoundVolume => _sound != null ? _sound.volume : 0f;
        public ParticleSystem Drops => drops;

        private void Awake()
        {
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.clip = SoundBank.Clip(PatrolSoundKind.Rain);
            _sound.loop = true;
            _sound.spatialBlend = 0f;
            _sound.volume = 0.18f;
            _sound.Play();
        }

        /// <summary>Si no es null, la lluvia sigue a esta cámara en lugar de la principal (la revisión de grabaciones mira desde otro lugar).</summary>
        public static Transform ViewOverride { get; set; }

        private void LateUpdate()
        {
            var camera = Camera.main;
            if (ViewOverride == null && camera == null) return;
            var position = ViewOverride != null ? ViewOverride.position : camera.transform.position;
            transform.position = position + Vector3.up * 11f;

            Indoors = IsIndoors(position);
            if (drops != null)
            {
                var emission = drops.emission;
                emission.rateOverTime = Indoors ? 0f : DropsPerSecond;
            }
            if (_sound != null) _sound.volume = Mathf.MoveTowards(_sound.volume, Indoors ? 0.05f : 0.18f, Time.unscaledDeltaTime * 0.6f);
        }

        /// <summary>Adentro de la comisaría o del supermercado.</summary>
        public bool IsIndoors(Vector3 position) => (Places.Name(position) != Places.Street && Places.Name(position) != Places.Store) || indoor.Contains(position);
    }
}
