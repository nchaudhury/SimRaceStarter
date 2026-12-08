# Builds SimLaunch.exe with the C# compiler that ships with Windows (.NET Framework 4.8). No SDK needed.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc (needs .NET Framework 4.8)" }
$src  = Join-Path $root 'src'
$out  = Join-Path $root 'SimLaunch.exe'
$ex   = "/resource:$root\simlaunch.example.json,simlaunch.example.json"  # first-run config for a lone downloaded exe
$res  = @("/resource:$src\web\index.html,index.html", $ex)
$icon = @()
if (Test-Path "$src\app.ico") { $res += "/resource:$src\app.ico,app.ico"; $icon = @("/win32icon:$src\app.ico") }
& $csc /nologo /target:winexe /optimize+ /debug- /platform:anycpu /out:$out "/win32manifest:$src\app.manifest" @icon @res `
  /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll `
  "$src\*.cs"
if ($LASTEXITCODE) { exit $LASTEXITCODE }
# Console build of the same code for terminals, scripts and MCP clients (no UI embedded).
$cli = Join-Path $root 'SimLaunchCli.exe'
& $csc /nologo /target:exe /optimize+ /debug- /platform:anycpu /out:$cli "/win32manifest:$src\app.manifest" @icon $ex `
  /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll `
  "$src\*.cs"
if ($LASTEXITCODE) { exit $LASTEXITCODE }
"Built $cli ({0:N0} KB)" -f ((Get-Item $cli).Length / 1KB)
"Built $out ({0:N0} KB)" -f ((Get-Item $out).Length / 1KB)
