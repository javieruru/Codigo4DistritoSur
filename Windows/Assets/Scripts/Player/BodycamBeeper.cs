using System.Collections.Generic;
using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Player
{
    /// <summary>
    /// Pitidos de la bodycam. El sonido se calcula en código (<see cref="BeepSynth"/>): no usa archivos de audio ni micrófono.
    /// Va en una fuente 2D porque la cámara está en el pecho del propio jugador.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class BodycamBeeper : MonoBehaviour
    {
        private static readonly Dictionary<BeepKind, AudioClip> Clips = new();

        private AudioSource _source;

        public int PlayedCount { get; private set; }
        public BeepKind? LastKind { get; private set; }

        /// <summary>Si la fuente de audio está sonando ahora mismo (depende de que la máquina tenga salida de audio).</summary>
        public bool IsPlaying => _source != null && _source.isPlaying;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.loop = false;
        }

        public void Play(BeepKind kind)
        {
            PlayedCount++;
            LastKind = kind;
            _source.PlayOneShot(ClipFor(kind), 1f);
        }

        public static AudioClip ClipFor(BeepKind kind)
        {
            if (Clips.TryGetValue(kind, out var existing) && existing != null) return existing;

            var samples = BeepSynth.Samples(kind);
            var clip = AudioClip.Create($"Pitido_{kind}", samples.Length, 1, BeepSynth.DefaultSampleRate, false);
            clip.SetData(samples, 0);
            Clips[kind] = clip;
            return clip;
        }
    }
}
