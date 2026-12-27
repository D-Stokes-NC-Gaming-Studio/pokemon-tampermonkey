# Build everything into dist\ :  powershell -File build.ps1 [-Bump none|patch|minor]
# -Bump patch (default) adds 1 to the last number (2.17.0 -> 2.17.1), minor adds 1 to the middle (2.17.0 -> 2.18.0), none keeps it.
param([ValidateSet('none','patch','minor')][string]$Bump = 'patch')
# Steps: publish the app, run the headless self-test, build Setup.exe, copy both to dist, write latest.json.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot; $dist = Join-Path $root 'dist'; New-Item -ItemType Directory $dist -Force | Out-Null
# ---- bump the version in Model.cs, the csproj and the installer ----
$old = (Select-String -Path "$root\native\Model.cs" -Pattern 'Version = "([0-9.]+)"' | Select-Object -First 1).Matches[0].Groups[1].Value
if ($Bump -ne 'none') {
  $p = $old.Split('.') | ForEach-Object { [int]$_ }
  if ($Bump -eq 'minor') { $p[1]++; $p[2] = 0 } else { $p[2]++ }
  $new = $p -join '.'
  foreach ($f in 'native\Model.cs', 'native\PokemonBattleNative.csproj', 'installer\Setup.cs') {
    $fp = Join-Path $root $f; $txt = [IO.File]::ReadAllText($fp); [IO.File]::WriteAllText($fp, $txt.Replace($old, $new))
  }
  Write-Host "Version $old -> $new"
}
Push-Location "$root\native"
dotnet publish -c Release -o out | Out-Null
$ver = (Select-String -Path Model.cs -Pattern 'Version = "([0-9.]+)"' | Select-Object -First 1).Matches[0].Groups[1].Value
$env:PKM_SIM = '1'; $env:PKM_DATA = "$env:TEMP\pkmdata"; Remove-Item "$env:TEMP\pkm-sim.txt" -ErrorAction SilentlyContinue
$p = Start-Process .\out\PokemonBattleNative.exe -WindowStyle Hidden -PassThru; if (-not $p.WaitForExit(240000)) { $p.Kill() }
Remove-Item Env:\PKM_SIM; Pop-Location
$sim = Get-Content "$env:TEMP\pkm-sim.txt" -ErrorAction SilentlyContinue
if (-not ($sim -match 'PAGES all open') -or ($sim -match 'FAILED')) { throw 'Self-test failed. See %TEMP%\pkm-sim.txt' }
Push-Location "$root\installer"
Copy-Item ..\native\out\PokemonBattleNative.exe app.exe -Force
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize /out:"Pokemon Battle Setup.exe" /win32icon:..\native\app.ico /resource:app.exe,app.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll Setup.cs
Pop-Location
try { Copy-Item "$root\installer\app.exe" "$dist\Pokemon Battle Native.exe" -Force -ErrorAction Stop }
catch { Copy-Item "$root\installer\app.exe" "$dist\Pokemon Battle Native (new).exe" -Force; Write-Warning "Pokemon Battle Native.exe is open, so the new build is saved as 'Pokemon Battle Native (new).exe'. Close the app and copy it over." }
Copy-Item "$root\installer\Pokemon Battle Setup.exe" "$dist\Pokemon Battle Setup.exe" -Force
$h = (Get-FileHash "$dist\Pokemon Battle Setup.exe" -Algorithm SHA256).Hash
@{ url = "https://github.com/D-Stokes-NC-Gaming-Studio/pokemon-tampermonkey/releases/download/native-v$ver/Pokemon.Battle.Setup.exe"; version = $ver; sha256 = $h } | ConvertTo-Json | Set-Content "$dist\latest.json" -Encoding utf8
Write-Host "Built $ver into $dist"