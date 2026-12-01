using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BrainVR.Coeur
{
    public enum HeartAction { Aucune, FlotDeMolecules, Tachycardie, Arythmie, ManqueOxygene, ChuteTension, ArretCardiaque }

    /// <summary>Une étape de la séquence 490 mg du cœur : un texte (panneau) ou une ALERTE (picto + son).</summary>
    [Serializable]
    public class HeartStep
    {
        [TextArea(2, 8)] public string text;
        [Tooltip("Affiché dans le picto d'alerte (avec son) au lieu du panneau de textes")]
        public bool isAlert;
        [Tooltip("Alerte avec flash rouge")]
        public bool flash;
        public HeartAction action;
        [Min(0.01f)] public float wordInterval = 0.12f;
        [Min(0f)] public float delayAfter = 4f;
        [Min(0.5f)] public float alertDuration = 3.5f;
    }

    /// <summary>
    /// Scénario THC du cœur, sur le même modèle que ThcScenario (cerveau) :
    /// - 1re prise : textes « 49 mg » (le bloc est verrouillé pendant la lecture) ;
    /// - à chaque prise : des molécules de THC (violettes) volent jusqu'au cœur et s'y fixent ;
    /// - dose max (490 mg) : séquence ALERTE (tachycardie, arythmie, manque d'oxygène, chute de tension) ;
    /// - fin : fondu puis retour au monde blanc pour choisir un autre organe.
    /// Réutilise sans les modifier : CannabisState, TextSequence, ThcAlert, ScreenFader, BrainAudio (Antoine).
    /// </summary>
    public class HeartScenario : MonoBehaviour
    {
        [Header("Références")]
        public CannabisState state;
        public TextSequence sequence;
        public ThcAlert alert;
        public ScreenFader fader;
        public HeartBeat beat;
        [Tooltip("Collider du cœur (les molécules se fixent à sa surface)")]
        public Collider heartCollider;

        [Header("Textes 49 mg (1re prise)")]
        public List<TextGroup> groups = new List<TextGroup>();

        [Header("Séquence 490 mg (dose max)")]
        public List<HeartStep> maxDoseSteps = new List<HeartStep>();

        [Header("Effets de la séquence 490 mg")]
        public float tachycardiaExtraBpm = 25f;
        [Tooltip("Rythme minimum pendant toute la fin de la séquence 490 mg (tachycardie)")]
        public float tachycardiaFloorBpm = 160f;
        [Range(0f, 1f)] public float arrhythmia = 0.6f;
        public Color oxygenLackTint = new Color(0.55f, 0.45f, 0.65f);
        [Tooltip("Durée de la fibrillation (le cœur tremble) avant l'arrêt (s)")]
        public float fibrillationDuration = 4f;

        [Header("Molécules de THC")]
        public Material moleculeMaterial;
        public float moleculeSize = 0.1f;
        public float moleculeSpeed = 2.5f;
        public int moleculesPerDose = 14;
        public int floodMolecules = 60;
        [Tooltip("Temps pendant lequel une molécule s'enfonce dans la paroi avant de disparaître (s)")]
        public float absorbDuration = 0.9f;

        [Header("Fin")]
        [Tooltip("Scène chargée à la fin (vide = on reste dans le cœur)")]
        public string returnSceneName = "MondeBlanc";
        [Tooltip("Message affiché à la fin : le joueur appuie sur A pour quitter")]
        public string exitPrompt = "Appuyez sur **A** pour quitter la simulation.";
        [Tooltip("Sécurité : retour automatique si personne n'appuie sur A (s)")]
        public float autoReturnDelay = 120f;

        bool sequencePlayed, sequenceRunning, maxPlayed;

        void Start()
        {
            if (state == null) state = CannabisState.Instance ?? FindFirstObjectByType<CannabisState>();
            if (sequence == null) sequence = FindFirstObjectByType<TextSequence>();
            if (alert == null) alert = FindFirstObjectByType<ThcAlert>();
            if (fader == null) fader = FindFirstObjectByType<ScreenFader>();
            if (beat == null) beat = FindFirstObjectByType<HeartBeat>();
            CannabisState.Consumed += OnConsumed;
            if (sequence != null) sequence.onSequenceFinished.AddListener(OnSequenceFinished);
            // On peut entrer dans le cœur : le joueur traverse sa paroi (les rayons et les molécules la touchent toujours)
            var player = FindFirstObjectByType<CharacterController>();
            if (player != null && heartCollider != null) Physics.IgnoreCollision(player, heartCollider);
        }

        void OnDestroy()
        {
            CannabisState.Consumed -= OnConsumed;
            if (state != null) state.Locked = false;
        }

        void OnConsumed(CannabisState s)
        {
            if (s.IsMaxed && !maxPlayed)
            {
                maxPlayed = true;
                StartCoroutine(MaxDoseSequence(s));
                return;
            }
            StartCoroutine(LaunchMolecules(moleculesPerDose));
            if (!sequencePlayed && sequence != null && groups.Count > 0)
            {
                sequencePlayed = true;
                sequenceRunning = true;
                if (state != null) state.Locked = true;
                sequence.Play(Formatted(s, groups));
            }
        }

        void OnSequenceFinished()
        {
            if (!sequenceRunning) return;
            sequenceRunning = false;
            if (state != null) state.Locked = false;
        }

        static string Fill(string text, CannabisState s)
        {
            float step = s.doseStepMg > 0f ? s.doseStepMg : 49f;
            int joints = Mathf.Max(1, Mathf.RoundToInt(s.DoseMg / step));
            return (text ?? "").Replace("{dose}", s.DoseMg.ToString("0"))
                               .Replace("{joints}", joints + (joints > 1 ? " joints" : " joint"));
        }

        static List<TextGroup> Formatted(CannabisState s, List<TextGroup> src)
        {
            var list = new List<TextGroup>();
            foreach (var g in src)
                list.Add(new TextGroup { title = Fill(g.title, s), text = Fill(g.text, s), wordInterval = g.wordInterval, delayAfter = g.delayAfter });
            return list;
        }

        // ---------------------------------------------------------------------
        IEnumerator MaxDoseSequence(CannabisState s)
        {
            if (state != null) state.Locked = true;
            if (fader != null) fader.Dip();
            for (int i = 0; i < maxDoseSteps.Count; i++)
            {
                var step = maxDoseSteps[i];
                string text = Fill(step.text, s);
                DoAction(step.action);
                bool last = i == maxDoseSteps.Count - 1;

                if (step.isAlert)
                {
                    if (alert != null) alert.Show(text, step.flash, null, step.alertDuration);
                    yield return new WaitForSeconds(step.alertDuration);
                }
                else if (sequence != null)
                {
                    if (last) sequence.hideWhenFinished = false; // le message de fin reste affiché
                    sequence.Play(new List<TextGroup> { new TextGroup { text = text, wordInterval = step.wordInterval, delayAfter = step.delayAfter } }, 0.1f);
                    yield return null;
                    while (!sequence.IsFinished) yield return null;
                }
                else yield return new WaitForSeconds(5f);
            }
            yield return ReturnToHub();
        }

        void DoAction(HeartAction action)
        {
            switch (action)
            {
                case HeartAction.FlotDeMolecules:
                    BrainAudio.Play(BrainSfx.Flood);
                    StartCoroutine(LaunchMolecules(floodMolecules, 0.04f));
                    break;
                case HeartAction.Tachycardie:
                    if (beat) { beat.extraBpm = tachycardiaExtraBpm; beat.floorBpm = tachycardiaFloorBpm; }
                    break;
                case HeartAction.Arythmie:
                    if (beat) beat.irregularity = arrhythmia;
                    break;
                case HeartAction.ManqueOxygene:
                    if (beat) beat.tint = oxygenLackTint;
                    break;
                case HeartAction.ArretCardiaque:
                    StartCoroutine(CardiacArrest());
                    break;
                case HeartAction.ChuteTension:
                    // Vertige : l'écran s'assombrit un moment (la caméra ne bouge jamais)
                    BrainAudio.Play(BrainSfx.FadeDip);
                    if (fader) fader.Dip(0.85f, 0.8f, 1.5f, 1.8f);
                    break;
            }
        }

        // Comme à l'hôpital : le tracé devient chaotique (fibrillation), puis plat (asystolie) avec un son continu
        IEnumerator CardiacArrest()
        {
            if (beat == null) yield break;
            beat.StartFibrillation();
            yield return new WaitForSeconds(fibrillationDuration);
            beat.StopHeart();
            BrainAudio.Play(BrainSfx.Darkness, 0.35f);
        }

        // Fin : « Appuyez sur A pour quitter la simulation » (même bouton A que pour les textes)
        IEnumerator ReturnToHub()
        {
            // Simulation terminée : débloque l'organe suivant dans le monde blanc
            BrainVR.Intro.OrganProgress.MarkCompleted(SceneManager.GetActiveScene().name);
            if (string.IsNullOrEmpty(returnSceneName) || !Application.CanStreamedLevelBeLoaded(returnSceneName)) yield break;
            if (sequence != null && !string.IsNullOrEmpty(exitPrompt))
            {
                sequence.hideWhenFinished = false;
                sequence.Play(new List<TextGroup> { new TextGroup { text = exitPrompt, wordInterval = 0.08f, delayAfter = 0f } }, 0.5f);
                yield return null;
                while (!sequence.IsFinished) yield return null;
            }
            var quit = new InputAction("Quitter la simulation", InputActionType.Button);
            quit.AddBinding("<XRController>{RightHand}/primaryButton");
            quit.AddBinding("<Keyboard>/space");
            quit.Enable();
            yield return new WaitForSeconds(0.3f); // évite de reprendre l'appui qui a fini le texte
            float waited = 0f;
            while (!quit.WasPressedThisFrame() && waited < autoReturnDelay)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            quit.Disable();
            quit.Dispose();
            if (state != null) state.Locked = true;
            if (fader) fader.FadeOut(2f);
            yield return new WaitForSeconds(2.2f);
            Debug.Log($"[Cœur] Fin de simulation : retour à « {returnSceneName} ».");
            SceneManager.LoadScene(returnSceneName);
        }

        // ---------------------------------------------------------------------
        // Molécules de THC : partent de devant le joueur, volent jusqu'au cœur et s'y fixent
        IEnumerator LaunchMolecules(int count, float interval = 0.12f)
        {
            if (moleculeMaterial == null || heartCollider == null) yield break;
            var cam = Camera.main;
            for (int i = 0; i < count; i++)
            {
                Vector3 from = cam ? cam.transform.position + cam.transform.forward * 0.8f + UnityEngine.Random.insideUnitSphere * 0.4f
                                   : heartCollider.bounds.center + Vector3.back * 6f;
                // Même effet dedans et dehors : la molécule rejoint la paroi du cœur
                if (TrySurfacePoint(out var point, out var normal))
                    StartCoroutine(Fly(from, point, normal));
                if (i % 3 == 0) BrainAudio.Play(BrainSfx.MoleculeLaunch, 0.5f);
                yield return new WaitForSeconds(interval);
            }
        }

        bool TrySurfacePoint(out Vector3 point, out Vector3 normal)
        {
            point = Vector3.zero; normal = Vector3.up;
            if (heartCollider == null) return false;
            var b = heartCollider.bounds;
            for (int k = 0; k < 6; k++)
            {
                var dir = UnityEngine.Random.onUnitSphere;
                var origin = b.center + dir * b.extents.magnitude * 1.5f;
                if (heartCollider.Raycast(new Ray(origin, (b.center - origin).normalized), out var hit, b.extents.magnitude * 3f))
                {
                    point = hit.point; normal = hit.normal;
                    return true;
                }
            }
            point = b.center; normal = Vector3.up;
            return false;
        }

        IEnumerator Fly(Vector3 from, Vector3 to, Vector3 normal)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Molecule THC";
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * moleculeSize;
            go.GetComponent<Renderer>().sharedMaterial = moleculeMaterial;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = moleculeMaterial;
            trail.time = 0.35f;
            trail.startWidth = moleculeSize * 0.6f;
            trail.endWidth = 0f;

            Vector3 mid = (from + to) * 0.5f + Vector3.up * 1.2f + UnityEngine.Random.insideUnitSphere;
            float duration = Mathf.Max(0.5f, Vector3.Distance(from, to) / moleculeSpeed);
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float u = Mathf.SmoothStep(0f, 1f, t);
                go.transform.position = Vector3.Lerp(Vector3.Lerp(from, mid, u), Vector3.Lerp(mid, to, u), u);
                yield return null;
            }
            // Elle s'enfonce dans la paroi (elle bat avec le cœur) puis disparaît : le THC passe dans le muscle cardiaque
            go.transform.SetParent(heartCollider.transform, true);
            Destroy(trail);
            if (UnityEngine.Random.value < 0.3f) BrainAudio.PlayAt(BrainSfx.MoleculeBind, to, 0.5f);
            var startScale = go.transform.localScale;
            var startLocal = go.transform.localPosition;
            var inward = heartCollider.transform.InverseTransformDirection(-normal) * (moleculeSize / Mathf.Max(0.0001f, heartCollider.transform.lossyScale.x));
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, absorbDuration))
            {
                go.transform.localScale = startScale * (1f - t);
                go.transform.localPosition = startLocal + inward * t;
                yield return null;
            }
            Destroy(go);
        }
    }
}
