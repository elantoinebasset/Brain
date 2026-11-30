using System;
using UnityEngine;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Les panneaux d'information (textes, jauge, bloc « Consommer », moniteur) restent fixes dans le décor,
    /// comme dans le cerveau. Il y en a une place devant le cœur et une place dans le cœur :
    /// quand le joueur traverse la paroi, ils passent à l'autre place.
    /// </summary>
    public class HeartInfoPlacement : MonoBehaviour
    {
        [Serializable]
        public class Placement
        {
            public Transform target;
            public Vector3 outsidePosition;
            public Quaternion outsideRotation = Quaternion.identity;
            public Vector3 insidePosition;
            public Quaternion insideRotation = Quaternion.identity;
        }

        [Tooltip("Collider du cœur (sert à savoir si le joueur est dedans)")]
        public Collider heart;
        public Placement[] items = new Placement[0];
        [Tooltip("Le joueur est « dedans » sous ce seuil (1 = bord de la boîte du cœur)")]
        public float enterThreshold = 0.6f;
        [Tooltip("… et « dehors » au-dessus de ce seuil (évite de changer sans arrêt sur le bord)")]
        public float exitThreshold = 0.85f;

        public bool PlayerInside { get; private set; }
        Transform cam;

        void Start()
        {
            cam = Camera.main ? Camera.main.transform : null;
            Apply(false);
        }

        void Update()
        {
            if (cam == null || heart == null) return;
            var b = heart.bounds;
            var d = cam.position - b.center;
            float n = new Vector3(d.x / Mathf.Max(0.01f, b.extents.x), d.y / Mathf.Max(0.01f, b.extents.y), d.z / Mathf.Max(0.01f, b.extents.z)).magnitude;
            if (!PlayerInside && n < enterThreshold) { PlayerInside = true; Apply(true); }
            else if (PlayerInside && n > exitThreshold) { PlayerInside = false; Apply(false); }
        }

        void Apply(bool inside)
        {
            foreach (var p in items)
            {
                if (p == null || p.target == null) continue;
                p.target.SetPositionAndRotation(inside ? p.insidePosition : p.outsidePosition,
                                                inside ? p.insideRotation : p.outsideRotation);
            }
        }
    }
}
