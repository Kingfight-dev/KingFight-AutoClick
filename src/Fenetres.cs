using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace KingFightAutoClick
{
    internal static class Couleurs
    {
        public static readonly Color Fond = Color.FromArgb(21, 18, 28);
        public static readonly Color Carte = Color.FromArgb(31, 26, 41);
        public static readonly Color Bord = Color.FromArgb(52, 44, 68);
        public static readonly Color Accent = Color.FromArgb(139, 92, 246);
        public static readonly Color Texte = Color.FromArgb(238, 234, 246);
        public static readonly Color Gris = Color.FromArgb(156, 149, 174);
        public static readonly Color Vert = Color.FromArgb(74, 222, 128);
        public static readonly Color Rouge = Color.FromArgb(248, 113, 113);
        public static readonly Color Jaune = Color.FromArgb(251, 191, 36);
    }

    /// <summary>La fenêtre du logiciel : choix des cases, marche/arrêt, repère, et ce qu'il voit.</summary>
    internal sealed class FenetrePrincipale : Form
    {
        private readonly Appli app;
        private readonly Button[] cases = new Button[9];
        private readonly Button toutes;
        private readonly CheckBox actif, repere;
        private readonly Button boutonBascule;
        private readonly Label infoBascule;
        private DateTime finCapture = DateTime.MinValue;
        private readonly Label touches, ligneLunar, ligneServeur, ligneCase, statut;
        private readonly Repere fenetreRepere = new Repere();
        private readonly Timer minuterie = new Timer();
        private DateTime messageRepereJusqua = DateTime.MinValue;
        private string messageRepere = "";

        public FenetrePrincipale(Appli app)
        {
            this.app = app;
            Text = "KingFight AutoClick";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Couleurs.Fond;
            ForeColor = Couleurs.Texte;
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(400, 464);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            PictureBox logo = new PictureBox();
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.Bounds = new Rectangle(16, 14, 70, 55);
            logo.Image = Logo();
            Controls.Add(logo);

            Label titre = Etiquette("KingFight AutoClick", 96, 18, 290, 28, new Font("Segoe UI Semibold", 15f), Couleurs.Texte);
            // le nombre de clics par seconde n'est écrit nulle part dans le logiciel
            Label sousTitre = Etiquette("Clique tout seul quand tu tiens le clic gauche, sur les cases choisies, seulement en jeu sur KingFight.",
                                        96, 46, 290, 36, new Font("Segoe UI", 8.25f), Couleurs.Gris);
            Controls.Add(titre);
            Controls.Add(sousTitre);

            Controls.Add(Etiquette("Cases où l'autoclick marche", 16, 92, 270, 20, new Font("Segoe UI Semibold", 9.75f), Couleurs.Texte));
            toutes = new Button();
            toutes.Text = "Toutes";
            toutes.Bounds = new Rectangle(303, 86, 77, 26);
            toutes.FlatStyle = FlatStyle.Flat;
            toutes.FlatAppearance.BorderSize = 1;
            toutes.Font = new Font("Segoe UI Semibold", 9f);
            toutes.Cursor = Cursors.Hand;
            toutes.TabStop = false;
            toutes.Click += delegate { app.BasculerToutes(); Dessiner(); };
            Controls.Add(toutes);
            for (int i = 0; i < 9; i++)
            {
                Button b = new Button();
                b.Text = (i + 1).ToString();
                b.Bounds = new Rectangle(16 + i * 41, 116, 36, 36);
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 1;
                b.Font = new Font("Segoe UI Semibold", 11f);
                b.Cursor = Cursors.Hand;
                b.TabStop = false;
                int n = i;
                b.Click += delegate { app.BasculerCase(n); Dessiner(); };
                cases[i] = b;
                Controls.Add(b);
            }
            touches = Etiquette("", 16, 156, 370, 18, new Font("Segoe UI", 8.25f), Couleurs.Gris);
            Controls.Add(touches);

            Controls.Add(Etiquette("Touche marche/arrêt en jeu", 16, 186, 190, 22, new Font("Segoe UI Semibold", 9.75f), Couleurs.Texte));
            boutonBascule = new Button();
            boutonBascule.Bounds = new Rectangle(208, 181, 176, 30);
            boutonBascule.FlatStyle = FlatStyle.Flat;
            boutonBascule.FlatAppearance.BorderSize = 1;
            boutonBascule.FlatAppearance.BorderColor = Couleurs.Accent;
            boutonBascule.BackColor = Couleurs.Carte;
            boutonBascule.ForeColor = Couleurs.Texte;
            boutonBascule.Font = new Font("Segoe UI Semibold", 9.75f);
            boutonBascule.Cursor = Cursors.Hand;
            boutonBascule.TabStop = false;
            boutonBascule.Click += delegate { ChoisirTouche(); };
            Controls.Add(boutonBascule);
            infoBascule = Etiquette("Clique sur le bouton puis appuie sur une touche ou un bouton de souris.", 16, 214, 370, 18,
                                    new Font("Segoe UI", 8.25f), Couleurs.Gris);
            Controls.Add(infoBascule);

            actif = Case("Autoclick activé", 16, 238);
            actif.Checked = Reglages.Actif;
            actif.CheckedChanged += delegate { if (actif.Checked != app.Etat.Actif) app.Activer(actif.Checked); };
            repere = Case("Petit repère en bas à droite du jeu", 16, 262);
            repere.Checked = Reglages.Repere;
            repere.CheckedChanged += delegate { Reglages.Repere = repere.Checked; Reglages.Enregistrer(); };
            Controls.Add(actif);
            Controls.Add(repere);

            Panel carte = new Panel();
            carte.Bounds = new Rectangle(16, 294, 368, 94);
            carte.BackColor = Couleurs.Carte;
            Controls.Add(carte);
            ligneLunar = Etiquette("", 12, 10, 350, 22, Font, Couleurs.Texte);
            ligneServeur = Etiquette("", 12, 36, 350, 22, Font, Couleurs.Texte);
            ligneCase = Etiquette("", 12, 62, 350, 22, Font, Couleurs.Texte);
            carte.Controls.Add(ligneLunar);
            carte.Controls.Add(ligneServeur);
            carte.Controls.Add(ligneCase);

            statut = Etiquette("", 16, 398, 368, 24, new Font("Segoe UI Semibold", 10.5f), Couleurs.Texte);
            Controls.Add(statut);
            Label pied = Etiquette("Version " + Appli.Version + "  ·  kingfight.fr  ·  journal : %APPDATA%\\KingFightAutoClick", 16, 432, 370, 18,
                                   new Font("Segoe UI", 7.5f), Couleurs.Gris);
            Controls.Add(pied);

            app.Basculee += delegate
            {
                messageRepere = app.Etat.Actif ? "AutoClick activé" : "AutoClick coupé";
                messageRepereJusqua = DateTime.UtcNow.AddSeconds(2);
                try { BeginInvoke((MethodInvoker)delegate { actif.Checked = app.Etat.Actif; }); } catch (Exception) { }
            };

            minuterie.Interval = 50;
            minuterie.Tick += delegate { Dessiner(); };
            minuterie.Start();
            Dessiner();
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr h, int attribut, ref int valeur, int taille);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int oui = 1;
            try { DwmSetWindowAttribute(Handle, 20, ref oui, 4); } catch (Exception) { } // barre de titre sombre (Windows 10 2004+ et 11)
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            minuterie.Stop();
            fenetreRepere.Close();
            base.OnFormClosed(e);
        }

        private static Image Logo()
        {
            try
            {
                Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png");
                return s == null ? null : Image.FromStream(s);
            }
            catch (Exception) { return null; }
        }

        private static Label Etiquette(string texte, int x, int y, int l, int h, Font police, Color couleur)
        {
            Label e = new Label();
            e.Text = texte;
            e.Bounds = new Rectangle(x, y, l, h);
            e.Font = police;
            e.ForeColor = couleur;
            e.BackColor = Color.Transparent;
            return e;
        }

        private CheckBox Case(string texte, int x, int y)
        {
            CheckBox c = new CheckBox();
            c.Text = texte;
            c.Bounds = new Rectangle(x, y, 370, 22);
            c.ForeColor = Couleurs.Texte;
            c.FlatStyle = FlatStyle.Flat;
            c.Cursor = Cursors.Hand;
            return c;
        }

        private void Dessiner()
        {
            Etat e = app.Etat;
            int cibles = e.Cibles, enMain = app.Barre.Case;
            for (int i = 0; i < 9; i++)
            {
                bool choisie = Cases.Contient(cibles, i);
                Button b = cases[i];
                b.BackColor = choisie ? Couleurs.Accent : Couleurs.Carte;
                b.ForeColor = choisie ? Color.White : Couleurs.Texte;
                b.FlatAppearance.BorderColor = i == enMain ? Couleurs.Vert : (choisie ? Couleurs.Accent : Couleurs.Bord);
            }
            bool tout = cibles == Cases.Toutes;
            toutes.BackColor = tout ? Couleurs.Accent : Couleurs.Carte;
            toutes.ForeColor = tout ? Color.White : Couleurs.Texte;
            toutes.FlatAppearance.BorderColor = tout ? Couleurs.Accent : Couleurs.Bord;
            string t = e.Touches;
            touches.Text = t.Length == 0 ? "Touches de la barre : celles de Minecraft (1 à 9) tant que Lunar n'est pas trouvé"
                                         : "Touches de ta barre dans Minecraft : " + t;

            Ligne(ligneLunar, e.LunarOuvert, "Lunar Client ouvert", "Lunar Client pas trouvé");
            Ligne(ligneServeur, e.KingFight, "Connecté à KingFight (" + e.Serveur + ")",
                  e.Serveur.Length == 0 ? "Pas connecté à KingFight" : "Pas sur KingFight (" + e.Serveur + ")");
            Ligne(ligneCase, Cases.Contient(cibles, enMain), tout ? "Autoclick sur toutes les cases" : "Case en main : " + (enMain + 1),
                  "Case en main : " + (enMain + 1) + " (autoclick : " + Cases.Texte(cibles) + ")");

            DessinerBascule();
            if (!e.Actif) Statut("Autoclick coupé" + (Bascule.Aucune ? "" : " (" + Bascule.Nom() + " en jeu pour le remettre)"), Couleurs.Gris);
            else if (!e.LunarOuvert) Statut("Lance Lunar Client", Couleurs.Jaune);
            else if (!e.KingFight) Statut("Connecte-toi à play.kingfight.fr", Couleurs.Jaune);
            else if (e.Pret) Statut("Clics prêts : tiens le clic gauche", Couleurs.Vert);
            else if (tout) Statut("Prêt : en jeu, tiens le clic gauche", Couleurs.Vert);
            else if ((cibles & (cibles - 1)) != 0) Statut("Prêt : en jeu, sur une case choisie", Couleurs.Vert); // plusieurs cases
            else Statut("Prêt : en jeu, case " + Cases.Texte(cibles) + ", tiens le clic gauche", Couleurs.Vert);

            DessinerRepere();
        }

        /// <summary>Clic sur le bouton de la touche : la prochaine touche (ou bouton de souris) devient la touche marche/arrêt.</summary>
        private void ChoisirTouche()
        {
            if (app.Crochets.Capture != null)
            {
                app.Crochets.Capture = null; // second clic : annulé
                Info("Choix annulé.", Couleurs.Gris);
                return;
            }
            finCapture = DateTime.UtcNow.AddSeconds(10);
            Info("Appuie sur une touche, la molette ou un bouton de côté. Échap : annuler, Suppr : aucune.", Couleurs.Jaune);
            app.Crochets.Capture = delegate (int vk, int souris)
            {
                try { BeginInvoke((MethodInvoker)delegate { ToucheChoisie(vk, souris); }); } catch (Exception) { }
            };
            DessinerBascule();
        }

        private void ToucheChoisie(int vk, int souris)
        {
            finCapture = DateTime.MinValue;
            if (vk == 0x1B)
            {
                Info("Choix annulé.", Couleurs.Gris);
            }
            else if (vk == 0x2E || vk == 0x08)
            {
                Bascule.Vk = 0;
                Bascule.Souris = 0;
                Reglages.Enregistrer();
                Journal.Ecrire("Touche marche/arrêt : aucune");
                Info("Plus de touche : active ou coupe avec la case ci-dessous.", Couleurs.Gris);
            }
            else
            {
                string refus = Bascule.Refus(vk, souris, app.Barre);
                if (refus != null)
                {
                    Info("Pas possible : " + refus + ". Choisis-en une autre.", Couleurs.Rouge);
                }
                else
                {
                    Bascule.Vk = vk;
                    Bascule.Souris = souris;
                    Reglages.Enregistrer();
                    Journal.Ecrire("Touche marche/arrêt : " + Bascule.Nom() + " (" + Bascule.Texte() + ")");
                    Info("En jeu, " + Bascule.Nom() + " active ou coupe l'autoclick.", Couleurs.Vert);
                }
            }
            DessinerBascule();
        }

        private void Info(string texte, Color c)
        {
            infoBascule.Text = texte;
            infoBascule.ForeColor = c;
        }

        private void DessinerBascule()
        {
            if (app.Crochets.Capture != null && DateTime.UtcNow > finCapture)
            {
                app.Crochets.Capture = null;
                Info("Temps écoulé, rien n'a changé.", Couleurs.Gris);
            }
            string t = app.Crochets.Capture != null ? "Appuie sur une touche…" : Bascule.Aucune ? "Aucune" : Bascule.Nom();
            if (boutonBascule.Text != t) boutonBascule.Text = t;
        }

        private static void Ligne(Label l, bool ok, string siOk, string sinon)
        {
            l.Text = (ok ? "●  " : "○  ") + (ok ? siOk : sinon);
            l.ForeColor = ok ? Couleurs.Texte : Couleurs.Gris;
        }

        private void Statut(string texte, Color c)
        {
            if (statut.Text != texte) statut.Text = texte;
            statut.ForeColor = c;
        }

        private void DessinerRepere()
        {
            Etat e = app.Etat;
            bool message = DateTime.UtcNow < messageRepereJusqua;
            bool montrer = Reglages.Repere && e.EnJeu && e.KingFight && (e.Actif || message);
            if (!montrer)
            {
                if (fenetreRepere.Visible) fenetreRepere.Hide();
                return;
            }
            if (message) fenetreRepere.Changer(messageRepere, e.Actif ? Couleurs.Vert : Couleurs.Gris);
            else if (Cases.Contient(e.Cibles, app.Barre.Case)) fenetreRepere.Changer("AutoClick ● actif", Couleurs.Vert);
            else fenetreRepere.Changer("AutoClick ○ case " + (app.Barre.Case + 1), Couleurs.Gris);
            fenetreRepere.Placer(e.FenetreJeu);
            if (!fenetreRepere.Visible) fenetreRepere.Show();
        }
    }

    /// <summary>Petit repère dans le coin du jeu : ne prend ni le clavier ni la souris (les clics passent à travers).</summary>
    internal sealed class Repere : Form
    {
        private string texte = "";
        private Color couleur = Couleurs.Vert;
        private readonly Font police = new Font("Segoe UI Semibold", 9f);

        public Repere()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(14, 12, 20);
            Opacity = 0.82;
            Size = new Size(150, 24);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // calque, clics à travers, pas dans Alt+Tab, ne prend jamais le focus, toujours devant
                cp.ExStyle |= 0x00080000 | 0x00000020 | 0x00000080 | 0x08000000 | 0x00000008;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public void Changer(string t, Color c)
        {
            if (t == texte && c == couleur) return;
            texte = t;
            couleur = c;
            Size taille = TextRenderer.MeasureText(t, police);
            Size = new Size(taille.Width + 16, taille.Height + 8);
            Invalidate();
        }

        public void Placer(IntPtr jeu)
        {
            if (jeu == IntPtr.Zero) return;
            Natif.RECT r;
            if (!Natif.GetClientRect(jeu, out r)) return;
            Natif.POINT p = new Natif.POINT();
            p.X = r.Right;
            p.Y = r.Bottom;
            Natif.ClientToScreen(jeu, ref p);
            Point voulu = new Point(p.X - Width - 10, p.Y - Height - 10);
            if (Location != voulu) Location = voulu;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            TextRenderer.DrawText(e.Graphics, texte, police, new Rectangle(0, 0, Width, Height), couleur,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
