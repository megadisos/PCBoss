using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

partial class Boss
{
    // This list never goes into Mobile.Catalog. URLs and file paths stay on this PC.
    class Tile
    {
        public string id { get; set; }
        public string kind { get; set; }
        public string url { get; set; }
        public string path { get; set; }
    }
    Tile[] tiles = Array.Empty<Tile>();
    readonly Dictionary<string, DateTime> nextPreview = new Dictionary<string, DateTime>();
    CancellationTokenSource previewStop;
    bool previewBusy, appBusy;
    int period = 180, previewVersion;
    string plan = "";
    bool Mosaic => !ending && previews && WindowState != FormWindowState.Minimized && tiles.Length > 0;

    void CancelPreview()
    {
        previewVersion++;
        previewStop?.Cancel();
    }

    void SetTiles(string list, int interval)
    {
        period = interval == 60 || interval == 300 || interval == 0 ? interval : 180;
        if (plan != list)
        {
            plan = list;
            CancelPreview();
            tiles = json.Deserialize<Tile[]>(list).Take(12).ToArray();
        }
        if (!previews)
            nextPreview.Clear();
        if (Mosaic)
            Ui(PreviewTick);
    }

    void RequestRefresh()
    {
        if (!Mosaic)
            return;
        foreach (var x in tiles)
            nextPreview.Remove(x.id);
        PreviewTick();
    }

    void Defer(string id, int seconds)
    {
        nextPreview[id] = seconds == 0 ? DateTime.MaxValue : DateTime.UtcNow.AddSeconds(seconds);
    }

    void PreviewTick()
    {
        if (!Mosaic || !Enabled)
            return;
        bool Due(Tile t) => !nextPreview.TryGetValue(t.id, out var when) || when <= DateTime.UtcNow;
        if (!previewBusy)
        {
            var item = tiles.Where(t => t.kind == "web" && WebUrl(t.url) && Due(t))
                           .OrderBy(t => nextPreview.TryGetValue(t.id, out var due) ? due : DateTime.MinValue)
                           .FirstOrDefault();
            if (item != null)
                RunPreview(item);
        }
        if (!appBusy)
        {
            var app = tiles.FirstOrDefault(t => t.kind == "app" && Due(t));
            if (app != null)
            {
                Defer(app.id, 12);
                _ = SampleProgram(app.id, app.path);
            }
        }
    }

