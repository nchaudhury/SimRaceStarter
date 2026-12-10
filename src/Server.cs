// Dashboard mode: elevation, local HTTP API, tray icon, opening the UI window.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SimLaunch
{
    static class Server
    {
        static HttpListener http;
        static NotifyIcon tray;
        static string token, uiToken, html; // token: server.json, for CLI/agents/scripts; uiToken: only the dashboard window, never on disk
        static readonly Dictionary<string, DateTime> codes = new Dictionary<string, DateTime>(); // one-time codes in the UI's URL -> expiry
        const int MaxBody = 8 << 20;
        static byte[] icon;
        static int port;
        static SynchronizationContext ui;

        public static int Run(string[] args)
        {
            bool noUi = args.Contains("--no-ui"), noAdmin = args.Contains("--no-admin");
            Core.LogFile("start", Program.ExePath + " " + string.Join(" ", args));
            if (!string.Equals(Program.ExePath, Program.GuiExe, StringComparison.OrdinalIgnoreCase))
            {
                Core.Exec(Program.GuiExe, string.Join(" ", args.Select(U.Quote)), Program.BaseDir); // console build: no console window for the dashboard
                return 0;
            }
            // Scheduled tasks start below-normal and children inherit it: launched sims must not.
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal; } catch { }

            var st = Client.State();
            if (st != null && Client.Ping(st))
            {
                Core.LogFile("info", "already running on port " + U.I(st, "port", 0) + ": asking it to open its window");
                // it opens the window itself, with a fresh one-time code: the server.json token must not become a UI session
                if (!noUi) try { Client.Call("POST", "/api/open"); } catch (Exception e) { Core.LogFile("warn", "could not open its window: " + e.Message); }
                return 0;
            }

            if (!noAdmin && !U.IsAdmin())
            {
                if (Tasks.Run()) { Core.LogFile("info", "started elevated via scheduled task"); return 0; } // installed: no UAC prompt
                try
                {
                    Core.LogFile("info", "not admin: relaunching with runas (UAC prompt)");
                    Core.Exec(Program.ExePath, string.Join(" ", args.Select(U.Quote)), Program.BaseDir, "runas");
                    return 0;
                }
                catch (Win32Exception e) { Core.LogFile("warn", "UAC declined or failed (" + e.Message + "): running un-elevated"); }
            }

            try { port = Core.Setting("port", 47800); }
            catch (Exception e) { MessageBox.Show(e.Message, "SimLaunch"); return 1; }

            token = NewToken();
            uiToken = NewToken();
            html = Resource("index.html") ?? "<h1>SimLaunch</h1><p>UI missing from build.</p>";
            html = html.Replace("__TOKEN__", ""); // token travels in the URL fragment only, so GET / leaks nothing
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                if (s != null) { icon = new byte[s.Length]; s.Read(icon, 0, icon.Length); }

            http = new HttpListener();
            http.Prefixes.Add("http://127.0.0.1:" + port + "/");
            http.Prefixes.Add("http://localhost:" + port + "/");
            try { http.Start(); }
            catch (Exception e)
            {
                if (!noUi) MessageBox.Show("Port " + port + " is busy (" + e.Message + ").\nChange settings.port in simlaunch.json.", "SimLaunch");
                return 1;
            }
            // as the user: %LOCALAPPDATA% is user-writable, an elevated write could be redirected by a junction
            try { Shell.AsUser(() => { Directory.CreateDirectory(Program.StateDir); File.WriteAllText(Program.StateFile, U.Json(U.D("port", port, "token", token, "pid", Process.GetCurrentProcess().Id, "exe", Program.ExePath))); return 0; }); }
            catch (Exception e) { Core.Log("error", "Could not write " + Program.StateFile + " (" + e.Message + "): the CLI and agents will not find this dashboard"); }
            new Thread(Listen) { IsBackground = true }.Start();
            Core.Log("info", "SimLaunch " + Program.Version + " ready on port " + port + (U.IsAdmin() ? " (administrator)" : " (NOT administrator - apps that need admin will prompt)"));
            string home = U.IsAdmin() ? Core.HomeWritable() : null;
            if (home != null) Core.Log("warn", "Running as administrator from a folder others can change (" + home + "). Apps still ask before they start as administrator; for full safety move SimLaunch to C:\\Program Files\\SimLaunch.");
            if (!noUi) OpenUi(port);

            tray = new NotifyIcon { Text = "SimLaunch", Visible = true };
            try { tray.Icon = Icon.ExtractAssociatedIcon(Program.ExePath); } catch { tray.Icon = SystemIcons.Application; }
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open dashboard", null, (s, e) => OpenUi(port));
            menu.Items.Add("Exit", null, (s, e) => Quit());
            ui = SynchronizationContext.Current;
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => OpenUi(port);
            Application.Run();
            return 0;
        }

        static string Resource(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return s == null ? null : new StreamReader(s, Encoding.UTF8).ReadToEnd();
        }

        public static void Quit()
        {
            // the tray icon must be removed on the UI thread or a ghost icon stays behind
            if (ui != null && SynchronizationContext.Current != ui) { ui.Send(_ => Quit(), null); return; }
            try { tray.Visible = false; tray.Dispose(); } catch { }
            try { Shell.AsUser(() => { File.Delete(Program.StateFile); return 0; }); } catch { }
            Environment.Exit(0);
        }

        // ------------------------------------------------------------------ UI window
        static string NewToken()
        {
            var rnd = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(rnd);
            return BitConverter.ToString(rnd).Replace("-", "").ToLowerInvariant();
        }

        /// Opens the dashboard window with a one-time code, which the page trades for uiToken at POST /api/session.
        public static void OpenUi(int p)
        {
            string code = NewToken();
            lock (codes)
            {
                foreach (var k in codes.Where(c => c.Value < DateTime.UtcNow).Select(c => c.Key).ToList()) codes.Remove(k);
                codes[code] = DateTime.UtcNow.AddMinutes(2);
            }
            string url = "http://127.0.0.1:" + p + "/#" + code, edge = FindBrowser();
            try
            {
                if (edge != null) RunPlain(edge, "--app=" + url + " --window-size=1180,760");
                else RunPlain(url, "");
            }
            catch (Exception e) { Core.Log("error", "Could not open the dashboard window: " + e.Message); }
        }

        /// Start something with the user's normal (un-elevated) rights, so the browser never runs as admin.
        static void RunPlain(string file, string args)
        {
            Core.LogFile("info", "opening window: " + file + (U.IsAdmin() ? " (un-elevated via shell)" : ""));
            if (!U.IsAdmin()) { Core.Exec(file, args, ""); return; }
            // never elevated: the browser would hold the UI session with admin rights
            try { Shell.RunUnelevated(file, args, ""); }
            catch (Exception e) { Core.Log("error", "Could not open the dashboard window without administrator rights, not opening it: " + e.Message); }
        }

        /// Chromium browser for the chromeless --app window: settings.browser, else the default browser
        /// when it is Chromium-based (Brave, Chrome, Edge, Vivaldi...), else Edge.
        static string FindBrowser()
        {
            try
            {
                var set = U.O(Core.Config().ContainsKey("settings") ? Core.Config()["settings"] : null);
                string b = U.Env(U.S(set, "browser", "")).Trim('"');
                if (b != "" && File.Exists(b)) return b;
            }
            catch { }
            var progId = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice", "ProgId", null) as string;
            var cmd = progId == null ? null : Registry.GetValue(@"HKEY_CLASSES_ROOT\" + progId + @"\shell\open\command", "", null) as string;
            if (!string.IsNullOrEmpty(cmd))
            {
                cmd = cmd.Trim();
                string exe = cmd.StartsWith("\"") ? cmd.Substring(1, Math.Max(0, cmd.IndexOf('"', 1) - 1)) : cmd.Split(' ')[0];
                // Edge is skipped here on purpose: redirect tools (MSEdgeRedirect) can hijack it; it stays the last fallback
                if (File.Exists(exe) && System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(exe), @"^(brave|chrome|vivaldi|chromium|thorium|msedge)\.exe$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    return exe;
            }
            return FindEdge();
        }

        static string FindEdge()
        {
            foreach (var hive in new[] { "HKEY_LOCAL_MACHINE", "HKEY_CURRENT_USER" })
            {
                var v = Registry.GetValue(hive + @"\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe", "", null) as string;
                if (v != null && File.Exists(v.Trim('"'))) return v.Trim('"');
            }
            var def = Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe");
            return File.Exists(def) ? def : null;
        }

        // ------------------------------------------------------------------ HTTP
        static void Listen()
        {
            while (http.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = http.GetContext(); } catch { return; }
                ThreadPool.QueueUserWorkItem(_ => Handle(ctx));
            }
        }

        static void Handle(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            try
            {
                string host = (req.Headers["Host"] ?? "").ToLowerInvariant();
                if (!req.IsLocal || (host != "127.0.0.1:" + port && host != "localhost:" + port)) { Send(res, 403, "text/plain", "forbidden"); return; }
                string path = req.Url.AbsolutePath;
                if (path == "/" || path == "/index.html") { Send(res, 200, "text/html; charset=utf-8", html); return; }
                if (path == "/favicon.ico" && icon != null)
                {
                    res.ContentType = "image/x-icon";
                    res.OutputStream.Write(icon, 0, icon.Length);
                    return;
                }
                if (path == "/api/ping") { Send(res, 200, null, U.D("app", "simlaunch", "version", Program.Version, "pid", Process.GetCurrentProcess().Id, "admin", U.IsAdmin())); return; }
                if (!path.StartsWith("/api/")) { Send(res, 404, "text/plain", "not found"); return; }
                if (req.ContentLength64 > MaxBody) { Send(res, 413, null, U.D("ok", false, "error", "request body is larger than 8 MB")); return; }
                string body = req.HttpMethod == "GET" ? null : ReadBody(req.InputStream);
                if (req.HttpMethod == "POST" && path == "/api/session") { Session(res, body); return; }
                string tok = req.Headers["X-SimLaunch-Token"];
                bool isUi = Eq(tok, uiToken);
                if (!isUi && !Eq(tok, token)) { Send(res, 401, null, U.D("ok", false, "error", "missing or wrong X-SimLaunch-Token")); return; }
                var result = Route(req.HttpMethod + " " + path, req.QueryString, body, isUi);
                Send(res, 200, result is string ? "text/plain; charset=utf-8" : null, result);
            }
            // the error reply itself can throw (client gone, HEAD request): an exception escaping a pool thread kills the dashboard
            catch (ApiError e) { try { Send(res, 400, null, U.D("ok", false, "error", e.Message)); } catch { } }
            catch (Exception e) { try { Send(res, 500, null, U.D("ok", false, "error", e.Message)); } catch { } }
            finally { try { res.Close(); } catch { } }
        }

        static string ReadBody(Stream s)
        {
            var ms = new MemoryStream();
            var buf = new byte[65536];
            for (int n; (n = s.Read(buf, 0, buf.Length)) > 0; ms.Write(buf, 0, n))
                if (ms.Length + n > MaxBody) throw new ApiError("request body is larger than 8 MB"); // chunked: no Content-Length to check up front
            return Encoding.UTF8.GetString(ms.ToArray()).TrimStart('\uFEFF');
        }

        /// POST /api/session {"code"}: a one-time code from OpenUi's URL -> {"ok":true,"token":uiToken}; else 401.
        static void Session(HttpListenerResponse res, string body)
        {
            string code = "";
            try { code = U.S(U.O(U.Parse(body ?? "")), "code", ""); } catch { }
            bool good;
            lock (codes) { DateTime exp; good = code != "" && codes.TryGetValue(code, out exp) && exp > DateTime.UtcNow && codes.Remove(code); }
            if (good) Send(res, 200, null, U.D("ok", true, "token", uiToken));
            else Send(res, 401, null, U.D("ok", false, "error", "unknown, used or expired code: open the dashboard from the SimLaunch tray icon or shortcut"));
        }

        static bool Eq(string a, string b) // constant time: no timing hints about the token
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int d = 0;
            for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        /// ui: the caller holds uiToken (the dashboard window); else an agent, the CLI or a script.
        static object Route(string route, System.Collections.Specialized.NameValueCollection q, string body, bool ui)
        {
            Dictionary<string, object> b = null;
            if (!string.IsNullOrEmpty(body) && route != "PUT /api/file")
            {
                try { b = U.O(U.Parse(body)); } catch (Exception e) { throw new ApiError("invalid JSON body: " + e.Message); }
            }
            Func<string, string> need = k =>
            {
                string v = U.S(b, k, "");
                if (v == "") throw new ApiError("\"" + k + "\" is required");
                return v;
            };
            var ok = U.D("ok", true);
            switch (route)
            {
                case "GET /api/config": return Core.Config();
                case "PUT /api/config": Core.SaveConfig(b, ui); return ok;
                case "GET /api/status": return Core.Status();
                case "POST /api/launch":
                    return U.D("ok", true, "job", Core.Launch(need("group"), U.Has(b, "game") ? (bool?)U.B(b, "game", true) : null,
                        U.B(b, "restart", false), U.B(b, "dryRun", false), ui));
                case "POST /api/stop": return U.D("ok", true, "stopped", Core.StopGroup(need("group"), U.B(b, "game", false)));
                case "POST /api/app/start": return U.D("ok", true, "detail", Core.StartItem("apps", need("id"), b.ContainsKey("args") ? U.S(b, "args", "") : null, ui));
                case "POST /api/app/stop": return U.D("ok", true, "stopped", Core.StopItem("apps", need("id")));
                case "POST /api/game/start": return U.D("ok", true, "detail", Core.StartItem("games", need("id"), b.ContainsKey("args") ? U.S(b, "args", "") : null, ui));
                case "POST /api/game/stop": return U.D("ok", true, "stopped", Core.StopItem("games", need("id")));
                // file access uses the user's normal rights: configDirs come from the config, which a non-admin can change
                case "GET /api/files": return U.D("files", Shell.AsUser(() => Core.ListFiles(q["app"])));
                case "GET /api/file": return Shell.AsUser(() => Core.ReadFile(q["app"], q["path"]));
                case "PUT /api/file": Shell.AsUser(() => { Core.WriteFile(q["app"], q["path"], body); return 0; }); return ok;
                case "POST /api/browse":
                    if (!ui) throw new ApiError("only the SimLaunch dashboard window can open a file dialog");
                    return U.D("ok", true, "path", Browse(U.S(b, "path", "")));
                case "POST /api/open": OpenUi(port); return ok;
                case "POST /api/quit":
                    ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(200); Quit(); });
                    return ok;
            }
            throw new ApiError("unknown endpoint " + route);
        }

        /// Native "open file" dialog for the UI's Browse button (a browser page can't see full paths). null = cancelled.
        static string Browse(string start)
        {
            if (ui == null) throw new ApiError("no desktop session: type the path instead");
            string picked = null;
            OnTop(owner =>
            {
                using (var d = new OpenFileDialog { Title = "SimLaunch: choose a program", Filter = "Programs and shortcuts|*.exe;*.lnk;*.bat;*.cmd|All files|*.*", DereferenceLinks = false })
                {
                    try { string s = U.Env(start).Trim('"'); if (File.Exists(s)) { d.InitialDirectory = Path.GetDirectoryName(s); d.FileName = Path.GetFileName(s); } } catch { }
                    if (d.ShowDialog(owner) == DialogResult.OK) picked = d.FileName;
                }
            });
            return picked;
        }

        /// Native Yes/No from the dashboard; default No. When elevated, Windows (UIPI) keeps non-admin programs from clicking it.
        public static bool Confirm(string text)
        {
            if (ui == null) return false;
            bool yes = false;
            OnTop(owner => yes = MessageBox.Show(owner, text, "SimLaunch: run as administrator?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes);
            return yes;
        }

        // invisible topmost owner on the UI thread: the dashboard is elevated, so dialogs would otherwise open behind the browser window
        static void OnTop(Action<Form> show)
        {
            ui.Send(_ => { using (var owner = new Form { TopMost = true, ShowInTaskbar = false }) show(owner); }, null);
        }

        static void Send(HttpListenerResponse res, int code, string type, object body)
        {
            var bytes = U.Utf8.GetBytes(body as string ?? U.Json(body));
            res.StatusCode = code;
            res.ContentType = type ?? "application/json; charset=utf-8";
            res.Headers["Cache-Control"] = "no-store";
            // the page carries the token: no framing by other sites (clickjacking the Launch/Stop buttons)
            res.Headers["X-Frame-Options"] = "DENY";
            res.Headers["Content-Security-Policy"] = "frame-ancestors 'none'";
            res.ContentLength64 = bytes.Length;
            res.OutputStream.Write(bytes, 0, bytes.Length);
        }
    }

    /// Runs a program un-elevated from an elevated process by asking the desktop shell (explorer) to start it.
    /// Port of Raymond Chen's IShellWindows -> IShellDispatch2.ShellExecute technique.
    static class Shell
    {
        [ComImport, Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")] class ShellWindowsClass { }

        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows
        {
            void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7();
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW([MarshalAs(UnmanagedType.Struct)] ref object loc, [MarshalAs(UnmanagedType.Struct)] ref object locRoot, int swClass, out int hwnd, int options);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServiceProvider
        {
            [return: MarshalAs(UnmanagedType.IUnknown)] object QueryService(ref Guid service, ref Guid riid);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser
        {
            void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11();
            IShellView QueryActiveShellView();
        }

        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellView
        {
            void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11();
            [return: MarshalAs(UnmanagedType.IUnknown)] object GetItemObject(uint item, ref Guid riid);
        }

        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr token, uint access, IntPtr attrs, int level, int type, out IntPtr dup);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        /// Runs f with the rights of the user's desktop shell (explorer), so an elevated dashboard grants no extra file access.
        public static T AsUser<T>(Func<T> f)
        {
            if (!U.IsAdmin()) return f();
            int session = Process.GetCurrentProcess().SessionId;
            var ex = Process.GetProcessesByName("explorer").FirstOrDefault(p => p.SessionId == session);
            if (ex == null) throw new ApiError("no desktop shell to take your normal rights from");
            IntPtr tok = IntPtr.Zero, dup = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(ex.Handle, 0x0002 | 0x0008 /*TOKEN_DUPLICATE|TOKEN_QUERY*/, out tok)
                    || !DuplicateTokenEx(tok, 0x0004 | 0x0008 /*TOKEN_IMPERSONATE|TOKEN_QUERY*/, IntPtr.Zero, 2 /*SecurityImpersonation*/, 2 /*TokenImpersonation*/, out dup))
                    throw new ApiError("cannot take your normal rights from explorer (error " + Marshal.GetLastWin32Error() + ")");
                using (System.Security.Principal.WindowsIdentity.Impersonate(dup)) return f();
            }
            finally { if (dup != IntPtr.Zero) CloseHandle(dup); if (tok != IntPtr.Zero) CloseHandle(tok); ex.Dispose(); }
        }

        public static void RunUnelevated(string file, string args, string dir)
        {
            var windows = (IShellWindows)new ShellWindowsClass();
            object loc = 0, root = null; // CSIDL_DESKTOP
            int hwnd;
            object desktop = windows.FindWindowSW(ref loc, ref root, 8 /*SWC_DESKTOP*/, out hwnd, 1 /*SWFO_NEEDDISPATCH*/);
            Guid sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), iid = typeof(IShellBrowser).GUID; // SID_STopLevelBrowser
            var browser = (IShellBrowser)((IServiceProvider)desktop).QueryService(ref sid, ref iid);
            Guid idisp = new Guid("00020400-0000-0000-C000-000000000046");
            object bg = browser.QueryActiveShellView().GetItemObject(0 /*SVGIO_BACKGROUND*/, ref idisp);
            object app = bg.GetType().InvokeMember("Application", BindingFlags.GetProperty, null, bg, null);
            app.GetType().InvokeMember("ShellExecute", BindingFlags.InvokeMethod, null, app, new object[] { file, args ?? "", dir ?? "", "open", 1 });
        }
    }

    /// Optional "install": a highest-privilege scheduled task so the dashboard starts elevated with no UAC prompt.
    static class Tasks
    {
        const string Name = "SimLaunch";
        static readonly string Marker = Path.Combine(Program.StateDir, "task-installed");

        public static bool Run()
        {
            if (!File.Exists(Marker) || !string.Equals(File.ReadAllText(Marker).Trim(), Program.GuiExe, StringComparison.OrdinalIgnoreCase)) return false;
            return Schtasks("/Run /TN " + Name) == 0;
        }

        public static int Schtasks(string args)
        {
            var psi = new ProcessStartInfo("schtasks.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        public static void Install()
        {
            string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name, esc = System.Security.SecurityElement.Escape(Program.GuiExe);
            string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><Description>Starts the SimLaunch dashboard elevated without a UAC prompt.</Description></RegistrationInfo>" +
                "<Principals><Principal id=\"Author\"><UserId>" + System.Security.SecurityElement.Escape(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority>" +
                "<AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + esc + "</Command><Arguments>serve</Arguments><WorkingDirectory>" +
                System.Security.SecurityElement.Escape(Program.BaseDir) + "</WorkingDirectory></Exec></Actions></Task>";
            // not in the user's %TEMP%: a user process could swap the file before schtasks reads it and get an admin task.
            // A random folder under C:\Windows\Temp: standard users cannot list it, nor delete or rename what we create there.
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", Guid.NewGuid().ToString("N")), tmp = Path.Combine(dir, "simlaunch-task.xml");
            int rc;
            try
            {
                Directory.CreateDirectory(dir);
                using (var w = new StreamWriter(new FileStream(tmp, FileMode.CreateNew), Encoding.Unicode)) w.Write(xml);
                rc = Schtasks("/Create /F /TN " + Name + " /XML \"" + tmp + "\"");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
            if (rc != 0) throw new ApiError("schtasks /Create failed (exit " + rc + ")");
            Shell.AsUser(() => { Directory.CreateDirectory(Program.StateDir); File.WriteAllText(Marker, Program.GuiExe); return 0; }); // user's folder: write as the user
        }

        public static void Uninstall()
        {
            Schtasks("/Delete /F /TN " + Name);
            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\SimLaunch", false); } catch { } // run-as-admin approvals
            try { Shell.AsUser(() => { File.Delete(Marker); return 0; }); } catch { }
        }
    }
}
