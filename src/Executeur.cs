using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace KingFightAutoClick
{
    /// <summary>
    /// Le fil des clics : fait tourner le Moteur à l'heure exacte (horloge haute précision, minuterie Windows à 1 ms seulement
    /// pendant les clics) et injecte les gestes avec SendInput, marqués pour que nos propres crochets les reconnaissent.
    /// </summary>
    internal sealed class Executeur
    {
        /// <summary>Marque posée sur nos clics injectés (« KFAC »).</summary>
        public static readonly IntPtr Marque = new IntPtr(0x4B464143);

        private readonly Moteur moteur;
        private readonly Func<bool> pret;
        private readonly AutoResetEvent reveil = new AutoResetEvent(false);
        private readonly Stopwatch horloge = Stopwatch.StartNew();
        private Thread fil;
        private volatile bool fin;

        /// <summary>Remplaçable pour les essais (sinon : vrai clic Windows).</summary>
        public Action<List<Geste>> Injecteur;

        public Executeur(Moteur moteur, Func<bool> pret)
        {
            this.moteur = moteur;
            this.pret = pret;
            Injecteur = InjecterWindows;
        }

        public double Maintenant
        {
            get { return horloge.Elapsed.TotalMilliseconds; }
        }

        public void Demarrer()
        {
            fil = new Thread(Boucle);
            fil.IsBackground = true;
            fil.Priority = ThreadPriority.Highest;
            fil.Name = "clics";
            fil.Start();
        }

        public void Reveiller()
        {
            reveil.Set();
        }

        public void Arreter()
        {
            fin = true;
            reveil.Set();
            if (fil != null) fil.Join(500);
            List<Geste> g = new List<Geste>();
            moteur.Liberer(g);
            if (g.Count > 0) Injecteur(g);
        }

        private void Boucle()
        {
            List<Geste> gestes = new List<Geste>();
            bool precis = false;
            try
            {
                while (!fin)
                {
                    gestes.Clear();
                    double suivant = moteur.Pas(Maintenant, pret(), gestes);
                    if (gestes.Count > 0) Injecteur(gestes);
                    if (moteur.Occupe)
                    {
                        if (!precis) { Natif.timeBeginPeriod(1); precis = true; }
                        double attente = suivant - Maintenant;
                        if (attente > 2.5)
                            reveil.WaitOne((int)Math.Min(4, attente - 1.5)); // on revient au moins toutes les 4 ms (case, menu…)
                        else if (attente > 0)
                        {
                            // dernière milliseconde : on attend activement pour être à l'heure
                            while (Maintenant < suivant && !fin) Thread.Yield();
                        }
                    }
                    else
                    {
                        if (precis) { Natif.timeEndPeriod(1); precis = false; }
                        reveil.WaitOne(250);
                    }
                }
            }
            finally
            {
                if (precis) Natif.timeEndPeriod(1);
            }
        }

        private static void InjecterWindows(List<Geste> gestes)
        {
            Natif.INPUT[] entrees = new Natif.INPUT[gestes.Count];
            for (int i = 0; i < gestes.Count; i++)
            {
                entrees[i].type = Natif.INPUT_MOUSE;
                entrees[i].mi.dwFlags = gestes[i] == Geste.Appui ? Natif.MOUSEEVENTF_LEFTDOWN : Natif.MOUSEEVENTF_LEFTUP;
                entrees[i].mi.dwExtraInfo = Marque;
            }
            Natif.SendInput((uint)entrees.Length, entrees, Marshal.SizeOf(typeof(Natif.INPUT)));
        }
    }
}
