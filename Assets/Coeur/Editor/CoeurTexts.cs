using System.Collections.Generic;

namespace BrainVR.Coeur.EditorTools
{
    /// <summary>
    /// Textes de la scène Coeur, sur le modèle des textes du cerveau.
    /// **gras**, {dose} = mg consommés, {joints} = « 1 joint » / « 10 joints ».
    /// Sources : effets cardiovasculaires aigus du THC (tachycardie +20 à 100 % pendant 2 à 3 h, vasodilatation,
    /// hypotension orthostatique, monoxyde de carbone de la fumée) ; risque d'infarctus ×4,8 dans l'heure
    /// qui suit la consommation (Mittleman et al., Circulation 2001).
    /// Après modification : Tools > Coeur VR > Créer la scène Coeur.
    /// </summary>
    public static class CoeurTexts
    {
        static TextGroup G(string title, string text, float after = 4f) =>
            new TextGroup { title = title, text = text, wordInterval = 0.12f, delayAfter = after };

        /// <summary>Textes d'introduction (au début de la scène).</summary>
        public static List<TextGroup> Intro() => new List<TextGroup>
        {
            G("Avertissement",
              "Cette simulation contient des **lumières qui clignotent**, des **alarmes sonores** et la représentation " +
              "d'un **arrêt cardiaque**. Si vous ne vous sentez pas bien, retirez le casque à tout moment.", 6f),
            G("Bienvenue dans le cœur !",
              "Le cœur est un **muscle creux** situé dans la cage thoracique, entre les deux poumons. " +
              "Il fonctionne comme une **pompe** : à chaque battement, il propulse le sang dans tout le corps " +
              "pour apporter l'oxygène et les nutriments aux organes.", 5f),
            G("",
              "Divisé en **quatre cavités**, deux oreillettes et deux ventricules, il bat en moyenne " +
              "**60 à 100 fois par minute** au repos, grâce à des signaux électriques qu'il produit lui-même. " +
              "Son rythme s'adapte en permanence aux besoins du corps, sous le contrôle du système nerveux.", 5f),
            G("",
              "Vous allez désormais consommer une certaine quantité de **cannabis**. Celui-ci contient une molécule " +
              "psychoactive appelée **THC**, ou tétrahydrocannabinol. Vous allez absorber **49 mg** de cette substance, " +
              "l'équivalent d'environ un joint. Puis vous passerez à **490 mg**, l'équivalent de 10 joints.", 6f),
        };

        /// <summary>Textes de la 1re prise (49 mg).</summary>
        public static List<TextGroup> Dose49() => new List<TextGroup>
        {
            G("Consommation de THC",
              "Plongez au cœur de notre moteur… Vous avez choisi de consommer **{dose} mg de THC**, l'équivalent de {joints}.", 3f),
            G("", "Regardez : le THC passe des poumons dans le **sang** et atteint le cœur en quelques minutes."),
            G("", "Il agit sur le **système endocannabinoïde**, présent aussi dans le système cardiovasculaire : " +
                  "des **récepteurs cannabinoïdes** se trouvent sur les cellules du cœur et sur la paroi des vaisseaux sanguins."),
            G("", "Le THC active le **système nerveux sympathique**, celui qui prépare le corps à « fuir ou combattre », " +
                  "et freine le système qui ralentit le cœur."),
            G("", "Écoutez : votre cœur **s'accélère**. Le rythme cardiaque peut augmenter de **20 à 100 %** " +
                  "et rester élevé pendant **2 à 3 heures**."),
            G("", "Les **vaisseaux sanguins se dilatent**. C'est aussi pour cela que les yeux deviennent rouges."),
            G("", "Si vous vous levez brusquement, la **tension peut chuter** : vertiges, sensation de tête légère."),
            G("", "Votre cœur travaille plus et réclame davantage d'**oxygène**. Mais la fumée du joint apporte du " +
                  "**monoxyde de carbone**, qui réduit l'oxygène transporté par le sang.", 5f),
        };

        static HeartStep T(string text, HeartAction action = HeartAction.Aucune, float after = 4f) =>
            new HeartStep { text = text, action = action, delayAfter = after };

        static HeartStep A(string text, HeartAction action = HeartAction.Aucune, bool flash = false, float duration = 3.5f) =>
            new HeartStep { text = text, isAlert = true, flash = flash, action = action, alertDuration = duration };

        /// <summary>Séquence 490 mg (dose max).</summary>
        public static List<HeartStep> Dose490() => new List<HeartStep>
        {
            T("Plongez au cœur de notre moteur… Vous avez choisi de consommer **{dose} mg de THC**, l'équivalent de {joints}.", after: 3f),
            A("EXPOSITION MASSIVE AU THC DÉTECTÉE !", flash: true),
            T("Vous avez choisi de consommer l'équivalent de **{joints}** en une seule fois, soit environ **{dose} mg de THC**, " +
              "sur la base de 49 mg par joint."),
            T("**Attention** : cette quantité représente le THC contenu dans les joints, et non la quantité réellement " +
              "absorbée par votre organisme."),
            T("Le THC envahit le sang et atteint le cœur et les vaisseaux, où il agit sur les **récepteurs cannabinoïdes**.",
              HeartAction.FlotDeMolecules),
            A("TACHYCARDIE !", HeartAction.Tachycardie),
            T("Le **système nerveux sympathique** est fortement stimulé : le cœur s'emballe et bat beaucoup trop vite."),
            A("TROUBLES DU RYTHME CARDIAQUE !", HeartAction.Arythmie),
            T("Les **signaux électriques** qui commandent chaque battement sont perturbés : palpitations, battements " +
              "irréguliers, impression que le cœur « saute » un battement."),
            A("MANQUE D'OXYGÈNE !", HeartAction.ManqueOxygene),
            T("Le cœur réclame toujours plus d'oxygène, alors que le **monoxyde de carbone** de la fumée en réduit l'apport. " +
              "Le muscle cardiaque souffre."),
            A("CHUTE DE TENSION !", HeartAction.ChuteTension),
            T("Les vaisseaux se dilatent, la **pression artérielle** chute : vertiges, malaise, risque de **perte de connaissance**."),
            A("ATTENTION : INTOXICATION AIGUË AU THC !", flash: true, duration: 4.5f),
            T("Une telle consommation expose à des effets intenses : **douleur dans la poitrine**, palpitations, anxiété, " +
              "panique, malaise. Dans l'heure qui suit la consommation de cannabis, le risque d'**infarctus** est " +
              "multiplié par près de cinq.", after: 5f),
            T("Notre moteur est désormais fortement perturbé."),
            A("ARRÊT CARDIAQUE !", HeartAction.ArretCardiaque, flash: true, duration: 6f),
            T("Dans de rares cas, une intoxication massive au THC peut aller jusqu'à l'**arrêt cardiaque**, " +
              "surtout chez les personnes dont le cœur est déjà fragile.", after: 5f),
            T("**Fin de simulation** : une exposition massive au THC peut entraîner une intoxication aiguë et nécessite " +
              "une vigilance médicale.", after: 6f),
        };
    }
}
