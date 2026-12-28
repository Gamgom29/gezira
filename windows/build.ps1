# Tests the shared rules, then makes build\Gezira\Gezira.exe, which needs nothing installed.
# A folder and not one big file: that starts slower, takes more memory, and Windows checks it for half a minute the first time.
# -SkipTests leaves the tests out.
param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = "$env:ProgramFiles\dotnet\dotnet.exe" }
if (-not (Test-Path $dotnet)) { throw 'The .NET 10 SDK is needed: winget install Microsoft.DotNet.SDK.10' }

if (-not $SkipTests) {
    & $dotnet test "$PSScriptRoot\tests\Gezira.Core.Tests" --nologo
    if ($LASTEXITCODE) { throw 'The tests failed.' }
}
& $dotnet publish "$PSScriptRoot\src\Gezira" -c Release -r win-x64 --self-contained --nologo -o "$PSScriptRoot\build\Gezira" -p:PublishReadyToRun=true -p:DebugType=none
if ($LASTEXITCODE) { throw 'The build failed. If Gezira is open from this folder, quit it first.' }
Remove-Item "$PSScriptRoot\build\Gezira\*.xml"
Write-Host "Made $PSScriptRoot\build\Gezira\Gezira.exe"
