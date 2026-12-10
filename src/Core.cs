// Config, process control, launch jobs, config-file API.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using System.Text.RegularExpressions;
using System.Threading;

namespace SimLaunch
{
    static class Core
    {
        public static readonly string ConfigPath = Path.Combine(Program.BaseDir, "simlaunch.json");
        static readonly string[] Kinds = { "apps", "games", "groups" };
        static readonly object cfgLock = new object(), jobLock = new object(), logLock = new object(), procLock = new object();
        static Dictionary<string, object> cfg;
        static DateTime cfgTime;
        static readonly Dictionary<string, string> resolved = new Dictionary<string, string>(); // "kind:id" -> path, or null if missing
        static Dictionary<string, object> job;
        static readonly List<object> log = new List<object>();
        static HashSet<string> procs;
        static DateTime procsAt;

        // ---------------------------------------------------------------- log
        public static void Log(string level, string msg)
        {
            lock (logLock)
            {
                log.Add(U.D("t", U.Now(), "level", level, "msg", msg));
                if (log.Count > 200) log.RemoveRange(0, log.Count - 200);
                LogFile(level, msg);
            }
        }

        /// %LOCALAPPDATA%\SimLaunch\simlaunch.log: survives the process, so silent exits can be diagnosed.
        public static void LogFile(string level, string msg)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + Process.GetCurrentProcess().Id + (U.IsAdmin() ? " admin" : "") + "] " + level + ": " + msg + Environment.NewLine;
            try
            {
                // as the user: the folder is user-writable, so an elevated write could be redirected by a junction (no elevated fallback)
                Shell.AsUser(() =>
                {
                    Directory.CreateDirectory(Program.StateDir);
                    string f = Path.Combine(Program.StateDir, "simlaunch.log");
                    if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Delete(f);
                    File.AppendAllText(f, line);
                    return 0;
                });
            }
            catch { }
        }

