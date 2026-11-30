using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace BrainVR.Intro
{
    /// <summary>
    /// Déroulé de la scène Intro :
    /// 1. Menu : logo (nom du jeu) + petit texte d'intro + bouton « Entrer dans la simulation ».
    /// 2. Écran de chargement : logo + schéma des manettes.
    ///    La scène suivante (le monde blanc / hub) se charge en arrière-plan ; une fois prête :
    ///    « Appuyez sur n'importe quel bouton pour continuer ».
    /// 3. Fondu au noir puis activation du hub, où le joueur choisit l'organe (Cœur, Cerveau, Yeux).
    /// Test sans casque (vue Game) : Entrée = bouton du menu, puis n'importe quelle touche.
    /// </summary>
    public class IntroFlow : MonoBehaviour
    {
        enum Step { Menu, Chargement, Pret, Transition }

        [Header("Scène suivante")]
        [Tooltip("Nom de la scène chargée après l'intro : le monde blanc (doit être dans File > Build Profiles > Scene List)")]
        [FormerlySerializedAs("brainSceneName")]
        public string nextSceneName = "MondeBlanc";

        [Header("Menu")]
        public GameObject menuPanel;
        public Button startButton;

        [Header("Écran de chargement")]
        [Tooltip("Logo + schéma des manettes")]
        public GameObject loadingRoot;
        public TMP_Text loadingStatus;
        [Tooltip("Durée minimale de l'écran de chargement (s), pour laisser le temps de lire les commandes")]
        public float minLoadingTime = 4f;
        public string loadingMessage = "Chargement… {0} %";
        public string readyMessage = "Appuyez sur n'importe quel bouton pour continuer";

        [Header("Transition")]
        [Tooltip("Fondu au noir (script ScreenFader d'Antoine). Vide = recherché dans la scène")]
        public ScreenFader fader;
        public float fadeDuration = 0.6f;
        public float fadeOutDuration = 1.5f;
        [Tooltip("Particules qui accélèrent pendant la transition (effet « plongée »)")]
        public ParticleSystem tunnel;
        public float tunnelMaxSpeed = 8f;
        public AudioSource transitionSound;

        Step step;
        AsyncOperation op;
        IDisposable anyButton;

        void Start()
        {
            if (fader == null) fader = FindFirstObjectByType<ScreenFader>();
            if (startButton) startButton.onClick.AddListener(OnStart);
            Show(Step.Menu);
        }

        void OnDestroy() => anyButton?.Dispose();

        void Update()
        {
#if UNITY_EDITOR
            var kb = Keyboard.current;
            if (kb != null && step == Step.Menu && kb.enterKey.wasPressedThisFrame) OnStart();
#endif
            if (step == Step.Pret && loadingStatus)
            {
                // Le message « appuyez » pulse doucement
                var c = loadingStatus.color;
                c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 2.2f));
                loadingStatus.color = c;
            }
        }

        void Show(Step s)
        {
            step = s;
            if (menuPanel) menuPanel.SetActive(s == Step.Menu);
            if (loadingRoot) loadingRoot.SetActive(s != Step.Menu);
        }

        // ---------------------------------------------------------------------
        [ContextMenu("Entrer dans la simulation")]
        public void OnStart()
        {
            if (step != Step.Menu) return;
            StartCoroutine(Loading());
        }

        IEnumerator Loading()
        {
            step = Step.Chargement;

            // Petit fondu entre le menu et l'écran de chargement
            if (fader) { fader.FadeOut(fadeDuration); yield return new WaitForSeconds(fadeDuration); }
            Show(Step.Chargement);
            if (fader) fader.FadeIn(fadeDuration);

            op = SceneManager.LoadSceneAsync(nextSceneName);
            if (op == null)
            {
                Debug.LogError($"[Intro] Scène « {nextSceneName} » introuvable : ajoute-la dans File > Build Profiles > Scene List.");
                yield break;
            }
            op.allowSceneActivation = false;

            float t = 0f;
            while (op.progress < 0.9f || t < minLoadingTime)
            {
                t += Time.deltaTime;
                // Progression affichée : la plus lente entre le chargement réel et le temps minimum
                float p = Mathf.Min(op.progress / 0.9f, t / minLoadingTime);
                if (loadingStatus) loadingStatus.text = string.Format(loadingMessage, Mathf.RoundToInt(p * 100f));
                yield return null;
            }

            step = Step.Pret;
            if (loadingStatus) loadingStatus.text = readyMessage;
            Debug.Log("[Intro] Scène suivante chargée : en attente d'un bouton.");
            // N'importe quel bouton : manettes (A, B, X, Y, gâchettes, grip, joysticks cliqués), clavier, souris
            anyButton = InputSystem.onAnyButtonPress.CallOnce(_ => Continue());
        }

        [ContextMenu("Continuer (n'importe quel bouton)")]
        public void Continue()
        {
            if (step != Step.Pret) return;
            StartCoroutine(EnterBrain());
        }

        IEnumerator EnterBrain()
        {
            step = Step.Transition;
            if (transitionSound) transitionSound.Play();
            if (fader) fader.FadeOut(fadeOutDuration);

            float t = 0f;
            float baseSpeed = tunnel ? tunnel.main.simulationSpeed : 1f;
            while (t < fadeOutDuration)
            {
                t += Time.deltaTime;
                if (tunnel)
                {
                    var main = tunnel.main;
                    main.simulationSpeed = Mathf.Lerp(baseSpeed, tunnelMaxSpeed, t / fadeOutDuration);
                }
                yield return null;
            }
            // Le ScreenFader de la scène suivante rouvre au noir.
            op.allowSceneActivation = true;
        }
    }
}
