using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace BrainVR
{
    /// <summary>Tous les effets sonores du Cerveau VR. Le nom = le nom du fichier dans Resources/Sons (variantes : Nom_1, Nom_2…).</summary>
    public enum BrainSfx
    {
        UiClick, PanelGrab, PanelRelease, WristOpen, WristClose, TextPanel,
        Consume, MoleculeLaunch, MoleculeBind, Flood,
        Alert, AlertStrong,
        NeuronFire, SignalCut, Wave, Heartbeat,
        OrbSpawn, OrbGrab, OrbToNeuron, NeuronToOrb, ConnectionGrow, ConnectionDone,
        HallucinationAppear, HallucinationVanish,
        FadeDip, Darkness, Reset,
        AmbientDrone
    }

    [Serializable]
    public class BrainSound
    {
        [HideInInspector] public string name;
        public BrainSfx id;
        [Tooltip("Laisser vide = son par défaut (Assets/Brain/Resources/Sons)")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.7f;
        [Tooltip("Hauteur aléatoire (min-max)")]
        public Vector2 pitch = new Vector2(0.95f, 1.05f);
        [Tooltip("Temps minimum entre deux lectures (s), évite la cacophonie")]
        public float minInterval = 0.05f;
        [Tooltip("Son placé dans l'espace (3D) quand une position est donnée")]
        public bool spatial = true;
        [NonSerialized] public float last = -100f;
        [NonSerialized] public AudioClip[] defaults;
    }

    /// <summary>
    /// Gestionnaire central des sons : se crée tout seul dans les scènes du cerveau,
    /// joue les effets (2D ou 3D) avec un pool de sources, une ambiance en boucle qui suit la dose,
    /// et ajoute un son de clic à tous les boutons de la scène.
    /// </summary>
    public class BrainAudio : MonoBehaviour
    {
        public static BrainAudio Instance { get; private set; }

        [Header("Général")]
        [Range(0f, 1f)] public float masterVolume = 1f;
        public bool mute;
        [Tooltip("Ajoute le son « UiClick » à tous les boutons de la scène")]
        public bool clickOnAllButtons = true;
        public int poolSize = 24;

        [Header("Son 3D")]
        public float minDistance = 1.5f;
        public float maxDistance = 30f;

        [Header("Ambiance (suit la dose et la perturbation)")]
        [Range(0f, 1f)] public float ambientVolumeCalm = 0.35f;
        [Range(0f, 1f)] public float ambientVolumeMax = 0.6f;
        [Tooltip("Hauteur de l'ambiance à la perturbation max (1 = inchangée)")]
        public float ambientPitchMax = 0.88f;
        [Tooltip("Filtre passe-bas de l'ambiance : au calme → perturbation max (Hz)")]
        public Vector2 ambientCutoff = new Vector2(900f, 5000f);

        [Header("Sons (laisser les clips vides = sons générés par défaut)")]
        public List<BrainSound> sounds = new List<BrainSound>();

        readonly Dictionary<BrainSfx, BrainSound> map = new Dictionary<BrainSfx, BrainSound>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        int next;
        AudioSource ambient;
        AudioLowPassFilter ambientFilter;
        float ambientFade = 0f, ambientFadeTarget = 1f, ambientFadeSpeed = 0.5f;
        CannabisState state;
        BrainEnvironment env;

        // ---------------------------------------------------------------------
        // Création automatique

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInScene();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => EnsureInScene();

        static void EnsureInScene()
        {
            if (Instance != null) return;
            var existing = FindFirstObjectByType<BrainAudio>();
            if (existing != null) return;
            if (FindFirstObjectByType<BrainEnvironment>() == null) return; // pas une scène du cerveau
            new GameObject("Sons (BrainAudio)").AddComponent<BrainAudio>();
        }

        // ---------------------------------------------------------------------
        // API

        /// <summary>Joue un son non spatialisé (dans la tête).</summary>
        public static void Play(BrainSfx id, float volumeMul = 1f)
        {
            if (Instance != null) Instance.PlayInternal(id, false, Vector3.zero, volumeMul);
        }

        /// <summary>Joue un son placé à une position du monde (3D).</summary>
        public static void PlayAt(BrainSfx id, Vector3 position, float volumeMul = 1f)
        {
            if (Instance != null) Instance.PlayInternal(id, true, position, volumeMul);
        }

        /// <summary>Joue un son qui survit au rechargement de la scène (ex. réinitialisation).</summary>
        public static void PlayPersistent(BrainSfx id)
        {
            if (Instance == null) return;
            var s = Instance.Get(id);
            var clip = Instance.PickClip(s);
            if (clip == null || Instance.mute) return;
            var go = new GameObject("Son persistant");
            DontDestroyOnLoad(go);
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.volume = s.volume * Instance.masterVolume;
            src.PlayOneShot(clip);
            Destroy(go, clip.length + 0.1f);
        }

        /// <summary>Fait monter / descendre l'ambiance (0 = silence, 1 = normal).</summary>
        public static void FadeAmbient(float target, float duration)
        {
            if (Instance == null) return;
            Instance.ambientFadeTarget = Mathf.Clamp01(target);
            Instance.ambientFadeSpeed = duration > 0.01f ? 1f / duration : 1000f;
        }

        // ---------------------------------------------------------------------

        void Reset() => EnsureSlots();
        void OnValidate() => EnsureSlots();

        void EnsureSlots()
        {
            foreach (BrainSfx id in Enum.GetValues(typeof(BrainSfx)))
            {
                if (sounds.Exists(s => s.id == id)) continue;
                sounds.Add(Defaults(id));
            }
            sounds.Sort((a, b) => a.id.CompareTo(b.id));
            foreach (var s in sounds) s.name = s.id.ToString();
        }

        /// <summary>Réglages de départ de chaque son.</summary>
        static BrainSound Defaults(BrainSfx id)
        {
            var s = new BrainSound { id = id };
            void Set(float vol, float pMin, float pMax, float interval, bool spatial)
            {
                s.volume = vol; s.pitch = new Vector2(pMin, pMax); s.minInterval = interval; s.spatial = spatial;
            }
            switch (id)
            {
                case BrainSfx.UiClick: Set(0.5f, 0.97f, 1.03f, 0.03f, true); break;
                case BrainSfx.PanelGrab: Set(0.45f, 0.95f, 1.05f, 0.05f, true); break;
                case BrainSfx.PanelRelease: Set(0.45f, 0.95f, 1.05f, 0.05f, true); break;
                case BrainSfx.WristOpen: Set(0.35f, 1f, 1f, 0.1f, true); break;
                case BrainSfx.WristClose: Set(0.3f, 1f, 1f, 0.1f, true); break;
                case BrainSfx.TextPanel: Set(0.25f, 0.98f, 1.02f, 0.3f, false); break;
                case BrainSfx.Consume: Set(0.8f, 0.95f, 1.05f, 0.2f, true); break;
                case BrainSfx.MoleculeLaunch: Set(0.35f, 0.85f, 1.2f, 0.12f, true); break;
                case BrainSfx.MoleculeBind: Set(0.5f, 0.85f, 1.15f, 0.08f, true); break;
                case BrainSfx.Flood: Set(0.8f, 1f, 1f, 1f, false); break;
                case BrainSfx.Alert: Set(0.3f, 1f, 1f, 0.3f, false); break;
                case BrainSfx.AlertStrong: Set(0.32f, 1f, 1f, 0.3f, false); break;
                case BrainSfx.NeuronFire: Set(0.12f, 0.8f, 1.4f, 0.09f, true); break;
                case BrainSfx.SignalCut: Set(0.15f, 0.8f, 1.3f, 0.15f, true); break;
                case BrainSfx.Wave: Set(0.4f, 0.95f, 1.05f, 1f, false); break;
                case BrainSfx.Heartbeat: Set(0.5f, 1f, 1f, 0.3f, false); break;
                case BrainSfx.OrbSpawn: Set(0.55f, 0.97f, 1.03f, 0.1f, true); break;
                case BrainSfx.OrbGrab: Set(0.45f, 0.95f, 1.08f, 0.1f, true); break;
                case BrainSfx.OrbToNeuron: Set(0.6f, 0.97f, 1.03f, 0.1f, true); break;
                case BrainSfx.NeuronToOrb: Set(0.55f, 0.95f, 1.05f, 0.1f, true); break;
                case BrainSfx.ConnectionGrow: Set(0.3f, 0.9f, 1.1f, 0.2f, true); break;
                case BrainSfx.ConnectionDone: Set(0.4f, 0.95f, 1.1f, 0.1f, true); break;
                case BrainSfx.HallucinationAppear: Set(0.5f, 0.9f, 1.1f, 0.5f, true); break;
                case BrainSfx.HallucinationVanish: Set(0.45f, 0.9f, 1.1f, 0.5f, true); break;
                case BrainSfx.FadeDip: Set(0.5f, 1f, 1f, 0.5f, false); break;
                case BrainSfx.Darkness: Set(0.8f, 1f, 1f, 1f, false); break;
                case BrainSfx.Reset: Set(0.6f, 1f, 1f, 0.5f, false); break;
                case BrainSfx.AmbientDrone: Set(1f, 1f, 1f, 0f, false); break;
            }
            return s;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            EnsureSlots();
            LoadDefaults();
            foreach (var s in sounds) map[s.id] = s;

            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject("Source " + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = minDistance;
                src.maxDistance = maxDistance;
                src.dopplerLevel = 0f;
                pool.Add(src);
            }

            var ambGo = new GameObject("Ambiance");
            ambGo.transform.SetParent(transform, false);
            ambient = ambGo.AddComponent<AudioSource>();
            ambient.playOnAwake = false;
            ambient.loop = true;
            ambient.spatialBlend = 0f;
            ambient.volume = 0f;
            ambient.priority = 0;
            ambientFilter = ambGo.AddComponent<AudioLowPassFilter>();
            ambientFilter.cutoffFrequency = ambientCutoff.x;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            state = CannabisState.Instance ?? FindFirstObjectByType<CannabisState>();
            env = FindFirstObjectByType<BrainEnvironment>();

            var amb = PickClip(Get(BrainSfx.AmbientDrone));
            if (amb != null)
            {
                ambient.clip = amb;
                ambient.Play();
            }
            // L'ambiance arrive avec l'ouverture au noir
            var fader = FindFirstObjectByType<ScreenFader>();
            FadeAmbient(1f, fader != null ? fader.startDelay + fader.fadeInDuration : 2f);

            if (clickOnAllButtons)
                foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var t = b.transform;
                    b.onClick.AddListener(() => PlayAt(BrainSfx.UiClick, t.position));
                }
        }

        void LoadDefaults()
        {
            var all = Resources.LoadAll<AudioClip>("Sons");
            foreach (var s in sounds)
            {
                string key = s.id.ToString();
                var list = new List<AudioClip>();
                foreach (var c in all)
                    if (c.name == key || c.name.StartsWith(key + "_")) list.Add(c);
                s.defaults = list.ToArray();
            }
        }

        BrainSound Get(BrainSfx id)
        {
            if (!map.TryGetValue(id, out var s))
            {
                s = Defaults(id);
                map[id] = s;
            }
            return s;
        }

        AudioClip PickClip(BrainSound s)
        {
            var arr = s.clips != null && s.clips.Length > 0 ? s.clips : s.defaults;
            if (arr == null || arr.Length == 0) return null;
            for (int tries = 0; tries < 4; tries++)
            {
                var c = arr[Random.Range(0, arr.Length)];
                if (c != null) return c;
            }
            return Array.Find(arr, c => c != null);
        }

        void PlayInternal(BrainSfx id, bool positioned, Vector3 pos, float volumeMul)
        {
            if (mute || masterVolume <= 0f || pool.Count == 0) return;
            var s = Get(id);
            float now = Time.unscaledTime;
            if (now - s.last < s.minInterval) return;
            var clip = PickClip(s);
            if (clip == null) return;
            s.last = now;

            // Source libre, sinon on réutilise la plus ancienne
            AudioSource src = null;
            for (int k = 0; k < pool.Count; k++)
            {
                var c = pool[(next + k) % pool.Count];
                if (!c.isPlaying) { src = c; next = (next + k + 1) % pool.Count; break; }
            }
            if (src == null) { src = pool[next]; next = (next + 1) % pool.Count; }

            bool spatial = positioned && s.spatial;
            src.transform.position = spatial ? pos : transform.position;
            src.spatialBlend = spatial ? 1f : 0f;
            src.clip = clip;
            src.volume = Mathf.Clamp01(s.volume * masterVolume * volumeMul);
            src.pitch = Random.Range(Mathf.Min(s.pitch.x, s.pitch.y), Mathf.Max(s.pitch.x, s.pitch.y));
            src.Play();
        }

        void Update()
        {
            if (ambient == null) return;
            ambientFade = Mathf.MoveTowards(ambientFade, ambientFadeTarget, Time.deltaTime * ambientFadeSpeed);
            float dose = state != null ? state.DoseRatio : 0f;
            float pert = env != null ? env.perturbation : 0f;
            var s = Get(BrainSfx.AmbientDrone);
            float vol = Mathf.Lerp(ambientVolumeCalm, ambientVolumeMax, dose) * s.volume * masterVolume * ambientFade;
            ambient.volume = mute ? 0f : vol;
            ambient.pitch = Mathf.Lerp(1f, ambientPitchMax, pert);
            if (ambientFilter) ambientFilter.cutoffFrequency = Mathf.Lerp(ambientCutoff.x, ambientCutoff.y, pert);
        }
    }
}
