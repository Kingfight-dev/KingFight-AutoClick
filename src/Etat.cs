using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;

namespace KingFightAutoClick
{
    /// <summary>
    /// Surveille, toutes les 10 ms, si les clics automatiques ont le droit de partir :
    ///   - la fenêtre au premier plan est celle de Lunar Client (fenêtre LWJGL d'un java lancé depuis .lunarclient) ;
    ///   - le joueur est en jeu, pas dans un menu (curseur transparent) ;
    ///   - le dernier serveur du journal de Lunar est KingFight et le jeu y est encore connecté (toutes les secondes) ;
    ///   - la case en main est une des cases choisies.
    /// Les crochets et le fil des clics lisent ces valeurs sans attendre.
    /// </summary>
    internal sealed class Etat
    {
        private readonly Barre barre;
        private readonly JournalLunar journal = new JournalLunar();
        private Thread fil;
        private volatile bool fin;

        public volatile bool Actif = true;
        public volatile int Cibles = Cases.Defaut; // cases choisies, voir Cases

        public volatile bool LunarDevant, CurseurInvisible, KingFight, Connecte, LunarOuvert;
        public volatile string Serveur = "";
        public volatile string Touches = "";
        public IntPtr FenetreJeu = IntPtr.Zero;
        private volatile uint pidJeu;

        private IntPtr derniereFenetre = new IntPtr(-1);
        private bool derniereEstLunar;
        private readonly HashSet<uint> pidsVus = new HashSet<uint>();
        private readonly HashSet<IntPtr> curseursVus = new HashSet<IntPtr>();

        public Etat(Barre barre)
        {
            this.barre = barre;
        }

        public bool EnJeu
        {
            get { return LunarDevant && CurseurInvisible; }
        }

        public bool PretSaufCase
        {
            get { return Actif && EnJeu && KingFight; }
        }

        public bool Pret
        {
            get { return Actif && EnJeu && KingFight && Cases.Contient(Cibles, barre.Case); }
        }

        public void Demarrer()
        {
            fil = new Thread(Boucle);
            fil.IsBackground = true;
            fil.Priority = ThreadPriority.AboveNormal;
            fil.Name = "surveillance";
            fil.Start();
        }

        public void Arreter()
        {
            fin = true;
            if (fil != null) fil.Join(500);
        }

        private void Boucle()
        {
            long tour = 0;
            bool avantEnJeu = false, avantKf = false, avantCo = false;
            while (!fin)
            {
                try
                {
                    Fenetre();
                    if (tour % 50 == 0) Journal500ms();
                    if (tour % 100 == 0) Connexion1s();
                    if (tour % 200 == 0) ChercherLunar();
                    bool ej = EnJeu;
                    if (ej != avantEnJeu && LunarDevant) Journal.Ecrire(ej ? "En jeu (curseur transparent)" : "Dans un menu (curseur visible)");
                    avantEnJeu = ej;
                    if (KingFight != avantKf || Connecte != avantCo)
                        Journal.Ecrire("Serveur « " + Serveur + " » : " + (JournalLunar.EstKingFight(journal.Hote) ? "KingFight" : "pas KingFight")
                                       + ", connexion " + (Connecte ? "ouverte" : "fermée") + " → autoclick " + (KingFight ? "permis" : "coupé"));
                    avantKf = KingFight;
                    avantCo = Connecte;
                }
                catch (Exception e)
                {
                    Journal.Ecrire("Erreur de surveillance : " + e.Message);
                }
                tour++;
                Thread.Sleep(10);
            }
        }

        private void Fenetre()
        {
            IntPtr fg = Natif.GetForegroundWindow();
            if (fg != derniereFenetre)
            {
                derniereFenetre = fg;
                uint pid;
                Natif.GetWindowThreadProcessId(fg, out pid);
                derniereEstLunar = fg != IntPtr.Zero && EstLunar(fg, pid);
                if (derniereEstLunar)
                {
                    FenetreJeu = fg;
                    pidJeu = pid;
                }
            }
            bool lunar = derniereEstLunar && !Natif.IsIconic(fg);
            bool invisible = false;
            if (lunar)
            {
                IntPtr h;
                invisible = Curseur.Invisible(out h);
                if (curseursVus.Count < 40 && curseursVus.Add(h))
                    Journal.Ecrire("Curseur 0x" + h.ToInt64().ToString("X") + " : " + (invisible ? "invisible (en jeu)" : "visible (menu)"));
            }
            CurseurInvisible = invisible;
            LunarDevant = lunar;
        }

