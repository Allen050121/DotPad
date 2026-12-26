using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
sealed class Marker : Form
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x080800A0; return c; } }
    static Marker instance;
    static int packed = -1, pending;
    [StructLayout(LayoutKind.Sequential)]
    struct CursorInfo
    {
        public int size, flags;
        public IntPtr handle;
        public Point position;
    }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
    static bool NativeCursorVisible()
    {
        var info = new CursorInfo { size = Marshal.SizeOf<CursorInfo>() };
        return GetCursorInfo(ref info) && (info.flags & 1) != 0 && info.handle != IntPtr.Zero;
    }
    public static void Start()
    {
        var t = new Thread(() => { var f = new Marker(); var handle = f.Handle; instance = f; Console.WriteLine("Ring ready"); Application.Run(); });
        t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    public static void At(int x, int y)
    {

        Volatile.Write(ref packed, x < 0 ? -1 : (x << 16) | y);
        var f = instance;
        if (f != null && Interlocked.Exchange(ref pending, 1) == 0) f.BeginInvoke((Action)f.Render);
    }
    readonly System.Windows.Forms.Timer timer = new() { Interval = 32 };
    Marker()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual;
        BackColor = TransparencyKey = Color.Magenta; ClientSize = new Size(25, 25);
        timer.Tick += (_, _) => { if (Volatile.Read(ref packed) >= 0 && Visible != (Pen.Active && !NativeCursorVisible())) Render(); }; timer.Start();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        using var outer = new System.Drawing.Pen(Color.White, 1);
        using var inner = new System.Drawing.Pen(Color.Black, 1);
        e.Graphics.DrawEllipse(outer, 6, 6, 12, 12); e.Graphics.DrawEllipse(inner, 7, 7, 10, 10);
    }
    int seen;
    void Render()
    {
        Interlocked.Exchange(ref pending, 0); int v = Volatile.Read(ref packed);
        if (v < 0 || !Pen.Active || NativeCursorVisible()) { if (Visible) Hide(); return; }
        int x = (v >> 16) - 12, y = (v & 65535) - 12;
        if (!Visible) { Location = new Point(x, y); Show(); }
        if (SetWindowPos(Handle, new IntPtr(-1), x, y, 0, 0, 0x11) && ++seen % 250 == 1) Console.WriteLine("Ring moved " + seen);
    }
}
