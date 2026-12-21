using System.Collections.Generic;
using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Vehicles
{
    /// <summary>
    /// Lo que se ve y se oye de un vehículo: balizas rojas y azules que se alternan, sirena, bocina y zumbido de motor.
    /// Los sonidos se calculan en código (<see cref="VehicleSynth"/>): no hay archivos de audio ni licencias. Sirena y balizas
    /// son independientes, como piden los controles (L balizas, K sirena, H bocina).
    /// </summary>
    public sealed class VehicleEffects : MonoBehaviour
    {
        private const float FlashesPerSecond = 3f;

        private static readonly Dictionary<VehicleSoundKind, AudioClip> Clips = new();

        [SerializeField] private Renderer[] redLights = System.Array.Empty<Renderer>();
        [SerializeField] private Renderer[] blueLights = System.Array.Empty<Renderer>();
        [SerializeField] private Material lightOff;
        [SerializeField] private Material redOn;
        [SerializeField] private Material blueOn;
        [SerializeField] private Light[] headlights = System.Array.Empty<Light>();

        private AudioSource _engine, _siren, _horn;
        private bool _redPhase;

        public bool LightbarOn { get; private set; }
        public bool SirenOn { get; private set; }
        public bool HornOn { get; private set; }

        /// <summary>Alguna de las luces de las balizas está encendida ahora (para pruebas y para mirar el parpadeo).</summary>
        public bool AnyBeaconLit { get; private set; }

        /// <summary>Los faros delanteros están encendidos (se encienden con el motor).</summary>
        public bool HeadlightsOn { get; private set; }

        public bool EngineAudioPlaying => _engine != null && _engine.isPlaying;
        public bool SirenAudioPlaying => _siren != null && _siren.isPlaying;
        public bool HornAudioPlaying => _horn != null && _horn.isPlaying;
        public float EnginePitch => _engine != null ? _engine.pitch : 0f;

        private void Awake()
        {
            _engine = NewSource("Motor", VehicleSoundKind.Engine, 0.5f);
            _siren = NewSource("Sirena", VehicleSoundKind.Siren, 1f);
            _horn = NewSource("Bocina", VehicleSoundKind.Horn, 0.9f);
            foreach (var light in headlights)
                if (light != null) light.enabled = false;
            ApplyLights();
        }

        private AudioSource NewSource(string name, VehicleSoundKind kind, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = ClipFor(kind);
            source.loop = true;
            source.playOnAwake = false;
            source.volume = volume;
            source.spatialBlend = 0.7f;
            source.minDistance = 4f;
            source.maxDistance = 70f;
            return source;
        }

        public static AudioClip ClipFor(VehicleSoundKind kind)
        {
            if (Clips.TryGetValue(kind, out var existing) && existing != null) return existing;
            var samples = VehicleSynth.Samples(kind);
            var clip = AudioClip.Create($"Vehiculo_{kind}", samples.Length, 1, VehicleSynth.SampleRate, false);
            clip.SetData(samples, 0);
            Clips[kind] = clip;
            return clip;
        }

        public void SetLightbar(bool on)
        {
            LightbarOn = on;
            if (!on) ApplyLights();
        }

        public void SetSiren(bool on)
        {
            SirenOn = on;
            Loop(_siren, on);
        }

        public void SetHorn(bool on)
        {
            HornOn = on;
            Loop(_horn, on);
        }

        /// <summary>El motor suena mientras está encendido; el tono sube con la velocidad.</summary>
        public void SetEngine(bool on, float speedKmh)
        {
            SetHeadlights(on);
            if (_engine == null) return;
            _engine.pitch = 0.8f + Mathf.Clamp(speedKmh, 0f, 160f) / 160f * 1.4f;
            Loop(_engine, on);
        }

        private void SetHeadlights(bool on)
        {
            if (HeadlightsOn == on) return;
            HeadlightsOn = on;
            foreach (var light in headlights)
                if (light != null) light.enabled = on;
        }

        private static void Loop(AudioSource source, bool on)
        {
            if (source == null) return;
            if (on && !source.isPlaying) source.Play();
            else if (!on && source.isPlaying) source.Stop();
        }

        private void Update()
        {
            if (!LightbarOn) return;
            var red = Mathf.FloorToInt(Time.time * FlashesPerSecond * 2f) % 2 == 0;
            if (red == _redPhase && AnyBeaconLit) return;
            _redPhase = red;
            ApplyLights();
        }

        private void ApplyLights()
        {
            AnyBeaconLit = LightbarOn;
            SetAll(redLights, LightbarOn && _redPhase ? redOn : lightOff);
            SetAll(blueLights, LightbarOn && !_redPhase ? blueOn : lightOff);
        }

        private static void SetAll(Renderer[] renderers, Material material)
        {
            if (material == null) return;
            foreach (var renderer in renderers)
                if (renderer != null) renderer.sharedMaterial = material;
        }

        /// <summary>El material actual de la primera luz roja (para saber si está encendida).</summary>
        public Material RedLightMaterial => redLights.Length > 0 && redLights[0] != null ? redLights[0].sharedMaterial : null;

        public Material BlueLightMaterial => blueLights.Length > 0 && blueLights[0] != null ? blueLights[0].sharedMaterial : null;
        public Material RedOnMaterial => redOn;
        public Material BlueOnMaterial => blueOn;
    }
}
