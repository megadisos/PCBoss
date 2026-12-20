using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Text;
using System.Collections.Generic;

partial class Boss
{
    [DllImport("user32")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")]
    static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")]
    static extern bool IsIconic(IntPtr h);
    [DllImport("user32")]
    static extern bool IsZoomed(IntPtr h);
    [DllImport("user32")]
    static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32")]
    static extern int GetClassName(IntPtr h, StringBuilder b, int n);
    [DllImport("user32")]
    static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32")]
    static extern int GetWindowLong(IntPtr h, int n);
    [DllImport("user32")]
    static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")]
    static extern bool ShowWindowAsync(IntPtr h, int cmd);
    delegate bool EnumCallback(IntPtr h, IntPtr arg);
    [DllImport("user32")]
    static extern bool EnumWindows(EnumCallback cb, IntPtr arg);
    [DllImport("user32")]
    static extern bool GetWindowRect(IntPtr h, out Rect rect);
    [DllImport("user32")]
    static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [StructLayout(LayoutKind.Sequential)]
    struct Rect
    {
        public int left, top, right, bottom;
    }
    [DllImport("kernel32")]
    static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [StructLayout(LayoutKind.Sequential)]
    struct Memory
    {
        public uint length, load;
        public ulong total, free, page, pageFree, virtualTotal, virtualFree, ex;
    }
    [DllImport("kernel32")]
    static extern bool GlobalMemoryStatusEx(ref Memory m);
    long lastTotal, lastIdle;
    void Stats()
    {
        GetSystemTimes(out var idle, out var k, out var u);
        long total = k + u;
        int cpu = (int)Math.Max(0, Math.Min(100, 100 - 100 * (idle - lastIdle) / Math.Max(1, total - lastTotal)));
        lastTotal = total;
        lastIdle = idle;
        var mem = new Memory { length = (uint)Marshal.SizeOf(typeof(Memory)) };
        GlobalMemoryStatusEx(ref mem);
        var disk = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
        var model = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                                      "ProcessorNameString", "PC");
        Send(new { type = "stats", cpu, ram = mem.load, total = Math.Round(mem.total / 1073741824.0, 1),
                   disk = 100 - 100 * disk.AvailableFreeSpace / disk.TotalSize,
                   free = disk.AvailableFreeSpace / 1073741824, drive = disk.Name, model });
    }
    readonly Dictionary<IntPtr, (int pid, bool zoom)> hidden = new Dictionary<IntPtr, (int, bool)>();
    void Tidy()
    {
        var self = Process.GetCurrentProcess().Id;
        EnumWindows(
            (h, p) =>
            {
                if (!IsWindowVisible(h) || IsIconic(h) || GetWindowTextLength(h) == 0 ||
                    (GetWindowLong(h, -20) & 0x80) != 0 || (GetWindowLong(h, -16) & 0x20000) == 0)
                    return true;
                GetWindowThreadProcessId(h, out var pid);
                var b = new StringBuilder(256);
                GetClassName(h, b, 256);
                if (pid != self && b.ToString() != "Progman" && b.ToString() != "Shell_TrayWnd" &&
                    b.ToString() != "WorkerW")
                {
                    hidden[h] = (pid, IsZoomed(h));
                    ShowWindowAsync(h, 6);
                }
                return true;
            },
            IntPtr.Zero);
        SetForegroundWindow(Handle);
    }
    void Restore()
    {
        foreach (var e in hidden)
        {
            GetWindowThreadProcessId(e.Key, out var pid);
            if (pid == e.Value.pid && IsIconic(e.Key))
                ShowWindowAsync(e.Key, e.Value.zoom ? 3 : 9);
        }
        hidden.Clear();
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == 104)
        {
            GoHome();
            return;
        }
        base.WndProc(ref m);
        if (m.Msg == 0x007e && !firstSync) Ui(DisplaysChanged); // WM_DISPLAYCHANGE
    }
    void BringPanel()
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Show();
        Activate();
        BringToFront();
        SetForegroundWindow(Handle);
        panel.Focus();
    }
    void GoHome()
    {
        EndApp();
        BringPanel();
        Send(new { type = "home" });
    }
    Form floating;
    IntPtr appHandle;
    int appPid, launchVersion;
    string programId;
    readonly Dictionary<string, Process> launched = new Dictionary<string, Process>();
    void EndApp()
    {
        launchVersion++;
        floating?.Close();
        floating = null;
        if (appHandle != IntPtr.Zero)
        {
            GetWindowThreadProcessId(appHandle, out int pid);
            if (pid == appPid)
                ShowWindowAsync(appHandle, 6);
        }
        appHandle = IntPtr.Zero;
        programId = null;
    }
    async Task Launch(string id)
    {
        EndApp();
        int version = launchVersion;
        var cfg = json.Deserialize<Settings>(saved);
        var target = cfg.items.FirstOrDefault(t => t.id == id && t.kind == "app");
        if (target == null || !ValidExe(target.path))
            throw new Exception("Vuelve a elegir el programa desde el menú de la ventana.");
        var path = target.path;
        if (!launched.TryGetValue(path, out var p) || p.HasExited)
        {
            p = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path))
                    .FirstOrDefault(q =>
                                    {
                                        try
                                        {
                                            return q.MainWindowHandle != IntPtr.Zero &&
                                                   string.Equals(q.MainModule.FileName, path,
                                                                 StringComparison.OrdinalIgnoreCase);
                                        }
                                        catch
                                        {
                                            return false;
                                        }
                                    });
            if (p == null)
                p = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true,
                                                               WorkingDirectory = Path.GetDirectoryName(path),
                                                               WindowStyle = ProcessWindowStyle.Maximized });
            if (p != null)
                launched[path] = p;
        }
        floating = new Form { FormBorderStyle = FormBorderStyle.None,
                              Size = new Size(125, 38),
                              TopMost = true,
                              ShowInTaskbar = false,
                              StartPosition = FormStartPosition.Manual,
                              Location = new Point(Bounds.Left + 8, Bounds.Top + 8) };
        var back =
            new Button { Dock = DockStyle.Fill, Text = "◩   Mosaico", BackColor = Color.FromArgb(14, 32, 48),
                         ForeColor = Color.Aqua, FlatStyle = FlatStyle.Flat };
        back.Click += (s, e) => GoHome();
        floating.Controls.Add(back);
        floating.Show();
        for (int i = 0; i < 60 && p != null && !p.HasExited; i++)
        {
            if (version != launchVersion)
                return;
            p.Refresh();
            var hwnd = p.MainWindowHandle;
            if (hwnd != IntPtr.Zero)
            {
                appHandle = hwnd;
                appPid = p.Id;
                programId = target.@private ? null : id;
                MoveProgram(hwnd, appPid, Screen.FromControl(this));
                await Task.Delay(500);
                if (version == launchVersion && programId != null) await SampleProgram(id, null, hwnd, appPid);
                return;
            }
            await Task.Delay(180);
        }
    }
    static bool ValidExe(string p) =>
        !string.IsNullOrEmpty(p) && p.Length > 3 && p[1] == ':' && p[2] == '\\' &&
        Path.GetExtension(p).Equals(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(p) &&
        !string.Equals(p, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    static byte[] AppFrame(IntPtr h, int pid, int width = 1366)
    {
        GetWindowThreadProcessId(h, out var owner);
        if (h == IntPtr.Zero || owner != pid || IsIconic(h) || !GetWindowRect(h, out var rect))
            return null;
        int w = rect.right - rect.left, height = rect.bottom - rect.top;
        if (w <= 0 || height <= 0 || w > 7680 || height > 4320)
            return null;
        using (var bmp = new Bitmap(w, height))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                var dc = g.GetHdc();
                try
                {
                    if (!PrintWindow(h, dc, 2))
                        return null;
                }
                finally
                {
                    g.ReleaseHdc(dc);
                }
            }
            return Jpeg(bmp, width);
        }
    }
    static object Listing(string path, bool mini = false)
    {
        var list = new List<object>();
        string parent = "", label = "Este equipo";
        if (string.IsNullOrEmpty(path))
        {
            foreach (var name in new[] { Environment.SpecialFolder.DesktopDirectory,
                                         Environment.SpecialFolder.MyDocuments,
                                         Environment.SpecialFolder.MyPictures,
                                         Environment.SpecialFolder.MyVideos })
            {
                var p = Environment.GetFolderPath(name);
                if (Directory.Exists(p))
                    list.Add(new { dir = true, path = p, name = Path.GetFileName(p), size = "" });
            }
            string downloads =
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(downloads))
                list.Add(new { dir = true, path = downloads, name = "Descargas", size = "" });
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady))
                list.Add(new { dir = true, path = d.Name, name = d.Name,
                               size = (d.AvailableFreeSpace >> 30) + " GB libres" });
        }
        else
        {
            var info = new DirectoryInfo(path);
            parent = info.Parent?.FullName ?? "";
            label = info.FullName;
            var files = info.EnumerateFileSystemInfos()
                            .Where(f => (f.Attributes & FileAttributes.Hidden) == 0)
                            .Take(1001)
                            .ToList();
            if (files.Count > 1000)
                label += " · Primeros 1000 elementos";
            foreach (var f in files.Take(1000).OrderByDescending(f => f is DirectoryInfo).ThenBy(f => f.Name))
            {
                bool dir = f is DirectoryInfo;
                list.Add(new { dir, path = f.FullName, name = f.Name,
                               size = dir ? "" : Math.Ceiling(((FileInfo)f).Length / 1024.0) + " KB" });
            }
        }
        if (mini) return new { type = "folders", path, label, list = list.Take(8).ToArray() };
        return new { type = "files", path, label, parent, list };
    }
}
