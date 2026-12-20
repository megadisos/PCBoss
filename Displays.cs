using System;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Boss
{
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int width, int height, uint flags);

    // Keep all coordinates in the same Windows desktop space, including negative positions.
    static Screen[] Desktops() => Screen.AllScreens.GroupBy(s => s.Bounds)
                                      .Select(g => g.First())
                                      .OrderBy(s => s.Bounds.Left)
                                      .ThenBy(s => s.Bounds.Top)
                                      .ToArray();

    void AnnounceDisplay(bool notify)
    {
        var screens = Desktops();
        var here = Screen.FromControl(this).Bounds;
        var index = Array.FindIndex(screens, s => s.Bounds == here);
        Send(new { type = "display", number = Math.Max(1, index + 1), count = screens.Length, notify });
    }

    void SwitchDisplay()
    {
        var screens = Desktops();
        if (screens.Length < 2)
        {
            AnnounceDisplay(true);
            return;
        }
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        var index = Array.FindIndex(screens, s => s.Bounds == Screen.FromControl(this).Bounds);
        PlaceOn(screens[(index + 1) % screens.Length]);
        AnnounceDisplay(true);
    }

    void PlaceOn(Screen destination)
    {
        Bounds = destination.Bounds;
        if (floating != null && !floating.IsDisposed)
            floating.Location = new Point(Bounds.Left + 8, Bounds.Top + 8);
        if (appHandle != IntPtr.Zero)
            MoveProgram(appHandle, appPid, destination);
        else
        {
            Activate();
            SetForegroundWindow(Handle);
        }
    }

    void MoveProgram(IntPtr h, int pid, Screen target)
    {
        GetWindowThreadProcessId(h, out int owner);
        if (owner != pid || h != appHandle)
            return;
        if (Screen.FromHandle(h).Bounds != target.Bounds)
        {
            // Restore, position and maximize in order on the program's own UI thread.
            var r = target.WorkingArea;
            ShowWindowAsync(h, 9);
            const uint asynchronous = 0x4000, noZOrder = 0x0004, noActivate = 0x0010;
            SetWindowPos(h, IntPtr.Zero, r.Left + r.Width / 10, r.Top + r.Height / 10, r.Width * 8 / 10,
                         r.Height * 8 / 10, asynchronous | noZOrder | noActivate);
        }
        ShowWindowAsync(h, 3);
        SetForegroundWindow(h);
    }

    void DisplaysChanged()
    {
        if (ending || !IsHandleCreated)
            return;
        if (WindowState != FormWindowState.Minimized)
            PlaceOn(Screen.FromControl(this));
        AnnounceDisplay(false);
    }
}
