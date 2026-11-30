using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Entrée / sortie lumineuse du cœur. Quand le joueur marche dedans : fondu, il est déplacé
    /// jusqu'au point d'arrivée de l'autre portail (dans la cavité du cœur ou dehors), puis l'image revient.
    /// Les objets « à emporter » (panneau de textes, jauge, bloc « Consommer »…) suivent le joueur
    /// et gardent leur place par rapport à lui.
    /// </summary>
    public class HeartPortal : MonoBehaviour
    {
        [Tooltip("Portail d'arrivée")]
        public HeartPortal destination;
        [Tooltip("Où le joueur arrive quand il vient de l'autre portail (position au sol + direction du regard)")]
        public Transform arrival;
        [Tooltip("Ce portail est à l'intérieur du cœur")]
        public bool isInside;
        [Tooltip("Distance (m) à laquelle le joueur entre dans le portail")]
        public float radius = 0.8f;
        public ScreenFader fader;
        [Tooltip("Objets déplacés avec le joueur")]
        public Transform[] carry = new Transform[0];
        [Tooltip("Partie visuelle qui tourne et pulse")]
        public Transform visual;

        /// <summary>Vrai quand le joueur est dans la cavité du cœur.</summary>
        public static bool PlayerInside { get; private set; }

        static float lastTeleport = -10f;
        static bool busy;
        Transform rig, cam;
        CharacterController controller;

        void Start()
        {
            PlayerInside = false;
            busy = false;
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin)
            {
                rig = origin.transform;
                controller = origin.GetComponent<CharacterController>();
                cam = origin.Camera ? origin.Camera.transform : Camera.main ? Camera.main.transform : null;
            }
            if (fader == null) fader = FindFirstObjectByType<ScreenFader>();
        }

        void Update()
        {
            if (visual)
            {
                visual.Rotate(0f, 0f, 25f * Time.deltaTime, Space.Self);
                visual.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.time * 3f));
            }
            if (busy || rig == null || cam == null || destination == null || Time.time - lastTeleport < 2f) return;
            var d = cam.position - transform.position;
            d.y = 0f;
            if (d.magnitude < radius) StartCoroutine(Go());
        }

        IEnumerator Go()
        {
            busy = true;
            BrainAudio.Play(BrainSfx.Wave);
            if (fader) fader.FadeOut(0.35f);
            yield return new WaitForSeconds(0.4f);
            Teleport(destination.arrival ? destination.arrival : destination.transform);
            PlayerInside = destination.isInside;
            lastTeleport = Time.time;
            if (fader) fader.FadeIn(0.6f);
            busy = false;
            yield return BringPanelsIntoView();
        }

        // Les panneaux posés dans le monde (textes, jauge) reviennent devant le joueur après le passage,
        // comme quand on clique sur « Consommer » : leur HeadUpPanel est activé un court instant.
        IEnumerator BringPanelsIntoView()
        {
            var toggled = new System.Collections.Generic.List<HeadUpPanel>();
            foreach (var t in carry)
            {
                if (t == null) continue;
                var hud = t.GetComponent<HeadUpPanel>();
                if (hud != null && !hud.enabled) { hud.enabled = true; toggled.Add(hud); }
            }
            yield return new WaitForSeconds(1.2f);
            foreach (var hud in toggled) if (hud) hud.enabled = false;
        }

        void Teleport(Transform target)
        {
            // Le joueur (la caméra) arrive sur le point d'arrivée, en regardant dans sa direction
            float camYaw = cam.eulerAngles.y - rig.eulerAngles.y;
            var newRot = Quaternion.Euler(0f, target.eulerAngles.y - camYaw, 0f);
            var camLocal = rig.InverseTransformPoint(cam.position);
            camLocal.y = 0f;
            var newPos = target.position - newRot * Vector3.Scale(camLocal, rig.lossyScale);
            newPos.y = target.position.y;

            var oldPos = rig.position;
            var oldRot = rig.rotation;
            var delta = newRot * Quaternion.Inverse(oldRot);
            foreach (var t in carry)
            {
                if (t == null) continue;
                var rel = t.position - oldPos;
                t.SetPositionAndRotation(newPos + delta * rel, delta * t.rotation);
            }

            if (controller) controller.enabled = false;
            rig.SetPositionAndRotation(newPos, newRot);
            if (controller) controller.enabled = true;
        }
    }
}
