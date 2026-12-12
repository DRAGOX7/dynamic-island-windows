# Builds dist\DynamicIslandSetup-<version>.exe:   pwsh setup\build.ps1
# The island with its own .NET, packed into an installer that runs on any Windows 10 or 11.
param([string]$Out = "$PSScriptRoot\..\dist", [string]$Version)
$ErrorActionPreference = 'Stop'
$app = "$PSScriptRoot\..\DynamicIsland"
if (-not $Version) { $Version = ([xml](Get-Content "$app\DynamicIsland.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1 }
$work = Join-Path ([IO.Path]::GetTempPath()) "island-setup-$PID"
$files = "$work\files"
New-Item -ItemType Directory -Force $files, $Out | Out-Null
try {
    dotnet publish $app -c Release -r win-x64 --self-contained true "-p:Version=$Version" -p:DebugType=none -o $files -nologo -v q
    if ($LASTEXITCODE) { throw 'The app did not build' }

    $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $flags = '/nologo', '/optimize+', '/target:winexe', '/platform:x64', '/codepage:65001', "/win32icon:$app\Assets\island.ico", "/win32manifest:$PSScriptRoot\setup.manifest",
        "/r:$fx\WPF\PresentationFramework.dll", "/r:$fx\WPF\PresentationCore.dll", "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\System.Xaml.dll", "/r:$fx\System.IO.Compression.dll"
    $about = "$work\about.cs"
    "[assembly: System.Reflection.AssemblyVersion(""$Version.0"")] [assembly: System.Reflection.AssemblyFileVersion(""$Version.0"")]" | Set-Content $about

    & "$fx\csc.exe" @flags "/out:$files\Uninstall.exe" "$PSScriptRoot\Setup.cs" $about
    if ($LASTEXITCODE) { throw 'The uninstaller did not build' }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($files, "$work\island.zip", [IO.Compression.CompressionLevel]::SmallestSize, $false)
    (Get-FileHash "$work\island.zip" -Algorithm SHA256).Hash | Set-Content "$work\island.sha256"
    $Version | Set-Content "$work\version.txt"
    $exe = "$Out\DynamicIslandSetup-$Version.exe"
    & "$fx\csc.exe" @flags "/out:$exe" "/res:$work\island.zip,island.zip" "/res:$work\island.sha256,island.sha256" "/res:$work\version.txt,version.txt" "$PSScriptRoot\Setup.cs" $about
    if ($LASTEXITCODE) { throw 'The installer did not build' }
    '{0}  {1:0.0} MB, {2:0} MB installed' -f (Split-Path $exe -Leaf), ((Get-Item $exe).Length / 1MB), ((Get-ChildItem $files -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)
}
finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
