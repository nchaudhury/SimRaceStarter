// Checks the automation limits (Core.AutomationEditError) and the configDirs file confinement (Core.Inside).
// Build and run with the real sources (CI does this):
//   csc /main:SimLaunch.SecurityTest /out:st.exe /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll src\*.cs tests\SecurityTest.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace SimLaunch
{
    static class SecurityTest
    {
        const string Base = @"{""settings"":{""browser"":""auto""},
""apps"":[{""id"":""hub"",""name"":""SimHub"",""path"":""C:\\SimHub\\SimHubWPF.exe"",""args"":""-hidemainwindow"",""admin"":true,""process"":""SimHubWPF"",""configDirs"":[""%LOCALAPPDATA%\\SimHub""],""notes"":""n""}],
""games"":[{""id"":""fh5"",""name"":""FH5"",""launch"":""steam://rungameid/1551360""}],
""groups"":[{""id"":""g"",""name"":""G"",""game"":""fh5"",""apps"":[{""id"":""hub"",""args"":""-switchgame FH5""}]}]}";

        static int bad;
        static void Check(string name, bool ok, string why)
        {
            if (!ok) bad++;
            Console.WriteLine((ok ? "  ok   " : "  FAIL ") + name + (why != null ? " -> " + why : ""));
        }

        static Dictionary<string, object> Cfg() { return U.O(U.Parse(Base)); }
        static Dictionary<string, object> First(Dictionary<string, object> c, string k) { return U.O(U.A(c[k])[0]); }

        static void Edit(string name, bool allowed, Action<Dictionary<string, object>> change)
        {
            var n = Cfg();
            change(n);
            string why;
            try { why = Core.AutomationEditError(Cfg(), n); } catch (Exception e) { why = "threw " + e.Message; }
            Check((allowed ? "allowed: " : "refused: ") + name, (why == null) == allowed, why);
        }

        static void In(string name, bool allowed, string root, string rel)
        {
            string why = null;
            try { Core.Inside(root, rel); } catch (ApiError e) { why = e.Message; } catch (Exception e) { why = "unexpected " + e.GetType().Name + ": " + e.Message; }
            Check((allowed ? "allowed: " : "refused: ") + name, allowed ? why == null : why != null && !why.StartsWith("unexpected"), why);
        }

        static int Main()
        {
            Edit("group profile args", true, c => U.O(U.A(First(c, "groups")["apps"])[0])["args"] = "-switchgame FH6");
            Edit("app notes", true, c => First(c, "apps")["notes"] = "new notes");
            Edit("same config, keys reordered", true, c =>
            {
                var a = First(c, "apps");
                var r = a.Keys.Reverse().ToDictionary(k => k, k => a[k]);
                c["apps"] = new object[] { r };
                c["settings"] = U.D("browser", "auto");
            });
            Edit("app path", false, c => First(c, "apps")["path"] = @"C:\evil.exe");
            Edit("app args", false, c => First(c, "apps")["args"] = "--evil");
            Edit("app admin flip", false, c => First(c, "apps")["admin"] = false);
            Edit("app configDirs", false, c => First(c, "apps")["configDirs"] = new object[] { @"C:\Windows" });
            Edit("app process", false, c => First(c, "apps")["process"] = "explorer");
            Edit("new app", false, c => c["apps"] = U.A(c["apps"]).Concat(new object[] { U.D("id", "x", "path", @"C:\x.exe") }).ToArray());
            Edit("deleted game", false, c => c["games"] = new object[0]);
            Edit("settings.browser", false, c => U.O(c["settings"])["browser"] = @"C:\evil.exe");

            string tmp = Path.Combine(Path.GetTempPath(), "slsec-" + Guid.NewGuid().ToString("N"));
            string root = Path.Combine(tmp, "root"), outside = Path.Combine(tmp, "out"), j = Path.Combine(root, "j");
            Directory.CreateDirectory(Path.Combine(root, "sub"));
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(root, @"sub\f.txt"), "x");
            File.WriteAllText(Path.Combine(outside, "secret.txt"), "x");
            try
            {
                In("file under root", true, root, @"sub\f.txt");
                In(@"..\x", false, root, @"..\x");
                In("absolute path", false, root, Path.Combine(outside, "secret.txt"));
                using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + j + "\" \"" + outside + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                    p.WaitForExit();
                if (!Directory.Exists(j)) Check("create junction", false, "mklink /J failed");
                else
                {
                    In("junction as the directory", false, root, "j");
                    In("file through a junction", false, root, @"j\secret.txt");
                }
            }
            finally
            {
                try { if (Directory.Exists(j)) Directory.Delete(j); } catch { } // removes the link only, never the target
                try { if (!Directory.Exists(j)) Directory.Delete(tmp, true); } catch { }
            }

            Console.WriteLine(bad == 0 ? "All checks passed." : bad + " check(s) failed");
            return bad;
        }
    }
}
