# Smoke test: starts an un-elevated headless dashboard if none is running, then checks the API, CLI and MCP.
# Nothing is launched (dry runs only). Usage: powershell -File tests\smoke.ps1
$ErrorActionPreference = 'Stop'
$exe = Join-Path (Split-Path $PSScriptRoot) 'SimLaunchCli.exe'
$fail = 0
function Check($name, $cond) { if ($cond) { "  ok   $name" } else { "  FAIL $name"; $script:fail++ } }

$state = "$env:LOCALAPPDATA\SimLaunch\server.json"
function Ping { try { $s = Get-Content $state -Raw | ConvertFrom-Json; Invoke-RestMethod "http://127.0.0.1:$($s.port)/api/ping" -TimeoutSec 1 | Out-Null; $true } catch { $false } }
$up = Ping
# Poll up to ~10 s: a cold CI runner is slow, and a stale server.json may linger.
if (-not $up) { Start-Process $exe 'serve --no-admin --no-ui'; for ($i = 0; $i -lt 40 -and -not (Ping); $i++) { Start-Sleep -Milliseconds 250 } }
$s = Get-Content $state -Raw | ConvertFrom-Json
$base = "http://127.0.0.1:$($s.port)"; $h = @{ 'X-SimLaunch-Token' = $s.token }

Check 'ping'               ((Invoke-RestMethod "$base/api/ping").app -eq 'simlaunch')
try { Invoke-RestMethod "$base/api/status"; Check 'no token -> 401' $false } catch { Check 'no token -> 401' ($_.Exception.Response.StatusCode.value__ -eq 401) }
Check 'status'             ($null -ne (Invoke-RestMethod "$base/api/status" -Headers $h).running)
$cfg = Invoke-RestMethod "$base/api/config" -Headers $h
Check 'config has groups'  ($cfg.groups.Count -gt 0)
$g = $cfg.groups[0].id
$r = Invoke-RestMethod "$base/api/launch" -Method Post -Headers $h -ContentType 'application/json' -Body (@{ group = $g; dryRun = $true } | ConvertTo-Json)
Check 'dry-run launch'     ($r.ok -and $r.job.steps.Count -gt 0)
Start-Sleep -Milliseconds 300
try { Invoke-RestMethod "$base/api/file?app=$($cfg.apps[0].id)&path=0/../../x" -Headers $h; Check 'path traversal refused' $false } catch { Check 'path traversal refused' $true }
$out = & $exe groups | Out-String
Check 'cli groups'         ($out -match [regex]::Escape($g))
$mcp = '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}', '{"jsonrpc":"2.0","id":2,"method":"tools/list"}' | & $exe mcp
Check 'mcp tools/list'     (($mcp | Select-Object -Last 1) -match 'launch_group')
if (-not $up) { & $exe quit }
if ($fail) { "$fail check(s) failed"; exit 1 } else { 'All checks passed.' }
