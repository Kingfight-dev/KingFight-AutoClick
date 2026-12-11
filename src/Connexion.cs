using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;

namespace KingFightAutoClick
{
    /// <summary>
    /// Le jeu est-il encore connecté ? On regarde dans la table des connexions TCP de Windows (comme « netstat ») si le processus du
    /// jeu a une connexion ouverte vers le serveur noté dans le journal. L'adresse IP seule ne prouve pas que c'est KingFight
    /// (play.kingfight.fr passe par un anti-DDoS dont les adresses servent aussi à d'autres serveurs) : c'est le journal qui dit
    /// « KingFight », ceci dit seulement « toujours connecté ».
    /// </summary>
    internal static class Connexion
    {
        private const int AF_INET = 2, AF_INET6 = 23, TCP_TABLE_OWNER_PID_CONNECTIONS = 4;
        private const uint ETABLIE = 5;

        /// <summary>
        /// Le processus pid a-t-il une connexion TCP établie vers ce port, sur une des adresses données (n'importe laquelle si la liste est vide) ?
        /// </summary>
        public static bool Ouverte(uint pid, int port, ICollection<IPAddress> adresses)
        {
            return Chercher(AF_INET, pid, port, adresses) || Chercher(AF_INET6, pid, port, adresses);
        }

        private static bool Chercher(int famille, uint pid, int port, ICollection<IPAddress> adresses)
        {
            int taille = 0;
            Natif.GetExtendedTcpTable(IntPtr.Zero, ref taille, false, famille, TCP_TABLE_OWNER_PID_CONNECTIONS, 0);
            if (taille <= 0) return false;
            for (int essai = 0; essai < 3; essai++)
            {
                taille += 4096;
                IntPtr t = Marshal.AllocHGlobal(taille);
                try
                {
                    uint r = Natif.GetExtendedTcpTable(t, ref taille, false, famille, TCP_TABLE_OWNER_PID_CONNECTIONS, 0);
                    if (r == 122) continue; // ERROR_INSUFFICIENT_BUFFER : la table a grandi
                    if (r != 0) return false;
                    int n = Marshal.ReadInt32(t);
                    if (famille == AF_INET)
                    {
                        // MIB_TCPROW_OWNER_PID : état, adresse locale, port local, adresse distante, port distant, pid (6 × 4 octets)
                        for (int i = 0; i < n; i++)
                        {
                            IntPtr ligne = new IntPtr(t.ToInt64() + 4 + i * 24);
                            uint etat = (uint)Marshal.ReadInt32(ligne, 0);
                            uint p = (uint)Marshal.ReadInt32(ligne, 20);
                            if (p != pid || etat != ETABLIE) continue;
                            if (PortReseau(Marshal.ReadInt32(ligne, 16)) != port) continue;
                            if (adresses.Count == 0) return true;
                            IPAddress a = new IPAddress((long)(uint)Marshal.ReadInt32(ligne, 12));
                            if (Contient(adresses, a)) return true;
                        }
                    }
                    else
                    {
                        // MIB_TCP6ROW_OWNER_PID : adresse locale (16), portée (4), port local (4), adresse distante (16), portée (4),
                        // port distant (4), état (4), pid (4) = 56 octets
                        for (int i = 0; i < n; i++)
                        {
                            IntPtr ligne = new IntPtr(t.ToInt64() + 4 + i * 56);
                            uint etat = (uint)Marshal.ReadInt32(ligne, 48);
                            uint p = (uint)Marshal.ReadInt32(ligne, 52);
                            if (p != pid || etat != ETABLIE) continue;
                            if (PortReseau(Marshal.ReadInt32(ligne, 44)) != port) continue;
                            if (adresses.Count == 0) return true;
                            byte[] octets = new byte[16];
                            Marshal.Copy(new IntPtr(ligne.ToInt64() + 24), octets, 0, 16);
                            IPAddress a = new IPAddress(octets);
                            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
                            if (Contient(adresses, a)) return true;
                        }
                    }
                    return false;
                }
                finally
                {
                    Marshal.FreeHGlobal(t);
                }
            }
            return false;
        }

        private static int PortReseau(int brut)
        {
            return ((brut & 0xFF) << 8) | ((brut >> 8) & 0xFF);
        }

        private static bool Contient(ICollection<IPAddress> adresses, IPAddress a)
        {
            foreach (IPAddress b in adresses) if (b.Equals(a)) return true;
            return false;
        }
    }
}
