using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace BrainVR
{
    public enum ThcAction { Aucune, FlotDeMolecules, PerturbationMaximale, Eclairs, Obscurite }

    /// <summary>Une étape de la séquence 490 mg : un texte (panneau) ou une ALERTE (picto + son).</summary>
    [Serializable]
    public class ThcBeat
    {
        [TextArea(2, 8)] public string text;
        [Tooltip("Affiché dans le picto d'alerte (avec son) au lieu du panneau de textes")]
        public bool isAlert;
        [Tooltip("Alerte avec flash rouge + secousse")]
        public bool flash;
        [Tooltip("Son de cette alerte (vide = son par défaut de « Alerte THC »)")]
        public AudioClip sound;
        [Tooltip("Ce qui se passe dans le cerveau au début de l'étape")]
        public ThcAction action;
        [Min(0.01f)] public float wordInterval = 0.12f;
        [Min(0f)] public float delayAfter = 4f;
        [Tooltip("Durée d'affichage d'une alerte (s)")]
        [Min(0.5f)] public float alertDuration = 3.5f;
        [Tooltip("Moment (s) où la voix off commence cette étape (-1 = pas de voix)")]
        public float voiceStart = -1f;
        [Tooltip("Moment (s) où la voix off finit cette étape")]
        public float voiceEnd = -1f;
        [Tooltip("Coupe la voix off entre voiceStart et voiceEnd (ex. alertes : on garde le picto et le bip, sans la voix)")]
        public bool muteVoice;
    }

    /// <summary>
    /// Scénario de consommation :
    /// - 1re prise : joue la séquence commentée (panneau de textes) et verrouille le bloc jusqu'à la fin ;
    /// - à chaque prise : des molécules de THC entrent devant le joueur et se fixent sur quelques neurones,
    ///   qui deviennent « bloqués » (ils ne s'activent plus).
    /// </summary>
    public class ThcScenario : MonoBehaviour
    {
        [Header("Références (trouvées automatiquement si vides)")]
        public CannabisState state;
        public TextSequence sequence;
        public BrainEnvironment env;
        public ThcAlert alert;
        public LightningStorm storm;
        public PlayerHaloLight playerLight;
        public HallucinationSpawner hallucinations;
        public BrainBreathing breathing;
        public ScreenFader fader;

        [Header("Molécules de THC")]
        public Material moleculeMaterial;
        public Material trailMaterial;
        public Color trailColor = new Color(0.75f, 0.35f, 1f, 1f);
        public float moleculeSize = 0.07f;
        public int moleculesPerDose = 6;
        [Tooltip("Vitesse de déplacement (m/s)")]
        public float moleculeSpeed = 2.2f;
        [Tooltip("Délai entre deux molécules qui entrent (s)")]
        public float spawnInterval = 0.35f;
        [Tooltip("Distance du point d'entrée devant le joueur (m)")]
        public float entryDistance = 6f;
        public float entryHeight = 2f;

        [Header("Neurones bloqués")]
        [Tooltip("Part des neurones bloqués ajoutée à chaque prise (0.06 = 6 %)")]
        [Range(0f, 0.3f)] public float blockedFractionPerDose = 0.06f;
        public int minBlockedPerDose = 2;
        [Tooltip("On choisit de préférence les neurones à moins de cette distance du joueur (pour qu'on les voie)")]
        public float preferredRadius = 9f;

        [Header("Voix off")]
        [Tooltip("Voix de la 1re prise (« Prise 1 vf texte 2 X ») : les textes suivent voiceStart / voiceEnd")]
        public AudioClip firstDoseVoice;
        [Tooltip("Voix de la séquence 490 mg (« Prise 1 texte 3 X »)")]
        public AudioClip maxDoseVoice;

        [Header("Séquence de texte (1re prise)")]
        [Tooltip("Index du texte pendant lequel les molécules entrent (« Regardez, il entre… »)")]
        public int entryGroupIndex = 1;
        [Tooltip("{dose} = dose en mg, {joints} = « 1 joint », « 2 joints »…")]
        public List<TextGroup> groups = DefaultGroups();

        [Header("Activité perturbée selon la dose")]
        [Tooltip("Perturbation atteinte juste avant la dose max (la séquence 490 mg monte à 1)")]
        [Range(0f, 1f)] public float perturbationBeforeMax = 0.7f;

        [Header("Séquence 490 mg (dose max)")]
        [Tooltip("{dose} = dose en mg, {joints} = « 10 joints »")]
        public List<ThcBeat> maxDoseBeats = DefaultMaxBeats();
        [Tooltip("Part des neurones encore sains visés par le flot de molécules")]
        [Range(0f, 1f)] public float floodFraction = 0.5f;
        public int floodMolecules = 50;
        [Tooltip("Durée de l'assombrissement final (s)")]
        public float darkenDuration = 12f;
        [Tooltip("Densité du brouillard une fois tout noir (plus haut = on voit moins loin)")]
        public float darkFogDensity = 0.6f;

        [Header("Fin : retour au monde blanc")]
        [Tooltip("Scène chargée quand la séquence finale est terminée (vide = on reste dans le cerveau)")]
        public string returnSceneName = "MondeBlanc";
        [Tooltip("Durée du fondu au noir avant de changer de scène (s)")]
        public float returnFadeDuration = 2f;

        [Header("Événements")]
        [Tooltip("Appelé quand la 1re molécule d'une prise se fixe (déclenche l'alerte)")]
        public UnityEvent onMoleculesBound = new UnityEvent();

        class Molecule
        {
            public Transform t;
            public TrailRenderer trail;
            public Vector3 p0, p1, p2;
            public float u, duration, phase;
            public int neuron;
            public Transform anchor;
            public Vector3 anchorLocal;
            public int batch;
        }

        readonly List<Molecule> flying = new List<Molecule>();
        readonly List<Molecule> attached = new List<Molecule>();
        readonly Queue<int> pending = new Queue<int>();   // neurone visé par chaque molécule à lancer
        readonly HashSet<int> targeted = new HashSet<int>();
        float spawnTimer;
        float currentSpawnInterval;
        bool maxPlayed, maxPerturbation;
        int batchCounter;
        readonly HashSet<int> alertedBatches = new HashSet<int>();
        readonly Queue<int> pendingBatch = new Queue<int>();
        bool sequencePlayed, sequenceRunning, waitingEntry;
        Vector3 entryPoint;
        bool entrySet;

        void Start()
        {
            if (state == null) state = CannabisState.Instance ?? FindFirstObjectByType<CannabisState>();
            if (sequence == null) sequence = FindFirstObjectByType<TextSequence>();
            if (env == null) env = FindFirstObjectByType<BrainEnvironment>();
            if (alert == null) alert = FindFirstObjectByType<ThcAlert>();
            if (storm == null) storm = FindFirstObjectByType<LightningStorm>();
            if (playerLight == null) playerLight = FindFirstObjectByType<PlayerHaloLight>(FindObjectsInactive.Include);
            if (hallucinations == null) hallucinations = FindFirstObjectByType<HallucinationSpawner>();
            if (breathing == null) breathing = FindFirstObjectByType<BrainBreathing>();
            if (fader == null) fader = FindFirstObjectByType<ScreenFader>();
            currentSpawnInterval = spawnInterval;
            CannabisState.Consumed += OnConsumed;
            if (sequence != null)
            {
                sequence.onGroupStarted.AddListener(OnGroupStarted);
                sequence.onSequenceFinished.AddListener(OnSequenceFinished);
            }
        }

        void OnDestroy()
        {
            CannabisState.Consumed -= OnConsumed;
            if (state != null) state.Locked = false;
        }

        // ---------------------------------------------------------------------
        void OnConsumed(CannabisState s)
        {
            if (s.IsMaxed && !maxPlayed)
            {
                maxPlayed = true;
                StartCoroutine(MaxDoseSequence(s));
                return;
            }
            QueueMolecules(PickNeurons());
            if (!sequencePlayed && sequence != null && groups.Count > 0)
            {
                sequencePlayed = true;
                sequenceRunning = true;
                waitingEntry = true;
                if (state != null) state.Locked = true;
                sequence.Play(Formatted(s), 0.3f, firstDoseVoice);
            }
        }

        void OnGroupStarted(int i)
        {
            if (sequenceRunning && i >= entryGroupIndex) waitingEntry = false;
        }

        void OnSequenceFinished()
        {
            if (!sequenceRunning) return;
            sequenceRunning = false;
            waitingEntry = false;
            if (state != null) state.Locked = false;
        }

        static string Fill(string text, CannabisState s)
        {
            float step = s.doseStepMg > 0f ? s.doseStepMg : 49f;
            int joints = Mathf.Max(1, Mathf.RoundToInt(s.DoseMg / step));
            return (text ?? "").Replace("{dose}", s.DoseMg.ToString("0"))
                               .Replace("{joints}", joints + (joints > 1 ? " joints" : " joint"));
        }

        // ---------------------------------------------------------------------
        // Séquence 490 mg
        IEnumerator MaxDoseSequence(CannabisState s)
        {
            if (state != null) state.Locked = true;
            waitingEntry = true;
            // Courte transition avant la séquence finale
            if (fader != null) fader.Dip();
            bool voiced = maxDoseVoice != null && sequence != null;
            if (voiced)
            {
                sequence.Play(new List<TextGroup>(), 0f); // arrête une éventuelle séquence en cours
                sequence.StartVoice(maxDoseVoice);
                foreach (var b in maxDoseBeats)
                    if (b.muteVoice && b.voiceStart >= 0f) sequence.MuteVoiceRange(b.voiceStart, b.voiceEnd);
            }
            for (int b = 0; b < maxDoseBeats.Count; b++)
            {
                var beat = maxDoseBeats[b];
                bool beatVoiced = voiced && beat.voiceStart >= 0f;
                // Avec la voix : chaque étape démarre quand la voix y arrive
                if (beatVoiced) while (sequence.VoiceTime < beat.voiceStart) yield return null;
                string text = Fill(beat.text, s);
                DoAction(beat.action);
                bool last = b == maxDoseBeats.Count - 1;

                if (beat.isAlert)
                {
                    if (alert != null) alert.Show(text, beat.flash, beat.sound, beat.alertDuration);
                    if (!beatVoiced) yield return new WaitForSeconds(beat.alertDuration);
                }
                else if (sequence != null)
                {
                    if (last) sequence.hideWhenFinished = false; // le message de fin reste affiché
                    var group = new TextGroup { text = text, wordInterval = beat.wordInterval, delayAfter = beat.delayAfter };
                    if (beatVoiced)
                    {
                        group.voiceStart = beat.voiceStart;
                        group.voiceEnd = beat.voiceEnd;
                        // Le panneau reste affiché jusqu'à l'étape suivante (sauf pour la dernière)
                        if (!last)
                        {
                            float next = maxDoseBeats[b + 1].voiceStart;
                            group.delayAfter = next > beat.voiceEnd ? next - Mathf.Max(beat.voiceEnd, beat.voiceStart) : 0f;
                        }
                        sequence.PlayOnVoice(new List<TextGroup> { group });
                    }
                    else
                    {
                        sequence.Play(new List<TextGroup> { group }, 0.1f);
                        yield return null;
                    }
                    while (!sequence.IsFinished) yield return null;
                }
                else yield return new WaitForSeconds(5f);
            }
            if (voiced) sequence.StopVoice();
            yield return ReturnToHub();
        }

        // Fin : une fois le cerveau obscurci et le dernier texte lu, fondu au noir puis retour au monde blanc
        IEnumerator ReturnToHub()
        {
            // Simulation terminée : débloque l'organe suivant dans le monde blanc
            BrainVR.Intro.OrganProgress.MarkCompleted(SceneManager.GetActiveScene().name);
            if (string.IsNullOrEmpty(returnSceneName) || !Application.CanStreamedLevelBeLoaded(returnSceneName))
            {
                if (!string.IsNullOrEmpty(returnSceneName))
                    Debug.LogWarning($"[Cerveau VR] Scène « {returnSceneName} » absente du build : le joueur reste dans le cerveau.");
                yield break;
            }
            var op = SceneManager.LoadSceneAsync(returnSceneName);
            op.allowSceneActivation = false;
            if (fader != null) fader.FadeOut(returnFadeDuration);
            yield return new WaitForSeconds(returnFadeDuration + 0.2f);
            while (op.progress < 0.9f) yield return null;
            Debug.Log($"[Cerveau VR] Fin de simulation : retour à « {returnSceneName} ».");
            op.allowSceneActivation = true; // le ScreenFader du monde blanc rouvre au noir
        }

        void DoAction(ThcAction action)
        {
            switch (action)
            {
                case ThcAction.FlotDeMolecules:
                    waitingEntry = false;
                    currentSpawnInterval = 0.08f;
                    BrainAudio.Play(BrainSfx.Flood);
                    var targets = PickNeurons(floodFraction);
                    if (targets.Count == 0) targets = PickNeurons();
                    QueueMolecules(targets, floodMolecules);
                    break;
                case ThcAction.PerturbationMaximale:
                    maxPerturbation = true;
                    break;
                case ThcAction.Eclairs:
                    maxPerturbation = true;
                    if (storm != null) storm.StartStorm();
                    // Les hallucinations disparaissent quand les éclairs arrivent
                    if (hallucinations != null)
                    {
                        hallucinations.Stop();
                        hallucinations.gameObject.SetActive(false);
                    }
                    break;
                case ThcAction.Obscurite:
                    if (breathing != null) breathing.enabled = false; // remet les lumières à leur base avant de les éteindre
                    StartCoroutine(Darken());
                    BrainAudio.Play(BrainSfx.Darkness);
                    BrainAudio.FadeAmbient(0f, darkenDuration);
                    if (hallucinations != null) hallucinations.Stop();
                    if (playerLight != null) playerLight.TurnOn();
                    break;
            }
        }

        IEnumerator Darken()
        {
            Color amb0 = RenderSettings.ambientLight;
            Color fog0 = RenderSettings.fogColor;
            float dens0 = RenderSettings.fogDensity;
            RenderSettings.fog = true;
            var lights = env != null ? env.GetComponentsInChildren<Light>() : new Light[0];
            var intens = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) intens[i] = lights[i].intensity;

            float t = 0f;
            while (t < darkenDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / darkenDuration);
                var amb = Color.Lerp(amb0, Color.black, k);
                RenderSettings.ambientLight = amb;
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(amb);
                RenderSettings.ambientProbe = sh;
                RenderSettings.fogColor = Color.Lerp(fog0, Color.black, k);
                RenderSettings.fogDensity = Mathf.Lerp(dens0, darkFogDensity, k);
                for (int i = 0; i < lights.Length; i++) if (lights[i]) lights[i].intensity = intens[i] * (1f - k);
                yield return null;
            }
        }

        List<TextGroup> Formatted(CannabisState s)
        {
            float step = s.doseStepMg > 0f ? s.doseStepMg : 49f;
            int joints = Mathf.Max(1, Mathf.RoundToInt(s.DoseMg / step));
            string dose = s.DoseMg.ToString("0");
            string j = joints + (joints > 1 ? " joints" : " joint");
            var list = new List<TextGroup>();
            foreach (var g in groups)
                list.Add(new TextGroup
                {
                    title = (g.title ?? "").Replace("{dose}", dose).Replace("{joints}", j),
                    text = (g.text ?? "").Replace("{dose}", dose).Replace("{joints}", j),
                    wordInterval = g.wordInterval,
                    delayAfter = g.delayAfter,
                    voiceStart = g.voiceStart,
                    voiceEnd = g.voiceEnd
                });
            return list;
        }

        // ---------------------------------------------------------------------
        List<int> PickNeurons(float fraction = -1f)
        {
            var result = new List<int>();
            if (env == null) return result;
            var cam = Camera.main;
            Vector3 eye = cam ? cam.transform.position : Vector3.up * 1.6f;
            Vector3 fwd = cam ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;

            // Score : d'abord les neurones devant le joueur et pas trop loin (pour qu'on voie le blocage)
            var candidates = new List<(int idx, float score)>();
            int alive = 0;
            for (int i = 0; i < env.neurons.Count; i++)
            {
                var n = env.neurons[i];
                if (n.removed || n.renderer == null) continue;
                alive++;
                if (env.IsBlocked(i) || targeted.Contains(i)) continue;
                Vector3 to = n.renderer.transform.position - eye;
                float dist = to.magnitude;
                float angle = Vector3.Angle(fwd, Vector3.ProjectOnPlane(to, Vector3.up));
                float score = angle / 45f + Mathf.Max(0f, dist - preferredRadius) / 3f + Random.value * 0.6f;
                candidates.Add((i, score));
            }
            int count = fraction >= 0f
                ? Mathf.RoundToInt(candidates.Count * fraction)
                : Mathf.Max(minBlockedPerDose, Mathf.RoundToInt(alive * blockedFractionPerDose));
            candidates.Sort((x, y) => x.score.CompareTo(y.score));
            for (int k = 0; k < candidates.Count && result.Count < count; k++) result.Add(candidates[k].idx);
            foreach (var i in result) targeted.Add(i);
            return result;
        }

        void QueueMolecules(List<int> targets, int count = -1)
        {
            if (count < 0) count = moleculesPerDose;
            if (env == null) return;
            if (targets.Count == 0)
            {
                // Plus de neurone libre : les molécules renforcent ceux déjà touchés
                foreach (var i in targeted) targets.Add(i);
                if (targets.Count == 0) return;
            }
            batchCounter++;
            for (int k = 0; k < count; k++)
            {
                pending.Enqueue(targets[k % targets.Count]);
                pendingBatch.Enqueue(batchCounter);
            }
            entrySet = false;
        }

        // ---------------------------------------------------------------------
        void Update()
        {
            float dt = Time.deltaTime;

            // Activité neuronale perturbée selon la dose
            if (env != null && state != null)
            {
                float target = maxPerturbation ? 1f : state.DoseRatio * perturbationBeforeMax;
                env.perturbation = Mathf.MoveTowards(env.perturbation, target, dt * 0.25f);
            }

            if (pending.Count > 0 && !waitingEntry)
            {
                if (!entrySet)
                {
                    var cam = Camera.main;
                    if (cam)
                    {
                        Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                        entryPoint = cam.transform.position + fwd * entryDistance + Vector3.up * entryHeight;
                    }
                    else entryPoint = new Vector3(0f, 3.5f, entryDistance);
                    entrySet = true;
                    spawnTimer = 0f;
                }
                spawnTimer -= dt;
                if (spawnTimer <= 0f)
                {
                    Launch(pending.Dequeue(), pendingBatch.Count > 0 ? pendingBatch.Dequeue() : 0);
                    spawnTimer = currentSpawnInterval;
                }
            }

            for (int k = flying.Count - 1; k >= 0; k--)
            {
                var m = flying[k];
                if (m.anchor == null) { Kill(m); flying.RemoveAt(k); continue; }
                m.p2 = m.anchor.TransformPoint(m.anchorLocal);
                m.u += dt / m.duration;
                float u = Mathf.Clamp01(m.u);
                float e = u * u * (3f - 2f * u);
                Vector3 a = Vector3.Lerp(m.p0, m.p1, e);
                Vector3 b = Vector3.Lerp(m.p1, m.p2, e);
                Vector3 pos = Vector3.Lerp(a, b, e);
                // Légère ondulation pendant le trajet
                pos += new Vector3(Mathf.Sin(Time.time * 5f + m.phase), Mathf.Cos(Time.time * 4f + m.phase), 0f) * 0.05f * (1f - u);
                m.t.position = pos;
                if (u >= 1f)
                {
                    flying.RemoveAt(k);
                    Attach(m);
                }
            }

            for (int k = attached.Count - 1; k >= 0; k--)
            {
                var m = attached[k];
                if (m.t == null || m.anchor == null) { Kill(m); attached.RemoveAt(k); continue; }
                float s = 1f + 0.18f * Mathf.Sin(Time.time * 3f + m.phase);
                m.t.localScale = Vector3.one * moleculeSize * s / Mathf.Max(1e-4f, m.anchor.lossyScale.x);
            }
        }

        void Launch(int neuron, int batch)
        {
            if (neuron < 0 || neuron >= env.neurons.Count) return;
            var n = env.neurons[neuron];
            if (n.removed || n.renderer == null) return;

            var go = new GameObject("Molecule THC");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * moleculeSize;
            go.AddComponent<MeshFilter>().sharedMesh = env.pulseMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = moleculeMaterial != null ? moleculeMaterial : env.pulseMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = trailMaterial != null ? trailMaterial : env.trailMaterial;
            tr.time = 0.5f;
            tr.minVertexDistance = 0.03f;
            tr.widthMultiplier = moleculeSize * 0.8f;
            tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(trailColor, 0f), new GradientColorKey(trailColor, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.shadowCastingMode = ShadowCastingMode.Off;

            // Récepteur : un point à la surface du corps du neurone
            var anchor = n.renderer.transform;
            float soma = 0.3f; // rayon max du corps du neurone : la molécule reste visible à la surface
            Vector3 dir = Random.onUnitSphere;
            Vector3 local = anchor.InverseTransformDirection(dir) * soma / Mathf.Max(1e-4f, anchor.lossyScale.x);

            var m = new Molecule
            {
                t = go.transform,
                trail = tr,
                anchor = anchor,
                anchorLocal = local,
                neuron = neuron,
                batch = batch,
                phase = Random.value * 10f
            };
            m.p0 = entryPoint + Random.insideUnitSphere * 0.4f;
            m.p2 = anchor.TransformPoint(local);
            Vector3 mid = (m.p0 + m.p2) * 0.5f;
            m.p1 = mid + Random.insideUnitSphere * 1.5f + Vector3.up * 0.8f;
            float dist = Vector3.Distance(m.p0, m.p1) + Vector3.Distance(m.p1, m.p2);
            m.duration = Mathf.Max(1.5f, dist / Mathf.Max(0.1f, moleculeSpeed));
            go.transform.position = m.p0;
            flying.Add(m);
            BrainAudio.PlayAt(BrainSfx.MoleculeLaunch, m.p0);
        }

        void Attach(Molecule m)
        {
            m.t.SetParent(m.anchor, true);
            m.t.position = m.anchor.TransformPoint(m.anchorLocal);
            if (m.trail) m.trail.emitting = false;
            env.SetBlocked(m.neuron);
            attached.Add(m);
            BrainAudio.PlayAt(BrainSfx.MoleculeBind, m.t.position);
            if (alertedBatches.Add(m.batch)) onMoleculesBound.Invoke();
        }

        static void Kill(Molecule m)
        {
            if (m.t != null) Destroy(m.t.gameObject);
        }

        // ---------------------------------------------------------------------
        // Textes calés sur la voix off « Prise 1 texte 3 X » (voiceStart / voiceEnd en secondes dans le fichier)
        public static List<ThcBeat> DefaultMaxBeats() => new List<ThcBeat>
        {
            new ThcBeat { voiceStart = 1.6f, voiceEnd = 10.0f, delayAfter = 1f,
                          text = "Plongez au cœur de notre centre de contrôle.\n\n" +
                                 "Vous avez choisi de consommer **{dose} mg de THC**, l'équivalent de **{joints}**." },
            new ThcBeat { isAlert = true, flash = true, muteVoice = true, voiceStart = 11.0f, voiceEnd = 14.95f, alertDuration = 3.9f,
                          text = "EXPOSITION MASSIVE AU THC DÉTECTÉE !" },
            new ThcBeat { action = ThcAction.FlotDeMolecules, voiceStart = 15.2f, voiceEnd = 27.5f,
                          text = "Le THC pénètre dans votre organisme et atteint le cerveau. Ici, cela agit directement sur le " +
                                 "**système endocannabinoïde**, un système naturel qui participe à la régulation de nombreuses fonctions cérébrales." },
            new ThcBeat { isAlert = true, action = ThcAction.PerturbationMaximale, muteVoice = true, voiceStart = 27.5f, voiceEnd = 31.4f, alertDuration = 3.9f,
                          text = "ACTIVATION MASSIVE DES RÉCEPTEURS CANNABINOÏDES !" },
            new ThcBeat { voiceStart = 31.5f, voiceEnd = 38.9f,
                          text = "Avec une exposition aussi importante, leur fonction est fortement perturbée. " +
                                 "La régulation de la libération des **neurotransmetteurs**." },
            new ThcBeat { voiceStart = 39.3f, voiceEnd = 45.5f,
                          text = "Le THC modifie notamment la libération de **neurotransmetteurs** essentiels à l'équilibre de l'activité cérébrale." },
            new ThcBeat { isAlert = true, action = ThcAction.Eclairs, muteVoice = true, voiceStart = 45.7f, voiceEnd = 49.7f, alertDuration = 4f,
                          text = "PERTURBATION DE L'HIPPOCAMPE !" },
            new ThcBeat { isAlert = true, muteVoice = true, voiceStart = 49.7f, voiceEnd = 52.72f, alertDuration = 3f,
                          text = "DYSFONCTIONNEMENT DU CORTEX PRÉFRONTAL !" },
            new ThcBeat { voiceStart = 52.9f, voiceEnd = 70.5f,
                          text = "Cette région, qui intervient dans la prise de décision, le raisonnement et le contrôle des comportements, " +
                                 "subit une exposition massive au THC, altérant fortement ses fonctions. Le jugement devient alors moins fiable, " +
                                 "l'attention diminue et la capacité à prendre des décisions est perturbée." },
            new ThcBeat { isAlert = true, muteVoice = true, voiceStart = 70.6f, voiceEnd = 75.3f, alertDuration = 4.7f,
                          text = "PERTURBATION DES CIRCUITS MOTEURS !" },
            new ThcBeat { isAlert = true, flash = true, muteVoice = true, voiceStart = 75.3f, voiceEnd = 78.48f, alertDuration = 3.2f,
                          text = "ATTENTION : INTOXICATION AIGUË AU THC !" },
            new ThcBeat { voiceStart = 78.6f, voiceEnd = 91.3f,
                          text = "Une telle consommation en une seule fois expose à des effets intenses : confusion, panique, anxiété importante, " +
                                 "accélération du rythme cardiaque, troubles de la perception et parfois hallucinations ou perte de conscience." },
            new ThcBeat { voiceStart = 93.0f, voiceEnd = 99.2f,
                          text = "Notre centre de contrôle est désormais fortement perturbé, " +
                                 "les communications entre les neurones ne fonctionnent plus normalement." },
            new ThcBeat { action = ThcAction.Obscurite, voiceStart = 101.0f, voiceEnd = 109.2f, delayAfter = 30f,
                          text = "**Fin de la simulation** : une exposition massive au THC peut entraîner une intoxication aiguë " +
                                 "et nécessite une vigilance médicale." },
        };

        // Textes calés sur la voix off « Prise 1 vf texte 2 X »
        public static List<TextGroup> DefaultGroups() => new List<TextGroup>
        {
            new TextGroup
            {
                title = "Consommation de THC",
                text = "Vous avez choisi de consommer **{dose} mg de THC**, l'équivalent de **{joints}**.",
                voiceStart = 0f, voiceEnd = 6.4f, delayAfter = 1f
            },
            new TextGroup
            {
                text = "Désormais, il entre dans le cerveau, agissant directement sur le **système endocannabinoïde**, " +
                       "un système naturel qui participe à la régulation de nombreuses fonctions cérébrales.",
                voiceStart = 7.5f, voiceEnd = 17.6f, delayAfter = 1f
            },
            new TextGroup
            {
                text = "Le THC se fixe maintenant sur les **récepteurs** présents à la surface des neurones. " +
                       "Normalement, ces récepteurs sont activés par des molécules produites naturellement par notre organisme.",
                voiceStart = 17.7f, voiceEnd = 27.5f, delayAfter = 1f
            },
            new TextGroup
            {
                text = "Ces récepteurs permettent notamment de réguler la libération des **neurotransmetteurs**, " +
                       "les substances chimiques qui transmettent les informations entre les neurones.",
                voiceStart = 27.6f, voiceEnd = 36.6f, delayAfter = 1f
            },
            new TextGroup
            {
                text = "Dès lors que le THC se fixe sur les récepteurs, il perturbe cette régulation. " +
                       "Il modifie alors la libération de neurotransmetteurs, qui jouent un rôle essentiel dans l'activité cérébrale.",
                voiceStart = 37.6f, voiceEnd = 49.7f, delayAfter = 1f
            },
            new TextGroup
            {
                text = "Vous avez désormais du mal à **mémoriser** de nouvelles informations.",
                voiceStart = 50.7f, voiceEnd = 53.6f, delayAfter = 1f
            },
            new TextGroup
            {
                text = "Au niveau du **cortex préfrontal**, qui intervient dans la concentration, la prise de décision et le raisonnement, " +
                       "le cannabis peut diminuer les capacités d'attention et ralentir certaines fonctions cognitives.",
                voiceStart = 53.7f, voiceEnd = 65.1f, delayAfter = 1f
            },
            new TextGroup
            {
                text = "Et ici, voilà le **cervelet** et les circuits moteurs. Le THC peut perturber la coordination des mouvements, " +
                       "l'équilibre et les réflexes.",
                voiceStart = 66.3f, voiceEnd = 75.2f, delayAfter = 5f
            },
        };

#if UNITY_EDITOR
        // Remet les textes calés sur la voix off et branche les fichiers de Assets/voices
        // (les textes déjà enregistrés dans la scène remplacent ceux du code : il faut passer par ici une fois).
        [ContextMenu("Appliquer les textes et la voix off")]
        void ApplyVoiceOver()
        {
            const string dir = "Assets/voices/";
            UnityEditor.Undo.RecordObject(this, "Voix off");
            groups = DefaultGroups();
            maxDoseBeats = DefaultMaxBeats();
            firstDoseVoice = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(dir + "Prise 1 vf texte 2 X.wav");
            maxDoseVoice = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(dir + "Prise 1 texte 3 X.wav");
            UnityEditor.EditorUtility.SetDirty(this);

            var seq = sequence != null ? sequence : FindFirstObjectByType<TextSequence>(FindObjectsInactive.Include);
            if (seq != null)
            {
                UnityEditor.Undo.RecordObject(seq, "Voix off");
                seq.groups = TextSequence.DefaultIntroGroups();
                seq.voice = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(dir + "Prise 1 vf texte 1 X.wav");
                UnityEditor.EditorUtility.SetDirty(seq);
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log($"[Cerveau VR] Voix off appliquée (1re prise : {(firstDoseVoice ? "ok" : "MANQUANTE")}, " +
                      $"490 mg : {(maxDoseVoice ? "ok" : "MANQUANTE")}, accueil : {(seq != null && seq.voice ? "ok" : "MANQUANTE")}).");
        }
#endif
    }
}
