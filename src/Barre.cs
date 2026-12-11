using System;
using System.Collections.Generic;
using System.IO;

namespace KingFightAutoClick
{
    /// <summary>
    /// Suit la case de la barre que le joueur a en main, comme le jeu 1.8 : touches de la barre (lues dans son options.txt), boutons
    /// de souris attribués à une case, molette (vers le haut = case précédente). Le logiciel ne lit rien dans la mémoire du jeu : s'il se
    /// trompe (le serveur change la case en arrivant sur un autre serveur, par exemple), appuyer sur la touche de la case le recale.
    /// </summary>
    internal sealed class Barre
    {
        private volatile int caseEnMain; // 0 à 8
        private volatile int[] codes = Defaut();
        private string fichierLu = "";
        private DateTime dateLue = DateTime.MinValue;

        /// <summary>Changement de case (fil des crochets).</summary>
        public event Action Changee;

        public int Case
        {
            get { return caseEnMain; }
        }

        public int[] Codes
        {
            get { return (int[])codes.Clone(); }
        }

        public void Fixer(int c)
        {
            if (c < 0 || c > 8) return;
            if (caseEnMain == c) return;
            caseEnMain = c;
            Action a = Changee;
            if (a != null) a();
        }

        private static int[] Defaut()
        {
            return new int[] { 2, 3, 4, 5, 6, 7, 8, 9, 10 }; // KEY_1 à KEY_9 de LWJGL
        }

        /// <summary>Touche appuyée en jeu (code virtuel Windows). Renvoie true si c'est une touche de la barre.</summary>
        public bool Touche(uint vk, bool etendue)
        {
            int code = Lwjgl.DepuisVk(vk, etendue);
            if (code == 0) return false;
            int[] c = codes;
            // le jeu parcourt les cases de 1 à 9 et garde la dernière qui correspond
            int trouve = -1;
            for (int i = 0; i < 9; i++) if (c[i] == code) trouve = i;
            if (trouve < 0) return false;
            Fixer(trouve);
            return true;
        }

        /// <summary>Bouton de souris appuyé en jeu (0 gauche, 1 droit, 2 milieu, 3 et 4 boutons de côté).</summary>
        public bool BoutonSouris(int bouton)
        {
            int code = -100 + bouton;
            int[] c = codes;
            int trouve = -1;
            for (int i = 0; i < 9; i++) if (c[i] == code) trouve = i;
            if (trouve < 0) return false;
            Fixer(trouve);
            return true;
        }

        /// <summary>Un cran de molette en jeu : comme InventoryPlayer.changeCurrentItem de la 1.8.</summary>
        public void Molette(int delta)
        {
            if (delta == 0) return;
            int c = caseEnMain;
            Fixer(delta > 0 ? (c + 8) % 9 : (c + 1) % 9);
        }

