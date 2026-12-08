// Checks Core.Writable, which decides whether a folder is safe to run SimLaunch elevated from.
// Build and run with the real sources (CI does this):
//   csc /main:SimLaunch.WritableTest /out:wt.exe /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll src\*.cs tests\WritableTest.cs
namespace SimLaunch
{
    static class WritableTest
    {
        static int Main()
        {
            int bad = 0;
            System.Action<string, bool> check = (p, safe) =>
            {
                p = System.Environment.ExpandEnvironmentVariables(p);
                string why = Core.Writable(p);
                bool ok = (why == null) == safe;
                if (!ok) bad++;
                System.Console.WriteLine((ok ? "  ok   " : "  FAIL ") + p + " -> " + (why ?? "only administrators can change it"));
            };
            check(@"%ProgramFiles%", true);
            check(@"%ProgramFiles%\Common Files", true);
            check(@"%WINDIR%\System32\notepad.exe", true);
            check(@"%LOCALAPPDATA%", false);
            check(@"%TEMP%", false);
            System.Console.WriteLine(bad == 0 ? "All checks passed." : bad + " check(s) failed");
            return bad;
        }
    }
}
