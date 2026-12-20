using System;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Linq;
using System.Threading.Tasks;
using System.Net.Http;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using QRCoder;

partial class Boss : Form
{
    [STAThread]
    static void Main()
    {
        using (var mutex = new System.Threading.Mutex(true, @"Local\PCBoss_1", out bool first))
        {
            if (!first)
            {
                MessageBox.Show("PCBoss ya está abierto. Usa Ctrl + Alt + M.");
                return;
            }
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Boss());
        }
    }
    class Item
    {
        public string id { get; set; }
        public string path { get; set; }
        public string kind { get; set; }
        public bool @private { get; set; }
    }
    class Settings
    {
        public Item[] items { get; set; }
        public bool minimize { get; set; } = true;
    }
    readonly string dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCBoss");
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8000000 };
    readonly WebView2 panel =
        new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(6, 11, 21) };
    readonly Timer tick = new Timer { Interval = 1000 };
    readonly HttpClient local =
        new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) {
            Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 6000000
        };
    CoreWebView2Environment env;
    Mobile mobile;
    Speech speech;
    string file, saved = "", catalog = "{}", vta = "", activeId = "";
    int seconds = 0, epoch = 0;
    bool hotkey, firstSync = true, light = true, previews = true, sharingBusy = false, camBusy = false,
                 speechBusy = false, ending = false;
    WebView2 web;
    readonly Dictionary<string, WebView2> cache = new Dictionary<string, WebView2>();
    static string Resource(string name)
    {
        using (var r = new StreamReader(
                   Assembly.GetExecutingAssembly().GetManifestResourceStream(name))) return r.ReadToEnd();
    }
    Boss()
    {
        Text = "PCBoss 1.1";
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        Bounds = Screen.FromPoint(Cursor.Position).Bounds;
        BackColor = Color.FromArgb(6, 11, 21);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Controls.Add(panel);
        Shown += async (s, e) =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                file = Path.Combine(dir, "panel.json");
                if (File.Exists(file))
                {
                    saved = File.ReadAllText(file);
                    try
                    {
                        if (json.Deserialize<Settings>(saved)?.items == null)
                            throw new Exception();
                    }
                    catch
                    {
                        File.Copy(file, file + "." + DateTime.Now.Ticks + ".bak");
                        saved = "";
                    }
                }
                if (File.Exists(Path.Combine(dir, "visor.txt")))
                    vta = File.ReadAllText(Path.Combine(dir, "visor.txt"));
                env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(dir, "perfil"));
                await panel.EnsureCoreWebView2Async(env);
                var core = panel.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsPinchZoomEnabled = false;
                core.Settings.AreHostObjectsAllowed = false;
                bool loadingPanel = true;
                core.NavigationStarting += (o, a) =>
                {
                    if (!loadingPanel)
                        a.Cancel = true;
                    loadingPanel = false;
                };
                panel.AllowExternalDrop = false;
                core.NewWindowRequested += (o, a) => a.Handled = true;
                core.WebMessageReceived += MessageReceived;
                hotkey = RegisterHotKey(Handle, 104, 3, (uint)Keys.M);
                tick.Tick += Tick;
                core.NavigateToString(Resource("panel"));
            }
            catch (Exception err)
            {
                if (MessageBox.Show("Extrae toda la carpeta y comprueba que tengas WebView2 Runtime. ¿Abrir la " +
                                    "descarga de Microsoft?\n\n" +
                                        err.Message,
                                    "PCBoss", MessageBoxButtons.YesNo) == DialogResult.Yes)
                    External("https://developer.microsoft.com/microsoft-edge/webview2/");
                Close();
            }
        };
        Resize += (s, e) =>
        {
            if (WindowState == FormWindowState.Minimized)
            {
                CancelPreview();
                Restore();
            }
        };
        FormClosing += (s, e) =>
        {
            ending = true;
            CancelPreview();
            tick.Stop();
            EndApp();
            mobile?.Dispose();
            speech?.Dispose();
            UnregisterHotKey(Handle, 104);
            Restore();
            local.Dispose();
        };
    }
    void Send(object message)
    {
        if (ending || IsDisposed || panel.IsDisposed)
            return;
        panel.CoreWebView2?.PostWebMessageAsJson(json.Serialize(message));
    }
    void Ui(Action a)
    {
        if (!ending && IsHandleCreated)
            try
            {
                BeginInvoke(a);
            }
            catch (InvalidOperationException)
            {
            }
    }
    void Notify(string text) => Send(new { type = "message", text });
    static bool WebUrl(string s) =>
        Uri.TryCreate(s, UriKind.Absolute, out var u) &&
        (u.Scheme == "http" || u.Scheme == "https") && string.IsNullOrEmpty(u.UserInfo);
    static void External(string s)
    {
        if (WebUrl(s))
            Process.Start(new ProcessStartInfo(new Uri(s).AbsoluteUri) { UseShellExecute = true });
    }
    async void MessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (ending)
            return;
        try
        {
            var msg = json.Deserialize<Dictionary<string, object>>(args.WebMessageAsJson);
            string S(string key) => msg.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";
            bool B(string k) => S(k) == "True";
            string id = S("id"), path = S("path");
            switch (S("action"))
            {
            case "ready":
                Send(new { type = "ready", data = saved });
                tick.Start();
                AnnounceDisplay(false);
                Stats();
                if (!hotkey)
                    Notify("Ctrl + Alt + M está en uso. Usa el botón Mosaico.");
                break;
            case "sync":
                catalog = S("catalog");
                if (mobile != null)
                {
                    mobile.Catalog = catalog;
                    mobile.Image = null;
                }
                light = B("light");
                previews = B("previews");
                if (light)
                    Trim();
                SetTiles(S("tiles"), int.TryParse(S("interval"), out int interval) ? interval : 180);
                if (firstSync)
                {
                    firstSync = false;
                    if (B("minimize"))
                        await SampleBeforeTidy();
                }
                break;
            case "display":
                SwitchDisplay();
                break;
            case "refresh":
                RequestRefresh();
                if (Mosaic && !camBusy && tiles.Any(x=>x.kind=="cam")) Camera();
                break;
            case "save":
                var data = S("data");
                if (json.Deserialize<Settings>(data)?.items == null)
                    return;
                File.WriteAllText(file + ".tmp", data, Encoding.UTF8);
                if (File.Exists(file))
                    File.Replace(file + ".tmp", file, file + ".bak");
                else
                    File.Move(file + ".tmp", file);
                saved = data;
                Send(new { type = "saved" });
                break;
            case "min":
                if (mobile != null)
                    mobile.Image = null;
                WindowState = FormWindowState.Minimized;
                break;
            case "quit":
                Close();
                break;
            case "web":
                await Open(id, S("url"), B("cam"), int.Parse(S("top")));
                break;
            case "forget":
                CancelPreview();
                nextPreview.Remove(id);
                if (cache.TryGetValue(id, out var old))
                {
                    cache.Remove(id);
                    old.Dispose();
                }
                break;
            case "hide":
                EndApp();
                HideWeb();
                BringPanel();
                break;
            case "reload":
                web?.Reload();
                break;
            case "back":
                if (web != null && web.CanGoBack)
                    web.GoBack();
                break;
            case "external":
                External(S("url"));
                break;
            case "voice":
                await Voice(B("on"), S("words"));
                break;
            case "pick":
                using (var d = new OpenFileDialog { Title = "Elegir una aplicación de confianza",
                                                    Filter = "Programa de Windows|*.exe" })
                {
                    if (d.ShowDialog(this) == DialogResult.OK && ValidExe(d.FileName))
                        Send(new { type = "picked", path = d.FileName,
                                   name = Path.GetFileNameWithoutExtension(d.FileName) });
                }
                break;
            case "launch":
                await Launch(id);
                break;
            case "link":
                Link();
                break;
            case "folders":
                try
                {
                    var folders = await Task.Run(() => Listing(path, true));
                    if (previews && !ending) Send(folders);
                }
                catch { Send(new {type="folderError"}); }
                break;
            case "list":
                Send(await Task.Run(() => Listing(path)));
                break;
            case "explorer":
                if (path == "" || Directory.Exists(path) || File.Exists(path))
                    Process.Start(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                        path == "" ? "shell:MyComputerFolder"
                                   : (File.Exists(path) ? "/select," : "") + "\"" + path + "\"");
                break;
            case "adapters":
                Send(new { type = "adapters", ips = Mobile.Interfaces().ToArray() });
                break;
            case "start":
                Pair(S("ip"), B("share"));
                break;
            case "stop":
                mobile?.Dispose();
                mobile = null;
                break;
            case "share":
                if (mobile != null)
                {
                    mobile.Share = B("share");
                    mobile.Image = null;
                }
                break;
            }
        }
        catch (Exception e)
        {
            Notify(e.Message);
        }
    }
    async Task Voice(bool on, string words)
    {
        if (speechBusy)
            return;
        if (!on)
        {
            speech?.Dispose();
            speech = null;
            Send(new { type = "voice", on = false });
            return;
        }
        speechBusy = true;
        Notify("Preparando el reconocimiento local…");
        var service = new Speech();
        try
        {
            await Task.Run(
                () => service.Start(words,
                                    text => Ui(() =>
                                               {
                                                   if (speech == service)
                                                       Send(new { type = "speech", text, mobile = false });
                                               }),
                                    () => Ui(() =>
                                             {
                                                 if (speech == service)
                                                 {
                                                     speech.Dispose();
                                                     speech = null;
                                                     Send(new { type = "voice", on = false,
                                                                text = "Se perdió el micrófono." });
                                                 }
                                             })));
            if (ending)
            {
                service.Dispose();
                return;
            }
            speech = service;
            Send(new { type = "voice", on = true, text = "Escuchando en este PC" });
        }
        catch (Exception e)
        {
            service.Dispose();
            Send(new { type = "voice", on = false, text = e.Message });
        }
        finally
        {
            speechBusy = false;
        }
    }
    void Pair(string ip, bool share)
    {
        mobile?.Dispose();
        mobile = null;
        Mobile server = null;
        server = new Mobile(ip, Resource("remote"),
                            s => Ui(() =>
                                    {
                                        if (mobile != server)
                                            return;
                                        if (s.StartsWith("open:"))
                                            Send(new { type = "remote", id = s.Substring(5) });
                                        else if (s.StartsWith("voice:"))
                                            Send(new { type = "speech", text = s.Substring(6), mobile = true });
                                    }));
        mobile = server;
        mobile.Catalog = catalog;
        mobile.Share = share;
        using (var generator = new QRCodeGenerator()) using (
            var data = generator.CreateQrCode("http://" + mobile.Host + "/#" + mobile.Key,
                                              QRCodeGenerator.ECCLevel.M)) using (var code =
                                                                                      new PngByteQRCode(data))
        {
            Send(new { type = "paired", host = mobile.Host, key = mobile.Key,
                       qr = Convert.ToBase64String(code.GetGraphic(7)), share });
        }
    }
    void Tick(object sender, EventArgs e)
    {
        if (ending)
            return;
        try
        {
            if (seconds++ % 2 == 0)
                Stats();
            PreviewTick();
            if (seconds % 2 == 1 && programId != null && appHandle != IntPtr.Zero && previews)
                _ = SampleProgram(programId, null, appHandle, appPid);
            if (seconds % 4 == 1 && !camBusy && Mosaic && tiles.Any(x=>x.kind=="cam"))
                Camera();
            var m = mobile;
            if (m != null && m.Share && !sharingBusy &&
                DateTime.UtcNow.Ticks - System.Threading.Interlocked.Read(ref m.Requested) <
                    TimeSpan.TicksPerSecond * 4)
                StreamFrame(m);
        }
        catch
        {
        }
    }
    static byte[] Jpeg(Image img, int max)
    {
        var w = Math.Min(max, img.Width);
        var h = Math.Max(1, (int)((double)img.Height * w / img.Width));
        using (var output = new MemoryStream()) using (var resized = new Bitmap(img, w, h))
        {
            resized.Save(output, ImageFormat.Jpeg);
            return output.ToArray();
        }
    }
    static async Task<byte[]> Snap(WebView2 v, int width)
    {
        if (v == null || v.IsDisposed || v.CoreWebView2 == null)
            return null;
        using (var ms = new MemoryStream())
        {
            await v.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, ms);
            ms.Position = 0;
            using (var img = Image.FromStream(ms)) return Jpeg(img, width);
        }
    }
    async void StreamFrame(Mobile m)
    {
        sharingBusy = true;
        int version = epoch;
        var h = appHandle;
        var pid = appPid;
        try
        {
            if (WindowState == FormWindowState.Minimized || !Enabled)
            {
                m.Image = null;
                return;
            }
            if (await panel.CoreWebView2.ExecuteScriptAsync("document.querySelector('dialog').open") != "false")
            {
                m.Image = null;
                return;
            }
            byte[] image =
                h != IntPtr.Zero ? await Task.Run(() => AppFrame(h, pid)) : await Snap(web ?? panel, 1366);
            if (m == mobile && version == epoch && m.Share && h == appHandle &&
                await panel.CoreWebView2.ExecuteScriptAsync("document.querySelector('dialog').open") == "false")
                m.Image = image;
        }
        catch
        {
            m.Image = null;
        }
        finally
        {
            sharingBusy = false;
        }
    }
    void Trim()
    {
        foreach (var k in cache.Keys.ToList())
            if (cache[k] != web)
            {
                cache[k].Dispose();
                cache.Remove(k);
            }
    }
    async void HideWeb()
    {
        epoch++;
        var v = web;
        string id = activeId;
        web = null;
        activeId = "";
        if (v == null || v.IsDisposed)
            return;
        bool close = light || id == "cam" || v.CoreWebView2 == null;
        if (close)
            cache.Remove(id);
        try
        {
            if (previews && id != "cam") Defer(id, period);
            var snap = previews && id != "cam" ? Snap(v, 720) : Task.FromResult<byte[]>(null);
            v.Visible = false;
            if (v.CoreWebView2 != null)
                v.CoreWebView2.IsMuted = true;
            var data = await snap;
            if (previews && HasContent(data))
                Send(new { type = "shot", id, data = Convert.ToBase64String(data) });
            else if (id != "cam") nextPreview.Remove(id);
        }
        catch
        {
            nextPreview.Remove(id);
        }
        finally
        {
            if (close)
                v.Dispose();
        }
    }
    void Fail(string id, string text)
    {
        if (id != activeId)
            return;
        if (web != null)
        {
            cache.Remove(id);
            web.Dispose();
            web = null;
        }
        Send(new { type = "fail", id, text });
    }
    async Task Open(string id, string url, bool cam, int top)
    {
        int version = ++epoch;
        activeId = id;
        if (!WebUrl(url))
            return;
        try
        {
            if (cam && !await CheckViewer(version))
            {
                if (version == epoch)
                    Fail(id, "Inicia el Visor VTA+ que ya usas o vincula VisorVTA.exe, iniciar.bat o app.py de " +
                             "su carpeta instalada. Después pulsa Reintentar.");
                return;
            }
            if (version != epoch)
                return;
            if (cache.TryGetValue(id, out var existing))
            {
                web = existing;
                web.Visible = true;
                web.BringToFront();
                web.CoreWebView2.IsMuted = false;
                web.Focus();
                Send(new { type = "location", id, url = web.Source.AbsoluteUri });
                return;
            }
            var v = new WebView2 { Bounds = new Rectangle(0, top, ClientSize.Width, ClientSize.Height - top),
                                   Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right |
                                            AnchorStyles.Bottom };
            web = v;
            Controls.Add(v);
            v.BringToFront();
            await v.EnsureCoreWebView2Async(env);
            if (version != epoch || v.IsDisposed)
            {
                v.Dispose();
                return;
            }
            cache[id] = v;
            var core = v.CoreWebView2;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDevToolsEnabled = false;
            core.NavigationStarting += (o, a) =>
            {
                if (!WebUrl(a.Uri) && !a.Uri.StartsWith("blob:") && a.Uri != "about:blank")
                    a.Cancel = true;
            };
            core.SourceChanged += (o, a) =>
            {
                if (v == web && WebUrl(core.Source))
                    Send(new { type = "location", id, url = core.Source });
            };
            core.NavigationCompleted += (o, a) =>
            {
                if (!a.IsSuccess && a.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled && web == v)
                    Ui(() =>
                       {
                           if (web == v)
                               Fail(id, "No se pudo cargar la página. Revisa la conexión o usa Navegador. " +
                                            a.WebErrorStatus);
                       });
            };
            core.NewWindowRequested += (o, a) =>
            {
                a.Handled = true;
                if (a.IsUserInitiated && WebUrl(a.Uri))
                    Ui(() => External(a.Uri));
            };
            core.WindowCloseRequested += (o, a) =>
            {
                if (web == v)
                    Ui(GoHome);
            };
            v.KeyDown += (o, a) =>
            {
                if (a.KeyCode == Keys.Escape)
                {
                    a.Handled = true;
                    Ui(GoHome);
                }
            };
            core.Navigate(url);
            v.Focus();
        }
        catch (Exception ex)
        {
            if (version == epoch)
                Fail(id, ex.Message);
        }
    }
    const string Root = "http://127.0.0.1:8765/";
    void Link()
    {
        using (var d = new OpenFileDialog { Title = "Selecciona el Visor VTA+ que instalaste",
                                            Filter = "Visor VTA+|VisorVTA.exe;iniciar.bat;app.py" })
        {
            if (d.ShowDialog(this) != DialogResult.OK)
                return;
            string path = d.FileName;
            if (Path.GetFileName(path).Equals("iniciar.bat", StringComparison.OrdinalIgnoreCase))
                path = Path.Combine(Path.GetDirectoryName(path), "app.py");
            if (!File.Exists(path) ||
                !(Path.GetFileName(path).Equals("app.py", StringComparison.OrdinalIgnoreCase) ||
                  Path.GetFileName(path).Equals("VisorVTA.exe", StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Elige la instalación de Visor VTA+.");
            if (path.EndsWith(".py", StringComparison.OrdinalIgnoreCase) &&
                !File.Exists(Path.Combine(Path.GetDirectoryName(path), @".venv\Scripts\python.exe")))
                throw new Exception(
                    "Ejecuta iniciar.bat del visor una vez para preparar su entorno y luego vincúlalo.");
            if (MessageBox.Show(this,
                                "PCBoss podrá iniciar este visor cuando abras Cámaras, también desde el control " +
                                "móvil. Comprueba que es tu instalación de confianza.\n\n" +
                                    path,
                                "Vincular visor", MessageBoxButtons.OKCancel) != DialogResult.OK)
                return;
            File.WriteAllText(Path.Combine(dir, "visor.txt"), path);
            vta = path;
            Notify("Visor vinculado. Pulsa Reintentar o abre Cámaras.");
        }
    }
    async Task<bool> Ready()
    {
        try
        {
            return (await local.GetStringAsync(Root)).Contains("<title>Visor VTA+</title>");
        }
        catch
        {
            return false;
        }
    }
    DateTime lastLaunch;
    async Task<bool> CheckViewer(int version)
    {
        if (await Ready())
            return true;
        if (version != epoch || !File.Exists(vta))
            return false;
        if ((DateTime.Now - lastLaunch).TotalSeconds > 20)
        {
            lastLaunch = DateTime.Now;
            string folder = Path.GetDirectoryName(vta);
            bool py = vta.EndsWith(".py", StringComparison.OrdinalIgnoreCase);
            var start = new ProcessStartInfo(py ? Path.Combine(folder, @".venv\Scripts\python.exe") : vta,
                                             py ? "app.py --no-browser" : "--no-browser") {
                WorkingDirectory = folder, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Minimized
            };
            start.EnvironmentVariables["PYTHONUTF8"] = "1";
            Process.Start(start);
        }
        for (int i = 0; i < 18 && epoch == version; i++)
        {
            await Task.Delay(700);
            if (await Ready())
                return true;
        }
        return false;
    }
    class ViewerCameras { public ViewerId[] cameras { get; set; } }
    class ViewerId { public string id { get; set; } }
    async void Camera()
    {
        camBusy = true;
        try
        {
            if (!await Ready())
                return;
            var status =
                json.Deserialize<Dictionary<string, object>>(await local.GetStringAsync(Root + "api/status"));
            var workers = (Dictionary<string, object>)status["workers"];
            var key = workers.Keys.FirstOrDefault();
            // The viewer starts a worker lazily when the first snapshot is requested.
            if (key == null)
            {
                var cfg = json.Deserialize<ViewerCameras>(await local.GetStringAsync(Root + "api/config"));
                key = cfg?.cameras?.FirstOrDefault()?.id;
            }
            if (!Mosaic || !tiles.Any(x=>x.kind=="cam")) return;
            if (key == null || !System.Text.RegularExpressions.Regex.IsMatch(key, @"^[a-zA-Z0-9_-]+$"))
                return;
            var bytes = await local.GetByteArrayAsync(Root + "snapshot/" + key + ".jpg");
            using (var ms = new MemoryStream(bytes)) using (var img = Image.FromStream(ms)) if (Mosaic && tiles.Any(x=>x.kind=="cam"))
                Send(new { type = "camera", data = Convert.ToBase64String(Jpeg(img, 720)) });
        }
        catch
        {
        }
        finally
        {
            camBusy = false;
        }
    }
}
