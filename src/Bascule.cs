using System;
using System.Runtime.InteropServices;
using System.Text;

namespace KingFightAutoClick
{
    /// <summary>
    /// Touche qui active ou coupe l'autoclick quand Lunar est devant (choisie dans la fenêtre) : une touche du clavier (code virtuel
    /// Windows), un bouton de souris (2 = molette, 3 et 4 = boutons de côté) ou aucune. Inser par défaut.
    /// Lue par le fil des crochets à chaque touche : champs volatils.
    /// </summary>
    internal static class Bascule
    {
        public const int VkDefaut = 0x2D; // Inser
        public static volatile int Vk = VkDefaut;   // 0 = pas de touche du clavier
        public static volatile int Souris = 0;      // 0 = pas de bouton de souris

        public static bool Aucune
        {
            get { return Vk == 0 && Souris == 0; }
        }

        /// <summary>Forme enregistrée dans reglages.txt : « vk:45 », « souris:3 » ou « aucune ».</summary>
        public static string Texte()
        {
            if (Vk != 0) return "vk:" + Vk;
            if (Souris != 0) return "souris:" + Souris;
            return "aucune";
        }

        public static void Lire(string t)
        {
            int n;
            if (t == "aucune") { Vk = 0; Souris = 0; }
            else if (t.StartsWith("vk:", StringComparison.Ordinal) && int.TryParse(t.Substring(3), out n) && n > 0 && n < 256) { Vk = n; Souris = 0; }
            else if (t.StartsWith("souris:", StringComparison.Ordinal) && int.TryParse(t.Substring(7), out n) && n >= 2 && n <= 4) { Vk = 0; Souris = n; }
        }

        public static string Nom()
        {
            if (Vk != 0) return NomTouche((uint)Vk);
            if (Souris != 0) return NomBouton(Souris);
            return "aucune";
        }

        public static string NomBouton(int b)
        {
            return b == 2 ? "Clic molette" : b == 3 ? "Souris 4" : b == 4 ? "Souris 5" : "Souris " + (b + 1);
        }

        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetKeyNameText(int lParam, StringBuilder sb, int n);

        // touches « étendues » : sans ce bit, Windows donnerait le nom de la touche du pavé numérique (Inser → « 0 (pavé num.) »)
        private static readonly uint[] etendues = { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x6F, 0x90, 0xA3, 0xA5, 0x5B, 0x5C, 0x5D, 0x2C };

        /// <summary>Nom de la touche dans la langue du clavier de Windows (« INSER », « F8 », « C »…).</summary>
        public static string NomTouche(uint vk)
        {
            try
            {
                uint scan = MapVirtualKey(vk, 0);
                if (scan != 0)
                {
                    int lParam = (int)(scan << 16);
                    if (Array.IndexOf(etendues, vk) >= 0) lParam |= 1 << 24;
                    StringBuilder sb = new StringBuilder(64);
                    if (GetKeyNameText(lParam, sb, sb.Capacity) > 0) return sb.ToString();
                }
            }
            catch (Exception) { }
            return "touche " + vk;
        }

        /// <summary>
        /// Pourquoi cette touche ne peut pas servir (null si elle peut) : Échap annule le choix, les clics gauche et droit et les
        /// touches de la barre du jeu sont déjà pris.
        /// </summary>
        public static string Refus(int vk, int souris, Barre barre)
        {
            int[] codes = barre.Codes;
            if (vk != 0)
            {
                int code = Lwjgl.DepuisVk((uint)vk, false);
                for (int i = 0; i < 9; i++) if (code != 0 && codes[i] == code) return "c'est la touche de ta case " + (i + 1);
                return null;
            }
            if (souris == 0 || souris == 1) return "les clics gauche et droit servent au jeu";
            for (int i = 0; i < 9; i++) if (codes[i] == -100 + souris) return "c'est le bouton de ta case " + (i + 1);
            return null;
        }
    }
}