        /// <summary>Lit les touches de la barre dans options.txt (relu seulement s'il a changé). Renvoie true si quelque chose a changé.</summary>
        public bool ChargerOptions(string fichier)
        {
            try
            {
                if (string.IsNullOrEmpty(fichier) || !File.Exists(fichier)) return false;
                DateTime d = File.GetLastWriteTimeUtc(fichier);
                if (fichier == fichierLu && d == dateLue) return false;
                fichierLu = fichier;
                dateLue = d;
                int[] lus = Defaut();
                using (FileStream fs = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader r = new StreamReader(fs))
                {
                    string l;
                    while ((l = r.ReadLine()) != null) LireLigne(l, lus);
                }
                codes = lus;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static void LireLigne(string l, int[] lus)
        {
            const string debut = "key_key.hotbar.";
            if (!l.StartsWith(debut, StringComparison.Ordinal)) return;
            int deuxPoints = l.IndexOf(':');
            if (deuxPoints < 0) return;
            int n, code;
            if (!int.TryParse(l.Substring(debut.Length, deuxPoints - debut.Length), out n)) return;
            if (!int.TryParse(l.Substring(deuxPoints + 1).Trim(), out code)) return;
            if (n >= 1 && n <= 9) lus[n - 1] = code;
        }

        /// <summary>Texte des touches pour l'écran : « 1 2 3 4 5 6 7 C V ».</summary>
        public string TexteTouches()
        {
            int[] c = codes;
            List<string> t = new List<string>();
            for (int i = 0; i < 9; i++) t.Add(Lwjgl.Nom(c[i]));
            return string.Join(" ", t.ToArray());
        }
    }

    /// <summary>
    /// Codes de touches de LWJGL 2 (ceux d'options.txt en 1.8). Sous Windows, LWJGL 2 les tire du code VIRTUEL de la touche
    /// (org.lwjgl.opengl.WindowsKeycodes) : sur un clavier AZERTY, la touche « &amp; 1 » donne bien KEY_1 et la touche A donne KEY_A.
    /// </summary>
    internal static class Lwjgl
    {
        private static readonly Dictionary<uint, int> table = Construire();

        private static Dictionary<uint, int> Construire()
        {
            Dictionary<uint, int> t = new Dictionary<uint, int>();
            t[0x1B] = 1; // Échap
            for (uint i = 1; i <= 9; i++) t[0x30 + i] = (int)(1 + i); // 1..9 → 2..10
            t[0x30] = 11; // 0
            t[0xBD] = 12; t[0xBB] = 13; t[0x08] = 14; t[0x09] = 15;
            string ligne1 = "QWERTYUIOP";
            for (int i = 0; i < ligne1.Length; i++) t[ligne1[i]] = 16 + i;
            t[0xDB] = 26; t[0xDD] = 27; t[0x0D] = 28; t[0xA2] = 29;
            string ligne2 = "ASDFGHJKL";
            for (int i = 0; i < ligne2.Length; i++) t[ligne2[i]] = 30 + i;
            t[0xBA] = 39; t[0xDE] = 40; t[0xC0] = 41; t[0xA0] = 42; t[0xDC] = 43;
            string ligne3 = "ZXCVBNM";
            for (int i = 0; i < ligne3.Length; i++) t[ligne3[i]] = 44 + i;
            t[0xBC] = 51; t[0xBE] = 52; t[0xBF] = 53; t[0xA1] = 54; t[0x6A] = 55; t[0xA4] = 56; t[0x20] = 57; t[0x14] = 58;
            for (uint i = 0; i < 10; i++) t[0x70 + i] = 59 + (int)i; // F1..F10
            t[0x90] = 69; t[0x91] = 70;
            t[0x67] = 71; t[0x68] = 72; t[0x69] = 73; t[0x6D] = 74; t[0x64] = 75; t[0x65] = 76; t[0x66] = 77; t[0x6B] = 78;
            t[0x61] = 79; t[0x62] = 80; t[0x63] = 81; t[0x60] = 82; t[0x6E] = 83;
            t[0x7A] = 87; t[0x7B] = 88; // F11, F12
            t[0x7C] = 100; t[0x7D] = 101; t[0x7E] = 102; t[0x7F] = 103; t[0x80] = 104; t[0x81] = 105; t[0x82] = 113; // F13..F19
            t[0xA3] = 157; t[0x6C] = 179; t[0x6F] = 181; t[0x2C] = 183; t[0xA5] = 184; t[0x13] = 197;
            t[0x24] = 199; t[0x26] = 200; t[0x21] = 201; t[0x25] = 203; t[0x27] = 205; t[0x23] = 207; t[0x28] = 208; t[0x22] = 209;
            t[0x2D] = 210; t[0x2E] = 211; t[0x5B] = 219; t[0x5C] = 220; t[0x5D] = 221; t[0x5F] = 223;
            return t;
        }

        public static int DepuisVk(uint vk, bool etendue)
        {
            if (vk == 0x0D && etendue) return 156; // Entrée du pavé numérique
            int code;
            return table.TryGetValue(vk, out code) ? code : 0;
        }

        public static string Nom(int code)
        {
            if (code >= 2 && code <= 10) return (code - 1).ToString();
            if (code == 11) return "0";
            if (code == -100) return "Clic G";
            if (code == -99) return "Clic D";
            if (code == -98) return "Clic M";
            if (code == -97) return "Souris 4";
            if (code == -96) return "Souris 5";
            foreach (KeyValuePair<uint, int> p in table)
            {
                if (p.Value != code) continue;
                if (p.Key >= 'A' && p.Key <= 'Z') return ((char)p.Key).ToString();
                if (p.Key >= 0x70 && p.Key <= 0x82) return "F" + (p.Key - 0x6F);
                if (p.Key >= 0x60 && p.Key <= 0x69) return "Pavé " + (p.Key - 0x60);
            }
            return "#" + code;
        }
    }
}
