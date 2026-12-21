using System.Collections.Generic;

namespace KingFightAutoClick
{
    /// <summary>
    /// Les cases où l'autoclick marche, dans un seul nombre : un bit par case (bit 0 = case 1). Il y en a toujours au moins une.
    /// Avec les 9, la case en main ne compte plus : autoclick normal, même si le logiciel se trompe de case.
    /// </summary>
    internal static class Cases
    {
        public const int Toutes = 0x1FF;
        public const int Defaut = 1; // case 1

        /// <summary>La case c (0 à 8) est-elle choisie ?</summary>
        public static bool Contient(int cases, int c)
        {
            return c >= 0 && c <= 8 && (cases & (1 << c)) != 0;
        }

        /// <summary>Allume ou éteint la case c (0 à 8). La dernière case allumée ne s'éteint pas.</summary>
        public static int Basculer(int cases, int c)
        {
            if (c < 0 || c > 8) return cases;
            int apres = cases ^ (1 << c);
            return apres == 0 ? cases : apres;
        }

        /// <summary>« 1, 3 » → cases 1 et 3 (« 1 » seul aussi : réglage d'avant la 1.1.0). 0 si le texte ne donne aucune case.</summary>
        public static int Lire(string texte)
        {
            int cases = 0;
            foreach (string m in texte.Split(','))
            {
                int n;
                if (int.TryParse(m.Trim(), out n) && n >= 1 && n <= 9) cases |= 1 << (n - 1);
            }
            return cases;
        }

        /// <summary>« 1, 3 ».</summary>
        public static string Texte(int cases)
        {
            List<string> t = new List<string>();
            for (int i = 0; i < 9; i++) if (Contient(cases, i)) t.Add((i + 1).ToString());
            return string.Join(", ", t.ToArray());
        }
    }
}
