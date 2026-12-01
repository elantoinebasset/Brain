using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace BrainVR.Intro
{
    /// <summary>
    /// Monde blanc : le joueur choisit un organe en visant un tableau et en appuyant sur le grip
    /// (« Select » XRI, comme le bloc « Consommer » du cerveau) — ou sur la gâchette pendant qu'il le vise.
    /// Un thème est disponible si sa scène est dans la liste des scènes du build (File > Build Profiles).
    /// Sinon le tableau affiche « Bientôt disponible » — ajouter plus tard les scènes Coeur / Yeux au build
    /// suffit à les activer, sans toucher au code.
    /// Tant que le tutoriel (HubTutorial) n'est pas arrivé à l'étape « Choisir un organe » (ou passé),
    /// les tableaux sont verrouillés : pas de survol, pas de sélection, étiquette « Terminez le tutoriel ».
    /// Test sans casque (vue Game) : 1 = Cœur, 2 = Cerveau, 3 = Yeux.
    /// </summary>
    public class HubSelector : MonoBehaviour
    {
        [Serializable]
        public class Theme
        {
            public string displayName = "Cerveau";
            [Tooltip("Nom de la scène à charger (doit être dans la liste des scènes du build). Vide = pas encore prête")]
            public string sceneName;
            [Tooltip("Tableau sur lequel le joueur appuie (collider + XR Simple Interactable)")]
            public XRSimpleInteractable tableau;
            public TMP_Text label;
            public TMP_Text status;
        }

        public Theme[] themes = new Theme[0];

        [Header("Textes")]
        public string availableText = "Appuyez pour explorer";
        public string comingSoonText = "Bientôt disponible";
        public string lockedText = "Terminez le tutoriel";
        [Tooltip("Organe pas encore débloqué ({0} = organe à terminer d'abord)")]
        public string orderLockedText = "Terminez d'abord : {0}";

        [Header("Tutoriel")]
        [Tooltip("Tutoriel du monde blanc : les tableaux restent verrouillés tant qu'il n'est pas fini. Vide = recherché dans la scène (aucun = pas de verrou)")]
        public HubTutorial tutorial;

        [Header("Couleurs des étiquettes")]
        public Color labelColor = new Color(0.08f, 0.08f, 0.1f);
        public Color hoverColor = new Color(0f, 0.66f, 0.8f);
        public Color availableColor = new Color(0f, 0.55f, 0.7f);
        public Color comingSoonColor = new Color(0.45f, 0.45f, 0.5f);

        [Header("Transition")]
        [Tooltip("Fondu au noir (script ScreenFader d'Antoine). Vide = recherché dans la scène")]
        public ScreenFader fader;
        public float fadeOutDuration = 1.2f;
        [Tooltip("Musique d'ambiance (baissée en fondu au départ). Vide = recherchée dans la scène")]
        public HubAmbience ambience;

        bool loading;
        bool? unlocked;
        int hovered = -1;
        InputAction triggerAction;

        void Awake()
        {
            // Gâchette (index) des deux manettes : choisit le tableau visé
            triggerAction = new InputAction("Choisir (gâchette)", InputActionType.Button);
            triggerAction.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
            triggerAction.AddBinding("<XRController>{RightHand}/{TriggerButton}");
            triggerAction.performed += _ => { if (hovered >= 0) Choose(hovered); };
        }

        void OnEnable() => triggerAction?.Enable();
        void OnDisable() => triggerAction?.Disable();
        void OnDestroy() => triggerAction?.Dispose();

        public bool IsAvailable(Theme t) =>
            t != null && !string.IsNullOrEmpty(t.sceneName) && Application.CanStreamedLevelBeLoaded(t.sceneName);

        /// <summary>Ordre des organes : Cerveau d'abord, puis Cœur (voir OrganProgress).</summary>
        public bool IsOpen(Theme t) => t != null && OrganProgress.IsUnlocked(t.sceneName);

        string DisplayNameOf(string sceneName)
        {
            foreach (var t in themes)
                if (t != null && t.sceneName == sceneName) return t.displayName;
            return sceneName;
        }

        /// <summary>Les tableaux sont utilisables : tutoriel absent, passé ou arrivé à « Choisir un organe ».</summary>
        public bool Unlocked => tutorial == null || tutorial.Finished || tutorial.Current >= HubTutorial.StepChoose;

        void Start()
        {
            if (fader == null) fader = FindFirstObjectByType<ScreenFader>();
            if (tutorial == null) tutorial = FindFirstObjectByType<HubTutorial>();
            if (ambience == null) ambience = FindFirstObjectByType<HubAmbience>();
            for (int i = 0; i < themes.Length; i++)
            {
                var t = themes[i];
                int index = i;
                if (t.tableau != null)
                {
                    t.tableau.selectEntered.AddListener(_ => Choose(index));
                    t.tableau.hoverEntered.AddListener(_ => { hovered = index; SetHover(t, true); });
                    t.tableau.hoverExited.AddListener(_ => { if (hovered == index) hovered = -1; SetHover(t, false); });
                }
                if (t.label) { t.label.text = t.displayName; t.label.color = labelColor; }
            }
            ApplyLock();
        }

        /// <summary>Active / désactive les tableaux selon l'avancée du tutoriel (seulement quand ça change).</summary>
        void ApplyLock()
        {
            bool open = Unlocked;
            if (unlocked == open) return;
            unlocked = open;
            if (!open) hovered = -1;
            foreach (var t in themes)
            {
                // XR Simple Interactable désactivé = le rayon ne le survole plus et le grip ne le sélectionne plus
                bool orderOk = IsOpen(t);
                if (t.tableau) t.tableau.enabled = open && orderOk;
                if ((!open || !orderOk) && t.label) t.label.color = labelColor;
                if (t.status)
                {
                    bool ok = IsAvailable(t);
                    t.status.text = !open ? lockedText
                        : !ok ? comingSoonText
                        : !orderOk ? string.Format(orderLockedText, DisplayNameOf(OrganProgress.RequiredBefore(t.sceneName)))
                        : availableText;
                    t.status.color = !open || !ok || !orderOk ? comingSoonColor : availableColor;
                }
            }
            if (open) Debug.Log("[Hub] Tutoriel terminé : les tableaux sont déverrouillés.");
        }

        void Update()
        {
            ApplyLock();

#if UNITY_EDITOR
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) Choose(0);
            if (kb.digit2Key.wasPressedThisFrame) Choose(1);
            if (kb.digit3Key.wasPressedThisFrame) Choose(2);
            // U = débloquer tous les organes (test sans refaire le cerveau)
            if (kb.uKey.wasPressedThisFrame) { OrganProgress.UnlockAll(); unlocked = null; ApplyLock(); }
#endif
        }

        void SetHover(Theme t, bool on)
        {
            if (t.label) t.label.color = on ? hoverColor : labelColor;
        }

        /// <summary>Choisit le thème n° <paramref name="index"/> (0 = Cœur, 1 = Cerveau, 2 = Yeux).</summary>
        public void Choose(int index)
        {
            if (loading || !Unlocked || index < 0 || index >= themes.Length) return;
            var t = themes[index];
            if (IsAvailable(t) && !IsOpen(t))
            {
                Debug.Log($"[Hub] {t.displayName} : verrouillé, terminez d'abord « {OrganProgress.RequiredBefore(t.sceneName)} ».");
                StartCoroutine(ComingSoon(t));
            }
            else if (IsAvailable(t))
            {
                Debug.Log($"[Hub] {t.displayName} : chargement de « {t.sceneName} ».");
                StartCoroutine(Load(t.sceneName));
            }
            else
            {
                Debug.Log($"[Hub] {t.displayName} : bientôt disponible.");
                StartCoroutine(ComingSoon(t));
            }
        }

        IEnumerator ComingSoon(Theme t)
        {
            // Petit « sursaut » de l'étiquette pour montrer que le choix a été pris en compte
            var target = t.status ? t.status.transform : null;
            if (target == null) yield break;
            var baseScale = target.localScale;
            float d = 0.5f, time = 0f;
            while (time < d)
            {
                time += Time.deltaTime;
                float k = 1f + 0.25f * Mathf.Sin(Mathf.Clamp01(time / d) * Mathf.PI);
                target.localScale = baseScale * k;
                yield return null;
            }
            target.localScale = baseScale;
        }

        IEnumerator Load(string sceneName)
        {
            loading = true;
            var op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;
            if (fader) fader.FadeOut(fadeOutDuration);
            if (ambience) ambience.FadeOut(fadeOutDuration);
            yield return new WaitForSeconds(fadeOutDuration);
            while (op.progress < 0.9f) yield return null;
            // Le ScreenFader de la scène suivante rouvre au noir.
            op.allowSceneActivation = true;
        }
    }
}