        // ---------------------------------------------------------------- config
        public static Dictionary<string, object> Config()
        {
            lock (cfgLock)
            {
                string example = Path.Combine(Program.BaseDir, "simlaunch.example.json");
                if (!File.Exists(ConfigPath) && File.Exists(example)) File.Copy(example, ConfigPath); // first run: start from the sample
                else if (!File.Exists(ConfigPath))
                    using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("simlaunch.example.json")) // a lone downloaded exe: sample embedded at build time
                    if (s != null) using (var f = File.Create(ConfigPath)) s.CopyTo(f);
                    else File.WriteAllText(ConfigPath, U.Pretty(U.Json(U.D("settings", U.D("port", 47800, "delayMs", 1500),
                        "apps", new object[0], "games", new object[0], "groups", new object[0]))), U.Utf8);
                var t = File.GetLastWriteTimeUtc(ConfigPath);
                if (cfg == null || t != cfgTime)
                {
                    cfgTime = t;
                    try
                    {
                        var c = U.O(U.Parse(File.ReadAllText(ConfigPath)));
                        string err = Validate(c);
                        if (err != null) throw new ApiError(err);
                        cfg = c;
                        lock (resolved) resolved.Clear();
                    }
                    catch (Exception e)
                    {
                        if (cfg == null) throw new ApiError("simlaunch.json is invalid: " + e.Message);
                        Log("error", "simlaunch.json edit ignored: " + e.Message);
                    }
                }
                return cfg;
            }
        }

        public static string Validate(Dictionary<string, object> c)
        {
            if (c == null) return "config must be a JSON object";
            var ids = new Dictionary<string, HashSet<string>>();
            foreach (var kind in Kinds)
            {
                if (U.Has(c, kind) && !(c[kind] is object[]) && !(c[kind] is System.Collections.IList)) return kind + " must be an array";
                var seen = ids[kind] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var o in U.A(c.ContainsKey(kind) ? c[kind] : null))
                {
                    var it = U.O(o);
                    string id = U.S(it, "id", "");
                    if (!U.Has(it, "id") || !(it["id"] is string) || id.Trim() == "") return kind + ": every entry needs a string \"id\"";
                    if (!seen.Add(id)) return kind + ": duplicate id \"" + id + "\"";
                    if (kind == "apps" && !U.Has(it, "path") && !U.Has(it, "find")) return "app \"" + id + "\" needs \"path\" (or \"find\")";
                    if (kind == "games" && !U.Has(it, "launch")) return "game \"" + id + "\" needs \"launch\" (exe path or steam://rungameid/<id>)";
                }
            }
            foreach (var o in U.A(c.ContainsKey("groups") ? c["groups"] : null))
            {
                var g = U.O(o);
                string gid = U.S(g, "id"), game = U.S(g, "game", "");
                if (game != "" && !ids["games"].Contains(game)) return "group \"" + gid + "\": unknown game \"" + game + "\"";
                if (U.Has(g, "apps") && !(g["apps"] is object[]) && !(g["apps"] is System.Collections.IList)) return "group \"" + gid + "\": apps must be an array";
                foreach (var e in U.A(g.ContainsKey("apps") ? g["apps"] : null))
                {
                    string aid = U.S(U.O(e), "id", "");
                    if (!ids["apps"].Contains(aid)) return "group \"" + gid + "\": unknown app \"" + aid + "\"";
                }
            }
            int port = U.I(U.O(c.ContainsKey("settings") ? c["settings"] : null), "port", 47800);
            if (port < 1024 || port > 65535) return "settings.port must be 1024-65535";
            return null;
        }

        /// ui: saved from the dashboard window. Others (agents, CLI, scripts) may only change groups and names/notes/colors.
        public static void SaveConfig(Dictionary<string, object> c, bool ui)
        {
            string err = Validate(c);
            if (err != null) throw new ApiError(err);
            lock (cfgLock)
            {
                if (!ui && (err = AutomationEditError(Config(), c)) != null) throw new ApiError(err);
                if (File.Exists(ConfigPath)) File.Copy(ConfigPath, ConfigPath + ".bak", true);
                File.WriteAllText(ConfigPath, U.Readable(U.Pretty(U.Json(c))), U.Utf8);
                cfg = c;
                cfgTime = File.GetLastWriteTimeUtc(ConfigPath);
                lock (resolved) resolved.Clear();
            }
            Log("info", "Config saved");
        }

        // path/args/admin/process/workDir/find/folder/configDirs/resend/settings decide what runs, what gets killed and which files
        // the file API reaches: only the dashboard window may change them
        static readonly string[] Descriptive = { "name", "notes", "color" };
        const string EditRefused = "only the SimLaunch dashboard can add or change apps, games, settings or configDirs (agents and the CLI may edit groups and names/notes)";

        /// null when a save from an agent/CLI/script may go from oldCfg to newCfg, else why not.
        public static string AutomationEditError(Dictionary<string, object> oldCfg, Dictionary<string, object> newCfg)
        {
            oldCfg = oldCfg ?? new Dictionary<string, object>(); newCfg = newCfg ?? new Dictionary<string, object>();
            var top = Changed(oldCfg, newCfg).Where(k => k != "groups" && k != "apps" && k != "games").ToList();
            if (top.Count > 0) return EditRefused + ": changed " + string.Join(", ", top);
            foreach (var kind in new[] { "apps", "games" })
            {
                string what = kind.TrimEnd('s');
                var olds = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
                foreach (var o in U.A(oldCfg.ContainsKey(kind) ? oldCfg[kind] : null)) olds[U.S(U.O(o), "id", "")] = U.O(o);
                var news = U.A(newCfg.ContainsKey(kind) ? newCfg[kind] : null).Select(U.O).ToList();
                foreach (var it in news)
                {
                    Dictionary<string, object> old;
                    if (!olds.TryGetValue(U.S(it, "id", ""), out old)) return EditRefused + ": " + what + " \"" + U.S(it, "id", "") + "\" added";
                    var diff = Changed(old, it).Where(k => !Descriptive.Contains(k)).ToList();
                    if (diff.Count > 0) return EditRefused + ": " + what + " \"" + U.S(it, "id", "") + "\" changed " + string.Join(", ", diff);
                }
                if (news.Count != olds.Count) return EditRefused + ": " + kind + " removed";
            }
            return null;
        }

        /// Keys whose values differ; a missing key equals null.
        static IEnumerable<string> Changed(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            a = a ?? new Dictionary<string, object>(); b = b ?? new Dictionary<string, object>();
            return a.Keys.Union(b.Keys).Where(k => { object x, y; a.TryGetValue(k, out x); b.TryGetValue(k, out y); return !Same(x, y); }).ToList();
        }

        /// JSON equality: objects ignore key order, arrays keep it, numbers compare by value.
        public static bool Same(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is Dictionary<string, object> || b is Dictionary<string, object>)
                return U.O(a) != null && U.O(b) != null && !Changed(U.O(a), U.O(b)).Any();
            if (a is string || b is string || a is bool || b is bool) return a.Equals(b);
            if (a is System.Collections.IList || b is System.Collections.IList)
            {
                if (!(a is System.Collections.IList) || !(b is System.Collections.IList)) return false;
                object[] x = U.A(a), y = U.A(b);
                if (x.Length != y.Length) return false;
                for (int i = 0; i < x.Length; i++) if (!Same(x[i], y[i])) return false;
                return true;
            }
            try { return Convert.ToDecimal(a, System.Globalization.CultureInfo.InvariantCulture) == Convert.ToDecimal(b, System.Globalization.CultureInfo.InvariantCulture); }
            catch { try { return Convert.ToDouble(a, System.Globalization.CultureInfo.InvariantCulture) == Convert.ToDouble(b, System.Globalization.CultureInfo.InvariantCulture); } catch { return a.Equals(b); } }
        }

        public static object[] List(string kind) { var c = Config(); return U.A(c.ContainsKey(kind) ? c[kind] : null); }

        public static Dictionary<string, object> Find(string kind, string id)
        {
            foreach (var o in List(kind))
                if (string.Equals(U.S(U.O(o), "id"), id, StringComparison.OrdinalIgnoreCase)) return U.O(o);
            throw new ApiError("no " + kind.TrimEnd('s') + " with id \"" + id + "\"");
        }

        public static int Setting(string key, int def) { var c = Config(); return U.I(U.O(c.ContainsKey("settings") ? c["settings"] : null), key, def); }

        // ---------------------------------------------------------------- path resolution
        static bool IsUri(string p) { return p.Contains("://") || p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase); }
        static readonly Regex Skip = new Regex("unins|uninstall|setup|install|update|readme|help|manual|website|crash|redist", RegexOptions.IgnoreCase);

        /// Exe/lnk path or URI for an app or game; null when it cannot be found.
        public static string Resolve(string kind, Dictionary<string, object> it)
        {
            string key = kind + ":" + U.S(it, "id");
            lock (resolved) { string r; if (resolved.TryGetValue(key, out r)) return r; }
            string p = U.Env(U.S(it, "path") ?? U.S(it, "launch")).Trim().Trim('"'), hit = null;
            if (p != "" && (IsUri(p) || File.Exists(p))) hit = p;
            else if (U.Has(it, "find")) hit = Search(U.S(it, "find"), U.Env(U.S(it, "folder")));
            lock (resolved) resolved[key] = hit;
            return hit;
        }

        static string Search(string pattern, string folder)
        {
            var rx = new Regex("^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase);
            Func<string, string, string> scan = (dir, ext) =>
            {
                if (dir == "" || !Directory.Exists(dir)) return null;
                try
                {
                    return Directory.EnumerateFiles(dir, "*" + ext, SearchOption.AllDirectories)
                        .FirstOrDefault(f => { var n = Path.GetFileNameWithoutExtension(f); return rx.IsMatch(n) && !Skip.IsMatch(n); });
                }
                catch { return null; }
            };
            var found = scan(folder, ".exe");
            foreach (var d in new[] {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
                if (found == null) found = scan(d, ".lnk");
            return found;
        }

        public static string LnkTarget(string lnk)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                return (string)l.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, l, null);
            }
            catch { return null; }
        }

        /// Process names that mean "this item is running": explicit "process" ("a|b") or the exe name.
        public static string[] ProcNames(string kind, Dictionary<string, object> it)
        {
            string p = U.S(it, "process", "");
            if (p != "") return p.Split('|').Select(x => x.Trim()).Where(x => x != "").ToArray();
            string path = Resolve(kind, it);
            if (path == null || IsUri(path)) return new string[0];
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) path = LnkTarget(path) ?? "";
            return path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? new[] { Path.GetFileNameWithoutExtension(path) } : new string[0];
        }

        static HashSet<string> Procs()
        {
            lock (procLock)
            {
                if (procs == null || (DateTime.UtcNow - procsAt).TotalMilliseconds > 400)
                {
                    var h = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var p in Process.GetProcesses()) { h.Add(p.ProcessName); p.Dispose(); }
                    procs = h;
                    procsAt = DateTime.UtcNow;
                }
                return procs;
            }
        }

        static void ForgetProcs() { lock (procLock) procs = null; }

        public static bool IsRunning(string kind, Dictionary<string, object> it)
        {
            var h = Procs();
            return ProcNames(kind, it).Any(h.Contains);
        }

        // ---------------------------------------------------------------- start / stop
        /// What Start runs: { path, args, workDir }. args == null -> the item's default args.
        static string[] Cmd(string kind, Dictionary<string, object> it, string args, out bool admin)
        {
            string path = Resolve(kind, it);
            if (path == null) throw new ApiError("not found - set its \"path\" in simlaunch.json");
            args = U.Env(args ?? U.S(it, "args", ""));
            string dir = U.Env(U.S(it, "workDir", ""));
            if (dir == "" && !IsUri(path)) dir = Path.GetDirectoryName(path);
            admin = U.B(it, "admin", kind == "apps"); // apps inherit admin by default, games don't
            return new[] { path, args, dir };
        }

        /// Starts an app or game. prompt: the caller is the dashboard window, so the user may be asked to approve admin runs.
        public static string Start(string kind, Dictionary<string, object> it, string args, bool prompt)
        {
            bool admin;
            var c = Cmd(kind, it, args, out admin);
            string path = c[0], dir = c[2], name = U.S(it, "name", U.S(it, "id"));
            args = c[1];
            if (!admin && U.IsAdmin())
            {
                try { Shell.RunUnelevated(path, args, dir); }
                catch (Exception e) { Log("warn", "un-elevated start failed (" + e.Message + "), starting elevated"); ExecElevated(path, args, dir, prompt, name); }
            }
            else ExecElevated(path, args, dir, prompt, name);
            ForgetProcs();
            return path + (args != "" ? " " + args : "") + (admin && U.IsAdmin() ? "  [admin]" : "");
        }

        public static void Exec(string path, string args, string dir, string verb = null)
        {
            var psi = new ProcessStartInfo(path, args ?? "") { UseShellExecute = true, Verb = verb ?? "" };
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) psi.WorkingDirectory = dir;
            using (Process.Start(psi)) { }
        }

        // ---------------------------------------------------------------- admin safety
        // The config, the token and app folders can usually be changed by any program running as the user, so nothing
        // from them may run as administrator until the user approves it in a native prompt of the elevated dashboard.
        const string ApprovedKey = @"SOFTWARE\SimLaunch\Approved"; // HKLM: only administrators can write it

        /// Process.Start, but when we are elevated only after the user approved this exact program, args, folder and file contents.
        /// prompt: false for agents/CLI/scripts, which can only use approvals the user already gave in the dashboard.
        public static void ExecElevated(string path, string args, string dir, bool prompt, string name = null)
        {
            var hold = new List<Stream>();
            try
            {
                if (U.IsAdmin())
                {
                    string target, id = ApprovalId(path, args, dir, hold, out target), line = path + (string.IsNullOrEmpty(args) ? "" : " " + args);
                    if (!Approved(id))
                    {
                        if (!prompt)
                        {
                            Log("warn", "Not approved to run as administrator yet (only the dashboard can approve), not started: " + line);
                            throw new ApiError("not approved to run as administrator yet: start it once from the SimLaunch dashboard to approve it (agents and the CLI cannot approve): " + line);
                        }
                        string risk = string.IsNullOrEmpty(target) || IsUri(target) ? null : Writable(target);
                        if (!Server.Confirm("SimLaunch wants to start " + (name ?? "this") + " as administrator:\n\n" + line + (string.IsNullOrEmpty(dir) ? "" : "\n\nIn: " + dir)
                            + (risk == null ? "" : "\n\nWarning: " + risk + ". Any program running as you could swap this app for its own. Safer: install it under C:\\Program Files.")
                            + "\n\nAllow? You are asked again if the program, its arguments or its file change."))
                        {
                            Log("warn", "Not approved to run as administrator, not started: " + line);
                            throw new ApiError("not approved to run as administrator: " + line);
                        }
                        using (var k = Registry.LocalMachine.CreateSubKey(ApprovedKey)) k.SetValue(id, line + "  (approved " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")");
                        Log("info", "Approved to run as administrator: " + line);
                    }
                }
                Exec(path, args, dir);
            }
            finally { foreach (var s in hold) s.Dispose(); }
        }

        /// Registry value name for this program, args, folder and file contents. The hashed files stay open in hold, shared for
        /// reading only, so nobody can swap or rewrite them between hashing and starting (image loads only need read sharing).
        static string ApprovalId(string path, string args, string dir, List<Stream> hold, out string target)
        {
            target = path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? LnkTarget(path) : path;
            var parts = new List<string> { path.ToLowerInvariant(), args ?? "", (dir ?? "").ToLowerInvariant() };
            foreach (var f in new[] { path, target }.Distinct())
            {
                if (string.IsNullOrEmpty(f) || !File.Exists(f)) continue;
                var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read);
                hold.Add(s);
                using (var sha = SHA256.Create()) parts.Add(BitConverter.ToString(sha.ComputeHash(s)).Replace("-", ""));
            }
            return Sha(U.Utf8.GetBytes(string.Join("\n", parts)));
        }

        static bool Approved(string id) { using (var k = Registry.LocalMachine.OpenSubKey(ApprovedKey)) return k != null && k.GetValue(id) != null; }

        /// For dry runs: would ExecElevated start this without asking?
        static bool IsApproved(string path, string args, string dir)
        {
            var hold = new List<Stream>();
            try { string t; return Approved(ApprovalId(path, args, dir, hold, out t)); }
            catch { return false; }
            finally { foreach (var s in hold) s.Dispose(); }
        }

        static string Sha(byte[] b) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", ""); }

        static readonly SecurityIdentifier[] Admins = {
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            new SecurityIdentifier(WellKnownSidType.CreatorOwnerSid, null), // only applies to what an administrator created
            new SecurityIdentifier("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464") }; // TrustedInstaller

        /// Why someone without admin rights could change this file or folder (or rename a parent and put another in its place);
        /// null when only administrators can.
        public static string Writable(string path)
        {
            const FileSystemRights swap = FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
            const FileSystemRights change = swap | FileSystemRights.WriteData | FileSystemRights.AppendData;
            try
            {
                FileSystemInfo it = File.Exists(path) ? (FileSystemInfo)new FileInfo(path) : new DirectoryInfo(path);
                for (bool self = true; it != null; self = false)
                {
                    var fi = it as FileInfo;
                    FileSystemSecurity sec = fi != null ? (FileSystemSecurity)fi.GetAccessControl() : ((DirectoryInfo)it).GetAccessControl();
                    var owner = (SecurityIdentifier)sec.GetOwner(typeof(SecurityIdentifier));
                    if (!Admins.Contains(owner)) return it.FullName + " is owned by " + Who(owner);
                    foreach (FileSystemAccessRule r in sec.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                    {
                        var sid = (SecurityIdentifier)r.IdentityReference;
                        if (r.AccessControlType != AccessControlType.Allow || Admins.Contains(sid)) continue;
                        // the item itself: inherit-only rules count too (they apply to the files inside); parents: only what allows a swap
                        if (!self && (r.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue;
                        if ((r.FileSystemRights & (self ? change : swap)) != 0) return Who(sid) + " can change " + it.FullName;
                    }
                    it = fi != null ? (FileSystemInfo)fi.Directory : ((DirectoryInfo)it).Parent;
                }
                return null;
            }
            catch (Exception e) { return "cannot read the permissions of " + path + " (" + e.Message + ")"; }
        }

        static string Who(SecurityIdentifier s) { try { return s.Translate(typeof(NTAccount)).Value; } catch { return s.Value; } }

        /// Why SimLaunch's own folder, exe or config could be changed without admin rights; null when safe.
        public static string HomeWritable() { return Writable(Program.GuiExe) ?? Writable(ConfigPath) ?? Writable(Program.BaseDir); }

        /// Closes windows gracefully, then kills what is left. Returns how many processes were stopped.
        public static int Stop(string kind, Dictionary<string, object> it)
        {
            int n = 0;
            var threads = new List<Thread>();
            foreach (var name in ProcNames(kind, it))
                foreach (var p in Process.GetProcessesByName(name))
                {
                    // only this desktop session: an elevated dashboard must not become a way to kill services or other users' programs
                    if (p.SessionId != Process.GetCurrentProcess().SessionId) { p.Dispose(); continue; }
                    n++;
                    var proc = p;
                    var t = new Thread(() =>
                    {
                        try
                        {
                            if (proc.CloseMainWindow()) proc.WaitForExit(3000);
                            if (!proc.HasExited) proc.Kill();
                        }
                        catch { }
                        finally { proc.Dispose(); }
                    }) { IsBackground = true };
                    t.Start();
                    threads.Add(t);
                }
            foreach (var t in threads) t.Join(5000);
            ForgetProcs();
            return n;
        }

        public static string StartItem(string kind, string id, string args, bool prompt)
        {
            var it = Find(kind, id);
            string d = Start(kind, it, args, prompt);
            Log("ok", "Started " + U.S(it, "name", id));
            return d;
        }

        public static int StopItem(string kind, string id)
        {
            var it = Find(kind, id);
            int n = Stop(kind, it);
            Log("info", "Stopped " + U.S(it, "name", id) + " (" + n + " process" + (n == 1 ? "" : "es") + ")");
            return n;
        }

        public static List<object> StopGroup(string gid, bool game)
        {
            var g = Find("groups", gid);
            var stopped = new List<object>();
            var entries = U.A(g.ContainsKey("apps") ? g["apps"] : null).Reverse();
            foreach (var e in entries)
            {
                string id = U.S(U.O(e), "id");
                if (Stop("apps", Find("apps", id)) > 0) stopped.Add(id);
            }
            string gameId = U.S(g, "game", "");
            if (game && gameId != "" && Stop("games", Find("games", gameId)) > 0) stopped.Add(gameId);
            Log("info", "Stopped " + U.S(g, "name", gid) + ": " + (stopped.Count == 0 ? "nothing was running" : string.Join(", ", stopped)));
            return stopped;
        }

        // ---------------------------------------------------------------- launch jobs
        public static Dictionary<string, object> Launch(string gid, bool? withGame, bool restart, bool dryRun, bool prompt)
        {
            var g = Find("groups", gid);
            var steps = new List<object>();
            foreach (var e in U.A(g.ContainsKey("apps") ? g["apps"] : null))
            {
                var entry = U.O(e);
                var app = Find("apps", U.S(entry, "id"));
                steps.Add(U.D("id", U.S(app, "id"), "name", U.S(app, "name", U.S(app, "id")), "kind", "app", "state", "pending", "detail", ""));
            }
            string gameId = U.S(g, "game", "");
            bool game = gameId != "" && (withGame ?? U.B(g, "launchGame", true));
            if (game)
            {
                var gm = Find("games", gameId);
                steps.Add(U.D("id", gameId, "name", U.S(gm, "name", gameId), "kind", "game", "state", "pending", "detail", ""));
            }
            Dictionary<string, object> j;
            lock (jobLock)
            {
                if (job != null && U.S(job, "state") == "running") throw new ApiError("a launch is already running (" + U.S(job, "name") + ")");
                job = j = U.D("group", U.S(g, "id"), "name", U.S(g, "name", gid), "state", "running", "dryRun", dryRun, "started", U.Now(), "steps", steps);
            }
            Log("info", (dryRun ? "Dry run: " : "Launching ") + U.S(g, "name", gid) + (restart ? " (restart)" : ""));
            new Thread(() => RunJob(g, steps, restart, dryRun, prompt)) { IsBackground = true }.Start();
            return JobSnapshot();
        }

        static void Step(object step, string state, string detail)
        {
            lock (jobLock) { var s = U.O(step); s["state"] = state; s["detail"] = detail ?? ""; }
        }

        static void RunJob(Dictionary<string, object> g, List<object> steps, bool restart, bool dryRun, bool prompt)
        {
            int failed = 0, defDelay = Setting("delayMs", 1500);
            var entries = U.A(g.ContainsKey("apps") ? g["apps"] : null);
            for (int i = 0; i < steps.Count; i++)
            {
                var step = U.O(steps[i]);
                bool isGame = U.S(step, "kind") == "game";
                string kind = isGame ? "games" : "apps";
                var entry = isGame ? null : U.O(entries[i]);
                try
                {
                    var it = Find(kind, U.S(step, "id"));
                    string args = entry != null && entry.ContainsKey("args") ? U.S(entry, "args", "") : null;
                    if (dryRun)
                    {
                        bool admin;
                        var c = Cmd(kind, it, args, out admin);
                        string adm = admin && U.IsAdmin() ? (IsApproved(c[0], c[1], c[2]) ? "  [admin: approved]" : "  [admin: needs approval in the dashboard]") : "";
                        Step(step, "dry-run", c[0] + " " + c[1] + adm + (IsRunning(kind, it) ? "  (running now)" : ""));
                        continue;
                    }
                    if (Resolve(kind, it) == null) throw new ApiError("not found - set its \"path\" in simlaunch.json");
                    bool running = IsRunning(kind, it);
                    if (running && restart && !isGame) { Step(step, "starting", "restarting"); Stop(kind, it); running = false; }
                    // "resend": the app forwards a second launch's args to the running instance (Simucube --load, SimHub -switchgame)
                    if (running && U.B(it, "resend", false) && !string.IsNullOrEmpty(args))
                    {
                        Step(step, "started", "profile sent to running app: " + Start(kind, it, args, prompt));
                        Log("ok", U.S(step, "name") + ": profile switched");
                        continue;
                    }
                    if (running) { Step(step, "running", "already running"); continue; }
                    Step(step, "starting", "");
                    Step(step, "started", Start(kind, it, args, prompt));
                    Log("ok", "Started " + U.S(step, "name"));
                    if (i < steps.Count - 1) Thread.Sleep(Math.Max(0, Math.Min(60000, U.I(entry, "delayMs", defDelay)))); // -1 would sleep forever and wedge the job
                }
                catch (Exception e)
                {
                    failed++;
                    Step(step, "failed", e.Message);
                    Log("error", U.S(step, "name") + ": " + e.Message);
                }
            }
            lock (jobLock) { job["state"] = failed > 0 ? "failed" : "done"; job["finished"] = U.Now(); }
            Log(failed > 0 ? "warn" : "ok", U.S(g, "name") + (failed > 0 ? ": finished with " + failed + " problem(s)" : ": all set"));
        }

        static Dictionary<string, object> JobSnapshot()
        {
            lock (jobLock) return job == null ? null : U.O(U.Parse(U.Json(job)));
        }

        public static Dictionary<string, object> Status()
        {
            var running = new Dictionary<string, object>();
            var missing = new Dictionary<string, object>();
            foreach (var kind in new[] { "apps", "games" })
                foreach (var o in List(kind))
                {
                    var it = U.O(o);
                    string id = U.S(it, "id");
                    if (Resolve(kind, it) == null) missing[id] = true;
                    else if (IsRunning(kind, it)) running[id] = true;
                }
            object[] logs;
            lock (logLock) logs = log.Skip(Math.Max(0, log.Count - 100)).ToArray();
            return U.D("version", Program.Version, "admin", U.IsAdmin(), "running", running, "missing", missing, "job", JobSnapshot(), "log", logs);
        }

        // ---------------------------------------------------------------- app config files (agents can read/write these)
        static string[] Dirs(string appId)
        {
            var app = Find("apps", appId);
            return U.A(app.ContainsKey("configDirs") ? app["configDirs"] : null).Select(d => U.Env(Convert.ToString(d))).ToArray();
        }

        public static List<object> ListFiles(string appId)
        {
            var dirs = Dirs(appId);
            var files = new List<object>();
            for (int i = 0; i < dirs.Length; i++)
            {
                if (!Directory.Exists(dirs[i])) continue;
                string root = Path.GetFullPath(dirs[i]).TrimEnd('\\');
                Walk(root, root, i, 0, files);
            }
            return files;
        }

        static void Walk(string root, string dir, int idx, int depth, List<object> files)
        {
            if (depth > 5 || files.Count >= 2000) return;
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir))
                {
                    if (files.Count >= 2000) return;
                    var fi = new FileInfo(f);
                    if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) continue; // links: Inside refuses them anyway
                    files.Add(U.D("path", idx + "/" + f.Substring(root.Length + 1).Replace('\\', '/'), "size", fi.Length,
                        "mtime", (long)(fi.LastWriteTimeUtc - new DateTime(1970, 1, 1)).TotalMilliseconds));
                }
                foreach (var d in Directory.EnumerateDirectories(dir))
                    if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0) Walk(root, d, idx, depth + 1, files);
            }
            catch { }
        }

        /// "<dirIndex>/<relative path>" -> full path, refusing anything outside that configDir.
        public static string FilePath(string appId, string rel)
        {
            var dirs = Dirs(appId);
            rel = (rel ?? "").Replace('\\', '/');
            int slash = rel.IndexOf('/'), idx;
            if (slash < 1 || !int.TryParse(rel.Substring(0, slash), out idx) || idx < 0 || idx >= dirs.Length)
                throw new ApiError("path must look like \"<dirIndex>/<file>\" (see list_app_files); this app has " + dirs.Length + " configDirs");
            return Inside(dirs[idx], rel.Substring(slash + 1));
        }

        /// root + relative path -> full path, refusing ".." escapes and junctions/symlinks anywhere below root.
        public static string Inside(string root, string rel)
        {
            root = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            string full = Path.GetFullPath(Path.Combine(root, (rel ?? "").Replace('/', '\\')));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new ApiError("path escapes the app's config folder");
            // shortcut: checked, then opened, so a link swapped in between still races; mitigated: file access runs as the user (Shell.AsUser)
            for (string p = full; p.Length > root.Length; p = Path.GetDirectoryName(p))
                if ((File.Exists(p) || Directory.Exists(p)) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new ApiError("path goes through a junction or symbolic link: " + p.Substring(root.Length));
            return full;
        }

        public static string ReadFile(string appId, string rel)
        {
            string p = FilePath(appId, rel);
            if (!File.Exists(p)) throw new ApiError("no such file");
            if (new FileInfo(p).Length > 4 << 20) throw new ApiError("file is larger than 4 MB");
            var bytes = File.ReadAllBytes(p);
            if (Array.IndexOf(bytes, (byte)0, 0, Math.Min(bytes.Length, 8192)) >= 0) throw new ApiError("binary file - not editable as text");
            return new UTF8Encoding(false).GetString(bytes).TrimStart('﻿');
        }

        public static void WriteFile(string appId, string rel, string text)
        {
            string p = FilePath(appId, rel);
            bool bom = false;
            if (File.Exists(p))
            {
                using (var f = File.OpenRead(p)) bom = f.ReadByte() == 0xEF && f.ReadByte() == 0xBB && f.ReadByte() == 0xBF;
                File.Copy(p, p + ".bak", true);
            }
            else Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text ?? "", new UTF8Encoding(bom));
            Log("info", "Wrote " + appId + " config file " + rel + " (backup: .bak)");
        }
    }
}
