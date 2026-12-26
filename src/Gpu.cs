using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Autumn
{
    // Presentazione GPU (autumn_gpu.dll): la DIB dipinta dal blitter originale viene caricata
    // su una texture D3D11 e composta da DirectComposition. Se la DLL o la GPU non ci sono,
    // Available e' false e Overlay usa il percorso originale (UpdateLayeredWindowIndirect).
    static class Gpu
    {
        [DllImport("autumn_gpu.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int ag_probe();
        [DllImport("autumn_gpu.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        static extern int ag_adapter(StringBuilder name, int n);
        [DllImport("autumn_gpu.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr ag_create(IntPtr hwnd, int w, int h);
        [DllImport("autumn_gpu.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int ag_upload(IntPtr h, int x, int y, int w, int height, IntPtr bits, int pitch);
        [DllImport("autumn_gpu.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int ag_present(IntPtr h);
        [DllImport("autumn_gpu.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern void ag_destroy(IntPtr h);

        static int probed = -1;

        public static bool Available
        {
            get
            {
                if (probed < 0)
                {
                    try { probed = ag_probe() != 0 ? 1 : 0; }
                    catch (Exception) { probed = 0; }
                }
                return probed == 1;
            }
        }

        public static string AdapterName
        {
            get
            {
                try
                {
                    var sb = new StringBuilder(256);
                    if (ag_adapter(sb, sb.Capacity) != 0) return sb.ToString();
                }
                catch (Exception) { }
                return null;
            }
        }

        public static IntPtr Create(IntPtr hwnd, int w, int h)
        {
            try { return ag_create(hwnd, w, h); }
            catch (Exception) { return IntPtr.Zero; }
        }

        public static bool Upload(IntPtr h, Rectangle r, IntPtr bits, int pitch)
        {
            try { return ag_upload(h, r.Left, r.Top, r.Width, r.Height, bits, pitch) != 0; }
            catch (Exception) { return false; }
        }

        public static bool Present(IntPtr h)
        {
            try { return ag_present(h) != 0; }
            catch (Exception) { return false; }
        }

        public static void Destroy(IntPtr h)
        {
            try { if (h != IntPtr.Zero) ag_destroy(h); }
            catch (Exception) { }
        }
    }
}
