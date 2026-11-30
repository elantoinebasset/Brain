# Coeur (Linda) — le THC et le cœur

Scène **`Coeur`** (`Scenes/Coeur.unity`), ouverte depuis le tableau « Cœur » du monde blanc.
Même fonctionnement que la scène Cerveau d'Antoine. `Assets/Brain/` et la scène Cerveau ne sont pas modifiés.

## Créer la scène
**Tools > Coeur VR > Créer la scène Coeur** (hors mode Play)
- copie depuis la scène Cerveau (sans la modifier) : état THC, panneau et séquence de textes, alerte,
  fondu, bloc « Consommer », jauge, post-process, lumière du joueur — placés par rapport au joueur
  comme dans le cerveau, références reconnectées automatiquement ;
- ajoute le cœur géant, son battement, le flux sanguin, les lumières, le scénario et les textes ;
- ajoute `Coeur` à la liste du build (après Cerveau) : le tableau « Cœur » devient cliquable.
→ Si Antoine modifie le panneau, le bloc ou l'alerte dans Cerveau, recréer la scène Coeur suffit pour les reprendre.

## Déroulé
1. Textes d'introduction (le cœur), le joueur est bloqué pendant la lecture (`IntroLock` d'Antoine).
2. **1re prise** (« Consommer », grip) : textes 49 mg, molécules de THC violettes qui se fixent sur le cœur,
   le cœur accélère (~70 → ~110 bpm).
3. Prises suivantes jusqu'à **490 mg** : séquence ALERTE — tachycardie (≥ 160 bpm), troubles du rythme
   (battements irréguliers), manque d'oxygène (le cœur s'assombrit), chute de tension (l'écran s'assombrit),
   intoxication aiguë.
4. Fin de simulation → fondu → retour au **MondeBlanc**.

Le battement est **visible** (contraction lub-dub), **audible** (son d'Antoine) et **ressenti** (vibration des manettes).

## Test sans casque (vue Game)
- **C** = consommer (+49 mg), **Espace** = texte suivant, **B** = cacher les textes

## Fichiers
- `Scripts/HeartBeat.cs` — battement : rythme selon le THC, contraction, lumières, son, vibration
- `Scripts/HeartScenario.cs` — scénario THC du cœur (textes 49 mg, séquence 490 mg, molécules, retour)
- `Editor/CoeurTexts.cs` — **tous les textes** (à modifier ici, puis recréer la scène)
- `Editor/CoeurSceneBuilder.cs` — construit la scène
- `Models/`, `Materials/` — modèle du cœur et matériaux · `CREDITS.md` — licence du modèle (CC BY-NC)

## Sources des textes
- Effets cardiovasculaires aigus du THC : tachycardie (+20 à 100 %, 2 à 3 h), vasodilatation,
  hypotension orthostatique, monoxyde de carbone de la fumée.
- Risque d'infarctus ×4,8 dans l'heure suivant la consommation : Mittleman et al., *Circulation*, 2001.
