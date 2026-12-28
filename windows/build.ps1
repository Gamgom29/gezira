# Tests the shared rules, then makes build\Gezira\Gezira.exe, which needs nothing installed.
# A folder and not one big file: that starts slower, takes more memory, and Windows checks it for half a minute the first time.
# -SkipTests leaves the tests out.
# -Release makes the files of a release instead, in a folder of its own, so an open Gezira is not in the way:
#   build\Gezira-Setup.exe    installs it and opens it
#   build\Gezira-Windows.zip  the same files, to run without installing
param([switch]$SkipTests, [switch]$Release)
$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = "$env:ProgramFiles\dotnet\dotnet.exe" }
if (-not (Test-Path $dotnet)) { throw 'The .NET 10 SDK is needed: winget install Microsoft.DotNet.SDK.10' }

if (-not $SkipTests) {
    & $dotnet test "$PSScriptRoot\tests\Gezira.Core.Tests" --nologo
    if ($LASTEXITCODE) { throw 'The tests failed.' }
}
$stage = "$PSScriptRoot\build\stage"
$out = if ($Release) { "$stage\Gezira" } else { "$PSScriptRoot\build\Gezira" }
if ($Release -and (Test-Path $stage)) { Remove-Item $stage -Recurse -Force }
& $dotnet publish "$PSScriptRoot\src\Gezira" -c Release -r win-x64 --self-contained --nologo -o $out -p:PublishReadyToRun=true -p:DebugType=none
if ($LASTEXITCODE) { throw 'The build failed. If Gezira is open from this folder, quit it first.' }
Remove-Item "$out\*.xml"
if (-not $Release) { Write-Host "Made $out\Gezira.exe"; return }

# The licences of everything that is passed on with the app.
$notes = New-Item -ItemType Directory "$out\licenses"
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$env:USERPROFILE\.nuget\packages" }
$web = Get-ChildItem "$packages\microsoft.web.webview2" | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$sdk = Split-Path $dotnet
Copy-Item "$PSScriptRoot\..\LICENSE" "$notes\Gezira.txt"
Copy-Item "$PSScriptRoot\..\Resources\Fonts\LICENSE.txt" "$notes\IBM Plex Sans Arabic.txt"
Copy-Item "$sdk\LICENSE.txt" "$notes\dotnet.txt"
Copy-Item "$sdk\ThirdPartyNotices.txt" "$notes\dotnet third parties.txt"
Copy-Item "$($web.FullName)\LICENSE.txt" "$notes\WebView2.txt"
Copy-Item "$($web.FullName)\NOTICE.txt" "$notes\WebView2 third parties.txt"

function Compress-App($file) {
    if (Test-Path $file) { Remove-Item $file }
    & "$env:SystemRoot\System32\tar.exe" -a -c -f $file -C $stage Gezira
    if ($LASTEXITCODE) { throw 'Packing failed.' }
}
function Build-Setup($name, $to, $payload) {
    & $dotnet build "$PSScriptRoot\src\Gezira.Setup" -c Release --nologo --no-incremental -o "$stage\$name" "-p:SetupName=$name" "-p:Payload=$payload"
    if ($LASTEXITCODE) { throw 'Building the installer failed.' }
    Copy-Item "$stage\$name\$name.exe" $to
}
$zip = "$PSScriptRoot\build\Gezira-Windows.zip"
$setup = "$PSScriptRoot\build\Gezira-Setup.exe"
Compress-App $zip
# The installer carries the app and what takes it away again.
Build-Setup 'Uninstall' "$out\Uninstall.exe" ''
Compress-App "$stage\payload.zip"
Build-Setup 'Gezira-Setup' $setup "$stage\payload.zip"
Remove-Item $stage -Recurse -Force
foreach ($f in $setup, $zip) { Write-Host "Made $f  SHA-256 $((Get-FileHash $f).Hash.ToLower())" }
