// SimLaunch — sim-racing app launcher. C# 5 / .NET Framework 4.8, built with the csc.exe that ships with Windows.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("SimLaunch")]
[assembly: AssemblyProduct("SimLaunch")]
[assembly: AssemblyDescription("Sim racing app launcher")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]

namespace SimLaunch
{
    static class Program
    {
        public const string Version = "0.3.0";
        public static readonly string ExePath = Assembly.GetEntryAssembly().Location;
        public static readonly string BaseDir = Path.GetDirectoryName(ExePath);
        /// The windowed build. SimLaunchCli.exe (console build of the same code) hands dashboard work to it.
        public static readonly string GuiExe = File.Exists(Path.Combine(BaseDir, "SimLaunch.exe")) ? Path.Combine(BaseDir, "SimLaunch.exe") : ExePath;
        public static readonly string StateDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimLaunch");
        public static readonly string StateFile = Path.Combine(StateDir, "server.json");

        [STAThread]
        static int Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Core.LogFile("crash", e.ExceptionObject.ToString());
            string cmd = args.Length > 0 ? args[0].ToLowerInvariant() : "serve";
            if (cmd == "serve" || cmd == "dashboard" || cmd.StartsWith("--")) return Server.Run(args);
            if (cmd == "mcp") return Mcp.Run();
            return Cli.Run(args);
        }
    }

    /// Small JSON / dictionary helpers. Config and API payloads stay as Dictionary<string,object> so unknown fields survive.
    static class U
    {
        public static readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 };
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static Dictionary<string, object> O(object o) { return o as Dictionary<string, object>; }

        public static object[] A(object o)
        {
            var a = o as object[];
            if (a != null) return a;
            var l = o as IList;
            if (l == null) return new object[0];
            var r = new object[l.Count];
            l.CopyTo(r, 0);
            return r;
        }

        public static bool Has(Dictionary<string, object> d, string k) { return d != null && d.ContainsKey(k) && d[k] != null; }

        public static string S(Dictionary<string, object> d, string k, string def = null)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : def;
        }

        public static bool B(Dictionary<string, object> d, string k, bool def)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v is bool ? (bool)v : def;
        }

        public static int I(Dictionary<string, object> d, string k, int def)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
                try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { }
            return def;
        }

        /// D("a", 1, "b", 2) -> {"a":1,"b":2}
        public static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        public static object Parse(string json) { return J.DeserializeObject(json); }
        public static string Json(object o) { return J.Serialize(o); }
        public static string Env(string s) { return Environment.ExpandEnvironmentVariables(s ?? ""); }
        public static long Now() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds; }

        public static bool IsAdmin()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// Quotes one command-line argument the way CommandLineToArgvW reads it back.
        public static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in a)
            {
                if (c == '\\') { bs++; continue; }
                sb.Append('\\', c == '"' ? bs * 2 + 1 : bs).Append(c);
                bs = 0;
            }
            return sb.Append('\\', bs * 2).Append('"').ToString();
        }

        /// Indents compact JSON (from JavaScriptSerializer) so simlaunch.json stays hand-editable.
        public static string Pretty(string s)
        {
            var sb = new StringBuilder(s.Length * 2);
            int ind = 0;
            bool str = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (str)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < s.Length) sb.Append(s[++i]);
                    else if (c == '"') str = false;
                    continue;
                }
                switch (c)
                {
                    case '"': str = true; sb.Append(c); break;
                    case '{':
                    case '[':
                        if (i + 1 < s.Length && (s[i + 1] == '}' || s[i + 1] == ']')) { sb.Append(c).Append(s[++i]); break; }
                        sb.Append(c).Append('\n').Append(' ', ++ind * 2); break;
                    case '}':
                    case ']': sb.Append('\n').Append(' ', --ind * 2).Append(c); break;
                    case ',': sb.Append(",\n").Append(' ', ind * 2); break;
                    case ':': sb.Append(": "); break;
                    default: if (!char.IsWhiteSpace(c)) sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// JavaScriptSerializer writes < > & ' as < etc.; undo that for readability (still valid JSON).
        public static string Readable(string json)
        {
            return json.Replace("\\u003c", "<").Replace("\\u003e", ">").Replace("\\u0026", "&").Replace("\\u0027", "'");
        }
    }

    class ApiError : Exception { public ApiError(string m) : base(m) { } }
}
