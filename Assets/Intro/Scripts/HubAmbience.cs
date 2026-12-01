using System.Collections;
using UnityEngine;

namespace BrainVR.Intro
{
    /// <summary>
    /// Musique d'ambiance calme du monde blanc : démarre en douceur, tourne en boucle,
    /// et s'éteint en fondu quand le joueur choisit un organe (appelé par HubSelector).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class HubAmbience : MonoBehaviour
    {
        [Range(0f, 1f)] public float volume = 0.1f;
        [Tooltip("Montée du son à l'arrivée dans le monde blanc (s)")]
        public float fadeInDuration = 4f;

        AudioSource source;
        Coroutine fade;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D : la musique est partout, pas dans un point de l'espace
            source.volume = 0f;
        }

        void Start()
        {
            if (source.clip == null) return;
            source.Play();
            FadeTo(volume, fadeInDuration);
        }

        /// <summary>Baisse la musique jusqu'au silence (fondu au noir avant de changer de scène).</summary>
        public void FadeOut(float duration) => FadeTo(0f, duration);

        void FadeTo(float target, float duration)
        {
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(FadeRoutine(target, duration));
        }

        IEnumerator FadeRoutine(float target, float duration)
        {
            float start = source.volume, t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            source.volume = target;
            fade = null;
        }
    }
}
