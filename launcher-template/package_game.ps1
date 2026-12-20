param(
    [Parameter(Mandatory = $true)]
    [string]$GameName,
    [string]$Title = '',
    [string]$Serial = '',
    [string]$DefaultIso = '',
    [switch]$ForSharing,
    [switch]$IncludeEeLive,
    [string]$ZipRelease = '',
    [string]$RecompRoot = '',
    [string]$OutRoot = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2

$parentDir = Split-Path -Parent $PSScriptRoot
$defaultRecomp = if (Test-Path -LiteralPath (Join-Path $parentDir 'CMakeLists.txt')) { $parentDir } else { Join-Path $parentDir 'ps2-native-recomp' }
if (-not $RecompRoot) { $RecompRoot = $defaultRecomp }
if (-not $OutRoot) { $OutRoot = Join-Path $parentDir 'dist' }

if (-not $Title) { $Title = $GameName }
$safeExe = ($Title -replace '[^A-Za-z0-9._ -]+', '').Trim()
if (-not $safeExe) { $safeExe = $GameName }

$nativeDir = Join-Path $RecompRoot ("build\native-$GameName")
$gameSrcDir = Join-Path $RecompRoot ("games\$GameName")
$runnerExe = Join-Path $nativeDir 'ps2run.exe'

if (-not (Test-Path -LiteralPath $runnerExe)) {
    throw "Built runner not found: $runnerExe. Build the game with scripts/port.sh first."
}
if (-not (Test-Path -LiteralPath $gameSrcDir)) {
    throw "Game folder not found: $gameSrcDir"
}

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "C# compiler not found at $csc"
}

$distDir = Join-Path $OutRoot $GameName
$binDir = Join-Path $distDir 'bin'
$gameDstDir = Join-Path $distDir 'game'
$savesDir = Join-Path $distDir 'saves'
$statesDir = Join-Path $savesDir 'states'

New-Item -ItemType Directory -Force -Path $binDir, $gameDstDir, $statesDir | Out-Null

# Compile per-game standalone UI launcher
$launcherCs = Join-Path $PSScriptRoot 'GameLauncher.cs'
$launcherExe = Join-Path $distDir ("$safeExe Launcher.exe")
$cscArgs = @('/nologo', '/target:winexe', '/optimize+', "/out:$launcherExe",
    '/r:System.Web.Extensions.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')
$gameIconPath = Join-Path $gameSrcDir 'icon.ico'
if (Test-Path -LiteralPath $gameIconPath) {
    $cscArgs += "/win32icon:$gameIconPath"
}
$cscArgs += $launcherCs
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Failed to compile $launcherExe" }

# Copy native runner + SDL2.dll + optional DXC compiler DLLs (never copy ISO or copyrighted game assets)
Copy-Item -LiteralPath $runnerExe -Destination (Join-Path $binDir 'ps2run.exe') -Force
foreach ($sdlCandidate in @(
    (Join-Path $nativeDir 'SDL2.dll'),
    (Join-Path $RecompRoot 'third_party\sdl2\bin\SDL2.dll')
)) {
    if (Test-Path -LiteralPath $sdlCandidate) {
        Copy-Item -LiteralPath $sdlCandidate -Destination (Join-Path $binDir 'SDL2.dll') -Force
        break
    }
}
$dxcDir = Join-Path $RecompRoot 'third_party\dxc'
foreach ($dxcFile in @('dxcompiler.dll', 'dxil.dll', 'LICENSE-MS.txt', 'LICENCE-MIT.txt', 'LICENSE-LLVM.txt')) {
    $src = if (Test-Path -LiteralPath (Join-Path $nativeDir $dxcFile)) { Join-Path $nativeDir $dxcFile } else { Join-Path $dxcDir $dxcFile }
    if (Test-Path -LiteralPath $src) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $binDir $dxcFile) -Force
    }
}

# Copy non-copyrighted recomp metadata & runtime caches
foreach ($dirName in @('vu1', 'vu0', 'overlays', 'programs')) {
    $src = Join-Path $gameSrcDir $dirName
    if (Test-Path -LiteralPath $src) {
        $dst = Join-Path $gameDstDir $dirName
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        Copy-Item -Path (Join-Path $src '*') -Destination $dst -Recurse -Force -ErrorAction SilentlyContinue
    }
}
foreach ($fileName in @('entries.txt', 'patches.txt', 'toggles.txt', 'hooks.txt', 'keys.ini', 'cheats.pnach', 'cheats_disabled.txt', 'icon.ico', 'banner.jpg', 'banner.png', 'creator_logo.png')) {
    $src = Join-Path $gameSrcDir $fileName
    if (Test-Path -LiteralPath $src) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $gameDstDir $fileName) -Force
    }
}
$sharedLogo = Join-Path $PSScriptRoot 'creator_logo.png'
if ((Test-Path -LiteralPath $sharedLogo) -and -not (Test-Path -LiteralPath (Join-Path $gameDstDir 'creator_logo.png'))) {
    Copy-Item -LiteralPath $sharedLogo -Destination (Join-Path $gameDstDir 'creator_logo.png') -Force
}
if ($IncludeEeLive) {
    $eeSrc = Join-Path $gameSrcDir 'ee-live'
    if (Test-Path -LiteralPath $eeSrc) {
        $eeDst = Join-Path $gameDstDir 'ee-live'
        New-Item -ItemType Directory -Force -Path $eeDst | Out-Null
        Get-ChildItem -LiteralPath $eeSrc -File | Where-Object { $_.Extension -in '.dll', '.mark' } | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $eeDst $_.Name) -Force
        }
    }
}

