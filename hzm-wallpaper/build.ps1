# Builds the .NET Framework 4.8 x64 host and assembles dist/.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$dist = Join-Path $root 'dist'
$lib = Join-Path $root 'lib'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$sources = Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }
$refs = @(
    (Join-Path $fw 'System.dll'),
    (Join-Path $fw 'System.Core.dll'),
    (Join-Path $fw 'System.Drawing.dll'),
    (Join-Path $fw 'System.Windows.Forms.dll'),
    (Join-Path $fw 'Accessibility.dll'),
    (Join-Path $lib 'Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll')
)
$compilerArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', '/utf8output',
    ('/out:' + (Join-Path $dist 'HZMDongWallpaper.exe')),
    ('/win32icon:' + (Join-Path $root 'assets\app.ico')),
    ('/win32manifest:' + (Join-Path $root 'src\app.manifest')),
    ('/resource:' + (Join-Path $root 'src\bridge.js') + ',BridgeScript.js')
)
foreach ($r in $refs) { $compilerArgs += ('/r:' + $r) }
$compilerArgs += $sources

& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }

Copy-Item (Join-Path $lib 'WebView2Loader.dll') $dist -Force
Copy-Item (Join-Path $lib 'Microsoft.Web.WebView2.Core.dll') $dist -Force
Copy-Item (Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll') $dist -Force
Copy-Item (Join-Path $root 'assets\app.ico') $dist -Force
Copy-Item (Join-Path $root 'src\app.config') (Join-Path $dist 'HZMDongWallpaper.exe.config') -Force
if (Test-Path (Join-Path $dist 'web')) { Remove-Item (Join-Path $dist 'web') -Recurse -Force }
Copy-Item (Join-Path $root 'web') (Join-Path $dist 'web') -Recurse -Force
Write-Host 'Built' (Join-Path $dist 'HZMDongWallpaper.exe')
