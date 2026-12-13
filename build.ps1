$ErrorActionPreference = 'Stop'
$framework = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
if (!(Test-Path -LiteralPath $framework)) {
    throw 'Run this script with Windows PowerShell (powershell.exe).'
}
$output = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs' |
    ForEach-Object FullName
$executable = Join-Path $output 'IpWallpaper.exe'
$manifest = Join-Path $PSScriptRoot 'src\app.manifest'
& $framework /nologo /target:winexe /optimize+ /warnaserror+ "/out:$executable" "/win32manifest:$manifest" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll $sources
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}
Write-Output $executable
