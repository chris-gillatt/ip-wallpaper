param(
    [string]$Version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim()
)

$ErrorActionPreference = 'Stop'
$number = '(?:0|[1-9][0-9]{0,4})'
$prerelease = '(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)'
$identifier = '[0-9A-Za-z-]+'
$pattern = "\A(?<core>$number\.$number\.$number)(?:-$prerelease(?:\.$prerelease)*)?(?:\+$identifier(?:\.$identifier)*)?\z"
$parsed = [regex]::Match($Version, $pattern)
$coreVersion = $parsed.Groups['core'].Value
if (!$parsed.Success -or ($coreVersion.Split('.') | Where-Object { [int]$_ -gt 65534 })) {
    throw 'Use a semantic version such as 0.0.1 or 0.0.2-rc.1. Windows version numbers must be between 0 and 65534.'
}

$compiler = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'Run this script with Windows PowerShell (powershell.exe).'
}

$output = Join-Path (Join-Path $PSScriptRoot 'build') $Version
New-Item -ItemType Directory -Path $output -Force | Out-Null
$stage = Join-Path $output ('.compile-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$metadata = Join-Path $stage 'AssemblyInfo.cs'
$compiled = Join-Path $stage 'IpWallpaper.exe'
$previous = Join-Path $stage 'Previous.exe'
$executable = Join-Path $output 'IpWallpaper.exe'

try {
    @"
using System.Reflection;
[assembly: AssemblyTitle("IP Wallpaper")]
[assembly: AssemblyProduct("IP Wallpaper")]
[assembly: AssemblyVersion("$coreVersion.0")]
[assembly: AssemblyFileVersion("$coreVersion.0")]
[assembly: AssemblyInformationalVersion("$Version")]
"@ | Set-Content -LiteralPath $metadata -Encoding UTF8

    $sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File |
        ForEach-Object FullName
    $manifest = Join-Path $PSScriptRoot 'src\app.manifest'
    $icon = Join-Path $PSScriptRoot 'assets\IpWallpaper.ico'
    $compilerArgs = @(
        '/nologo', '/target:winexe', '/optimize+', '/warnaserror+'
        "/out:$compiled", "/win32manifest:$manifest", "/win32icon:$icon"
        '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll'
        '/reference:System.Net.Http.dll', '/reference:System.Web.Extensions.dll'
        $metadata
    ) + $sources
    & $compiler @compilerArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed with exit code $LASTEXITCODE."
    }

    if (Test-Path -LiteralPath $executable -PathType Leaf) {
        try {
            [IO.File]::Replace($compiled, $executable, $previous)
        } catch [IO.IOException] {
            throw "Could not replace '$executable'. Close that version if it is running, then rebuild. $($_.Exception.Message)"
        }
    } else {
        [IO.File]::Move($compiled, $executable)
    }

    $hostFolder = [Security.SecurityElement]::Escape($output)
    @"
<Configuration>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$hostFolder</HostFolder>
      <SandboxFolder>C:\IpWallpaper</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>C:\IpWallpaper\IpWallpaper.exe</Command>
  </LogonCommand>
</Configuration>
"@ | Set-Content -LiteralPath (Join-Path $output 'Test in Windows Sandbox.wsb') -Encoding UTF8

    Write-Output $executable
} finally {
    foreach ($file in @($metadata, $compiled, $previous)) {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    Remove-Item -LiteralPath $stage
}