    // Only one temporary WebView is allowed at a time. Keep it below the dashboard
    // but renderable. A hidden or minimized control can return an empty bitmap.
    async void RunPreview(Tile item)
    {
        previewBusy = true;
        var generation = previewVersion;
        using (var source = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
        {
            previewStop = source;
            string data = null;
            try
            {
                Send(new { type = "preview", id = item.id, status = "loading" });
                data = await BackgroundPage(item, source.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.GetType().Name);
            }
            finally
            {
                previewStop = null;
                previewBusy = false;
                if (generation == previewVersion && Mosaic)
                {
                    Defer(item.id, data == null && period != 0 ? 60 : period);
                    Send(new { type = "preview", id = item.id, status = data == null ? "unavailable" : "ready",
                               data });
                }
                if (Mosaic)
                    Ui(PreviewTick);
            }
        }
    }

    static async Task AwaitPreview(Task job, CancellationToken token)
    {
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (token.Register(() => cancelled.TrySetResult(true)))
        {
            await Task.WhenAny(job, cancelled.Task);
            token.ThrowIfCancellationRequested();
            await job;
        }
    }

    static bool HasContent(byte[] data)
    {
        if (data == null || data.Length < 100)
            return false;
        using (var input = new MemoryStream(data)) using (var img = new Bitmap(input))
        {
            var first = img.GetPixel(0, 0);
            for (int y = 2; y < img.Height; y += 5)
                for (int x = 2; x < img.Width; x += 5)
                {
                    var px = img.GetPixel(x, y);
                    if (Math.Abs(px.R - first.R) + Math.Abs(px.G - first.G) + Math.Abs(px.B - first.B) > 36)
                        return true;
                }
            return false;
        }
    }

    async Task<string> BackgroundPage(Tile item, CancellationToken token)
    {
        bool reused = cache.TryGetValue(item.id, out var view) && !view.IsDisposed && view.CoreWebView2 != null;
        if (!reused)
        {
            // Use a desktop viewport. The UI scales it down without cropping.
            int width = Math.Max(640, Math.Min(1200, ClientSize.Width - 4));
            view = new WebView2 { Bounds = new Rectangle(0, 0, width, width * 9 / 16), TabStop = false,
                                  Enabled = false };
            Controls.Add(view);
        }
        try
        {
            view.SendToBack();
            view.Visible = true;
            if (!reused)
            {
                await AwaitPreview(view.EnsureCoreWebView2Async(env), token);
                token.ThrowIfCancellationRequested();
                var c = view.CoreWebView2;
                c.Settings.IsWebMessageEnabled = false;
                c.Settings.AreHostObjectsAllowed = false;
                c.Settings.AreDefaultScriptDialogsEnabled = false;
                c.Settings.AreDevToolsEnabled = false;
                c.Settings.AreDefaultContextMenusEnabled = false;
                c.IsMuted = true;
                c.NewWindowRequested += (s, e) => e.Handled = true;
                c.DownloadStarting += (s, e) => e.Cancel = true;
                c.BasicAuthenticationRequested += (s, e) => e.Cancel = true;
                c.LaunchingExternalUriScheme += (s, e) => e.Cancel = true;
                c.PermissionRequested += (s, e) =>
                {
                    e.SavesInProfile = false;
                    e.State = CoreWebView2PermissionState.Deny;
                };
                c.NavigationStarting += (s, e) =>
                {
                    if (!WebUrl(e.Uri))
                        e.Cancel = true;
                };
                var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                c.DOMContentLoaded += (s, e) =>
                {
                    if (WebUrl(c.Source))
                        ready.TrySetResult(true);
                };
                c.NavigationCompleted += (s, e) =>
                {
                    if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled && WebUrl(c.Source))
                        ready.TrySetResult(e.IsSuccess);
                };
                c.Navigate(item.url);
                await AwaitPreview(ready.Task, token);
                if (!ready.Task.Result)
                    return null;
                await Task.Delay(1500, token);
            }
            else
                await Task.Delay(320, token);

            for (var attempt = 0; attempt < 3; attempt++)
            {
                token.ThrowIfCancellationRequested();
                if (view == web || !Mosaic)
                    return null;
                var capture = Snap(view, 720);
                await AwaitPreview(capture, token);
                var bytes = await capture;
                if (HasContent(bytes))
                    return Convert.ToBase64String(bytes);
                await Task.Delay(1050, token);
            }
            return null;
        }
        finally
        {
            if (!view.IsDisposed && view != web)
            {
                if (reused)
                    view.Visible = false;
                else
                    view.Dispose();
            }
        }
    }

    // Sample already-running, registered programs before normal startup minimization.
    // A slow external window must not hold up the desktop.
    async Task SampleBeforeTidy()
    {
        var initial = previewVersion;
        var timer = Stopwatch.StartNew();
        foreach (var tile in tiles.Where(x => x.kind == "app"))
        {
            if (initial != previewVersion || !Mosaic || timer.ElapsedMilliseconds >= 800)
                break;
            Defer(tile.id, 12);
            await Task.WhenAny(SampleProgram(tile.id, tile.path),
                               Task.Delay(800 - (int)Math.Min(timer.ElapsedMilliseconds, 800)));
        }
        if (!ending && WindowState != FormWindowState.Minimized && initial == previewVersion)
            Tidy();
    }

    // Read a registered application's own window only. Do not launch programs
    // or take a desktop screenshot to populate the grid.
    async Task SampleProgram(string id, string path, IntPtr handle = default, int processId = 0)
    {
        if (appBusy || !previews || ending || id == null || WindowState == FormWindowState.Minimized)
            return;
        appBusy = true;
        var version = previewVersion;
        try
        {
            var result = await Task.Run(
                () =>
                {
                    if (handle != IntPtr.Zero)
                        return AppFrame(handle, processId, 720);
                    if (!ValidExe(path))
                        return null;
                    var matches = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
                    try
                    {
                        foreach (var p in matches)
                        {
                            try
                            {
                                if (p.MainWindowHandle != IntPtr.Zero &&
                                    string.Equals(p.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
                                    return AppFrame(p.MainWindowHandle, p.Id, 720);
                            }
                            catch
                            { /* Other integrity level or already closed. */
                            }
                        }
                    }
                    finally
                    {
                        foreach (var p in matches)
                            p.Dispose();
                    }
                    return null;
                });
            if (version == previewVersion && previews && !ending && HasContent(result))
                Send(new { type = "shot", id, data = Convert.ToBase64String(result) });
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.GetType().Name);
        }
        finally
        {
            appBusy = false;
        }
    }
}
