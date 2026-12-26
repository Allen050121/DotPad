using System.Runtime.InteropServices;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Buffers.Binary;
class Pen
{
    [StructLayout(LayoutKind.Explicit, Size = 152)]
    struct P
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public uint kind;
        [FieldOffset(12)] public uint id;
        [FieldOffset(20)] public uint flags;
        [FieldOffset(40)] public int x;
        [FieldOffset(44)] public int y;
        [FieldOffset(108)] public uint mask;
        [FieldOffset(112)] public uint pressure;
    }
    [DllImport("user32.dll")] static extern IntPtr CreateSyntheticPointerDevice(uint t, uint n, uint m);
    [DllImport("user32.dll", SetLastError = true)] static extern bool InjectSyntheticPointerInput(IntPtr d, ref P p, uint n);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    const uint InRange = 2, Update = 0x20000, Up = 0x40000;
    static long visible; public static bool Active => Interlocked.Read(ref visible) > 0 && Environment.TickCount64 - Interlocked.Read(ref visible) < 400;
    static int rotation = 3, generation;
    static int DecodeRotation(byte state) => state switch
    {
        1 => 3, 2 => 0, 3 => 1, 4 => 2, _ => -1
    };
    static (int, int) MapPen(int x, int y, int maxX, int maxY, int width, int height, int orientation)
    {
        int Scale(int v, int max, int size) => (int)((long)v * (size - 1) / max);
        return orientation switch
        {
            0 => (Scale(x,maxX,width), Scale(y,maxY,height)),
            1 => (Scale(y,maxY,width), Scale(maxX-x,maxX,height)),
            2 => (Scale(maxX-x,maxX,width), Scale(maxY-y,maxY,height)),
            3 => (Scale(maxY-y,maxY,width), Scale(x,maxX,height)),
            _ => throw new ArgumentOutOfRangeException(nameof(orientation))
        };
    }
    static readonly object gate = new();
    static async Task ReadPen(int w, int h, IntPtr d)
    {
        string adb = Environment.GetEnvironmentVariable("DOTPAD_ADB") ?? "adb";
        int Axis(string name) => int.Parse(Environment.GetEnvironmentVariable("DOTPAD_" + name) ?? throw new Exception("Use Start.ps1"));
        int maxX = Axis("X"), maxY = Axis("Y"), maxP = Axis("PRESSURE");
        using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(adb, "exec-out cat /dev/input/" + (Environment.GetEnvironmentVariable("DOTPAD_EVENT") ?? throw new Exception("Missing pen device"))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { if (!proc.HasExited) proc.Kill(); } catch { } };
        bool inRange = false, down = false, armed = true, contact = false, hover = false;
        int seenGeneration = 0;
        int x = -1, y = -1, pressure = 0, frames = 0, peak = 0;
        P p = new() { type = 3, kind = 3, id = 1, mask = 1 };
        bool send(uint flags)
        {
            p.flags = flags;
            if (InjectSyntheticPointerInput(d, ref p, 1)) return true;
            Console.WriteLine($"Error {flags} {Marshal.GetLastWin32Error()}"); return false;
        }
        void lift(bool stayInRange)
        {
            if (!down) return;
            p.pressure = 0;
            if (!send(stayInRange ? Up | InRange : Up)) return;
            inRange = stayInRange;
            down = false; Console.WriteLine($"up {frames} peak {peak}");
        }
        void leave()
        {
            if (inRange && !down && send(Update)) inRange = false;
            Marker.At(-1, -1);
        }
        void stop() { armed = false; lift(false); leave(); }
        void syncRotation()
        {
            if (seenGeneration == generation) return;
            seenGeneration = generation;
            stop();
            armed = !contact;
        }
        using var timer = new System.Threading.Timer(_ => {
            lock (gate) { syncRotation(); if (!Active && (down || armed)) stop(); }
        }, null, 50, 50);
        try
        {
            var stream = proc.StandardOutput.BaseStream;
            byte[] data = new byte[24];
            Console.WriteLine("Direct USB ready");
            while (true)
            {
                await stream.ReadExactlyAsync(data);
                int type = BitConverter.ToUInt16(data, 16), code = BitConverter.ToUInt16(data, 18), v = BitConverter.ToInt32(data, 20);
                if (type == 3)
                {
                    if (code == 0) x = v; if (code == 1) y = v; if (code == 25) hover = v == 1; if (code == 24) pressure = v;
                }
                if (type == 1 && code == 320 && v == 0) { hover = false; contact = false; pressure = 0; }
                if (type == 1 && code == 330) contact = v != 0;
                if (type != 0 || code != 0) continue;
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                lock (gate)
                {
                    syncRotation();
                    if (!Active) { if (armed || down) stop(); continue; }
                    if (!contact) { lift(hover); armed = true; }
                    if (!contact && !hover) { leave(); continue; }
                    if (x < 0 || x > maxX || y < 0 || y > maxY) continue;
                    var (px, py) = MapPen(x, y, maxX, maxY, w, h, rotation);
                    if (contact && armed)
                    {
                        p.x = px; p.y = py; p.pressure = (uint)Math.Clamp(pressure * 1024 / maxP, 1, 1024);
                        if (!down)
                        {
                            frames = peak = 0; down = send(0x10006);
                            Console.WriteLine($"down {System.Diagnostics.Stopwatch.GetElapsedTime(now).TotalMilliseconds:F3}");
                        }
                        else send(0x20006);
                        frames++; peak = Math.Max(peak, (int)p.pressure);
                    }
                    else if (!contact && !down)
                    {
                        // Keep hover and strokes on the same Windows Ink pointer.
                        p.x = px; p.y = py; p.pressure = 0;
                        if (send(Update | InRange) && !inRange)
                        {
                            inRange = true;
                            Console.WriteLine("Pen hover");
                        }
                    }
                    Marker.At(px, py);
                }
            }
        }
        catch (Exception e) { Console.WriteLine("USB stopped " + e.Message); }
        finally { lock (gate) stop(); }
    }
    static async Task Main()
    {
        SetProcessDpiAwarenessContext(-4);
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
        var d = CreateSyntheticPointerDevice(3, 1, 3);
        if (d == 0) throw new Exception("Pen unavailable");
        Marker.Start();
        var reader = ReadPen(w, h, d);
        byte[] state = new byte[1];
        bool enabled = false;
        int failures = 0, lastOrientation = -1;
        while (!reader.IsCompleted)
        {
            try
            {
                using var socket = new System.Net.Sockets.TcpClient();
                await socket.ConnectAsync("127.0.0.1", int.Parse(Environment.GetEnvironmentVariable("DOTPAD_PORT")));
                using var link = socket.GetStream();
                while (!reader.IsCompleted)
                {
                    using var timeout = new CancellationTokenSource(1200);
                    await link.ReadExactlyAsync(state, timeout.Token);
                    failures = 0;
                    int next = DecodeRotation(state[0]);
                    lock (gate)
                    {
                        if (next >= 0 && next != rotation)
                        {
                            rotation = next;
                            generation++;
                        }
                        Interlocked.Exchange(ref visible, next >= 0 ? Environment.TickCount64 : 0);
                    }
                    if (enabled != (next >= 0)) { enabled = next >= 0; Console.WriteLine("Enabled " + enabled); }
                    if (next >= 0 && lastOrientation != next)
                    {
                        lastOrientation = next;
                        Console.WriteLine($"Rotation {90 * next}");
                    }
                }
            }
            catch (Exception) { if (++failures > 30) break; }
            finally { Interlocked.Exchange(ref visible, 0); if (enabled) { enabled = false; Console.WriteLine("Enabled False"); } }
            await Task.Delay(180);
        }
    }
}
