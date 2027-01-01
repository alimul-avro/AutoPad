# Builds this version and a newer test version, and lets the first update itself to the second.
# See .github/workflows/update-test.yml. Meant for a build server, not for your own PC.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$new = '99.0.0'; $base = 'http://127.0.0.1:8765'
$work = (New-Item -ItemType Directory -Force update_test).FullName
$site = (New-Item -ItemType Directory -Force "$work/site").FullName
$source = Get-Content src/UpdateChecker.cs -Raw
$old = [regex]::Match($source, 'CurrentVersion = "([0-9.]+)"').Groups[1].Value
$key = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
$q = $key.ExportParameters($false).Q
$source = $source -replace '(LatestApiUrl = )"[^"]+"', "`$1`"$base/latest`"" -replace '(PublicKey = )"[^"]+"', "`$1`"$([Convert]::ToBase64String($q.X + $q.Y))`"" -replace '(FirstCheckSeconds = )\d+', '${1}3'

function Build($version, $to) {
  New-Item -ItemType Directory -Force $to | Out-Null
  $source.Replace("`"$old`"", "`"$version`"") | Set-Content src/UpdateChecker.cs
  cmd /c 'Build-AutoPad.bat < nul'
  Move-Item AutoPad.exe $to
}
Build $old "$work/old"
Build $new "$work/new"
git checkout src/UpdateChecker.cs

Copy-Item "$work/new/AutoPad.exe" $site
$hash = (Get-FileHash "$site/AutoPad.exe").Hash.ToLower()
$list = "$hash  AutoPad.exe`n$hash  AutoPad-v$new-win64-portable.zip`n"
$signature = [Convert]::ToBase64String($key.SignData([Text.Encoding]::UTF8.GetBytes($list), 'SHA256'))
"${list}signature $signature" | Set-Content "$site/SHA256SUMS.txt"
@{ tag_name = "v$new"; body = 'Test notes'; assets = @('AutoPad.exe', 'SHA256SUMS.txt' | ForEach-Object { @{ name = $_; browser_download_url = "$base/$_" } }) } |
  ConvertTo-Json -Depth 4 | Set-Content "$site/latest"
$server = Start-Process python -ArgumentList '-m', 'http.server', '8765', '--bind', '127.0.0.1', '--directory', "`"$site`"" -PassThru -NoNewWindow

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Shot($name) {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $i = [System.Drawing.Bitmap]::new($b.Width, $b.Height)
  [System.Drawing.Graphics]::FromImage($i).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
  $i.Save("$work/$name.png")
}
$state = "$env:LOCALAPPDATA/AutoPad/updates"
function Running { Get-Process AutoPad -ErrorAction SilentlyContinue }
function Wait($what, [scriptblock]$test, $seconds = 60) {
  for ($i = 0; $i -lt $seconds * 2; $i++) { if (& $test) { "ok: $what"; return }; Start-Sleep -Milliseconds 500 }
  Shot 'failed'; Get-ChildItem $work -Recurse -Filter autopad.log | Get-Content; throw "Timed out: $what"
}
function Reset($name, $settings) {
  Running | Stop-Process -Force; Start-Sleep 1
  if (Test-Path $state) { Remove-Item $state -Recurse -Force }
  New-Item -ItemType Directory $state | Out-Null
  if ($settings) { $settings | Set-Content "$state/state.json" }
  Copy-Item "$work/old" "$work/$name" -Recurse
  $script:exe = "$work/$name/AutoPad.exe"
}
function Is($version) { (Get-FileHash $exe).Hash -eq (Get-FileHash "$work/$($version -eq $new ? 'new' : 'old')/AutoPad.exe").Hash }
function Ready { (Test-Path "$state/state.json") -and (Get-Content "$state/state.json" -Raw) -match '"ready":"99.0.0"' }

try {
  '--- The question comes first, and nothing goes online before the answer'
  Reset 'question' $null
  $p = Start-Process $exe '--ui' -PassThru; Start-Sleep 12; Shot 'question'
  if (Ready) { throw 'It went online without an answer' }

  '--- It installs when AutoPad closes'
  Reset "it's closed" '{"internet":true}'
  $p = Start-Process $exe '--ui' -PassThru
  Wait 'the update is downloaded' { Ready }
  Start-Sleep 2; Shot 'ready'
  if (-not (Is $old)) { throw 'It changed AutoPad while it was in use' }
  & $exe --stop
  Wait 'the new version is in place' { (Is $new) -and -not (Running) }
  if ((Get-ChildItem (Split-Path $exe) -Recurse -Include *.old, *.new, *.probe)) { throw 'It left files behind' }
  $p = Start-Process $exe '--ui' -PassThru; Start-Sleep 6
  if ($p.HasExited) { throw 'The new version does not stay open' }
  if (Test-Path "$state/download") { throw 'The download was not removed' }

  '--- It installs at the next start after Windows was shut down'
  Reset 'start' '{"internet":true}'
  $p = Start-Process $exe '--silent' -PassThru
  Wait 'the update is downloaded' { Ready }
  $p | Stop-Process -Force; Start-Sleep 1
  Start-Process $exe '--silent'
  Wait 'the new version runs' { (Is $new) -and ((Running).Path -contains (Get-Item $exe).FullName) }

  '--- The switches turned off, and a release that is not ours'
  Add-Content "$site/SHA256SUMS.txt" 'x'
  $cases = @{ unsigned = '{"internet":true}' }
  foreach ($name in 'unsigned', 'off', 'offline') {
    if ($name -eq 'off') { (Get-Content "$site/SHA256SUMS.txt" -Raw) -replace 'x\s*$', '' | Set-Content "$site/SHA256SUMS.txt"; $cases.off = '{"internet":true,"auto":false}'; $cases.offline = '{"internet":false}' }
    Reset $name $cases[$name]
    $p = Start-Process $exe '--silent' -PassThru; Start-Sleep 12
    & $exe --stop; Start-Sleep 5
    if (-not (Is $old)) { throw "It updated although: $name" }
    "ok: no update when $name"
  }
} finally { Running | Stop-Process -Force; $server | Stop-Process -Force }
