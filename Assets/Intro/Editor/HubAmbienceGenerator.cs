using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BrainVR.Intro.EditorTools
{
    /// <summary>
    /// Compose la musique d'ambiance du monde blanc (aucun son calme dans le projet) :
    /// nappe douce en ré majeur (4 accords qui se fondent lentement) + quelques notes de clochette avec écho.
    /// Boucle parfaite de <see cref="LoopSeconds"/> s : chaque fréquence fait un nombre entier de cycles sur la boucle,
    /// et les enveloppes / échos « s'enroulent » (fin = début).
    /// Le fichier est créé une seule fois : supprimer le .wav pour le recomposer.
    /// </summary>
    public static class HubAmbienceGenerator
    {
        public const string ClipPath = IntroSceneBuilder.IntroDir + "/Audio/Ambiance_monde_blanc.wav";
        const int Rate = 32000;
        const float LoopSeconds = 60f;

        // Accords (Hz) : Dmaj9 → Bm11 → Gmaj7 → A6sus — doux, sans tension
        static readonly float[][] Chords =
        {
            new[] { 73.42f, 146.83f, 220.00f, 277.18f, 329.63f, 369.99f }, // D2 D3 A3 C#4 E4 F#4
            new[] { 61.74f, 123.47f, 185.00f, 220.00f, 293.66f, 329.63f }, // B1 B2 F#3 A3 D4 E4
            new[] { 49.00f, 98.00f, 146.83f, 185.00f, 246.94f, 293.66f },  // G1 G2 D3 F#3 B3 D4
            new[] { 55.00f, 110.00f, 164.81f, 246.94f, 277.18f, 369.99f }, // A1 A2 E3 B3 C#4 F#4
        };
        // Pentatonique de ré (va avec tous les accords)
        static readonly float[] BellNotes = { 440.00f, 493.88f, 587.33f, 659.25f, 739.99f, 880.00f, 987.77f };

        [MenuItem("Tools/Intro VR/Recomposer la musique du monde blanc")]
        static void RegenerateFromMenu()
        {
            if (File.Exists(ClipPath)) AssetDatabase.DeleteAsset(ClipPath);
            var clip = GetOrCreate();
            Debug.Log("[Hub] Musique d'ambiance composée : " + ClipPath + (clip ? "" : " (échec)"));
        }

        public static AudioClip GetOrCreate()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (existing != null) return existing;

            IntroSceneBuilder.EnsureFolder(IntroSceneBuilder.IntroDir, "Audio");
            Compose(out var left, out var right);
            WriteWav(ClipPath, left, right);
            AssetDatabase.ImportAsset(ClipPath);
            if (AssetImporter.GetAtPath(ClipPath) is AudioImporter ai)
            {
                var s = ai.defaultSampleSettings;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                ai.defaultSampleSettings = s;
                ai.loadInBackground = true;
                ai.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        }

        static void Compose(out float[] left, out float[] right)
        {
            int n = Mathf.RoundToInt(Rate * LoopSeconds);
            left = new float[n];
            right = new float[n];
            double L = LoopSeconds;
            double T = L / Chords.Length;   // durée d'un accord
            const double X = 6.0;           // durée du fondu entre deux accords (s)
            var rnd = new System.Random(7);

            // --- Nappe ---
            int voices = Chords[0].Length;
            var breath = new int[Chords.Length, voices];
            var phase0 = new double[Chords.Length, voices];
            for (int c = 0; c < Chords.Length; c++)
                for (int v = 0; v < voices; v++)
                {
                    breath[c, v] = 2 + rnd.Next(5);               // respiration lente (cycles par boucle)
                    phase0[c, v] = rnd.NextDouble() * Math.PI * 2;
                }

            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Rate;
                int c = (int)(t / T) % Chords.Length;
                double u = t - c * T;
                // fondu à puissance constante, centré sur la frontière entre deux accords
                int c2 = -1; double w1 = 1, w2 = 0;
                if (u < X / 2) { double s = (u + X / 2) / X; w1 = Math.Sin(s * Math.PI / 2); w2 = Math.Cos(s * Math.PI / 2); c2 = (c + Chords.Length - 1) % Chords.Length; }
                else if (u > T - X / 2) { double s = (u - T + X / 2) / X; w1 = Math.Cos(s * Math.PI / 2); w2 = Math.Sin(s * Math.PI / 2); c2 = (c + 1) % Chords.Length; }

                double l = 0, r = 0;
                AddChord(c, w1, t, L, breath, phase0, ref l, ref r);
                if (c2 >= 0) AddChord(c2, w2, t, L, breath, phase0, ref l, ref r);
                left[i] = (float)l;
                right[i] = (float)r;
            }

            // --- Clochettes (rares, douces), puis écho qui s'enroule sur la boucle ---
            var bl = new float[n];
            var br = new float[n];
            double time = 1.5;
            while (time < L - 0.5)
            {
                float f = BellNotes[rnd.Next(BellNotes.Length)];
                double pan = 0.2 + rnd.NextDouble() * 0.6;
                double amp = 0.05 + rnd.NextDouble() * 0.035;
                AddBell(bl, br, time, f, amp, pan);
                if (rnd.NextDouble() < 0.35) // parfois une 2e note juste après
                    AddBell(bl, br, time + 0.45 + rnd.NextDouble() * 0.4, BellNotes[rnd.Next(BellNotes.Length)], amp * 0.7, 1 - pan);
                time += 3.5 + rnd.NextDouble() * 4.5;
            }
            // Écho ping-pong (circulaire : la fin de la boucle déborde au début)
            int[] delays = { (int)(0.43 * Rate), (int)(0.71 * Rate), (int)(1.13 * Rate) };
            float[] gains = { 0.35f, 0.25f, 0.18f };
            var el = (float[])bl.Clone();
            var er = (float[])br.Clone();
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < delays.Length; k++)
                {
                    int d = delays[k]; float g = gains[k] * (pass == 0 ? 1f : 0.4f);
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i - d + n) % n;
                        el[i] += g * br[j]; // croisé gauche/droite = ping-pong
                        er[i] += g * bl[j];
                    }
                }
            for (int i = 0; i < n; i++) { left[i] += el[i]; right[i] += er[i]; }

            // --- Normalisation (crête à 0,7) ---
            float peak = 1e-6f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(left[i]), Mathf.Abs(right[i]));
            float k2 = 0.7f / peak;
            for (int i = 0; i < n; i++) { left[i] *= k2; right[i] *= k2; }
        }

        static void AddChord(int c, double w, double t, double L, int[,] breath, double[,] phase0, ref double l, ref double r)
        {
            var notes = Chords[c];
            for (int v = 0; v < notes.Length; v++)
            {
                // fréquence arrondie à un nombre entier de cycles sur la boucle → pas de clic au bouclage
                double fl = Math.Round(notes[v] * L) / L;
                double fr = fl + 2.0 / L; // léger désaccord droite/gauche : largeur stéréo, battement très lent
                double a = w * 0.22 / (1.0 + notes[v] / 260.0);
                if (v == 0) a *= 0.8; // basse profonde, discrète
                a *= 0.72 + 0.28 * Math.Sin(2 * Math.PI * breath[c, v] * t / L + phase0[c, v]);
                l += a * Voice(2 * Math.PI * fl * t + phase0[c, v]);
                r += a * Voice(2 * Math.PI * fr * t + phase0[c, v] * 1.3);
            }
        }

        // Timbre doux : fondamentale + un peu d'harmoniques
        static double Voice(double ph) => Math.Sin(ph) + 0.22 * Math.Sin(2 * ph) + 0.06 * Math.Sin(3 * ph);

        static void AddBell(float[] bl, float[] br, double start, double f, double amp, double pan)
        {
            int n = bl.Length;
            int s0 = (int)(start * Rate);
            int len = (int)(7.0 * Rate);
            double gl = Math.Cos(pan * Math.PI / 2), gr = Math.Sin(pan * Math.PI / 2);
            for (int k = 0; k < len; k++)
            {
                double t = k / (double)Rate;
                double env = (1 - Math.Exp(-t / 0.006)) * Math.Exp(-t / 1.9);
                double ph = 2 * Math.PI * f * t;
                double v = env * (Math.Sin(ph) + 0.25 * Math.Sin(2.0 * ph) * Math.Exp(-t / 0.5) + 0.12 * Math.Sin(2.76 * ph) * Math.Exp(-t / 0.35));
                int i = (s0 + k) % n;
                bl[i] += (float)(amp * gl * v);
                br[i] += (float)(amp * gr * v);
            }
        }

        static void WriteWav(string path, float[] left, float[] right)
        {
            int n = left.Length;
            using var bw = new BinaryWriter(File.Create(path));
            int dataBytes = n * 2 * 2;
            bw.Write(new[] { 'R', 'I', 'F', 'F' }); bw.Write(36 + dataBytes);
            bw.Write(new[] { 'W', 'A', 'V', 'E' });
            bw.Write(new[] { 'f', 'm', 't', ' ' }); bw.Write(16); bw.Write((short)1); bw.Write((short)2);
            bw.Write(Rate); bw.Write(Rate * 4); bw.Write((short)4); bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' }); bw.Write(dataBytes);
            for (int i = 0; i < n; i++)
            {
                bw.Write((short)Mathf.Clamp(Mathf.RoundToInt(left[i] * 32767f), -32768, 32767));
                bw.Write((short)Mathf.Clamp(Mathf.RoundToInt(right[i] * 32767f), -32768, 32767));
            }
        }
    }
}
