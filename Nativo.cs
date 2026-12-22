using System.Runtime.InteropServices;

namespace FrostShot;

static class Nativo
{
    public const int WM_HOTKEY = 0x0312;
    public const int WM_DPICHANGED = 0x02E0;
    public const uint ModShift = 0x4;
    public const uint ModNoRepeat = 0x4000;
    public const int EstiloTransparente = 0x20;
    public const int EstiloFerramenta = 0x80;
    public const int EstiloSemFoco = 0x08000000;

    [StructLayout(LayoutKind.Sequential)]
    struct Ponto { public int X, Y; }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr janela, int id, uint mod, uint tecla);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr janela, int id);

    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr janela, uint modo);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr janela);

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(Ponto p, uint modo);

    public static void EsconderDaCaptura(IntPtr janela) => SetWindowDisplayAffinity(janela, 0x11);

    public static long Monitor(Rectangle r) =>
        MonitorFromPoint(new Ponto { X = r.X + r.Width / 2, Y = r.Y + r.Height / 2 }, 2).ToInt64();
}
