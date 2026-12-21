using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace KingFightAutoClick
{
    /// <summary>
    /// Essais automatiques. Aucun ne bouge la souris ni n'injecte de clic dans Windows : le moteur tourne avec une fausse horloge ou
    /// un faux injecteur, les curseurs sont créés en mémoire sans être affichés, la connexion est une connexion locale.
    /// </summary>
    internal static class Essais
    {
        private static int ok, ko;

        private static void Verifier(bool condition, string nom)
        {
            if (condition) ok++; else ko++;
            Console.WriteLine((condition ? "  OK   " : "  ÉCHEC ") + nom);
        }

        [STAThread]
        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (args.Length == 2 && args[0] == "apercu") return Apercu(args[1]);
            Console.WriteLine("Moteur (fausse horloge)");
            Tenu10s();
            ClicCourt();
            CaseChangee();
            DejaTenuPuisPret();
            Gel();
            RelacheAuMilieu();
            NonPret();
            Console.WriteLine("Fil des clics (vraie horloge, faux injecteur)");
            TempsReel(5000);
            Console.WriteLine("Case en main");
            BarreOptions(args.Length > 0 ? args[0] : null);
            Console.WriteLine("Cases choisies");
            CasesChoisies();
            Console.WriteLine("Touche marche/arrêt");
            Touches();
            Console.WriteLine("Journal de Lunar");
            JournalLignes();
            JournalFichier(args.Length > 1 ? args[1] : null);
            Console.WriteLine("Curseur (en mémoire)");
            Curseurs();
            Console.WriteLine("Connexion TCP (locale)");
            ConnexionLocale();
            Console.WriteLine();
            Console.WriteLine(ok + " réussis, " + ko + " échoués");
            return ko == 0 ? 0 : 1;
        }

        // ---------- aperçu de la fenêtre (dessinée hors de l'écran, rien n'est démarré) ----------

        [STAThread]
        private static int Apercu(string dossier)
        {
            System.Windows.Forms.Application.EnableVisualStyles();
            Directory.CreateDirectory(dossier);
            string[] noms = { "fenetre-pret.png", "fenetre-sans-lunar.png" };
            for (int cas = 0; cas < 2; cas++)
            {
                Appli app = new Appli();
                if (cas == 0)
                {
                    app.Etat.LunarOuvert = true;
                    app.Etat.KingFight = true;
                    app.Etat.Connecte = true;
                    app.Etat.Serveur = "play.kingfight.fr:25565";
                    app.Etat.Touches = "1 2 3 4 5 6 7 C V";
                    app.Barre.Fixer(2);
                }
                FenetrePrincipale f = new FenetrePrincipale(app);
                f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                f.Location = new System.Drawing.Point(-8000, -8000);
                f.ShowInTaskbar = false;
                f.Show();
                System.Windows.Forms.Application.DoEvents();
                using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, f.Width, f.Height));
                    b.Save(Path.Combine(dossier, noms[cas]));
                }
                f.Close();
            }
            Repere r = new Repere();
            r.Location = new System.Drawing.Point(-8000, -8000);
            string[] textes = { "AutoClick ● actif", "AutoClick ○ case 3" };
            for (int i = 0; i < 2; i++)
            {
                r.Changer(textes[i], i == 0 ? Couleurs.Vert : Couleurs.Gris);
                r.Show();
                System.Windows.Forms.Application.DoEvents();
                using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(r.Width, r.Height))
                {
                    r.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, r.Width, r.Height));
                    b.Save(Path.Combine(dossier, "repere-" + (i + 1) + ".png"));
                }
            }
            r.Close();
            Console.WriteLine("aperçus dans " + dossier);
            return 0;
        }

        // ---------- moteur, temps simulé ----------

        private sealed class Simu
        {
            public readonly Moteur M = new Moteur();
            public readonly List<KeyValuePair<double, Geste>> Gestes = new List<KeyValuePair<double, Geste>>();

            public void Pas(double t, bool pret)
            {
                List<Geste> l = new List<Geste>();
                M.Pas(t, pret, l);
                foreach (Geste g in l) Gestes.Add(new KeyValuePair<double, Geste>(t, g));
            }

            public void Tourner(double de, double a, Func<double, bool> pret)
            {
                for (double t = de; t < a; t += 1) Pas(t, pret(t));
            }

            public List<double> Appuis(double de, double a)
            {
                List<double> r = new List<double>();
                foreach (KeyValuePair<double, Geste> p in Gestes) if (p.Value == Geste.Appui && p.Key >= de && p.Key < a) r.Add(p.Key);
                return r;
            }

            /// <summary>Appui et relâche alternés, en commençant par « etatDepart » (false = relâché).</summary>
            public bool Alternes(bool etatDepart)
            {
                bool bas = etatDepart;
                foreach (KeyValuePair<double, Geste> p in Gestes)
                {
                    if (p.Value == Geste.Appui) { if (bas) return false; bas = true; }
                    else { if (!bas) return false; bas = false; }
                }
                return true;
            }
        }

        private static void Tenu10s()
        {
            Simu s = new Simu();
            Verifier(s.M.AppuiPhysique(true), "appui avalé quand tout est prêt");
            s.Tourner(0, 10000, delegate { return true; });
            Verifier(s.M.RelachePhysique(), "relâche avalée");
            s.Pas(10000, true);
            List<double> a = s.Appuis(0, 20000);
            Verifier(a.Count == 140, "10 s tenu = 140 clics (" + a.Count + ")");
            double cps = (a.Count - 1) * 1000.0 / (a[a.Count - 1] - a[0]);
            Verifier(Math.Abs(cps - 14.0) < 0.01, "14,00 CPS du 1er au dernier clic (" + cps.ToString("0.000") + ")");
            double ecartMax = 0;
            for (int i = 0; i < a.Count; i++) ecartMax = Math.Max(ecartMax, Math.Abs(a[i] - i * Moteur.Periode));
            Verifier(ecartMax <= 1.0, "chaque clic à moins d'1 ms de l'heure idéale (" + ecartMax.ToString("0.00") + " ms)");
            Verifier(a[0] == 0, "premier clic tout de suite");
            Verifier(s.Alternes(false), "appuis et relâches alternés, bouton relâché à la fin");
            bool tenue = true;
            for (int i = 0; i + 1 < s.Gestes.Count; i += 2)
                if (Math.Abs(s.Gestes[i + 1].Key - s.Gestes[i].Key - Moteur.DureeAppui) > 1.01 && s.Gestes[i + 1].Key < 10000) tenue = false;
            Verifier(tenue, "chaque clic tenu 25 ms");
            int c; double d;
            Verifier(s.M.RafaleTerminee(out c, out d) && c == 140, "rafale notée pour le journal");
            Verifier(!s.M.Occupe, "plus rien à faire après la relâche");
        }

        private static void ClicCourt()
        {
            Simu s = new Simu();
            s.M.AppuiPhysique(true);
            s.M.RelachePhysique(); // relâché avant le premier pas
            s.Pas(0.3, true);
            s.Tourner(1, 200, delegate { return true; });
            Verifier(s.Gestes.Count == 2 && s.Gestes[0].Value == Geste.Appui && s.Gestes[1].Value == Geste.Relache,
                     "clic très court = exactement un clic (" + s.Gestes.Count + " gestes)");
        }

        private static void CaseChangee()
        {
            Simu s = new Simu();
            // tenu sur une autre case : le jeu voit le vrai appui (casser un bloc à la pioche)
            Verifier(!s.M.AppuiPhysique(false), "appui laissé passer hors de la bonne case");
            s.Tourner(0, 500, delegate { return false; });
            Verifier(s.Gestes.Count == 0, "rien d'injecté tant que la case n'est pas la bonne");
            // molette jusqu'à la bonne case pendant qu'il tient
            s.Tourner(500, 1500, delegate { return true; });
            Verifier(s.Gestes.Count >= 2 && s.Gestes[0].Value == Geste.Relache && s.Gestes[0].Key == 500 && s.Gestes[1].Value == Geste.Appui,
                     "arrivé sur la bonne case : relâche puis clics");
            List<double> a = s.Appuis(500, 1500);
            Verifier(a.Count == 14, "14 clics en 1 s (" + a.Count + ")");
            // retour sur la pioche, toujours tenu
            s.Tourner(1500, 2000, delegate { return false; });
            KeyValuePair<double, Geste> dernier = s.Gestes[s.Gestes.Count - 1];
            Verifier(dernier.Value == Geste.Appui && dernier.Key == 1500, "repassé sur une autre case : le jeu revoit le bouton tenu");
            Verifier(s.Alternes(true), "appuis et relâches cohérents");
            int avant = s.Gestes.Count;
            Verifier(!s.M.RelachePhysique(), "relâche laissée passer (le jeu la voit)");
            s.Tourner(2000, 2100, delegate { return false; });
            Verifier(s.Gestes.Count == avant && !s.M.Occupe, "plus rien ensuite");
        }

        private static void DejaTenuPuisPret()
        {
            // menu ouvert, bouton tenu dans le menu, menu fermé en tenant : les clics démarrent
            Simu s = new Simu();
            s.M.AppuiPhysique(false);
            s.Tourner(0, 100, delegate (double t) { return t >= 50; });
            Verifier(s.Gestes.Count >= 2 && s.Gestes[0].Value == Geste.Relache && s.Gestes[1].Value == Geste.Appui, "menu fermé en tenant : relâche puis clics");
        }

        private static void Gel()
        {
            Simu s = new Simu();
            s.M.AppuiPhysique(true);
            s.Pas(0, true);
            // le PC se fige 300 ms : pas de rattrapage en rafale
            s.Pas(300, true);
            s.Pas(301, true);
            List<double> a = s.Appuis(0, 302);
            Verifier(a.Count == 2, "après un gel de 300 ms : un seul clic, pas une rafale (" + a.Count + ")");
            s.Tourner(302, 1302, delegate { return true; });
            List<double> b = s.Appuis(302, 1302);
            Verifier(b.Count == 14, "puis 14 CPS normaux (" + b.Count + ")");
        }

        private static void RelacheAuMilieu()
        {
            Simu s = new Simu();
            s.M.AppuiPhysique(true);
            s.Tourner(0, 10, delegate { return true; });
            s.M.RelachePhysique();
            s.Tourner(10, 200, delegate { return true; });
            Verifier(s.Gestes.Count == 2 && s.Gestes[1].Value == Geste.Relache && s.Gestes[1].Key == 10, "relâché pendant un clic : relâche tout de suite");
        }

        private static void NonPret()
        {
            Simu s = new Simu();
            Verifier(!s.M.AppuiPhysique(false), "pas prêt : appui laissé passer");
            s.Tourner(0, 1000, delegate { return false; });
            Verifier(!s.M.RelachePhysique(), "pas prêt : relâche laissée passer");
            s.Tourner(1000, 1100, delegate { return false; });
            Verifier(s.Gestes.Count == 0, "pas prêt : aucun clic injecté");
        }

        // ---------- vraie horloge ----------

        private static void TempsReel(int ms)
        {
            Moteur m = new Moteur();
            Executeur e = new Executeur(m, delegate { return true; });
            List<double> appuis = new List<double>();
            object v = new object();
            e.Injecteur = delegate (List<Geste> g)
            {
                double t = e.Maintenant;
                lock (v) foreach (Geste x in g) if (x == Geste.Appui) appuis.Add(t);
            };
            e.Demarrer();
            Thread.Sleep(100);
            m.AppuiPhysique(true);
            e.Reveiller();
            Thread.Sleep(ms);
            m.RelachePhysique();
            e.Reveiller();
            Thread.Sleep(150);
            e.Arreter();
            List<double> a;
            lock (v) a = new List<double>(appuis);
            Verifier(a.Count >= 2, "des clics injectés (" + a.Count + ")");
            if (a.Count < 2) return;
            double cps = (a.Count - 1) * 1000.0 / (a[a.Count - 1] - a[0]);
            double ecartMax = 0, ecartMoy = 0;
            for (int i = 0; i < a.Count; i++)
            {
                double ec = Math.Abs(a[i] - a[0] - i * Moteur.Periode);
                ecartMax = Math.Max(ecartMax, ec);
                ecartMoy += ec;
            }
            ecartMoy /= a.Count;
            int attendu = (int)Math.Floor(ms / Moteur.Periode) + 1;
            Verifier(Math.Abs(a.Count - attendu) <= 1, ms / 1000 + " s tenu = " + a.Count + " clics (attendu " + attendu + ")");
            Verifier(Math.Abs(cps - 14.0) < 0.05, "cadence réelle " + cps.ToString("0.000") + " CPS");
            Verifier(ecartMax < 3.0, "écart à l'heure idéale : max " + ecartMax.ToString("0.00") + " ms, moyen " + ecartMoy.ToString("0.00") + " ms");
        }

        // ---------- case en main ----------

        private static void BarreOptions(string fichierOptions)
        {
            Barre b = new Barre();
            Verifier(b.Case == 0, "case 1 au départ");
            Verifier(b.Touche(0x33, false) && b.Case == 2, "touche 3 → case 3");
            b.Molette(-120);
            Verifier(b.Case == 3, "molette vers le bas → case suivante");
            b.Fixer(0);
            b.Molette(120);
            Verifier(b.Case == 8, "molette vers le haut depuis la 1 → case 9");
            b.Molette(-120);
            Verifier(b.Case == 0, "molette vers le bas depuis la 9 → case 1");
            Verifier(!b.Touche(0x41, false) && b.Case == 0, "touche A (pas de la barre) : rien");

            string tmp = Path.Combine(Path.GetTempPath(), "kfac-options-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllLines(tmp, new string[] { "key_key.attack:-100", "key_key.hotbar.1:2", "key_key.hotbar.5:-97", "key_key.hotbar.8:46", "key_key.hotbar.9:47" });
            Verifier(b.ChargerOptions(tmp), "options.txt lu");
            Verifier(b.Touche(0x43, false) && b.Case == 7, "touche C → case 8");
            Verifier(b.Touche(0x56, false) && b.Case == 8, "touche V → case 9");
            Verifier(!b.Touche(0x38, false), "touche 8 plus attribuée : rien");
            Verifier(b.BoutonSouris(3) && b.Case == 4, "bouton de côté (Souris 4) → case 5");
            Verifier(b.TexteTouches() == "1 2 3 4 Souris 4 6 7 C V", "texte des touches (" + b.TexteTouches() + ")");
            File.Delete(tmp);

            if (fichierOptions != null && File.Exists(fichierOptions))
            {
                Barre a = new Barre();
                a.ChargerOptions(fichierOptions);
                Console.WriteLine("         options.txt de Lunar 1.8 donné : " + a.TexteTouches());
            }
        }

        // ---------- cases choisies ----------

        private static void CasesChoisies()
        {
            Verifier(Cases.Lire("1") == Cases.Defaut, "ancien réglage « case=1 » : case 1");
            int c = Cases.Lire("1, 3");
            Verifier(Cases.Contient(c, 0) && !Cases.Contient(c, 1) && Cases.Contient(c, 2), "« 1, 3 » : cases 1 et 3, pas la 2");
            Verifier(Cases.Texte(c) == "1, 3" && Cases.Lire(Cases.Texte(c)) == c, "réécrit et relu pareil (" + Cases.Texte(c) + ")");
            Verifier(Cases.Lire("0, 10, x") == 0 && Cases.Lire("") == 0, "texte abîmé : aucune case");
            Verifier(Cases.Basculer(Cases.Defaut, 2) == c && Cases.Basculer(c, 2) == Cases.Defaut, "la case 3 s'allume puis s'éteint");
            Verifier(Cases.Basculer(Cases.Defaut, 0) == Cases.Defaut, "la dernière case ne s'éteint pas");
            Verifier(Cases.Texte(Cases.Toutes) == "1, 2, 3, 4, 5, 6, 7, 8, 9", "toutes les cases");

            Barre b = new Barre();
            Etat e = new Etat(b); // pas démarré : rien n'est surveillé
            e.LunarDevant = e.CurseurInvisible = e.KingFight = true;
            e.Cibles = c;
            Verifier(e.Pret, "cases 1 et 3, en main la 1 : prêt");
            b.Fixer(1);
            Verifier(!e.Pret, "en main la 2 : pas prêt");
            b.Fixer(2);
            Verifier(e.Pret, "en main la 3 : prêt");
            e.Cibles = Cases.Toutes;
            bool partout = true;
            for (int i = 0; i < 9; i++) { b.Fixer(i); partout &= e.Pret; }
            Verifier(partout, "toutes les cases : prêt quelle que soit la case suivie");
            e.KingFight = false;
            Verifier(!e.Pret, "toutes les cases, mais pas sur KingFight : pas prêt");
        }

        // ---------- touche marche/arrêt ----------

        private static void Touches()
        {
            Verifier(Bascule.Vk == 0x2D && Bascule.Texte() == "vk:45", "Inser par défaut");
            Console.WriteLine("         nom de Inser sur ce PC : « " + Bascule.Nom() + " », F8 : « " + Bascule.NomTouche(0x77) + " », C : « " + Bascule.NomTouche(0x43) + " »");
            Bascule.Lire("souris:3");
            Verifier(Bascule.Vk == 0 && Bascule.Souris == 3 && Bascule.Nom() == "Souris 4" && Bascule.Texte() == "souris:3", "bouton de côté lu et réécrit");
            Bascule.Lire("aucune");
            Verifier(Bascule.Aucune && Bascule.Texte() == "aucune", "aucune touche");
            Bascule.Lire("vk:119");
            Verifier(Bascule.Vk == 119 && Bascule.Souris == 0, "F8 lue");
            Bascule.Lire("n'importe quoi");
            Verifier(Bascule.Vk == 119, "texte abîmé : rien ne change");
            Bascule.Lire("vk:45");

            Barre b = new Barre();
            Verifier(Bascule.Refus(0x2D, 0, b) == null, "Inser acceptée");
            Verifier(Bascule.Refus(0x31, 0, b) != null, "touche 1 refusée (case 1) : " + Bascule.Refus(0x31, 0, b));
            Verifier(Bascule.Refus(0, 1, b) != null, "clic droit refusé");
            Verifier(Bascule.Refus(0, 2, b) == null && Bascule.Refus(0, 4, b) == null, "molette et Souris 5 acceptées");
            string tmp = Path.Combine(Path.GetTempPath(), "kfac-options-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllLines(tmp, new string[] { "key_key.hotbar.5:-97", "key_key.hotbar.8:46" });
            b.ChargerOptions(tmp);
            File.Delete(tmp);
            Verifier(Bascule.Refus(0, 3, b) != null, "Souris 4 refusée quand elle sert à la case 5 : " + Bascule.Refus(0, 3, b));
            Verifier(Bascule.Refus(0x43, 0, b) != null, "C refusée quand elle sert à la case 8");
            Verifier(Bascule.Refus(0x35, 0, b) == null, "5 acceptée quand la case 5 est sur Souris 4");
        }

        // ---------- journal de Lunar ----------

        private static void JournalLignes()
        {
            Verifier(JournalLunar.EstKingFight("play.kingfight.fr"), "play.kingfight.fr = KingFight");
            Verifier(JournalLunar.EstKingFight("KingFight.fr."), "KingFight.fr. = KingFight");
            Verifier(!JournalLunar.EstKingFight("kingfight.fr.exemple.com"), "kingfight.fr.exemple.com ≠ KingFight");
            Verifier(!JournalLunar.EstKingFight("paskingfight.fr"), "paskingfight.fr ≠ KingFight");
            Verifier(!JournalLunar.EstKingFight("(solo)") && !JournalLunar.EstKingFight(null), "solo et rien ≠ KingFight");

            JournalLunar j = new JournalLunar(Path.GetTempPath());
            j.Ligne("[23:04:46] [Client thread/INFO]: Connecting to play.kingfight.fr, 25565");
            Verifier(j.Hote == "play.kingfight.fr" && j.Port == 25565, "ligne de connexion lue");
            j.Ligne("[23:25:30] [Client thread/INFO]: [CHAT] Connecting to faux.serveur, 1 (écrit dans le chat)");
            Verifier(j.Hote == "play.kingfight.fr", "une ligne de chat ne change rien");
            j.Ligne("[23:30:00] [Server thread/INFO]: Starting integrated minecraft server version 1.8.9");
            Verifier(j.Hote == "(solo)", "partie solo vue");
            j.Ligne("[23:31:00] [Client thread/INFO]: Connecting to mc.hypixel.net, 25565");
            Verifier(j.Hote == "mc.hypixel.net", "autre serveur vu");
            j.Ligne("[23:59:21] [Client thread/INFO]: Stopping!");
            Verifier(j.Hote == null, "jeu fermé vu");
        }

        private static void JournalFichier(string journalGz)
        {
            string racine = Path.Combine(Path.GetTempPath(), "kfac-lunar-" + Guid.NewGuid().ToString("N"));
            string logs = Path.Combine(racine, "profiles", "1.8", "logs");
            Directory.CreateDirectory(logs);
            string f = Path.Combine(logs, "latest.log");
            try
            {
                if (journalGz != null && File.Exists(journalGz))
                {
                    // un vrai journal de Lunar (.log.gz) recopié, lu comme le ferait le logiciel
                    using (FileStream entree = File.OpenRead(journalGz))
                    using (GZipStream gz = new GZipStream(entree, CompressionMode.Decompress))
                    using (FileStream sortie = File.Create(f)) gz.CopyTo(sortie);
                    // on enlève la fin (« Stopping! ») pour voir le serveur comme pendant la partie
                    string[] lignes = File.ReadAllLines(f);
                    List<string> garde = new List<string>();
                    foreach (string l in lignes) { if (l.EndsWith("]: Stopping!")) break; garde.Add(l); }
                    File.WriteAllLines(f, garde.ToArray());
                    JournalLunar j = new JournalLunar(racine);
                    j.Lire();
                    Verifier(j.Hote == "play.kingfight.fr" && j.Port == 25565, "vrai journal de Lunar : « " + j.Hote + ":" + j.Port + " » (" + garde.Count + " lignes)");
                    File.AppendAllText(f, "[23:59:21] [Client thread/INFO]: Stopping!\n");
                    j.Lire();
                    Verifier(j.Hote == null, "fin du journal lue après coup (Stopping!)");
                    Verifier(j.DossierJeu == Path.Combine(racine, "profiles", "1.8"), "dossier du jeu trouvé (options.txt à côté)");
                }
                else
                {
                    File.WriteAllText(f, "[00:00:01] [Client thread/INFO]: Connecting to play.kingfight.fr, 25565\n[00:00:02] [Client thread/INFO]: demi-ligne");
                    JournalLunar j = new JournalLunar(racine);
                    j.Lire();
                    Verifier(j.Hote == "play.kingfight.fr", "journal lu (sans le vrai journal)");
                }
                // nouveau journal plus court (le jeu a redémarré)
                File.WriteAllText(f, "[00:00:01] [Client thread/INFO]: Setting user: X\n");
                JournalLunar k = new JournalLunar(racine);
                k.Lire();
                Verifier(k.Hote == null, "journal neuf sans connexion : aucun serveur");
            }
            finally
            {
                try { Directory.Delete(racine, true); } catch (Exception) { }
            }
        }

        // ---------- curseurs en mémoire ----------

        [DllImport("user32.dll")] private static extern IntPtr LoadCursor(IntPtr inst, IntPtr nom);
        [DllImport("user32.dll")] private static extern IntPtr CreateCursor(IntPtr inst, int x, int y, int l, int h, byte[] et, byte[] ou);
        [DllImport("user32.dll")] private static extern IntPtr CreateIconIndirect(ref Natif.ICONINFO ii);
        [DllImport("user32.dll")] private static extern bool DestroyCursor(IntPtr h);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateBitmap(int l, int h, uint plans, uint bits, byte[] pixels);

        private static void Curseurs()
        {
            IntPtr fleche = LoadCursor(IntPtr.Zero, new IntPtr(32512));
            Verifier(!Curseur.Transparent(fleche), "flèche de Windows : visible");
            IntPtr main = LoadCursor(IntPtr.Zero, new IntPtr(32649));
            Verifier(!Curseur.Transparent(main), "main de Windows : visible");

            byte[] et = new byte[32 * 32 / 8], ou = new byte[32 * 32 / 8];
            for (int i = 0; i < et.Length; i++) et[i] = 0xFF;
            IntPtr vide = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, et, ou);
            Verifier(Curseur.Transparent(vide), "curseur noir et blanc tout transparent : invisible");
            DestroyCursor(vide);

            et[64] = 0x7F; // un point opaque
            IntPtr point = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, et, ou);
            Verifier(!Curseur.Transparent(point), "curseur avec un seul point : visible");
            DestroyCursor(point);

            // comme LWJGL 2 en jeu : image 32 bits toute à zéro (transparente) + masque à 1
            Verifier(Curseur.Transparent(Couleur(0x00000000u, true)), "curseur couleur transparent façon LWJGL 2 : invisible");
            Verifier(!Curseur.Transparent(Couleur(0xFF00FF00u, true)), "curseur couleur opaque : visible");
            Verifier(!Curseur.Transparent(Couleur(0x00000000u, false)), "image noire sans transparence et masque à 0 : visible (carré noir)");

            IntPtr h;
            bool invisible = Curseur.Invisible(out h);
            Console.WriteLine("         curseur affiché en ce moment : 0x" + h.ToInt64().ToString("X") + (invisible ? " invisible" : " visible") + " (lecture seule)");
        }

        private static IntPtr Couleur(uint pixel, bool masqueTransparent)
        {
            const int t = 32;
            byte[] pixels = new byte[t * t * 4];
            for (int i = 0; i < t * t; i++) BitConverter.GetBytes(pixel).CopyTo(pixels, i * 4);
            IntPtr couleur = CreateBitmap(t, t, 1, 32, pixels);
            byte[] m = new byte[t * t / 8];
            if (masqueTransparent) for (int i = 0; i < m.Length; i++) m[i] = 0xFF;
            IntPtr masque = CreateBitmap(t, t, 1, 1, m);
            Natif.ICONINFO ii = new Natif.ICONINFO();
            ii.fIcon = false;
            ii.hbmColor = couleur;
            ii.hbmMask = masque;
            IntPtr c = CreateIconIndirect(ref ii);
            Natif.DeleteObject(couleur);
            Natif.DeleteObject(masque);
            return c;
        }

        // ---------- connexion ----------

        private static void ConnexionLocale()
        {
            TcpListener ecoute = new TcpListener(IPAddress.Loopback, 0);
            ecoute.Start();
            int port = ((IPEndPoint)ecoute.LocalEndpoint).Port;
            uint pid = (uint)Process.GetCurrentProcess().Id;
            TcpClient client = new TcpClient();
            client.Connect(IPAddress.Loopback, port);
            TcpClient cote = ecoute.AcceptTcpClient();
            Verifier(Connexion.Ouverte(pid, port, new List<IPAddress>()), "connexion ouverte vue (port " + port + ")");
            Verifier(Connexion.Ouverte(pid, port, new List<IPAddress> { IPAddress.Loopback }), "connexion vue avec la bonne adresse");
            Verifier(!Connexion.Ouverte(pid, port, new List<IPAddress> { IPAddress.Parse("1.2.3.4") }), "pas vue avec une autre adresse");
            // (pas port + 1 : c'est souvent le port local du client, et le côté serveur de la connexion locale y est relié)
            Verifier(!Connexion.Ouverte(pid, 9, new List<IPAddress>()), "pas vue sur un autre port");
            client.Close();
            cote.Close();
            ecoute.Stop();
            Thread.Sleep(100);
            Verifier(!Connexion.Ouverte(pid, port, new List<IPAddress>()), "connexion fermée : plus vue");
        }
    }
}
