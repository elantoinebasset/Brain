using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace BrainVR
{
    [Serializable]
    public class TextGroup
    {
        public string title;
        [TextArea(4, 15)]
        public string text;
        [Min(0.01f)]
        public float wordInterval = 0.12f;
        [Min(0f)]
        public float delayAfter = 4f;
        [Tooltip("Moment (s) où la voix off commence ce texte. -1 = pas de voix : le texte suit wordInterval / delayAfter")]
        public float voiceStart = -1f;
        [Tooltip("Moment (s) où la voix off finit ce texte : les mots apparaissent au rythme de la voix entre début et fin")]
        public float voiceEnd = -1f;
    }


    public class TextSequence : MonoBehaviour
    {
        [Header("Références")]
        public GameObject panel;
        public TMP_Text textField;

        [Header("Déroulement")]
        [Min(0f)] public float startDelay = 2f;
        public bool autoAdvance = true;
        public bool hideWhenFinished = true;

        [Header("Groupes de texte")]
        public List<TextGroup> groups = new List<TextGroup>();

        [Header("Voix off")]
        [Tooltip("Voix lue avec les groupes ci-dessus (vide = pas de voix)")]
        public AudioClip voice;
        public AudioSource voiceSource;
        [Range(0f, 1f)] public float voiceVolume = 1f;

        [Header("Événements")]
        public UnityEvent<int> onGroupStarted = new UnityEvent<int>();
        public UnityEvent onSequenceFinished = new UnityEvent();

        enum State { Waiting, Typing, Holding, Finished }
        State state;
        float timer;
        int groupIndex = -1;
        int visibleWords;
        int totalWords;
        readonly List<string> tokens = new List<string>();
        InputAction skipAction;
        InputAction toggleAction;
        bool panelHidden;
        AudioClip pendingVoice;
        bool voiceRunning;
        bool ownsVoice;   // voix lancée par Play() : coupée quand ses textes sont finis
        float voiceTime;
        readonly List<Vector2> voiceMutes = new List<Vector2>();   // passages de la voix rendus muets (x = début, y = fin, en s)
        const float MuteFade = 0.04f;

        public bool IsFinished => state == State.Finished;
        public int CurrentGroup => groupIndex;
        /// <summary>Position (s) dans la voix off en cours ; continue d'avancer après la fin du fichier.</summary>
        public float VoiceTime => voiceTime;

        void Awake()
        {
            skipAction = new InputAction("Passer le texte", InputActionType.Button);
            skipAction.AddBinding("<XRController>{RightHand}/primaryButton");
            skipAction.AddBinding("<Keyboard>/space");
            toggleAction = new InputAction("Cacher le panneau", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{RightHand}/secondaryButton");
            toggleAction.AddBinding("<Keyboard>/b");
        }

        void OnEnable() { skipAction?.Enable(); toggleAction?.Enable(); }
        void OnDisable() { skipAction?.Disable(); toggleAction?.Disable(); }
        void OnDestroy() { skipAction?.Dispose(); toggleAction?.Dispose(); }

        [ContextMenu("Cacher / afficher (bouton B)")]
        public void TogglePanel() => panelHidden = !panelHidden;

        void Start()
        {
            Restart();
        }

        [ContextMenu("Relancer la séquence")]
        public void Restart()
        {
            StopVoice();
            groupIndex = -1;
            state = State.Waiting;
            timer = startDelay;
            pendingVoice = voice;
            if (textField) textField.text = "";
        }

        /// <summary>Remplace les textes et lance la nouvelle séquence (ex. séquence THC).
        /// voiceClip : voix off lancée après le délai ; les groupes avec voiceStart suivent cette voix.</summary>
        public void Play(List<TextGroup> newGroups, float delay = 0.3f, AudioClip voiceClip = null)
        {
            StopVoice();
            groups = newGroups;
            groupIndex = -1;
            state = State.Waiting;
            timer = delay;
            pendingVoice = voiceClip;
            panelHidden = false;
            if (textField) textField.text = "";
        }

        /// <summary>Lance des textes calés sur la voix off déjà en cours (sans la relancer).</summary>
        public void PlayOnVoice(List<TextGroup> newGroups)
        {
            groups = newGroups;
            groupIndex = -1;
            state = State.Waiting;
            timer = 0f;
            pendingVoice = null;
            ownsVoice = false;
            panelHidden = false;
            if (textField) textField.text = "";
        }

        /// <summary>Démarre une voix off depuis le début (les textes la suivront via voiceStart / voiceEnd).</summary>
        public void StartVoice(AudioClip clip)
        {
            StopVoice();
            if (clip == null) return;
            if (voiceSource == null)
            {
                voiceSource = gameObject.AddComponent<AudioSource>();
                voiceSource.playOnAwake = false;
                voiceSource.spatialBlend = 0f;
            }
            voiceSource.clip = clip;
            voiceSource.volume = voiceVolume;
            voiceSource.time = 0f;
            voiceSource.Play();
            voiceRunning = true;
            voiceTime = 0f;
        }

        public void StopVoice()
        {
            if (voiceSource != null) voiceSource.Stop();
            voiceRunning = false;
            ownsVoice = false;
            voiceTime = 0f;
            voiceMutes.Clear();
        }

        /// <summary>Rend muets ces passages de la voix en cours (ex. les « Alerte… » lus par la voix).</summary>
        public void MuteVoiceRange(float start, float end)
        {
            if (end > start) voiceMutes.Add(new Vector2(start, end));
        }

        bool VoiceMutedAt(float t)
        {
            foreach (var r in voiceMutes) if (t >= r.x && t < r.y) return true;
            return false;
        }

        void StartOwnVoice()
        {
            StartVoice(pendingVoice);
            pendingVoice = null;
            ownsVoice = voiceRunning;
        }

        void SeekVoice(float t)
        {
            if (!voiceRunning || t <= voiceTime) return;
            voiceTime = t;
            if (voiceSource == null || voiceSource.clip == null) return;
            if (t < voiceSource.clip.length - 0.05f)
            {
                if (!voiceSource.isPlaying) voiceSource.Play();
                voiceSource.time = t;
                if (VoiceMutedAt(t)) voiceSource.volume = 0f;
            }
            else voiceSource.Stop();
        }

        bool IsVoiced(int i) => voiceRunning && i >= 0 && i < groups.Count && groups[i].voiceStart >= 0f;

        float VoiceEnd(int i)
        {
            var g = groups[i];
            if (g.voiceEnd > g.voiceStart) return g.voiceEnd;
            if (IsVoiced(i + 1)) return groups[i + 1].voiceStart;
            return g.voiceStart + Mathf.Max(1, totalWords) * 0.4f;
        }

        [ContextMenu("Texte suivant (bouton A)")]
        public void Skip()
        {
            if (state == State.Waiting)
            {
                if (pendingVoice != null) StartOwnVoice();
                if (IsVoiced(0)) SeekVoice(groups[0].voiceStart);
                ShowGroup(0);
            }
            else if (state == State.Typing || state == State.Holding)
            {
                // Avec la voix : on saute aussi la voix jusqu'au texte suivant (ou à la fin du texte en cours)
                if (IsVoiced(groupIndex + 1)) SeekVoice(groups[groupIndex + 1].voiceStart);
                else if (IsVoiced(groupIndex)) SeekVoice(VoiceEnd(groupIndex));
                Next();
            }
        }

        TextGroup Current => groups[groupIndex];

        void Update()
        {
            float dt = Time.deltaTime;
            if (voiceRunning)
            {
                // Horloge de la voix : position réelle du son, puis elle continue après la fin du fichier
                if (voiceSource != null && voiceSource.isPlaying) voiceTime = Mathf.Max(voiceTime, voiceSource.time);
                else voiceTime += dt;
                // Passages muets : court fondu pour éviter un clic
                if (voiceSource != null)
                {
                    float target = VoiceMutedAt(voiceTime) ? 0f : voiceVolume;
                    voiceSource.volume = Mathf.MoveTowards(voiceSource.volume, target, voiceVolume * dt / MuteFade);
                }
            }

            if (toggleAction != null && toggleAction.WasPressedThisFrame()) TogglePanel();
            if (skipAction != null && skipAction.WasPressedThisFrame()) Skip();
            if (state == State.Finished || groups.Count == 0) return;

            switch (state)
            {
                case State.Waiting:
                    timer -= dt;
                    if (timer > 0f) break;
                    if (pendingVoice != null) StartOwnVoice();
                    if (IsVoiced(0) && voiceTime < groups[0].voiceStart) break;
                    ShowGroup(0);
                    break;

                case State.Typing when IsVoiced(groupIndex):
                {
                    // Les mots apparaissent au rythme de la voix
                    float start = Current.voiceStart, end = VoiceEnd(groupIndex);
                    float k = Mathf.Clamp01((voiceTime - start) / Mathf.Max(0.1f, end - start));
                    int vis = Mathf.Clamp(Mathf.CeilToInt(k * totalWords), 1, totalWords);
                    if (vis != visibleWords) { visibleWords = vis; Render(); }
                    if (voiceTime >= end)
                    {
                        visibleWords = totalWords;
                        Render();
                        state = State.Holding;
                        timer = Current.delayAfter;
                    }
                    if (autoAdvance && IsVoiced(groupIndex + 1) && voiceTime >= groups[groupIndex + 1].voiceStart) Next();
                    break;
                }

                case State.Typing:
                    timer -= dt;
                    bool changed = false;
                    while (timer <= 0f && state == State.Typing)
                    {
                        visibleWords++;
                        changed = true;
                        if (visibleWords >= totalWords)
                        {
                            state = State.Holding;
                            timer = Current.delayAfter;
                        }
                        else timer += Current.wordInterval;
                    }
                    if (changed) Render();
                    break;

                case State.Holding:
                    if (!autoAdvance) break;
                    if (IsVoiced(groupIndex + 1))
                    {
                        // Le texte suivant arrive quand la voix le commence
                        if (voiceTime >= groups[groupIndex + 1].voiceStart) Next();
                        break;
                    }
                    timer -= dt;
                    if (timer <= 0f) Next();
                    break;
            }
        }

        void LateUpdate()
        {
            if (panel == null) return;
            bool show = !panelHidden && state != State.Waiting && !(state == State.Finished && hideWhenFinished);
            if (panel.activeSelf != show) panel.SetActive(show);
        }

        void Next()
        {
            if (groupIndex + 1 < groups.Count) ShowGroup(groupIndex + 1);
            else
            {
                state = State.Finished;
                if (ownsVoice) StopVoice();
                onSequenceFinished.Invoke();
            }
        }

        bool AnyVoicedFrom(int i)
        {
            for (int k = i; k < groups.Count; k++) if (groups[k].voiceStart >= 0f) return true;
            return false;
        }

        void ShowGroup(int i)
        {
            if (i < 0 || i >= groups.Count) { state = State.Finished; return; }
            groupIndex = i;
            // Plus aucun texte avec voix : on coupe la voix (évite d'entendre la suite du fichier, ex. une 2e prise)
            if (ownsVoice && !AnyVoicedFrom(i)) StopVoice();
            Tokenize(Format(groups[i]));
            visibleWords = 0;
            Render();
            if (!panelHidden) BrainAudio.Play(BrainSfx.TextPanel);
            onGroupStarted.Invoke(i);
            if (totalWords == 0)
            {
                state = State.Holding;
                timer = groups[i].delayAfter;
            }
            else
            {
                state = State.Typing;
                timer = groups[i].wordInterval;
            }
        }

        /// <summary>Textes d'accueil, calés sur « Prise 1 vf texte 1 X » (1re prise de la voix, 0 à 36,7 s).</summary>
        public static List<TextGroup> DefaultIntroGroups() => new List<TextGroup>
        {
            new TextGroup
            {
                title = "Bienvenue dans le cerveau !",
                text = "Le cerveau est un organe essentiel du système nerveux central, situé dans la boîte crânienne.\n\n" +
                       "Il est composé de milliards de neurones qui communiquent entre eux grâce à des signaux électriques et chimiques.",
                delayAfter = 1f, voiceStart = 0f, voiceEnd = 12f
            },
            new TextGroup
            {
                text = "Divisé en plusieurs parties, dont les principales sont le cerveau, le cervelet et le tronc cérébral, " +
                       "il assure le contrôle des mouvements volontaires, la mémoire, le langage, les émotions, les sensations " +
                       "et les fonctions vitales telles que la respiration et le rythme cardiaque.",
                delayAfter = 1f, voiceStart = 13.3f, voiceEnd = 30.4f
            },
            new TextGroup
            {
                text = "Il reçoit, analyse et transmet les informations provenant du corps et de l'environnement.",
                delayAfter = 4f, voiceStart = 31.5f, voiceEnd = 36.7f
            },
            // Pas de voix pour ce texte : il défile au rythme de wordInterval
            new TextGroup
            {
                text = "Vous allez désormais consommer une certaine quantité de cannabis. Celui-ci contient une molécule " +
                       "psychoactive appelée **THC**, ou **tétrahydrocannabinol**. Vous allez absorber **49 mg** de cette " +
                       "substance, l’équivalent d’environ un joint. Puis vous passerez à **490 mg**, l’équivalent de 10 joints.",
                wordInterval = 0.12f, delayAfter = 6f
            },
        };


        static readonly Regex BoldMarkdown = new Regex(@"\*\*(.+?)\*\*", RegexOptions.Singleline);
        static readonly Regex Tags = new Regex(@"<[^>]*>");
        static readonly Regex Spaces = new Regex(@"(\s+)");

        static string Format(TextGroup g)
        {
            string body = BoldMarkdown.Replace((g.text ?? "").Replace("\r", ""), "<b>$1</b>");
            if (string.IsNullOrWhiteSpace(g.title)) return body;
            string title = BoldMarkdown.Replace(g.title, "$1");
            return "<size=125%><b>" + title + "</b></size>\n<size=45%>\n</size>" + body;
        }

        void Tokenize(string text)
        {
            tokens.Clear();
            totalWords = 0;
            foreach (var t in Spaces.Split(text))
            {
                if (t.Length == 0) continue;
                tokens.Add(t);
                if (IsWord(t)) totalWords++;
            }
        }

        static bool IsWord(string token) =>
            !string.IsNullOrWhiteSpace(token) && Tags.Replace(token, "").Trim().Length > 0;

        void Render()
        {
            if (textField == null) return;
            var sb = new StringBuilder();
            int words = 0;
            bool hidden = false;
            foreach (var t in tokens)
            {
                if (!hidden && IsWord(t))
                {
                    if (words >= visibleWords)
                    {
                        sb.Append("<alpha=#00>");
                        hidden = true;
                    }
                    words++;
                }
                sb.Append(t);
            }
            textField.text = sb.ToString();
        }
    }
}
