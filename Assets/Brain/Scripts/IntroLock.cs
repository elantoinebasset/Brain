using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace BrainVR
{
    /// <summary>
    /// Au lancement, le joueur ne peut ni se déplacer (déplacement, rotation, téléportation)
    /// ni interagir (rayons, mains, boutons) tant que les textes d'introduction ne sont pas terminés.
    /// Se crée tout seul dans les scènes qui ont une <see cref="TextSequence"/> avec des textes.
    /// (Les mouvements réels de la tête et du corps restent possibles : on ne peut pas les bloquer en VR.)
    /// </summary>
    public class IntroLock : MonoBehaviour
    {
        /// <summary>Vrai pendant l'introduction.</summary>
        public static bool Locked { get; private set; }

        [Tooltip("Séquence de textes d'introduction (trouvée automatiquement si vide)")]
        public TextSequence sequence;
        public bool lockMovement = true;
        public bool lockInteraction = true;
        [Tooltip("Sécurité : déverrouille quoi qu'il arrive après ce délai (s). 0 = jamais")]
        public float maxDuration = 0f;

        readonly List<Behaviour> disabled = new List<Behaviour>();
        readonly List<Renderer> hiddenLines = new List<Renderer>();
        float startTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            Locked = false; // au cas où le rechargement du domaine est désactivé dans l'éditeur
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInScene();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => EnsureInScene();

        static void EnsureInScene()
        {
            if (FindFirstObjectByType<IntroLock>(FindObjectsInactive.Include) != null) return;
            var seq = FindFirstObjectByType<TextSequence>();
            if (seq == null || seq.groups == null || seq.groups.Count == 0) return;
            var go = new GameObject("Verrou introduction");
            go.AddComponent<IntroLock>().sequence = seq;
        }

        void Start()
        {
            if (sequence == null) sequence = FindFirstObjectByType<TextSequence>();
            if (sequence == null || sequence.groups == null || sequence.groups.Count == 0 || sequence.IsFinished)
            {
                enabled = false;
                return;
            }
            sequence.onSequenceFinished.AddListener(Unlock);
            startTime = Time.time;
            Lock();
        }

        void Update()
        {
            if (Locked && maxDuration > 0f && Time.time - startTime >= maxDuration) Unlock();
        }

        void OnDestroy()
        {
            if (sequence != null) sequence.onSequenceFinished.RemoveListener(Unlock);
            if (Locked) Unlock();
        }

        void Lock()
        {
            if (Locked) return;
            Locked = true;

            if (lockMovement)
                foreach (var p in FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Disable(p);

            if (lockInteraction)
            {
                foreach (var i in FindObjectsByType<XRBaseInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Disable(i);
                // Les rayons ne servent à rien pendant l'intro : on les cache
                foreach (var v in FindObjectsByType<XRInteractorLineVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Disable(v);
                foreach (var v in FindObjectsByType<CurveVisualController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    Disable(v);
                    foreach (var lr in v.GetComponents<LineRenderer>())
                        if (lr.enabled) { lr.enabled = false; hiddenLines.Add(lr); }
                }
                // Boutons des panneaux (et clic souris dans l'éditeur)
                foreach (var es in FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Disable(es);
            }
            Debug.Log("[Cerveau VR] Introduction : déplacements et interactions bloqués.");
        }

        void Disable(Behaviour b)
        {
            if (b == null || !b.enabled) return;
            b.enabled = false;
            disabled.Add(b);
        }

        [ContextMenu("Déverrouiller maintenant")]
        public void Unlock()
        {
            if (sequence != null) sequence.onSequenceFinished.RemoveListener(Unlock);
            if (!Locked) return;
            Locked = false;
            foreach (var b in disabled) if (b != null) b.enabled = true;
            foreach (var r in hiddenLines) if (r != null) r.enabled = true;
            disabled.Clear();
            hiddenLines.Clear();
            BrainAudio.Play(BrainSfx.UiClick);
            Debug.Log("[Cerveau VR] Introduction terminée : déplacements et interactions débloqués.");
            enabled = false;
        }
    }
}
