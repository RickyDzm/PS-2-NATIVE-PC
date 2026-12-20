param(
    [switch]$Upload,
    [switch]$SkipHub
)

$ErrorActionPreference = "Stop"
$Root = "D:\PS 2 NATIVE"
$Repo = Join-Path $Root "ps2-native-recomp"
$GamesDir = Join-Path $Root "Games"
$RelDir = Join-Path $Root "Releases"
$TplDir = Join-Path $Repo "launcher-template"
$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$GhRepo = "RickyDzm/PS-2-NATIVE-PC"

$Games = @(
    @{ Slug = "bully";                   Zip = "Bully v1.0.zip";                   Tag = "bully-v1.0";                   Launcher = "Bully Launcher.exe" },
    @{ Slug = "sengoku-basara-2-heroes"; Zip = "Sengoku Basara 2 Heroes v1.0.zip"; Tag = "sengoku-basara-2-heroes-v1.0"; Launcher = "Sengoku Basara 2 Heroes Launcher.exe" },
    @{ Slug = "the-simpsons-game";       Zip = "The Simpsons Game v1.0.zip";       Tag = "the-simpsons-game-v1.0";       Launcher = "The Simpsons Game Launcher.exe" },
    @{ Slug = "the-warriors";            Zip = "The Warriors v1.0.zip";            Tag = "the-warriors-v1.0";            Launcher = "The Warriors Launcher.exe" }
)

if (-not $SkipHub) {
    Write-Host "[1/4] Compiling PS2 Native Hub.exe..." -ForegroundColor Cyan
    & $Csc /nologo /target:winexe /optimize+ "/win32icon:$TplDir\creator_logo.ico" `
        /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
        /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
        "/out:$Root\PS2 Native Hub.exe" "$TplDir\GameHub.cs"
    if ($LASTEXITCODE -ne 0) { throw "Hub compile failed" }
}

Write-Host "[2/4] Compiling launchers & syncing ps2run.exe..." -ForegroundColor Cyan
foreach ($g in $Games) {
    $gDir = Join-Path $GamesDir $g.Slug
    if (-not (Test-Path $gDir)) { continue }
    $built = Join-Path $Repo "build\native-$($g.Slug)\ps2run.exe"
    $dest = Join-Path $gDir "game\ps2run.exe"
    if ((Test-Path $built) -and ((-not (Test-Path $dest)) -or ((Get-Item $built).LastWriteTimeUtc -gt (Get-Item $dest).LastWriteTimeUtc))) {
        Copy-Item -Force $built $dest
        Write-Host "  Synced newer ps2run.exe -> $($g.Slug)" -ForegroundColor Green
    }
    $ico = Join-Path $gDir "game\icon.ico"
    $out = Join-Path $gDir $g.Launcher
    & $Csc /nologo /target:winexe /optimize+ "/win32icon:$ico" `
        /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll `
        "/out:$out" "$TplDir\GameLauncher.cs"
    if ($LASTEXITCODE -ne 0) { throw "Launcher compile failed for $($g.Slug)" }
}

Write-Host "[3/4] Repackaging ZIPs in $RelDir..." -ForegroundColor Cyan
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

if (-not $SkipHub) {
    $hubZip = Join-Path $RelDir "PS2 Native Hub v1.0.zip"
    if (Test-Path $hubZip) { Remove-Item -Force $hubZip }
    $zf = [System.IO.Compression.ZipFile]::Open($hubZip, "Create")
    try {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zf, "$Root\PS2 Native Hub.exe", "PS2 Native Hub.exe", "Optimal") | Out-Null
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zf, "$Root\creator_logo.png", "creator_logo.png", "Optimal") | Out-Null
        $entry = $zf.CreateEntry("README-Hub.txt")
        $sw = New-Object System.IO.StreamWriter($entry.Open(), (New-Object System.Text.UTF8Encoding($false)))
        $sw.WriteLine("PS2 Native PC Hub v1.0 - by Ricky_Dzm")
        $sw.WriteLine("Auto-updates catalog & checks game updates from GitHub Releases.")
        $sw.WriteLine("Repo: https://github.com/$GhRepo")
        $sw.Dispose()
    } finally {
        $zf.Dispose()
    }
    Write-Host "  Updated $hubZip"
}

foreach ($g in $Games) {
    $zipPath = Join-Path $RelDir $g.Zip
    $srcRoot = Join-Path $GamesDir $g.Slug
    if (-not (Test-Path $zipPath)) { continue }
    $tmp = "$zipPath.tmp"
    $zOld = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    $zNew = [System.IO.Compression.ZipFile]::Open($tmp, "Create")
    try {
        foreach ($item in $zOld.Entries) {
            if ($item.FullName.EndsWith("/")) { continue }
            $rel = ($item.FullName -split "/", 2)[1]
            $local = Join-Path $srcRoot ($rel -replace "/", "\")
            if (Test-Path $local -PathType Leaf) {
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zNew, $local, $item.FullName, "Optimal") | Out-Null
            }
        }
    } finally {
        $zOld.Dispose()
        $zNew.Dispose()
    }
    Move-Item -Force $tmp $zipPath
    Write-Host "  Updated $zipPath"
}

if ($Upload) {
    Write-Host "[4/4] Uploading releases to GitHub ($GhRepo)..." -ForegroundColor Cyan
    if (-not $SkipHub) {
        gh release upload "ps2-native-hub-v1.0" (Join-Path $RelDir "PS2 Native Hub v1.0.zip") --repo $GhRepo --clobber
    }
    foreach ($g in $Games) {
        $zipPath = Join-Path $RelDir $g.Zip
        if (Test-Path $zipPath) {
            gh release upload $g.Tag $zipPath --repo $GhRepo --clobber
        }
    }
    Write-Host "All releases uploaded!" -ForegroundColor Green
} else {
    Write-Host "[4/4] Skipped upload. Pass -Upload to publish to GitHub Releases." -ForegroundColor Yellow
}
