using TMPro;
using UnityEngine;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Moniteur cardiaque « comme à l'hôpital » : tracé ECG vert, fréquence cardiaque (bpm), bip à chaque battement.
    /// Alarmes : TACHYCARDIE (rythme élevé), ARYTHMIE (fibrillation), ASYSTOLIE (arrêt : ligne plate + son continu).
    /// Suit le HeartBeat de la scène.
    /// </summary>
    public class HeartMonitor : MonoBehaviour
    {
        public HeartBeat beat;
        public EcgGraph graph;
        public TMP_Text bpmText;
        public TMP_Text alarmText;

        [Header("Tracé")]
        [Tooltip("Échantillons écrits par seconde (vitesse de défilement)")]
        public float samplesPerSecond = 80f;
        public Color normalColor = new Color(0.46f, 0.81f, 0.07f);   // #76CE12
        public Color alarmColor = new Color(1f, 0.15f, 0.2f);
        public float tachycardiaBpm = 130f;

        [Header("Son")]
        public AudioSource audioSource;
        [Range(0f, 1f)] public float beepVolume = 0.25f;
        [Range(0f, 1f), Tooltip("Son continu de l'arrêt cardiaque (volontairement doux)")]
        public float flatlineVolume = 0.1f;
        public float toneHz = 960f;

        AudioClip beep, tone;
        float sampleTimer, lastBeatTime = -10f, shownBpm, bpmRefresh;
        bool flatline;

        void Start()
        {
            if (beat == null) beat = FindFirstObjectByType<HeartBeat>();
            if (beat != null) beat.Beaten += OnBeat;
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
            beep = MakeTone("Bip", 0.09f, true);
            tone = MakeTone("Asystolie", 1f, false);
        }

        void OnDestroy()
        {
            if (beat != null) beat.Beaten -= OnBeat;
        }

        void OnBeat()
        {
            lastBeatTime = Time.time;
            if (beat != null && !beat.Fibrillating && audioSource) audioSource.PlayOneShot(beep, beepVolume);
        }

        void Update()
        {
            if (beat == null) return;

            // Tracé : on écrit des échantillons à vitesse constante
            sampleTimer += Time.deltaTime * samplesPerSecond;
            while (sampleTimer >= 1f)
            {
                sampleTimer -= 1f;
                if (graph) graph.Push(Sample());
            }

            // Fréquence affichée (rafraîchie 4 fois par seconde, comme un vrai moniteur)
            bpmRefresh -= Time.deltaTime;
            if (bpmRefresh <= 0f)
            {
                bpmRefresh = 0.25f;
                shownBpm = beat.Stopped ? 0f : beat.Fibrillating ? Random.Range(250f, 330f) : beat.CurrentBpm;
                if (bpmText) bpmText.text = Mathf.RoundToInt(shownBpm).ToString();
            }

            string alarm = beat.Stopped ? "ASYSTOLIE" : beat.Fibrillating ? "ARYTHMIE" : shownBpm >= tachycardiaBpm ? "TACHYCARDIE" : "";
            bool alarmOn = alarm.Length > 0;
            bool blink = Mathf.Repeat(Time.time, 0.8f) < 0.5f;
            var c = alarmOn ? alarmColor : normalColor;
            if (graph) graph.color = beat.Stopped ? alarmColor : normalColor;
            if (bpmText) bpmText.color = c;
            if (alarmText)
            {
                alarmText.text = alarm;
                alarmText.color = new Color(alarmColor.r, alarmColor.g, alarmColor.b, blink ? 1f : 0.25f);
            }

            // Arrêt : son continu (ligne plate)
            if (beat.Stopped && !flatline && audioSource)
            {
                flatline = true;
                audioSource.clip = tone;
                audioSource.loop = true;
                audioSource.volume = flatlineVolume;
                audioSource.Play();
            }
        }

        /// <summary>Forme d'un battement sur l'ECG : onde P, complexe QRS, onde T.</summary>
        float Sample()
        {
            float noise = Random.Range(-0.015f, 0.015f);
            if (beat.Stopped) return noise;
            if (beat.Fibrillating)
                return 0.35f * Mathf.Sin(Time.time * 31f) * Mathf.Sin(Time.time * 7.3f) + Random.Range(-0.12f, 0.12f);
            float t = Time.time - lastBeatTime;
            float interval = 60f / Mathf.Max(40f, beat.CurrentBpm);
            float k = Mathf.Clamp(interval / 0.85f, 0.45f, 1f); // ondes plus serrées quand le cœur s'emballe
            return noise
                 + 0.12f * G(t, 0.02f * k, 0.025f)    // P
                 - 0.12f * G(t, 0.085f * k, 0.008f)   // Q
                 + 1.00f * G(t, 0.1f * k, 0.011f)     // R
                 - 0.28f * G(t, 0.118f * k, 0.01f)    // S
                 + 0.25f * G(t, 0.3f * k, 0.045f);    // T
        }

        static float G(float t, float c, float w) { float x = (t - c) / w; return Mathf.Exp(-x * x); }

        AudioClip MakeTone(string name, float seconds, bool fade)
        {
            int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            // Durée entière de périodes pour que la boucle soit sans clic
            if (!fade) n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Round(seconds * toneHz) * rate / toneHz));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float env = fade ? Mathf.Min(1f, Mathf.Min(i, n - i) / (rate * 0.008f)) : 1f;
                data[i] = 0.5f * env * Mathf.Sin(2f * Mathf.PI * toneHz * i / rate);
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
