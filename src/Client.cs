// CLI and MCP modes: both are thin clients of the running dashboard's HTTP API.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SimLaunch
{
    static class Client
    {
        public static Dictionary<string, object> State()
        {
            try { return U.O(U.Parse(File.ReadAllText(Program.StateFile))); } catch { return null; }
        }

        static string Base(Dictionary<string, object> st) { return "http://127.0.0.1:" + U.I(st, "port", 47800); }

        public static bool Ping(Dictionary<string, object> st)
        {
            try
            {
                var r = U.O(U.Parse(Http(st, "GET", "/api/ping", null, 800)));
                return U.S(r, "app") == "simlaunch";
            }
            catch { return false; }
        }

        static string Http(Dictionary<string, object> st, string method, string path, string body, int timeout)
        {
            var req = (HttpWebRequest)WebRequest.Create(Base(st) + path);
            req.Method = method;
            req.Proxy = null; // no proxy auto-detect: that alone can cost seconds
            req.Timeout = req.ReadWriteTimeout = timeout;
            req.Headers["X-SimLaunch-Token"] = U.S(st, "token", "");
            if (body == null && method != "GET") req.ContentLength = 0;
            if (body != null)
            {
                var bytes = U.Utf8.GetBytes(body);
                req.ContentType = "application/json; charset=utf-8";
                using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
            }
            try
            {
                using (var res = req.GetResponse())
                using (var r = new StreamReader(res.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
            }
            catch (WebException e)
            {
                if (e.Response == null) throw;
                string text;
                using (var r = new StreamReader(e.Response.GetResponseStream(), Encoding.UTF8)) text = r.ReadToEnd();
                string msg = text;
                try { msg = U.S(U.O(U.Parse(text)), "error", text); } catch { }
                throw new ApiError(msg);
            }
        }

        /// Returns the running dashboard's state, starting the dashboard if needed.
        public static Dictionary<string, object> Ensure()
        {
            var st = State();
            if (st != null && Ping(st)) return st;
            Core.Exec(Program.GuiExe, "serve", Program.BaseDir); // self-elevates (or uses the installed task)
            for (int i = 0; i < 150; i++)
            {
                Thread.Sleep(300);
                st = State();
                if (st != null && Ping(st)) return st;
            }
            throw new ApiError("the SimLaunch dashboard did not start (UAC prompt declined?)");
        }

        public static object Call(string method, string path, object body = null)
        {
            string text = Http(Ensure(), method, path, body == null ? null : body as string ?? U.Json(body), 20000);
            try { return U.Parse(text); } catch { return text; }
        }

        public static Dictionary<string, object> WaitJob(int seconds, Action<Dictionary<string, object>> onTick)
        {
            Dictionary<string, object> job = null;
            for (int i = 0; i < seconds * 4; i++)
            {
                job = U.O(U.O(Call("GET", "/api/status"))["job"]);
                if (onTick != null) onTick(job);
                if (job == null || U.S(job, "state") != "running") break;
                Thread.Sleep(250);
            }
            return job;
        }
    }

    static class Cli
    {
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
        [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int n);

        const string Usage = @"SimLaunch " + Program.Version + @" - sim racing app launcher

  SimLaunch.exe                      open the dashboard (elevates; starts the server)
  SimLaunch.exe launch <group> [--no-game] [--restart] [--dry-run] [--no-wait]
  SimLaunch.exe stop <group> [--game]
  SimLaunch.exe start-app <id> [args...]    stop-app <id>
  SimLaunch.exe start-game <id>             stop-game <id>
  SimLaunch.exe status | groups | config | open | quit
  SimLaunch.exe install     scheduled task (no UAC prompt) + Desktop/Start Menu shortcuts
  SimLaunch.exe uninstall
  SimLaunch.exe mcp         MCP server on stdio (for Claude and other agents)

The CLI cannot approve anything to run as administrator: a new or changed admin step
(new app, new profile args) fails until you start it once from the dashboard.
Config: simlaunch.json next to SimLaunch.exe. API: see docs/DESIGN.md.";

        public static int Run(string[] args)
        {
            if (GetStdHandle(-11) == IntPtr.Zero) AttachConsole(-1); // GUI exe started from a console: print there
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            string cmd = args[0].ToLowerInvariant();
            var flags = new HashSet<string>(args.Where(a => a.StartsWith("--")), StringComparer.OrdinalIgnoreCase);
            var pos = args.Skip(1).Where(a => !a.StartsWith("--")).ToArray();
            Func<string> arg1 = () => { if (pos.Length == 0) throw new ApiError("missing argument; run 'SimLaunch.exe help'"); return pos[0]; };
            try
            {
                switch (cmd)
                {
                    case "launch": return Launch(arg1(), flags);
                    case "stop": Print(Client.Call("POST", "/api/stop", U.D("group", arg1(), "game", flags.Contains("--game")))); return 0;
                    case "start-app":
                        var body = U.D("id", arg1());
                        if (args.Length > 2) body["args"] = string.Join(" ", args.Skip(2).Select(U.Quote)); // raw: app args like --load must not be eaten as flags
                        Print(Client.Call("POST", "/api/app/start", body)); return 0;
                    case "stop-app": Print(Client.Call("POST", "/api/app/stop", U.D("id", arg1()))); return 0;
                    case "start-game": Print(Client.Call("POST", "/api/game/start", U.D("id", arg1()))); return 0;
                    case "stop-game": Print(Client.Call("POST", "/api/game/stop", U.D("id", arg1()))); return 0;
                    case "status": return Status();
                    case "groups": return Groups();
                    case "config": Console.WriteLine(U.Readable(U.Pretty(U.Json(Client.Call("GET", "/api/config"))))); return 0;
                    case "open": Client.Call("POST", "/api/open"); return 0;
                    case "quit":
                        var st = Client.State();
                        if (st != null && Client.Ping(st)) Client.Call("POST", "/api/quit");
                        return 0;
                    case "install": return Install(true);
                    case "uninstall": return Install(false);
                    default: Console.WriteLine(Usage); return cmd == "help" || cmd == "-h" || cmd == "/?" ? 0 : 2;
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("error: " + e.Message);
                return 1;
            }
        }

        static void Print(object o) { Console.WriteLine(U.Readable(U.Pretty(U.Json(o)))); }

        static int Launch(string group, HashSet<string> f)
        {
            var body = U.D("group", group, "restart", f.Contains("--restart"), "dryRun", f.Contains("--dry-run"));
            if (f.Contains("--no-game")) body["game"] = false;
            Client.Call("POST", "/api/launch", body);
            if (f.Contains("--no-wait")) return 0;
            var shown = new Dictionary<string, string>();
            var job = Client.WaitJob(300, j =>
            {
                if (j == null) return;
                foreach (var s in U.A(j["steps"]).Select(U.O))
                {
                    string key = U.S(s, "kind") + ":" + U.S(s, "id"), state = U.S(s, "state"), old;
                    if (state == "pending" || (shown.TryGetValue(key, out old) && old == state)) continue;
                    shown[key] = state;
                    Console.WriteLine("  {0,-9} {1,-22} {2}", state.ToUpperInvariant(), U.S(s, "name"), U.S(s, "detail"));
                }
            });
            string final = U.S(job, "state", "?");
            Console.WriteLine(final == "done" ? "  All set." : "  Finished: " + final);
            return final == "done" ? 0 : 1;
        }

        static int Status()
        {
            var st = U.O(Client.Call("GET", "/api/status"));
            var cfg = U.O(Client.Call("GET", "/api/config"));
            var running = U.O(st["running"]);
            var missing = U.O(st["missing"]);
            Console.WriteLine("SimLaunch " + U.S(st, "version") + (U.B(st, "admin", false) ? "  [administrator]" : "  [NOT administrator]"));
            foreach (var kind in new[] { "apps", "games" })
                foreach (var it in U.A(cfg.ContainsKey(kind) ? cfg[kind] : null).Select(U.O))
                {
                    string id = U.S(it, "id");
                    Console.WriteLine("  {0,-8} {1,-26} {2}", running.ContainsKey(id) ? "RUNNING" : missing.ContainsKey(id) ? "MISSING" : "-", U.S(it, "name", id), kind == "games" ? "(game)" : "");
                }
            var job = U.O(st["job"]);
            if (job != null) Console.WriteLine("Last launch: " + U.S(job, "name") + " - " + U.S(job, "state"));
            return 0;
        }

        static int Groups()
        {
            var cfg = U.O(Client.Call("GET", "/api/config"));
            foreach (var g in U.A(cfg.ContainsKey("groups") ? cfg["groups"] : null).Select(U.O))
                Console.WriteLine("  {0,-18} {1,-28} game: {2,-12} apps: {3}", U.S(g, "id"), U.S(g, "name"), U.S(g, "game", "-"),
                    string.Join(", ", U.A(g.ContainsKey("apps") ? g["apps"] : null).Select(e => U.S(U.O(e), "id"))));
            return 0;
        }

        static int Install(bool on)
        {
            // the task starts SimLaunch.exe as administrator with no prompt: only from a folder that only administrators can change
            string unsafeWhy = on ? Core.HomeWritable() : null;
            if (unsafeWhy != null)
            {
                Console.Error.WriteLine("Not installed: " + unsafeWhy + ".\nAny program running as you could replace SimLaunch and get administrator rights with no prompt.\n"
                    + "Move the SimLaunch folder to C:\\Program Files\\SimLaunch (or another folder only administrators can change) and run install from there.");
                return 2;
            }
            if (!U.IsAdmin())
            {
                // re-run elevated and wait, so the console sees the result
                var psi = new ProcessStartInfo(Program.ExePath, on ? "install" : "uninstall") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (var p = Process.Start(psi)) { p.WaitForExit(); Console.WriteLine(p.ExitCode == 0 ? (on ? "Installed." : "Uninstalled.") : "Failed (exit " + p.ExitCode + ")."); return p.ExitCode; }
            }
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SimLaunch");
            if (!on)
            {
                Tasks.Uninstall();
                try { File.Delete(Path.Combine(desk, "SimLaunch.lnk")); } catch { }
                try { if (Directory.Exists(menu)) Directory.Delete(menu, true); } catch { }
                return 0;
            }
            Tasks.Install();
            Directory.CreateDirectory(menu);
            Shortcut(Path.Combine(desk, "SimLaunch.lnk"), "", "SimLaunch dashboard");
            Shortcut(Path.Combine(menu, "SimLaunch.lnk"), "", "SimLaunch dashboard");
            foreach (var g in Core.List("groups").Select(U.O))
            {
                string name = new string(U.S(g, "name", U.S(g, "id")).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c).ToArray());
                Shortcut(Path.Combine(menu, "Launch " + name + ".lnk"), "launch " + U.Quote(U.S(g, "id")), "Launch " + U.S(g, "name"));
            }
            return 0;
        }

        static void Shortcut(string file, string args, string desc)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { file });
            Action<string, object> set = (k, v) => l.GetType().InvokeMember(k, BindingFlags.SetProperty, null, l, new[] { v });
            set("TargetPath", Program.GuiExe);
            set("Arguments", args);
            set("WorkingDirectory", Program.BaseDir);
            set("Description", desc);
            set("IconLocation", Program.GuiExe + ",0");
            l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }
    }

    /// Model Context Protocol server over stdio (newline-delimited JSON-RPC 2.0).
    static class Mcp
    {
        static object Schema(string props, params string[] required)
        {
            return U.D("type", "object", "properties", U.Parse(props), "required", required);
        }

        static readonly object[] Tools =
        {
            U.D("name", "status", "description", "Live status: which apps/games are running or missing (exe not found), whether the dashboard is admin, the current/last launch job with per-step results, and recent log lines.", "inputSchema", Schema("{}")),
            U.D("name", "list_groups", "description", "List launch groups (a game + the helper apps to start with it, each with its profile args).", "inputSchema", Schema("{}")),
            U.D("name", "get_config", "description", "Return the whole simlaunch.json config: settings, apps (path, args, process, admin, configDirs), games (launch = exe or steam://rungameid/<id>, process) and groups (game, launchGame, apps:[{id, args, delayMs}]). A group app entry's args, when present, replace the app's default args - that is how per-game profiles are selected. Read-only: only groups and app/game name/notes/color can be changed (upsert).", "inputSchema", Schema("{}")),
            U.D("name", "upsert", "description", "Create or update one group, or rename/annotate one app or game, by id. Fields are merged into the existing entry; a field set to null is removed; arrays are replaced whole. Group fields: id, name, game, launchGame, color (#hex), apps:[{id, args?, delayMs?}] (args = the profile args for that app). App/game: only name, notes and color of an existing entry. Adding apps or games, or changing path, args, admin, process, find, folder, workDir, configDirs, resend, launch or settings is refused: ask the user to do that in the SimLaunch dashboard.", "inputSchema", Schema("{\"kind\":{\"type\":\"string\",\"enum\":[\"app\",\"game\",\"group\"]},\"item\":{\"type\":\"object\",\"description\":\"must include id\"}}", "kind", "item")),
            U.D("name", "delete", "description", "Delete a group by id. Apps and games can only be deleted in the SimLaunch dashboard.", "inputSchema", Schema("{\"kind\":{\"type\":\"string\",\"enum\":[\"group\"]},\"id\":{\"type\":\"string\"}}", "kind", "id")),
            U.D("name", "launch_group", "description", "Start a group's apps in order with their profile args, then its game. Apps already running are left alone unless restart=true. dryRun=true shows exactly what would run without starting anything; elevated steps end with [admin: approved] or [admin: needs approval in the dashboard]. A step that needs approval fails on a real launch: tell the user to launch that group once from the SimLaunch dashboard (you cannot approve it). Waits for the launch to finish and returns the per-step results.", "inputSchema", Schema("{\"group\":{\"type\":\"string\"},\"game\":{\"type\":\"boolean\",\"description\":\"start the game too (default: the group's launchGame)\"},\"restart\":{\"type\":\"boolean\"},\"dryRun\":{\"type\":\"boolean\"}}", "group")),
            U.D("name", "stop_group", "description", "Close the group's apps (gracefully, then force). game=true also closes the game.", "inputSchema", Schema("{\"group\":{\"type\":\"string\"},\"game\":{\"type\":\"boolean\"}}", "group")),
            U.D("name", "start_app", "description", "Start one app or game by id, optionally with explicit args (replacing its default args). An admin app with args never started from the dashboard fails as not approved: tell the user to start it once from the dashboard.", "inputSchema", Schema("{\"kind\":{\"type\":\"string\",\"enum\":[\"app\",\"game\"]},\"id\":{\"type\":\"string\"},\"args\":{\"type\":\"string\"}}", "id")),
            U.D("name", "stop_app", "description", "Close one app or game by id.", "inputSchema", Schema("{\"kind\":{\"type\":\"string\",\"enum\":[\"app\",\"game\"]},\"id\":{\"type\":\"string\"}}", "id")),
            U.D("name", "list_app_files", "description", "List the settings/profile files inside an app's configDirs (junctions and symlinks are skipped). Paths look like \"<dirIndex>/<relative path>\".", "inputSchema", Schema("{\"app\":{\"type\":\"string\"}}", "app")),
            U.D("name", "read_app_file", "description", "Read a text settings file of an app (path from list_app_files).", "inputSchema", Schema("{\"app\":{\"type\":\"string\"},\"path\":{\"type\":\"string\"}}", "app", "path")),
            U.D("name", "write_app_file", "description", "Write a text settings file of an app (a .bak copy of the old file is kept). Close the app first if it rewrites its settings on exit.", "inputSchema", Schema("{\"app\":{\"type\":\"string\"},\"path\":{\"type\":\"string\"},\"content\":{\"type\":\"string\"}}", "app", "path", "content")),
        };

        public static int Run()
        {
            var input = new StreamReader(Console.OpenStandardInput(), U.Utf8);
            var output = new StreamWriter(Console.OpenStandardOutput(), U.Utf8) { AutoFlush = true, NewLine = "\n" };
            string line;
            while ((line = input.ReadLine()) != null)
            {
                if (line.Trim() == "") continue;
                Dictionary<string, object> msg;
                try { msg = U.O(U.Parse(line)); }
                catch { output.WriteLine(U.Json(U.D("jsonrpc", "2.0", "id", null, "error", U.D("code", -32700, "message", "parse error")))); continue; }
                if (msg == null || !msg.ContainsKey("id") || !msg.ContainsKey("method")) continue; // notification, or a response: never answered
                object reply;
                try { reply = U.D("jsonrpc", "2.0", "id", msg["id"], "result", Handle(U.S(msg, "method", ""), U.O(msg.ContainsKey("params") ? msg["params"] : null))); }
                catch (MissingMethodException e) { reply = U.D("jsonrpc", "2.0", "id", msg["id"], "error", U.D("code", -32601, "message", e.Message)); }
                catch (Exception e) { reply = U.D("jsonrpc", "2.0", "id", msg["id"], "error", U.D("code", -32603, "message", e.Message)); }
                output.WriteLine(U.Json(reply));
            }
            return 0;
        }

        static object Handle(string method, Dictionary<string, object> p)
        {
            switch (method)
            {
                case "initialize":
                    string pv = U.S(p, "protocolVersion", "");
                    return U.D("protocolVersion", Array.IndexOf(new[] { "2024-11-05", "2025-03-26", "2025-06-18", "2025-11-25" }, pv) >= 0 ? pv : "2025-06-18", // echo only versions we speak
                        "capabilities", U.D("tools", U.D()),
                        "serverInfo", U.D("name", "simlaunch", "version", Program.Version),
                        "instructions", "SimLaunch starts sim-racing helper apps (SimHub, wheelbase tools, CrewChief...) in per-game groups with profile args, then the game. " +
                            "Use list_groups/status first. You can: create or edit groups (which apps, their profile args, game, color), set names/notes of apps and games, run dry runs, launch/stop groups and apps, and read/write settings files inside an app's configDirs. " +
                            "You cannot add, delete or change apps, games, settings or configDirs (path, args, admin...): ask the user to do that in the SimLaunch dashboard. " +
                            "To set up a profile: upsert a group whose apps entries carry the profile args, then verify with launch_group dryRun=true before a real launch. " +
                            "You cannot approve anything to run as administrator: a dry-run step marked [admin: needs approval in the dashboard], or a launch error 'not approved to run as administrator yet', means the user must launch it once from the dashboard; do not retry. " +
                            "The dashboard (and apps it starts) runs as administrator; the first call may show a UAC prompt if the dashboard is not running.");
                case "ping": return U.D();
                case "tools/list": return U.D("tools", Tools);
                case "tools/call":
                    try
                    {
                        var result = Call(U.S(p, "name", ""), U.O(p != null && p.ContainsKey("arguments") ? p["arguments"] : null) ?? U.D());
                        string text = result as string ?? U.Readable(U.Pretty(U.Json(result)));
                        return U.D("content", new object[] { U.D("type", "text", "text", text) });
                    }
                    catch (Exception e)
                    {
                        return U.D("content", new object[] { U.D("type", "text", "text", "Error: " + e.Message) }, "isError", true);
                    }
            }
            throw new MissingMethodException("method not found: " + method);
        }

        static object Call(string name, Dictionary<string, object> a)
        {
            Func<string, string> need = k =>
            {
                string v = U.S(a, k, "");
                if (v == "") throw new ApiError("\"" + k + "\" is required");
                return v;
            };
            string kind = U.S(a, "kind", "app") == "game" ? "game" : "app";
            switch (name)
            {
                case "status":
                    var st = U.O(Client.Call("GET", "/api/status"));
                    st["log"] = U.A(st["log"]).Skip(Math.Max(0, U.A(st["log"]).Length - 25)).ToArray();
                    return st;
                case "list_groups":
                    var cfg = U.O(Client.Call("GET", "/api/config"));
                    return U.A(cfg.ContainsKey("groups") ? cfg["groups"] : null).Select(o =>
                    {
                        var g = U.O(o);
                        return (object)U.D("id", U.S(g, "id"), "name", U.S(g, "name"), "game", U.S(g, "game"), "launchGame", U.B(g, "launchGame", true),
                            "apps", U.A(g.ContainsKey("apps") ? g["apps"] : null));
                    }).ToArray();
                case "get_config": return Client.Call("GET", "/api/config");
                case "upsert": return Upsert(U.S(a, "kind", ""), U.O(a.ContainsKey("item") ? a["item"] : null));
                case "delete": return Delete(U.S(a, "kind", ""), need("id"));
                case "launch_group":
                    var body = U.D("group", need("group"), "restart", U.B(a, "restart", false), "dryRun", U.B(a, "dryRun", false));
                    if (a.ContainsKey("game")) body["game"] = U.B(a, "game", true);
                    Client.Call("POST", "/api/launch", body);
                    return Client.WaitJob(300, null);
                case "stop_group": return Client.Call("POST", "/api/stop", U.D("group", need("group"), "game", U.B(a, "game", false)));
                case "start_app":
                    var sb = U.D("id", need("id"));
                    if (a.ContainsKey("args")) sb["args"] = U.S(a, "args", "");
                    return Client.Call("POST", "/api/" + kind + "/start", sb);
                case "stop_app": return Client.Call("POST", "/api/" + kind + "/stop", U.D("id", need("id")));
                case "list_app_files": return Client.Call("GET", "/api/files?app=" + Uri.EscapeDataString(need("app")));
                case "read_app_file": return Client.Call("GET", "/api/file?app=" + Uri.EscapeDataString(need("app")) + "&path=" + Uri.EscapeDataString(need("path")));
                case "write_app_file":
                    return Client.Call("PUT", "/api/file?app=" + Uri.EscapeDataString(need("app")) + "&path=" + Uri.EscapeDataString(need("path")), U.S(a, "content", ""));
            }
            throw new ApiError("unknown tool " + name);
        }

        static string ListKey(string kind)
        {
            if (kind != "app" && kind != "game" && kind != "group") throw new ApiError("kind must be app, game or group");
            return kind + "s";
        }

        static object Upsert(string kind, Dictionary<string, object> item)
        {
            string key = ListKey(kind), id = U.S(item, "id", "");
            if (item == null || id == "") throw new ApiError("item must be an object with an id");
            var cfg = U.O(Client.Call("GET", "/api/config"));
            var list = U.A(cfg.ContainsKey(key) ? cfg[key] : null).ToList();
            var existing = list.Select(U.O).FirstOrDefault(x => string.Equals(U.S(x, "id"), id, StringComparison.OrdinalIgnoreCase));
            if (existing == null) { existing = U.D(); list.Add(existing); }
            foreach (var kv in item)
                if (kv.Value == null) existing.Remove(kv.Key); else existing[kv.Key] = kv.Value;
            cfg[key] = list;
            Client.Call("PUT", "/api/config", cfg);
            return U.D("ok", true, kind, existing);
        }

        static object Delete(string kind, string id)
        {
            string key = ListKey(kind);
            var cfg = U.O(Client.Call("GET", "/api/config"));
            var list = U.A(cfg.ContainsKey(key) ? cfg[key] : null).ToList();
            int n = list.RemoveAll(x => string.Equals(U.S(U.O(x), "id"), id, StringComparison.OrdinalIgnoreCase));
            if (n == 0) throw new ApiError("no " + kind + " \"" + id + "\"");
            cfg[key] = list;
            Client.Call("PUT", "/api/config", cfg); // validation refuses deleting something a group still uses
            return U.D("ok", true);
        }
    }
}
