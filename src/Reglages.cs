using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KingFightAutoClick
{
    /// <summary>Réglages du joueur (%APPDATA%\KingFightAutoClick\reglages.txt) et journal de diagnostic (journal.txt, même dossier).</summary>
    internal static class Reglages
    {
        public static readonly string Dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KingFightAutoClick");
        private static string Fichier { get { return Path.Combine(Dossier, "reglages.txt"); } }

        public static int Cibles = Cases.Defaut; // cases choisies, voir Cases
        public static bool Actif = true;
        public static bool Repere = true;

        public static void Charger()
        {
            try
            {
                if (!File.Exists(Fichier)) return;
                foreach (string l in File.ReadAllLines(Fichier, Encoding.UTF8))
                {
                    int i = l.IndexOf('=');
                    if (i <= 0) continue;
                    string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                    int n;
                    if ((k == "cases" || k == "case") && (n = Cases.Lire(v)) != 0) Cibles = n; // « case » : avant la 1.1.0
                    else if (k == "actif") Actif = v != "0";
                    else if (k == "repere") Repere = v != "0";
                    else if (k == "bascule") Bascule.Lire(v);
                }
            }
            catch (Exception) { /* réglages par défaut */ }
        }

        public static void Enregistrer()
        {
            try
            {
                Directory.CreateDirectory(Dossier);
                File.WriteAllLines(Fichier, new string[]
                {
                    "cases=" + Cases.Texte(Cibles),
                    "actif=" + (Actif ? 1 : 0),
                    "repere=" + (Repere ? 1 : 0),
                    "bascule=" + Bascule.Texte()
                }, Encoding.UTF8);
            }
            catch (Exception) { /* tant pis */ }
        }
    }

    internal static class Journal
    {
        private static readonly object verrou = new object();
        private static string Fichier { get { return Path.Combine(Reglages.Dossier, "journal.txt"); } }

        public static void Ecrire(string texte)
        {
            lock (verrou)
            {
                try
                {
                    Directory.CreateDirectory(Reglages.Dossier);
                    FileInfo f = new FileInfo(Fichier);
                    if (f.Exists && f.Length > 512 * 1024)
                    {
                        string ancien = Path.Combine(Reglages.Dossier, "journal.ancien.txt");
                        if (File.Exists(ancien)) File.Delete(ancien);
                        File.Move(Fichier, ancien);
                    }
                    File.AppendAllText(Fichier, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + texte + Environment.NewLine, Encoding.UTF8);
                }
                catch (Exception) { /* le journal ne doit jamais gêner */ }
            }
        }
    }
}