if (-not $Serial) {
    $cnf = Join-Path $gameSrcDir 'disc\SYSTEM.CNF'
    if (Test-Path -LiteralPath $cnf) {
        $raw = Get-Content -LiteralPath $cnf -Raw
        if ($raw -match '([A-Z]{4})_(\d{3})\.(\d{2})') {
            $Serial = "$($Matches[1])-$($Matches[2])$($Matches[3])"
        }
    }
}

$manifest = [ordered]@{
    title             = $Title
    serial            = $Serial
    runner            = 'bin\ps2run.exe'
    gameDir           = 'game'
    memcard           = 'saves\memcard.ps2'
    quickDir          = 'saves\states'
    defaultIso        = if ($ForSharing) { '' } else { $DefaultIso }
    defaultWidescreen = $true
    defaultFullscreen = $false
    defaultScale      = 2
    defaultSharp2d    = 1
    defaultEeSpeed    = 100
    defaultBackend    = 'Auto (DX12 -> Vulkan)'
    defaultPace       = 'Default (60 Hz Synced)'
    defaultLook       = '(Keep keys.ini)'
}
$manifestJson = $manifest | ConvertTo-Json -Depth 4
[IO.File]::WriteAllText((Join-Path $distDir 'game.json'), $manifestJson, [Text.UTF8Encoding]::new($false))

$readme = @"
$Title - Native PC Port (Bring Your Own Disc)
==============================================
Serial: $Serial

Cara Menjalankan:
1. Double-click "$safeExe Launcher.exe".
2. Klik "Browse..." lalu pilih file .iso PS2 milik Anda sendiri (atau taruh sebagai "disc.iso" di folder ini).
3. Atur resolusi (1x-4x), Widescreen 16:9, GPU Backend (DX12 / Vulkan), atau EE CPU Speed.
4. Klik "PLAY GAME".

Tombol di dalam game:
- F1        : Quick Menu (Save/Load, Resolusi, Mapping Keyboard/Controller)
- F2        : Ganti Picture Style (Sharp, Crisp, Soft, dll.)
- F5 / F8   : Quick Save / Quick Load
- F11       : Fullscreen

Catatan Share ke Teman:
Folder ini tidak menyertakan ISO/BIOS berhak cipta. Jika ingin dibagikan ke teman,
hapus file "launcher_settings.json" (jika ada) dan isi folder "saves\", lalu zip folder ini.
Teman Anda tinggal memilih ISO PS2 mereka sendiri lewat launcher.
"@
[IO.File]::WriteAllText((Join-Path $distDir 'README.txt'), $readme, [Text.UTF8Encoding]::new($false))

Write-Host "Packaged launcher ready at: $distDir"
Write-Host "Launcher executable: $launcherExe"

if ($ZipRelease) {
    $vuLive = Join-Path $gameDstDir 'vu1-live'
    if (Test-Path -LiteralPath $vuLive) { Remove-Item -LiteralPath $vuLive -Recurse -Force -ErrorAction SilentlyContinue }
    $zipDir = Split-Path -Parent $ZipRelease
    if ($zipDir -and -not (Test-Path -LiteralPath $zipDir)) { New-Item -ItemType Directory -Force -Path $zipDir | Out-Null }
    if (Test-Path -LiteralPath $ZipRelease) { Remove-Item -LiteralPath $ZipRelease -Force }
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::Open($ZipRelease, [System.IO.Compression.ZipArchiveMode]::Create)
    $baseLen = $distDir.TrimEnd('\', '/').Length + 1
    Get-ChildItem -LiteralPath $distDir -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($baseLen).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, "$safeExe/$rel", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    $zip.Dispose()
    Write-Host "ZIP release ready at: $ZipRelease"
}

# Notify Windows Shell to refresh cached .exe icons in Explorer and Task Manager
try {
    Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class ShellIconRefresh { [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern void SHChangeNotify(int wEventId, uint uFlags, string dwItem1, string dwItem2); }' -ErrorAction SilentlyContinue | Out-Null
    $dstRunner = Join-Path $binDir 'ps2run.exe'
    [ShellIconRefresh]::SHChangeNotify(0x00002000, 0x0005, $dstRunner, $null)
    [ShellIconRefresh]::SHChangeNotify(0x00002000, 0x0005, $launcherExe, $null)
    [ShellIconRefresh]::SHChangeNotify(0x08000000, 0x0000, $null, $null)
    Start-Process 'ie4uinit.exe' -ArgumentList '-show' -WindowStyle Hidden -ErrorAction SilentlyContinue
} catch { }
