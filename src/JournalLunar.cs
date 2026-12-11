using System;
using System.IO;
using System.Text;

namespace KingFightAutoClick
{
    /// <summary>
    /// Lit le journal du jeu Lunar (profiles\&lt;version&gt;\logs\latest.log) pour savoir à quel serveur le joueur s'est connecté en
    /// dernier. Seules trois sortes de lignes sont regardées :
    ///   « Connecting to play.kingfight.fr, 25565 »          → serveur et port
    ///   « Starting integrated minecraft server … »          → partie solo
    ///   « Stopping! »                                       → jeu fermé
    /// Le reste du journal (chat compris) est ignoré et rien n'est envoyé nulle part.
    /// </summary>
    internal sealed class JournalLunar
    {
        private string fichier = "";
        private long position;
        private DateTime derniereRecherche = DateTime.MinValue;
        private readonly string racine;

        public JournalLunar() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".lunarclient")) { }

        public JournalLunar(string racine)
        {
            this.racine = racine;
        }

        /// <summary>Dernier serveur (null : aucun, « (solo) » : partie solo).</summary>
        public string Hote { get; private set; }
        public int Port { get; private set; }

        /// <summary>Journal lu en ce moment (vide si Lunar n'a pas de journal).</summary>
        public string Fichier
        {
            get { return fichier; }
        }

        /// <summary>Dossier du jeu (celui du journal), où se trouve options.txt.</summary>
        public string DossierJeu
        {
            get { return fichier.Length == 0 ? "" : Path.GetDirectoryName(Path.GetDirectoryName(fichier)); }
        }

        public static bool EstKingFight(string hote)
        {
            if (string.IsNullOrEmpty(hote)) return false;
            string h = hote.Trim().TrimEnd('.').ToLowerInvariant();
            return h == "kingfight.fr" || h.EndsWith(".kingfight.fr", StringComparison.Ordinal);
        }

        /// <summary>Lit ce qui a été ajouté au journal depuis la dernière fois. Renvoie true si le serveur a changé.</summary>
        public bool Lire()
        {
            string avantHote = Hote;
            int avantPort = Port;
            if ((DateTime.UtcNow - derniereRecherche).TotalSeconds >= 5 || fichier.Length == 0)
            {
                derniereRecherche = DateTime.UtcNow;
                string f = Chercher();
                if (f != fichier)
                {
                    fichier = f;
                    position = 0;
                    Hote = null;
                    Port = 0;
                }
            }
            if (fichier.Length > 0) LireFichier();
            return avantHote != Hote || avantPort != Port;
        }

        /// <summary>Le latest.log de Lunar écrit le plus récemment (le jeu en cours).</summary>
        private string Chercher()
        {
            string meilleur = "";
            DateTime date = DateTime.MinValue;
            try
            {
                string profils = Path.Combine(racine, "profiles");
                if (Directory.Exists(profils))
                {
                    foreach (string d in Directory.GetDirectories(profils)) Comparer(Path.Combine(d, "logs", "latest.log"), ref meilleur, ref date);
                }
                // anciennes versions de Lunar
                Comparer(Path.Combine(racine, "offline", "multiver", "logs", "latest.log"), ref meilleur, ref date);
                Comparer(Path.Combine(racine, "offline", "1.8", "logs", "latest.log"), ref meilleur, ref date);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return meilleur;
        }

        private static void Comparer(string f, ref string meilleur, ref DateTime date)
        {
            try
            {
                if (!File.Exists(f)) return;
                DateTime d = File.GetLastWriteTimeUtc(f);
                if (d > date) { date = d; meilleur = f; }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void LireFichier()
        {
            try
            {
                using (FileStream fs = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long longueur = fs.Length;
                    if (longueur < position)
                    {
                        // nouveau journal (le jeu a redémarré)
                        position = 0;
                        Hote = null;
                        Port = 0;
                    }
                    if (longueur == position) return;
                    fs.Seek(position, SeekOrigin.Begin);
                    byte[] octets = new byte[(int)Math.Min(longueur - position, 8 * 1024 * 1024)];
                    int lus = 0;
                    while (lus < octets.Length)
                    {
                        int n = fs.Read(octets, lus, octets.Length - lus);
                        if (n <= 0) break;
                        lus += n;
                    }
                    if (lus <= 0) return;
                    // seulement les lignes complètes
                    int fin = Array.LastIndexOf(octets, (byte)'\n', lus - 1);
                    if (fin < 0) return;
                    string texte = Encoding.UTF8.GetString(octets, 0, fin + 1);
                    position += fin + 1;
                    foreach (string l in texte.Split('\n')) Ligne(l.TrimEnd('\r'));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal void Ligne(string l)
        {
            const string connexion = "]: Connecting to ";
            int i = l.IndexOf(connexion, StringComparison.Ordinal);
            if (i >= 0)
            {
                string reste = l.Substring(i + connexion.Length).Trim();
                int virgule = reste.LastIndexOf(',');
                int port;
                if (virgule > 0 && int.TryParse(reste.Substring(virgule + 1).Trim(), out port))
                {
                    Hote = reste.Substring(0, virgule).Trim();
                    Port = port;
                }
                return;
            }
            if (l.IndexOf("]: Starting integrated minecraft server", StringComparison.Ordinal) >= 0)
            {
                Hote = "(solo)";
                Port = 0;
                return;
            }
            if (l.EndsWith("]: Stopping!", StringComparison.Ordinal))
            {
                Hote = null;
                Port = 0;
            }
        }
    }
}
