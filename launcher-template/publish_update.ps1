param(
    [string]$Version = "",
    [switch]$Upload,
    [switch]$SkipHub
)

$ErrorActionPreference = "Stop"
$Root = "D:\PS 2 NATIVE"
$Repo = Join-Path $Root "ps2-native-recomp"
$GamesDir = Join-Path $Root "Games"
$RelDir = Join-Path $Root "Releases"
$TplDir = Join-Path $Repo "launcher-template"
$VerFile = Join-Path $TplDir "version.txt"
$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$GhRepo = "RickyDzm/PS-2-NATIVE-PC"

if ([string]::IsNullOrWhiteSpace($Version)) {
    if (Test-Path $VerFile) { $Version = (Get-Content $VerFile -Raw).Trim() }
    else { $Version = "v1.1" }
}
if (-not $Version.StartsWith("v")) { $Version = "v$Version" }
Set-Content -Path $VerFile -Value $Version -Encoding UTF8

# Sync AppVersion constant inside GameHub.cs & GameLauncher.cs (UTF-8 safe)
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
foreach ($cs in @("GameHub.cs", "GameLauncher.cs")) {
    $p = Join-Path $TplDir $cs
    if (Test-Path $p) {
        $txt = [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)
        $txt = [System.Text.RegularExpressions.Regex]::Replace($txt, 'private const string AppVersion = "[^"]+";', "private const string AppVersion = `"$Version`";")
        [System.IO.File]::WriteAllText($p, $txt, $Utf8NoBom)
    }
}

Write-Host "=== Publishing $Version ===" -ForegroundColor Yellow

$Games = @(
    @{ Slug = "bully";                   Base = "Bully";                   Title = "Bully (USA) - Native PC Port $Version";                   TagBase = "bully";                   Launcher = "Bully Launcher.exe" },
    @{ Slug = "sengoku-basara-2-heroes"; Base = "Sengoku Basara 2 Heroes"; Title = "Sengoku Basara 2 Heroes - Native PC Port $Version";       TagBase = "sengoku-basara-2-heroes"; Launcher = "Sengoku Basara 2 Heroes Launcher.exe" },
    @{ Slug = "the-simpsons-game";       Base = "The Simpsons Game";       Title = "The Simpsons Game - Native PC Port $Version";             TagBase = "the-simpsons-game";       Launcher = "The Simpsons Game Launcher.exe" },
    @{ Slug = "the-warriors";            Base = "The Warriors";            Title = "The Warriors - Native PC Port $Version";                  TagBase = "the-warriors";            Launcher = "The Warriors Launcher.exe" },
    @{ Slug = "crash-wrath-of-cortex";   Base = "Crash Bandicoot - The Wrath of Cortex"; Title = "Crash Bandicoot: The Wrath of Cortex - Native PC Port $Version"; TagBase = "crash-wrath-of-cortex"; Launcher = "Crash Bandicoot Launcher.exe" },
    @{ Slug = "black";                   Base = "Black";                   Title = "Black - Native PC Port $Version";                         TagBase = "black";                   Launcher = "Black Launcher.exe" },
    @{ Slug = "captain-tsubasa";         Base = "Captain Tsubasa";         Title = "Captain Tsubasa - Native PC Port $Version";               TagBase = "captain-tsubasa";         Launcher = "Captain Tsubasa Launcher.exe" },
    @{ Slug = "crash-tag-team-racing";   Base = "Crash Tag Team Racing";   Title = "Crash Tag Team Racing - Native PC Port $Version";         TagBase = "crash-tag-team-racing";   Launcher = "Crash Tag Team Racing Launcher.exe" },
    @{ Slug = "digimon-rumble-arena-2";  Base = "Digimon Rumble Arena 2";  Title = "Digimon Rumble Arena 2 - Native PC Port $Version";        TagBase = "digimon-rumble-arena-2";  Launcher = "Digimon Rumble Arena 2 Launcher.exe" },
    @{ Slug = "cars-race-o-rama";        Base = "Cars Race O Rama";        Title = "Cars Race-O-Rama - Native PC Port $Version";              TagBase = "cars-race-o-rama";        Launcher = "Cars Race O Rama Launcher.exe" },
    @{ Slug = "the-incredibles";         Base = "The Incredibles";         Title = "The Incredibles - Native PC Port $Version";               TagBase = "the-incredibles";         Launcher = "The Incredibles Launcher.exe" },
    @{ Slug = "ben-10-cosmic-destruction"; Base = "Ben 10 Ultimate Alien"; Title = "Ben 10: Ultimate Alien - Native PC Port $Version";        TagBase = "ben-10-cosmic-destruction"; Launcher = "Ben 10 Ultimate Alien Launcher.exe" },
    @{ Slug = "conflict-global-storm";     Base = "Conflict Global Storm"; Title = "Conflict: Global Storm - Native PC Port $Version";        TagBase = "conflict-global-storm";     Launcher = "Conflict Global Storm Launcher.exe" },
    @{ Slug = "ratatouille";               Base = "Ratatouille";           Title = "Disney-Pixar Ratatouille - Native PC Port $Version";      TagBase = "ratatouille";               Launcher = "Ratatouille Launcher.exe" },
    @{ Slug = "toy-story-3";               Base = "Toy Story 3";           Title = "Disney-Pixar Toy Story 3 - Native PC Port $Version";      TagBase = "toy-story-3";               Launcher = "Toy Story 3 Launcher.exe" },
    @{ Slug = "up";                        Base = "Up";                    Title = "Disney-Pixar Up - Native PC Port $Version";               TagBase = "up";                        Launcher = "Up Launcher.exe" },
    @{ Slug = "wall-e";                    Base = "WALL-E";                Title = "Disney-Pixar WALL-E - Native PC Port $Version";           TagBase = "wall-e";                    Launcher = "WALL-E Launcher.exe" },
    @{ Slug = "madagascar-2";              Base = "Madagascar 2";          Title = "Madagascar: Escape 2 Africa - Native PC Port $Version";   TagBase = "madagascar-2";              Launcher = "Madagascar 2 Launcher.exe" },
    @{ Slug = "madagascar";                Base = "Madagascar";            Title = "DreamWorks Madagascar - Native PC Port $Version";         TagBase = "madagascar";                Launcher = "Madagascar Launcher.exe" },
    @{ Slug = "family-guy";                Base = "Family Guy";            Title = "Family Guy - Video Game! - Native PC Port $Version";      TagBase = "family-guy";                Launcher = "Family Guy Launcher.exe" },
    @{ Slug = "jackass";                   Base = "Jackass The Game";      Title = "Jackass: The Game - Native PC Port $Version";             TagBase = "jackass";                   Launcher = "Jackass Launcher.exe" },
    @{ Slug = "looney-tunes";              Base = "Looney Tunes";          Title = "Looney Tunes: Back in Action - Native PC Port $Version";  TagBase = "looney-tunes";              Launcher = "Looney Tunes Launcher.exe" },
    @{ Slug = "shaolin-monks";             Base = "Shaolin Monks";         Title = "Mortal Kombat: Shaolin Monks - Native PC Port $Version";  TagBase = "shaolin-monks";             Launcher = "Shaolin Monks Launcher.exe" },
    @{ Slug = "jimmy-neutron-boy-genius";  Base = "Jimmy Neutron";         Title = "Jimmy Neutron: Boy Genius - Native PC Port $Version";     TagBase = "jimmy-neutron-boy-genius";  Launcher = "Jimmy Neutron Launcher.exe" },
    @{ Slug = "spongebob-the-movie";       Base = "SpongeBob SquarePants - The Movie"; Title = "SpongeBob SquarePants: The Movie - Native PC Port $Version"; TagBase = "spongebob-the-movie"; Launcher = "SpongeBob Launcher.exe" },
    @{ Slug = "scooby-doo-spooky-swamp";   Base = "Scooby-Doo Spooky Swamp"; Title = "Scooby-Doo! and the Spooky Swamp - Native PC Port $Version"; TagBase = "scooby-doo-spooky-swamp"; Launcher = "Scooby-Doo Launcher.exe" }
)

if (-not $SkipHub) {
    Write-Host "[1/4] Compiling PS2 Native Hub.exe ($Version)..." -ForegroundColor Cyan
    $hubNew = "$Root\PS2 Native Hub.new.exe"
    $hubExe = "$Root\PS2 Native Hub.exe"
    & $Csc /nologo /codepage:65001 /target:winexe /optimize+ "/win32icon:$TplDir\tools\creator_logo.ico" `
        /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
        /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
        "/out:$hubNew" "$TplDir\GameHub.cs"
    if ($LASTEXITCODE -ne 0) { throw "Hub compile failed" }
    try {
        Move-Item -Force -LiteralPath $hubNew -Destination $hubExe -ErrorAction Stop
    } catch {
        $hubOld = "$Root\PS2 Native Hub.old.exe"
        if (Test-Path $hubOld) { Remove-Item -Force $hubOld -ErrorAction SilentlyContinue }
        Move-Item -Force -LiteralPath $hubExe -Destination $hubOld
        Move-Item -Force -LiteralPath $hubNew -Destination $hubExe
        Write-Host "  Hub was open; swapped safely (close Hub & delete .old.exe later)." -ForegroundColor Yellow
    }
}

Write-Host "[2/4] Compiling launchers & syncing ps2run.exe..." -ForegroundColor Cyan
foreach ($g in $Games) {
    $gDir = Join-Path $GamesDir $g.Base
    if (-not (Test-Path $gDir)) { continue }
    $built = Join-Path $Repo "build\native-$($g.Slug)\ps2run.exe"
    $dest = Join-Path $gDir "bin\ps2run.exe"
    $ico = Join-Path $gDir "game\icon.ico"
    if ((Test-Path $built) -and ((-not (Test-Path $dest)) -or ((Get-Item $built).LastWriteTimeUtc -gt (Get-Item $dest).LastWriteTimeUtc))) {
        New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
        Copy-Item -Force $built $dest
        if ((Test-Path "$TplDir\tools\set_exe_icon.exe") -and (Test-Path $ico)) {
            & "$TplDir\tools\set_exe_icon.exe" $dest $ico | Out-Null
        }
        Write-Host "  Synced newer ps2run.exe (+ embedded icon) -> $($g.Base)\bin\" -ForegroundColor Green
    }
    $out = Join-Path $gDir $g.Launcher
    & $Csc /nologo /codepage:65001 /target:winexe /optimize+ "/win32icon:$ico" `
        /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll `
        /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
        "/out:$out" "$TplDir\GameLauncher.cs"
    if ($LASTEXITCODE -ne 0) { throw "Launcher compile failed for $($g.Slug)" }
    $hvPath = Join-Path $gDir ".hub_version.json"
    if (-not (Test-Path $hvPath)) {
        $verJson = @{ tag = "$($g.TagBase)-$Version"; name = ""; updatedAt = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"); size = 0 } | ConvertTo-Json -Compress
        [System.IO.File]::WriteAllText($hvPath, $verJson, $Utf8NoBom)
    }
}

Write-Host "[3/4] Packaging $Version ZIPs in $RelDir..." -ForegroundColor Cyan
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$hubZip = Join-Path $RelDir "PS2 Native Hub $Version.zip"
if (-not $SkipHub) {
    if (Test-Path $hubZip) { Remove-Item -Force $hubZip }
    $zf = [System.IO.Compression.ZipFile]::Open($hubZip, "Create")
    try {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zf, "$Root\PS2 Native Hub.exe", "PS2 Native Hub.exe", "Optimal") | Out-Null
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zf, "$Root\creator_logo.png", "creator_logo.png", "Optimal") | Out-Null
        $entry = $zf.CreateEntry("README-Hub.txt")
        $sw = New-Object System.IO.StreamWriter($entry.Open(), (New-Object System.Text.UTF8Encoding($false)))
        $sw.WriteLine("PS2 Native PC Hub $Version - by Ricky_Dzm")
        $sw.WriteLine("Auto-updates catalog & checks game/Hub updates from GitHub Releases.")
        $sw.WriteLine("Repo: https://github.com/$GhRepo")
        $sw.Dispose()
    } finally {
        $zf.Dispose()
    }
    Write-Host "  Created $hubZip"
    Get-ChildItem $RelDir -Filter "PS2 Native Hub v*.zip" | Where-Object { $_.FullName -ne $hubZip } | Remove-Item -Force -ErrorAction SilentlyContinue
}

foreach ($g in $Games) {
    $srcRoot = Join-Path $GamesDir $g.Base
    if (-not (Test-Path $srcRoot)) { continue }
    $outZip = Join-Path $RelDir "$($g.Base) $Version.zip"
    $tmp = "$outZip.tmp"
    if (Test-Path $tmp) { Remove-Item -Force $tmp }
    $zNew = [System.IO.Compression.ZipFile]::Open($tmp, "Create")
    try {
        $skipFiles = @(".hub_version.json", ".hub_self_version.json", ".hub_user_state.json", ".launcher_update_cache.json", "launcher_settings.json")
        Get-ChildItem -LiteralPath $srcRoot -Recurse -File | ForEach-Object {
            $rel = $_.FullName.Substring($srcRoot.Length).TrimStart('\', '/')
            if ($rel -match '^(?i)saves([\\/]|$)') { return }
            if ($skipFiles -contains $_.Name.ToLowerInvariant()) { return }
            $entryName = "$($g.Base)/" + ($rel -replace '\\', '/')
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zNew, $_.FullName, $entryName, "Optimal") | Out-Null
        }
    } finally {
        $zNew.Dispose()
    }
    Move-Item -Force $tmp $outZip
    Get-ChildItem $RelDir -Filter "$($g.Base) v*.zip" | Where-Object { $_.FullName -ne $outZip } | Remove-Item -Force -ErrorAction SilentlyContinue
    Write-Host "  Created $outZip"
}

if ($Upload) {
    Write-Host "[4/4] Publishing $Version to GitHub Releases ($GhRepo)..." -ForegroundColor Cyan
    $PublishedSizes = @{}
    function Format-Size($bytes) {
        if ($bytes -ge 1MB) { return ("{0:N2} MB" -f ($bytes / 1MB)) }
        return ("{0:N1} KB" -f ($bytes / 1KB))
    }
    function Publish-One($tagBase, $tag, $title, $zipPath, $targetBranch, $gameFolder) {
        $exists = $false
        try {
            $null = gh release view $tag --repo $GhRepo 2>$null
            if ($LASTEXITCODE -eq 0) { $exists = $true }
        } catch {}
        if ($exists) {
            gh release upload $tag $zipPath --repo $GhRepo --clobber
            Write-Host "  Updated existing release $tag" -ForegroundColor Green
        } else {
            gh release create $tag $zipPath --repo $GhRepo --target $targetBranch --title $title --notes "Release $Version - UI/UX Launcher & Hub upgrade + exact update detection."
            Write-Host "  Created new release $tag" -ForegroundColor Green
        }
        # Clean up any older releases & tags sharing the same base prefix so Releases/Tags stay clean
        $allTags = (gh release list --repo $GhRepo --limit 100 --json tagName | ConvertFrom-Json)
        foreach ($rel in $allTags) {
            $t = $rel.tagName
            if ($t -ne $tag -and $t -like "$tagBase-v*") {
                gh release delete $t --repo $GhRepo --yes --cleanup-tag
                Write-Host "  Cleaned old release & tag: $t" -ForegroundColor Yellow
            }
        }
        $info = gh api "repos/$GhRepo/releases/tags/$tag" | ConvertFrom-Json
        if ($info.assets -and $info.assets.Count -gt 0) {
            $a = $info.assets[0]
            $PublishedSizes[$tagBase] = Format-Size ([long]$a.size)
            if ($gameFolder -and (Test-Path $gameFolder)) {
                $verJson = @{ tag = $tag; name = $a.name; size = [long]$a.size; updatedAt = $a.updated_at } | ConvertTo-Json -Compress
                [System.IO.File]::WriteAllText((Join-Path $gameFolder ".hub_version.json"), $verJson, $Utf8NoBom)
            } elseif ($tagBase -eq "ps2-native-hub") {
                $selfJson = @{ tag = $tag; name = $a.name; size = [long]$a.size; updatedAt = $a.updated_at } | ConvertTo-Json -Compress
                [System.IO.File]::WriteAllText((Join-Path $Root ".hub_self_version.json"), $selfJson, $Utf8NoBom)
            }
        }
    }
    foreach ($g in $Games) {
        $outZip = Join-Path $RelDir "$($g.Base) $Version.zip"
        $gFolder = Join-Path $GamesDir $g.Base
        $branch = if ($g.Slug -eq "crash-wrath-of-cortex") { "crash-bandicoot-wrath-of-cortex" } else { $g.Slug }
        if (Test-Path $outZip) {
            Publish-One $g.TagBase "$($g.TagBase)-$Version" $g.Title $outZip $branch $gFolder
        }
    }
    if (-not $SkipHub) {
        Publish-One "ps2-native-hub" "ps2-native-hub-$Version" "PS2 Native PC Hub $Version - Ricky_Dzm" $hubZip "main" $null
        gh release edit "ps2-native-hub-$Version" --repo $GhRepo --latest
        Write-Host "  Marked ps2-native-hub-$Version as Latest (pinned at top of Releases)" -ForegroundColor Green
    }
    Write-Host "All $Version releases published!" -ForegroundColor Green

    # Auto-update README.md download links across main & game branches (only when working tree is clean)
    $origBranch = (git -C $Repo rev-parse --abbrev-ref HEAD).Trim()
    $dirty = (git -C $Repo status --porcelain)
    if (-not $dirty) {
        Write-Host "[5/5] Updating README.md links to $Version across branches..." -ForegroundColor Cyan
        $readmeBranches = @("main") + ($Games | ForEach-Object { if ($_.Slug -eq "crash-wrath-of-cortex") { "crash-bandicoot-wrath-of-cortex" } else { $_.Slug } })
        $utf8 = New-Object System.Text.UTF8Encoding($false)
        foreach ($b in $readmeBranches) {
            git -C $Repo checkout $b | Out-Null
            $rp = Join-Path $Repo "README.md"
            if (-not (Test-Path $rp)) { continue }
            $txt = [System.IO.File]::ReadAllText($rp, [System.Text.Encoding]::UTF8)
            $newTxt = $txt
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(/releases/(?:tag|download)/[a-z0-9-]+)-v\d+\.\d+(?:\.\d+)?', "`$1-$Version")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(/releases/download/[a-z0-9-]+-v\d+\.\d+(?:\.\d+)?/[A-Za-z0-9.\-_]+?)\.v\d+\.\d+(?:\.\d+)?\.zip', "`$1.$Version.zip")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(\[PS2\.Native\.Hub)\.v\d+\.\d+(?:\.\d+)?\.zip', "`$1.$Version.zip")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(\[[A-Za-z0-9.\-_]+?)\.v\d+\.\d+(?:\.\d+)?\.zip(\]\(https://github\.com/)', "`$1.$Version.zip`$2")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(All-in-One Hub )v\d+\.\d+(?:\.\d+)?', "`$1$Version")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(#-daftar-unduhan-portabel-)v\d+', "`${1}$($Version.Replace('.', ''))")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, 'Rilis v\d+\.\d+(\.\d+)?', "Rilis $Version")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, 'Launcher \(v\d+\.\d+(\.\d+)?\)', "Launcher ($Version)")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, 'Download v\d+\.\d+(\.\d+)?', "Download $Version")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(Suite_Version|Version|ALL--IN--ONE_HUB|DOWNLOAD_LAUNCHER|HUB)-v\d+\.\d+(\.\d+)?', "`$1-$Version")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(`)v\d+\.\d+(\.\d+)?(`)', "`$1$Version`$3")
            $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '(Version\s+)v\d+\.\d+(\.\d+)?', "`$1$Version")
            $verEsc = [regex]::Escape($Version)
            foreach ($tb in $PublishedSizes.Keys) {
                $sz = $PublishedSizes[$tb]
                $szUs = $sz -replace ' ', '_'
                # Update Hub/game badge button sizes and table/inline sizes tied to tagBase
                $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, "($tb-$verEsc/[^`"]+\.zip`"[^>]*>\s*<img[^>]*-)${verEsc}_\([\d\.]+_[KM]B\)", "`${1}${Version}_($szUs)")
                $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, "($tb-$verEsc/[^)]+\.zip\)\]\s*\()[\d\.]+\s*[KM]B(\))", "`${1}$sz`$2")
                $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, "($tb-$verEsc/[^)]+\.zip\)\]\s*\(``)[\d\.]+\s*[KM]B(``\))", "`${1}$sz`$2")
                $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, "(\[)[\d\.]+\s*[KM]B(\]\(https://github\.com/$GhRepo/releases/download/$tb-$verEsc/)", "`${1}$sz`$2")
            }
            if ($b -ne "main") {
                $tbSelf = if ($b -eq "crash-bandicoot-wrath-of-cortex") { "crash-wrath-of-cortex" } else { $b }
                if ($PublishedSizes.ContainsKey($tbSelf)) {
                    $sz = $PublishedSizes[$tbSelf]
                    $szUs = $sz -replace ' ', '_'
                    $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, "DOWNLOAD_LAUNCHER-${verEsc}_\([\d\.]+_[KM]B\)", "DOWNLOAD_LAUNCHER-${Version}_($szUs)")
                    $newTxt = [System.Text.RegularExpressions.Regex]::Replace($newTxt, '\.zip\)\*\*\s*\(`[\d\.]+\s*[KM]B`\)', ".zip)** (``$sz``)")
                }
            }
            if ($newTxt -ne $txt) {
                [System.IO.File]::WriteAllText($rp, $newTxt, $utf8)
                git -C $Repo add README.md
                git -C $Repo commit -m "docs($b): update README download links to $Version" | Out-Null
                git -C $Repo push origin $b
                Write-Host "  Updated & pushed README on $b -> $Version" -ForegroundColor Green
            }
        }
        git -C $Repo checkout $origBranch | Out-Null
    } else {
        Write-Host "[5/5] Skipped README auto-update (git working tree has uncommitted changes)." -ForegroundColor Yellow
    }
} else {
    Write-Host "[4/4] Skipped upload. Pass -Upload to publish to GitHub Releases." -ForegroundColor Yellow
}
