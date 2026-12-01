using System.Collections.Generic;
using UnityEngine;

namespace BrainVR.Intro
{
    /// <summary>
    /// Progression entre les organes, pour la session en cours (remise à zéro à chaque lancement du jeu) :
    /// après le tutoriel, seul le Cerveau est accessible ; une fois le Cerveau terminé, le Cœur s'ouvre.
    /// Les scènes qui ne sont pas dans <see cref="Order"/> (ex. Yeux) ne sont pas concernées par ce verrou.
    /// </summary>
    public static class OrganProgress
    {
        /// <summary>Ordre imposé des organes (noms de scènes).</summary>
        public static readonly string[] Order = { "Cerveau", "Coeur" };

        static readonly HashSet<string> completed = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => completed.Clear(); // utile en Play Mode sans rechargement de domaine

        public static bool IsCompleted(string sceneName) => completed.Contains(sceneName);

        /// <summary>À appeler quand le joueur termine la simulation d'un organe.</summary>
        public static void MarkCompleted(string sceneName)
        {
            if (!string.IsNullOrEmpty(sceneName) && completed.Add(sceneName))
                Debug.Log($"[Progression] « {sceneName} » terminé.");
        }

        /// <summary>Un organe est ouvert si tous ceux qui le précèdent dans l'ordre sont terminés.</summary>
        public static bool IsUnlocked(string sceneName)
        {
            int index = System.Array.IndexOf(Order, sceneName);
            if (index < 0) return true;
            for (int i = 0; i < index; i++)
                if (!completed.Contains(Order[i])) return false;
            return true;
        }

        /// <summary>Nom de l'organe à terminer d'abord pour ouvrir <paramref name="sceneName"/> (null s'il est ouvert).</summary>
        public static string RequiredBefore(string sceneName)
        {
            int index = System.Array.IndexOf(Order, sceneName);
            for (int i = 0; i < index; i++)
                if (!completed.Contains(Order[i])) return Order[i];
            return null;
        }

#if UNITY_EDITOR
        /// <summary>Test dans l'éditeur : marque tout comme terminé.</summary>
        public static void UnlockAll() { foreach (var s in Order) completed.Add(s); }
#endif
    }
}
