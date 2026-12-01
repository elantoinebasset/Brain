using System;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BrainVR.Intro
{
    /// <summary>
    /// Tutoriel interactif du monde blanc : une liste d'étapes qui se cochent toutes seules
    /// quand le joueur fait le bon geste. Mêmes commandes que dans la scène Cerveau
    /// (même XR Origin, mêmes boutons A / B que TextSequence, grip pour sélectionner les objets).
    /// 1. Se déplacer (joystick gauche)          → le joueur a avancé de quelques mètres
    /// 2. Tourner (joystick droit)               → le joueur a tourné
    /// 3. Sélectionner (gâchette)                → bouton du panneau pressé
    /// 4. Les textes (A puis B)                  → A et B pressés
    /// 5. Choisir un organe (grip sur un tableau) → géré par HubSelector (charge la scène)
    /// Test sans casque (vue Game) : N = valider l'étape en cours, Espace = A, B = B.
    /// </summary>
    public class HubTutorial : MonoBehaviour
    {
        [Serializable]
        public class Step
        {
            public string title;
            [TextArea(2, 5)] public string instruction;
            public TMP_Text line;
        }

        public Step[] steps = new Step[0];

        [Header("Panneau")]
        public TMP_Text instructionText;
        public TMP_Text progressText;
        [Tooltip("Bouton à presser avec la gâchette (étape « Sélectionner »)")]
        public Button pressButton;
        public Button skipButton;
        public CanvasGroup group;

        [Header("Détection")]
        [Tooltip("XR Origin du joueur (trouvé automatiquement si vide)")]
        public Transform rig;
        public float moveDistance = 1.5f;
        public float turnAngle = 40f;

        [Header("Couleurs")]
        public Color doneColor = new Color(0.46f, 0.81f, 0.07f);      // #76CE12
        public Color currentColor = new Color(0f, 0.83f, 1f);         // cyan des cadres
        public Color pendingColor = new Color(1f, 1f, 1f, 0.45f);

        public const int StepMove = 0, StepTurn = 1, StepTrigger = 2, StepButtons = 3, StepChoose = 4;

        public int Current { get; private set; }
        public bool Finished { get; private set; }

        Vector3 startPos;
        float startYaw;
        bool aPressed, bPressed;
        InputAction aAction, bAction;
        string doneMark = "✓";

        void Awake()
        {
            // Mêmes boutons que TextSequence (scène Cerveau) : A = texte suivant, B = cacher les textes
            aAction = new InputAction("Tutoriel A", InputActionType.Button);
            aAction.AddBinding("<XRController>{RightHand}/primaryButton");
            aAction.AddBinding("<Keyboard>/space");
            bAction = new InputAction("Tutoriel B", InputActionType.Button);
            bAction.AddBinding("<XRController>{RightHand}/secondaryButton");
            bAction.AddBinding("<Keyboard>/b");
        }

        void OnEnable() { aAction?.Enable(); bAction?.Enable(); }
        void OnDisable() { aAction?.Disable(); bAction?.Disable(); }
        void OnDestroy() { aAction?.Dispose(); bAction?.Dispose(); }

        void Start()
        {
            if (rig == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin) rig = origin.transform;
            }
            if (pressButton) pressButton.onClick.AddListener(() => { if (Current == StepTrigger) Complete(); });
            if (skipButton) skipButton.onClick.AddListener(Skip);

            // Coche ✓ si la police la contient, sinon un simple « OK »
            var font = instructionText ? instructionText.font : null;
            if (font != null && !font.HasCharacter('✓', false, true)) doneMark = "OK";

            // Retour au monde blanc après un organe : le tutoriel déjà fait n'est pas rejoué
            Begin(tutorialDoneThisSession ? StepChoose : 0);
        }

        // Tutoriel déjà arrivé à « Choisir un organe » pendant cette session de jeu
        static bool tutorialDoneThisSession;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() => tutorialDoneThisSession = false;

        void Update()
        {
            if (Finished) return;
#if UNITY_EDITOR
            var kb = Keyboard.current;
            if (kb != null && kb.nKey.wasPressedThisFrame && Current < StepChoose) Complete();
#endif
            switch (Current)
            {
                case StepMove:
                    if (rig && Flat(rig.position - startPos).magnitude >= moveDistance) Complete();
                    break;
                case StepTurn:
                    if (rig && Mathf.Abs(Mathf.DeltaAngle(rig.eulerAngles.y, startYaw)) >= turnAngle) Complete();
                    break;
                case StepButtons:
                    if (aAction.WasPressedThisFrame()) { aPressed = true; Refresh(); }
                    if (bAction.WasPressedThisFrame() && aPressed) { bPressed = true; Refresh(); }
                    if (aPressed && bPressed) Complete();
                    break;
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void Begin(int index)
        {
            Current = Mathf.Clamp(index, 0, steps.Length - 1);
            if (Current >= StepChoose) tutorialDoneThisSession = true;
            if (rig)
            {
                startPos = rig.position;
                startYaw = rig.eulerAngles.y;
            }
            Refresh();
        }

        /// <summary>Valide l'étape en cours et passe à la suivante.</summary>
        public void Complete()
        {
            if (Finished || Current >= StepChoose) return;
            Debug.Log($"[Tutoriel] Étape terminée : {steps[Current].title}");
            Begin(Current + 1);
        }

        /// <summary>Passe le tutoriel (bouton « Passer ») : on garde seulement la dernière étape.</summary>
        public void Skip()
        {
            if (Finished) return;
            Debug.Log("[Tutoriel] Passé.");
            Begin(StepChoose);
        }

        void Refresh()
        {
            for (int i = 0; i < steps.Length; i++)
            {
                var s = steps[i];
                if (s.line == null) continue;
                if (i < Current)
                {
                    s.line.text = $"<color=#{ColorUtility.ToHtmlStringRGB(doneColor)}>{doneMark}</color>  {s.title}";
                    s.line.color = new Color(1f, 1f, 1f, 0.7f);
                    s.line.fontStyle = FontStyles.Normal;
                }
                else if (i == Current)
                {
                    s.line.text = $"▶  {s.title}";
                    s.line.color = currentColor;
                    s.line.fontStyle = FontStyles.Bold;
                }
                else
                {
                    s.line.text = $"○  {s.title}";
                    s.line.color = pendingColor;
                    s.line.fontStyle = FontStyles.Normal;
                }
            }

            if (instructionText && Current < steps.Length)
            {
                string text = steps[Current].instruction;
                if (Current == StepButtons)
                    text += $"\n\n{Mark(aPressed)} A      {Mark(bPressed)} B";
                instructionText.text = text;
            }
            if (progressText) progressText.text = $"{Mathf.Min(Current + 1, steps.Length)} / {steps.Length}";
            if (pressButton) pressButton.gameObject.SetActive(Current == StepTrigger);
            if (skipButton) skipButton.gameObject.SetActive(Current < StepChoose);
        }

        string Mark(bool done) => done
            ? $"<color=#{ColorUtility.ToHtmlStringRGB(doneColor)}>{doneMark}</color>"
            : "<color=#FFFFFF80>○</color>";
    }
}