        private bool EstLunar(IntPtr h, uint pid)
        {
            string classe = Natif.Classe(h);
            if (classe != "LWJGL" && !classe.StartsWith("GLFW", StringComparison.Ordinal)) return false;
            string chemin = Natif.CheminProcessus(pid);
            string nom = Path.GetFileName(chemin).ToLowerInvariant();
            if (nom != "javaw.exe" && nom != "java.exe") return false;
            string titre = Natif.Titre(h);
            bool lunar = chemin.ToLowerInvariant().Contains("lunarclient") || titre.StartsWith("Lunar Client", StringComparison.Ordinal);
            if (lunar && pidsVus.Add(pid)) Journal.Ecrire("Lunar Client trouvé : « " + titre + " » (processus " + pid + ", fenêtre " + classe + ")");
            return lunar;
        }

        private void Journal500ms()
        {
            if (journal.Lire())
            {
                string h = journal.Hote;
                Serveur = h == null ? "" : (h == "(solo)" ? "partie solo" : h + ":" + journal.Port);
                Journal.Ecrire("Journal de Lunar (" + journal.Fichier + ") : dernier serveur « " + (h ?? "aucun") + " »" + (h != null && h != "(solo)" ? ", port " + journal.Port : ""));
            }
            if (journal.DossierJeu.Length > 0 && barre.ChargerOptions(Path.Combine(journal.DossierJeu, "options.txt")))
            {
                Touches = barre.TexteTouches();
                Journal.Ecrire("Touches de la barre (" + Path.Combine(journal.DossierJeu, "options.txt") + ") : " + Touches);
            }
        }

        private void Connexion1s()
        {
            string h = journal.Hote;
            bool kf = JournalLunar.EstKingFight(h);
            bool co = false;
            uint pid = pidJeu;
            // « KingFight » vient du journal (chaque connexion à un serveur y écrit une ligne « Connecting to ») ; ici on vérifie
            // seulement que le jeu est encore connecté sur ce port (pas revenu au menu ou en solo). Les adresses IP ne servent à
            // rien : celles de l'anti-DDoS de play.kingfight.fr sont partagées avec d'autres serveurs.
            if (kf && pid != 0) co = Connexion.Ouverte(pid, journal.Port, aucuneAdresse);
            Connecte = co;
            KingFight = kf && co;
        }

        private static readonly List<IPAddress> aucuneAdresse = new List<IPAddress>();

        /// <summary>Lunar est-il lancé (même en arrière-plan) ? Sert à l'écran et à suivre sa connexion avant d'y retourner.</summary>
        private void ChercherLunar()
        {
            uint pid = pidJeu;
            if (pid != 0 && Natif.Vivant(pid))
            {
                LunarOuvert = true;
                return;
            }
            pidJeu = 0;
            bool trouve = false;
            foreach (string nom in new string[] { "javaw", "java" })
            {
                foreach (Process p in Process.GetProcessesByName(nom))
                {
                    try
                    {
                        if (trouve || p.MainWindowHandle == IntPtr.Zero) continue;
                        uint id = (uint)p.Id;
                        if (!Natif.CheminProcessus(id).ToLowerInvariant().Contains("lunarclient")) continue;
                        pidJeu = id;
                        FenetreJeu = p.MainWindowHandle;
                        trouve = true;
                        if (pidsVus.Add(id)) Journal.Ecrire("Lunar Client trouvé en arrière-plan : « " + p.MainWindowTitle + " » (processus " + id + ")");
                    }
                    catch (Exception) { }
                    finally { p.Dispose(); }
                }
            }
            LunarOuvert = trouve;
        }
    }
}
