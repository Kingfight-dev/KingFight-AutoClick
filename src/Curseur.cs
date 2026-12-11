using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace KingFightAutoClick
{
    /// <summary>
    /// En jeu ou dans un menu ? En jeu, Minecraft 1.8 (LWJGL 2, celui de Lunar) « attrape » la souris et met un curseur TRANSPARENT ;
    /// dans un menu (inventaire, chat, coffre, échap…) on revoit la flèche. On regarde donc si le curseur affiché a au moins un point
    /// visible. Le résultat est gardé par curseur (Windows réutilise les mêmes).
    /// </summary>
    internal static class Curseur
    {
        private static readonly Dictionary<IntPtr, bool> connus = new Dictionary<IntPtr, bool>();

        /// <summary>Le curseur affiché en ce moment est-il invisible (caché, vide ou transparent) ? handle = celui lu.</summary>
        public static bool Invisible(out IntPtr handle)
        {
            Natif.CURSORINFO ci = new Natif.CURSORINFO();
            ci.cbSize = Marshal.SizeOf(typeof(Natif.CURSORINFO));
            handle = IntPtr.Zero;
            if (!Natif.GetCursorInfo(ref ci)) return false;
            handle = ci.hCursor;
            if ((ci.flags & Natif.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero) return true;
            return Transparent(ci.hCursor);
        }

        /// <summary>Aucun point visible dans ce curseur ?</summary>
        public static bool Transparent(IntPtr h)
        {
            lock (connus)
            {
                bool r;
                if (connus.TryGetValue(h, out r)) return r;
                r = Calculer(h);
                if (connus.Count > 64) connus.Clear();
                connus[h] = r;
                return r;
            }
        }

        private static bool Calculer(IntPtr h)
        {
            Natif.ICONINFO ii;
            if (!Natif.GetIconInfo(h, out ii)) return false;
            try
            {
                Natif.BITMAP bm;
                if (Natif.GetObject(ii.hbmMask, Marshal.SizeOf(typeof(Natif.BITMAP)), out bm) == 0) return false;
                int l = bm.bmWidth;
                bool mono = ii.hbmColor == IntPtr.Zero;
                int hMasque = bm.bmHeight;
                int haut = mono ? hMasque / 2 : hMasque;
                if (l <= 0 || haut <= 0 || l > 512 || hMasque > 1024) return false;
                uint[] masque = Pixels(ii.hbmMask, l, hMasque);
                if (masque == null) return false;
                if (mono)
                {
                    // moitié haute = masque ET (1 = transparent), moitié basse = masque OU-exclusif (1 = inverse l'écran)
                    for (int y = 0; y < haut; y++)
                        for (int x = 0; x < l; x++)
                        {
                            bool et = (masque[y * l + x] & 0xFFFFFF) != 0;
                            bool ou = (masque[(y + haut) * l + x] & 0xFFFFFF) != 0;
                            if (!et || ou) return false;
                        }
                    return true;
                }
                uint[] couleur = Pixels(ii.hbmColor, l, haut);
                if (couleur == null) return false;
                bool alpha = false;
                for (int i = 0; i < couleur.Length; i++) if ((couleur[i] >> 24) != 0) { alpha = true; break; }
                for (int i = 0; i < couleur.Length; i++)
                {
                    if (alpha)
                    {
                        if ((couleur[i] >> 24) != 0) return false;
                    }
                    else
                    {
                        bool et = (masque[i] & 0xFFFFFF) != 0;
                        if (!et || (couleur[i] & 0xFFFFFF) != 0) return false;
                    }
                }
                return true;
            }
            finally
            {
                if (ii.hbmMask != IntPtr.Zero) Natif.DeleteObject(ii.hbmMask);
                if (ii.hbmColor != IntPtr.Zero) Natif.DeleteObject(ii.hbmColor);
            }
        }

        private static uint[] Pixels(IntPtr bitmap, int l, int h)
        {
            Natif.BITMAPINFO bi = new Natif.BITMAPINFO();
            bi.bmiColors = new uint[256];
            bi.bmiHeader.biSize = Marshal.SizeOf(typeof(Natif.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = l;
            bi.bmiHeader.biHeight = -h; // de haut en bas
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            byte[] octets = new byte[l * h * 4];
            IntPtr dc = Natif.GetDC(IntPtr.Zero);
            try
            {
                if (Natif.GetDIBits(dc, bitmap, 0, (uint)h, octets, ref bi, 0) == 0) return null;
            }
            finally { Natif.ReleaseDC(IntPtr.Zero, dc); }
            uint[] p = new uint[l * h];
            Buffer.BlockCopy(octets, 0, p, 0, octets.Length);
            return p;
        }
    }
}
