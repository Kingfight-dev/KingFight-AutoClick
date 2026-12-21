using System;
using System.Threading;
using System.Windows.Forms;

namespace KingFightAutoClick
{
    /// <summary>Assemble les morceaux : état, case en main, moteur, fil des clics, crochets.</summary>
    internal sealed class Appli
    {
        public const string Version = "1.1.0";

        public readonly Barre Barre = new Barre();
        public readonly Moteur Moteur = new Moteur();
        public readonly Etat Etat;
        public readonly Executeur Executeur;
        public readonly Crochets Crochets;

        /// <summary>L'autoclick vient d'être activé ou coupé (touche Inser ou écran), sur le fil qui l'a fait.</summary>
        public event Action Basculee;

        public Appli()
        {
            Etat = new Etat(Barre);
            Executeur = new Executeur(Moteur, delegate { return Etat.Pret; });
            Crochets = new Crochets(Moteur, Executeur, Etat, Barre, delegate { Activer(!Etat.Actif); });
        }

        public string Demarrer()
        {
            Reglages.Charger();
            Etat.Actif = Reglages.Actif;
            Etat.Cibles = Reglages.Cibles;
            Journal.Ecrire("KingFight AutoClick " + Version + " démarré : cases " + Cases.Texte(Reglages.Cibles) + ", " + (Reglages.Actif ? "activé" : "coupé")
                           + ", touche marche/arrêt " + Bascule.Nom() + ", Windows " + Environment.OSVersion.Version + (Environment.Is64BitProcess ? " 64 bits" : " 32 bits"));
            Etat.Demarrer();
            Executeur.Demarrer();
            ThreadPool.QueueUserWorkItem(delegate { Rafales(); });
            if (!Crochets.Demarrer())
            {
                Journal.Ecrire("ERREUR : " + Crochets.Erreur);
                return Crochets.Erreur;
            }
            return null;
        }

        public void Arreter()
        {
            arret = true;
            Crochets.Arreter();
            Executeur.Arreter();
            Etat.Arreter();
            Journal.Ecrire("Arrêté");
        }

        private volatile bool arret;

        /// <summary>
        /// Chaque rafale terminée va dans le journal (aide en cas de souci : nombre de clics et durée). Le logiciel n'écrit
        /// nulle part le nombre de CPS.
        /// </summary>
        private void Rafales()
        {
            while (!arret)
            {
                int clics;
                double duree;
                if (Moteur.RafaleTerminee(out clics, out duree) && clics > 1 && duree > 0)
                    Journal.Ecrire("Rafale : " + clics + " clics, " + (duree / 1000.0).ToString("0.000") + " s du 1er au dernier");
                Thread.Sleep(100);
            }
        }

        public void Activer(bool oui)
        {
            Etat.Actif = oui;
            Reglages.Actif = oui;
            Reglages.Enregistrer();
            Journal.Ecrire(oui ? "Autoclick activé" : "Autoclick coupé");
            Action a = Basculee;
            if (a != null) a();
        }

        /// <summary>Allume ou éteint une case (0 à 8).</summary>
        public void BasculerCase(int c)
        {
            ChoisirCases(Cases.Basculer(Etat.Cibles, c));
        }

        private int avantToutes = Cases.Defaut;

        /// <summary>Choisit les 9 cases ; si elles le sont déjà, revient au choix d'avant.</summary>
        public void BasculerToutes()
        {
            if (Etat.Cibles == Cases.Toutes)
            {
                ChoisirCases(avantToutes);
                return;
            }
            avantToutes = Etat.Cibles;
            ChoisirCases(Cases.Toutes);
        }

        private void ChoisirCases(int cases)
        {
            if (cases == Etat.Cibles) return;
            Etat.Cibles = cases;
            Reglages.Cibles = cases;
            Reglages.Enregistrer();
            Journal.Ecrire("Cases choisies : " + Cases.Texte(cases));
        }
    }

    internal static class Programme
    {
        /// <summary>
        /// « KingFightAutoClick.exe --diagnostic [fichier] » : sans fenêtre, sans crochet ni clic. Regarde 3 s ce que le logiciel voit
        /// (Lunar, journal, serveur, connexion, touches) et l'écrit dans le fichier. Pour aider un joueur dont l'autoclick ne marche pas.
        /// </summary>
        private static void Diagnostic(string fichier)
        {
            Barre barre = new Barre();
            Etat etat = new Etat(barre);
            etat.Demarrer();
            Thread.Sleep(3000);
            string[] lignes =
            {
                "KingFight AutoClick " + Appli.Version + " : diagnostic du " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                "Lunar Client ouvert : " + (etat.LunarOuvert ? "oui" : "non"),
                "Lunar au premier plan : " + (etat.LunarDevant ? "oui" : "non") + ", en jeu (curseur invisible) : " + (etat.EnJeu ? "oui" : "non"),
                "Dernier serveur du journal : " + (etat.Serveur.Length == 0 ? "aucun" : etat.Serveur),
                "Connexion ouverte à ce serveur : " + (etat.Connecte ? "oui" : "non") + " → KingFight : " + (etat.KingFight ? "oui" : "non"),
                "Touches de la barre : " + (etat.Touches.Length == 0 ? "options.txt pas lu (1 à 9 par défaut)" : etat.Touches),
            };
            etat.Arreter();
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(fichier)));
                System.IO.File.WriteAllLines(fichier, lignes, System.Text.Encoding.UTF8);
            }
            catch (Exception) { }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length >= 1 && args[0] == "--diagnostic")
            {
                Diagnostic(args.Length >= 2 ? args[1] : System.IO.Path.Combine(Reglages.Dossier, "diagnostic.txt"));
                return;
            }
            bool seul;
            using (Mutex m = new Mutex(true, "Local\\KingFightAutoClick", out seul))
            {
                if (!seul)
                {
                    MessageBox.Show("KingFight AutoClick est déjà ouvert.", "KingFight AutoClick", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Appli app = new Appli();
                AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
                {
                    Journal.Ecrire("ERREUR : " + e.ExceptionObject);
                    try { app.Executeur.Arreter(); } catch (Exception) { }
                };
                string erreur = app.Demarrer();
                if (erreur != null)
                    MessageBox.Show("Windows a refusé l'accès à la souris : " + erreur + ".", "KingFight AutoClick", MessageBoxButtons.OK, MessageBoxIcon.Error);
                try
                {
                    Application.Run(new FenetrePrincipale(app));
                }
                finally
                {
                    app.Arreter();
                }
            }
        }
    }
}
