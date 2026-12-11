using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace KingFightAutoClick
{
    /// <summary>
    /// Crochets souris et clavier « bas niveau » de Windows, sur leur propre fil (Windows retire un crochet qui répond trop
    /// lentement, il ne doit donc jamais attendre l'écran). Ils ne font que lire l'état déjà calculé :
    ///   - bouton gauche : avalé et remplacé par les clics du Moteur quand tout est prêt, sinon laissé passer ;
    ///   - molette, touches et boutons de la barre (en jeu seulement) : suivent la case en main ;
    ///   - Inser (Lunar devant) : active ou coupe l'autoclick.
    /// Nos propres clics (marqués) et ceux injectés par d'autres logiciels passent sans être regardés.
    /// </summary>
    internal sealed class Crochets
    {
        private readonly Moteur moteur;
        private readonly Executeur executeur;
        private readonly Etat etat;
        private readonly Barre barre;
        private readonly Action bascule;

        private Thread fil;
        private uint idFil;
        private IntPtr hSouris, hClavier;
        private Natif.HookProc procSouris, procClavier; // gardés en vie (sinon le ramasse-miettes les libère)
        private bool basculeBas;

        /// <summary>
        /// Choix de la touche marche/arrêt : tant que ce n'est pas null, la prochaine touche du clavier ou le prochain bouton de souris
        /// (molette, côtés) lui est donné (vk, souris) et avalé. Les clics gauche et droit passent (pour cliquer ailleurs).
        /// </summary>
        public volatile Action<int, int> Capture;

        public string Erreur { get; private set; }

        public Crochets(Moteur moteur, Executeur executeur, Etat etat, Barre barre, Action bascule)
        {
            this.moteur = moteur;
            this.executeur = executeur;
            this.etat = etat;
            this.barre = barre;
            this.bascule = bascule;
        }

        public bool Demarrer()
        {
            ManualResetEvent pret = new ManualResetEvent(false);
            fil = new Thread(delegate ()
            {
                idFil = Natif.GetCurrentThreadId();
                procSouris = Souris;
                procClavier = Clavier;
                IntPtr module = Natif.GetModuleHandle(null);
                hSouris = Natif.SetWindowsHookEx(Natif.WH_MOUSE_LL, procSouris, module, 0);
                if (hSouris == IntPtr.Zero) Erreur = "crochet souris refusé (erreur " + Marshal.GetLastWin32Error() + ")";
                hClavier = Natif.SetWindowsHookEx(Natif.WH_KEYBOARD_LL, procClavier, module, 0);
                if (hClavier == IntPtr.Zero && Erreur == null) Erreur = "crochet clavier refusé (erreur " + Marshal.GetLastWin32Error() + ")";
                pret.Set();
                Natif.MSG m;
                while (Natif.GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
                {
                    Natif.TranslateMessage(ref m);
                    Natif.DispatchMessage(ref m);
                }
                if (hSouris != IntPtr.Zero) Natif.UnhookWindowsHookEx(hSouris);
                if (hClavier != IntPtr.Zero) Natif.UnhookWindowsHookEx(hClavier);
            });
            fil.IsBackground = true;
            fil.Priority = ThreadPriority.Highest;
            fil.Name = "crochets";
            fil.Start();
            pret.WaitOne();
            return Erreur == null;
        }

        public void Arreter()
        {
            if (fil == null) return;
            Natif.PostThreadMessage(idFil, Natif.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            fil.Join(500);
        }

        private IntPtr Souris(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    Natif.MSLLHOOKSTRUCT s = (Natif.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Natif.MSLLHOOKSTRUCT));
                    if ((s.flags & Natif.LLMHF_INJECTED) == 0)
                    {
                        int msg = wParam.ToInt32();
                        int bouton = msg == Natif.WM_MBUTTONDOWN ? 2 : msg == Natif.WM_XBUTTONDOWN ? (((s.mouseData >> 16) & 0xFFFF) == 1 ? 3 : 4) : 0;
                        Action<int, int> capture = Capture;
                        if (capture != null && bouton != 0)
                        {
                            Capture = null;
                            capture(0, bouton);
                            return new IntPtr(1);
                        }
                        if (bouton != 0 && bouton == Bascule.Souris && etat.LunarDevant)
                        {
                            bascule();
                            executeur.Reveiller();
                        }
                        if (msg == Natif.WM_LBUTTONDOWN)
                        {
                            bool avaler = moteur.AppuiPhysique(etat.Pret);
                            executeur.Reveiller();
                            if (avaler) return new IntPtr(1);
                        }
                        else if (msg == Natif.WM_LBUTTONUP)
                        {
                            bool avaler = moteur.RelachePhysique();
                            executeur.Reveiller();
                            if (avaler) return new IntPtr(1);
                        }
                        else if (etat.EnJeu)
                        {
                            if (msg == Natif.WM_MOUSEWHEEL) barre.Molette((short)((s.mouseData >> 16) & 0xFFFF));
                            else if (msg == Natif.WM_RBUTTONDOWN) barre.BoutonSouris(1);
                            else if (msg == Natif.WM_MBUTTONDOWN) barre.BoutonSouris(2);
                            else if (msg == Natif.WM_XBUTTONDOWN) barre.BoutonSouris(((s.mouseData >> 16) & 0xFFFF) == 1 ? 3 : 4);
                            if (msg == Natif.WM_MOUSEWHEEL || msg == Natif.WM_RBUTTONDOWN || msg == Natif.WM_MBUTTONDOWN || msg == Natif.WM_XBUTTONDOWN)
                                executeur.Reveiller();
                        }
                    }
                }
                catch (Exception) { /* jamais bloquer la souris */ }
            }
            return Natif.CallNextHookEx(hSouris, nCode, wParam, lParam);
        }

        private IntPtr Clavier(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    Natif.KBDLLHOOKSTRUCT k = (Natif.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Natif.KBDLLHOOKSTRUCT));
                    if ((k.flags & Natif.LLKHF_INJECTED) == 0)
                    {
                        Action<int, int> capture = Capture;
                        if (capture != null && (msg == Natif.WM_KEYDOWN || msg == Natif.WM_SYSKEYDOWN))
                        {
                            Capture = null;
                            capture((int)k.vkCode, 0);
                            return new IntPtr(1);
                        }
                        if (msg == Natif.WM_KEYDOWN || msg == Natif.WM_SYSKEYDOWN)
                        {
                            if (Bascule.Vk != 0 && k.vkCode == (uint)Bascule.Vk)
                            {
                                // une seule bascule par appui (la touche tenue se répète)
                                if (!basculeBas && etat.LunarDevant) bascule();
                                basculeBas = true;
                                executeur.Reveiller();
                            }
                            if (etat.EnJeu && barre.Touche(k.vkCode, (k.flags & Natif.LLKHF_EXTENDED) != 0))
                            {
                                executeur.Reveiller();
                            }
                        }
                        else if ((msg == Natif.WM_KEYUP || msg == Natif.WM_SYSKEYUP) && Bascule.Vk != 0 && k.vkCode == (uint)Bascule.Vk)
                        {
                            basculeBas = false;
                        }
                    }
                }
                catch (Exception) { /* jamais bloquer le clavier */ }
            }
            return Natif.CallNextHookEx(hClavier, nCode, wParam, lParam);
        }
    }
}
