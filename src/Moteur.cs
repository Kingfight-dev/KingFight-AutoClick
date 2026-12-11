using System;
using System.Collections.Generic;

namespace KingFightAutoClick
{
    internal enum Geste { Appui, Relache }

    /// <summary>
    /// Le coeur du logiciel, sans Windows : décide quand appuyer et relâcher le bouton gauche « pour le jeu ».
    ///
    /// Quand le joueur appuie sur le bouton gauche et que tout est prêt (Lunar devant, en jeu, sur KingFight, bonne case), son appui
    /// est avalé et remplacé par des clics réguliers : 14 par seconde (un toutes les 71,43 ms, en cumulant pour ne pas dériver), chacun
    /// tenu 25 ms. Le premier part tout de suite. Quand il relâche, on s'arrête.
    ///
    /// Si les conditions changent pendant qu'il tient le bouton (il passe sur une autre case à la molette, ouvre un menu…), on arrête les
    /// clics et on rend au jeu un bouton « tenu » : il continue comme sans logiciel (casser un bloc à la pioche, par exemple). Dans
    /// l'autre sens, s'il tient déjà le bouton et arrive sur la bonne case, le jeu voit le bouton relâché puis les clics commencent.
    ///
    /// Les heures sont en millisecondes, données par l'appelant : les essais passent une fausse horloge.
    /// </summary>
    internal sealed class Moteur
    {
        public const double Cps = 14.0;
        public const double Periode = 1000.0 / Cps;
        public const double DureeAppui = 25.0;

        private readonly object verrou = new object();
        private bool physique;   // bouton gauche réellement tenu par le joueur
        private bool jeu;        // bouton gauche tel que le jeu le croit (appuis laissés passer ou injectés)
        private bool auto;       // clics automatiques en cours
        private bool demande;    // appui avalé, pas encore traité par Pas
        private bool premier;    // le premier clic d'une rafale part même si le bouton est déjà relâché (clic très court)
        private double prochain;
        private double relacheA = double.NaN;

        // rafale en cours et dernière rafale terminée (pour le journal)
        private double debutRafale, dernierAppui;
        private int clicsRafale;
        private bool rafaleTerminee;
        private int derniereClics;
        private double derniereDuree;

        /// <summary>Appui physique (crochet souris). Renvoie true s'il faut l'avaler (le jeu ne le verra pas).</summary>
        public bool AppuiPhysique(bool pret)
        {
            lock (verrou)
            {
                physique = true;
                if (auto || demande) return true;
                if (pret)
                {
                    demande = true;
                    return true;
                }
                jeu = true;
                return false;
            }
        }

        /// <summary>Relâche physique (crochet souris). Renvoie true s'il faut l'avaler.</summary>
        public bool RelachePhysique()
        {
            lock (verrou)
            {
                physique = false;
                if (auto || demande) return true; // Pas relâchera lui-même si besoin
                jeu = false;
                return false;
            }
        }

        /// <summary>Le fil des clics doit-il tourner (bouton tenu ou clics en cours) ?</summary>
        public bool Occupe
        {
            get { lock (verrou) return physique || auto || demande; }
        }

        public bool Auto
        {
            get { lock (verrou) return auto; }
        }

        /// <summary>
        /// Un pas : ajoute à « sortie » les gestes à injecter maintenant et renvoie l'heure à laquelle il faut revenir
        /// (infini s'il n'y a rien de prévu ; l'appelant revient quand même souvent tant que le bouton est tenu, pour voir si « pret » change).
        /// </summary>
        public double Pas(double t, bool pret, List<Geste> sortie)
        {
            lock (verrou)
            {
                if (!auto && (physique || demande) && pret)
                {
                    if (jeu) { sortie.Add(Geste.Relache); jeu = false; }
                    auto = true;
                    premier = demande || physique;
                    prochain = t;
                    relacheA = double.NaN;
                    debutRafale = t;
                    clicsRafale = 0;
                }
                demande = false;

                if (auto)
                {
                    if (!double.IsNaN(relacheA) && t >= relacheA)
                    {
                        sortie.Add(Geste.Relache);
                        jeu = false;
                        relacheA = double.NaN;
                    }
                    bool continuer = physique && pret;
                    if ((continuer || premier) && !jeu && t >= prochain)
                    {
                        sortie.Add(Geste.Appui);
                        jeu = true;
                        relacheA = t + DureeAppui;
                        clicsRafale++;
                        dernierAppui = t;
                        premier = false;
                        prochain += Periode;
                        if (prochain <= t) prochain = t + Periode; // après un gel du PC : pas de rafale pour rattraper
                    }
                    if (!continuer)
                    {
                        if (jeu) { sortie.Add(Geste.Relache); jeu = false; }
                        relacheA = double.NaN;
                        auto = false;
                        premier = false;
                        derniereClics = clicsRafale;
                        derniereDuree = dernierAppui - debutRafale;
                        rafaleTerminee = true;
                    }
                }

                // bouton tenu sans clics automatiques : le jeu doit le voir tenu
                if (!auto && physique && !jeu)
                {
                    sortie.Add(Geste.Appui);
                    jeu = true;
                }

                if (!auto) return double.PositiveInfinity;
                return double.IsNaN(relacheA) ? prochain : Math.Min(prochain, relacheA);
            }
        }

        /// <summary>Fermeture du logiciel : ne jamais laisser le jeu avec un bouton enfoncé par nous.</summary>
        public void Liberer(List<Geste> sortie)
        {
            lock (verrou)
            {
                if (auto && jeu) { sortie.Add(Geste.Relache); jeu = false; }
                auto = false;
                demande = false;
                relacheA = double.NaN;
            }
        }

        /// <summary>Dernière rafale terminée (une seule fois) : nombre de clics et temps entre le premier et le dernier, en ms.</summary>
        public bool RafaleTerminee(out int clics, out double duree)
        {
            lock (verrou)
            {
                clics = derniereClics;
                duree = derniereDuree;
                if (!rafaleTerminee) return false;
                rafaleTerminee = false;
                return true;
            }
        }
    }
}
