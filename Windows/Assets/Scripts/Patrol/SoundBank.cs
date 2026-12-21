using System.Collections.Generic;
using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>Clips del caso (lluvia, golpes, disparos…) generados una sola vez a partir de <see cref="PatrolSynth"/>.</summary>
    public static class SoundBank
    {
        private static readonly Dictionary<PatrolSoundKind, AudioClip> Clips = new();

        public static AudioClip Clip(PatrolSoundKind kind)
        {
            if (Clips.TryGetValue(kind, out var existing) && existing != null) return existing;
            var samples = PatrolSynth.Samples(kind);
            var clip = AudioClip.Create($"Caso_{kind}", samples.Length, 1, PatrolSynth.SampleRate, false);
            clip.SetData(samples, 0);
            Clips[kind] = clip;
            return clip;
        }

        /// <summary>Suena una vez en un punto del mundo (3D). Devuelve la fuente por si hace falta leerla.</summary>
        public static AudioSource PlayAt(PatrolSoundKind kind, Vector3 position, float volume = 1f, float maxDistance = 60f)
        {
            var go = new GameObject($"Sonido_{kind}");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = Clip(kind);
            source.volume = volume;
            source.spatialBlend = 1f;
            source.minDistance = 3f;
            source.maxDistance = maxDistance;
            source.Play();
            Object.Destroy(go, source.clip.length + 0.25f);
            return source;
        }

        /// <summary>Suena una vez sin posición (lo que se oye en la cabeza, como la radio).</summary>
        public static AudioSource PlayFlat(PatrolSoundKind kind, float volume = 1f)
        {
            var go = new GameObject($"Sonido_{kind}");
            var source = go.AddComponent<AudioSource>();
            source.clip = Clip(kind);
            source.volume = volume;
            source.spatialBlend = 0f;
            source.Play();
            Object.Destroy(go, source.clip.length + 0.25f);
            return source;
        }
    }
}
