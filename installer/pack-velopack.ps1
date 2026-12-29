<#
.SYNOPSIS
  Builds Muslim Prayer Times end to end on Windows:
    1. dotnet publish (WinUI 3, unpackaged, self-contained, win-x64)
    2. Velopack pack  -> Releases\ (Setup.exe, *-full.nupkg, *-delta.nupkg,
       releases.win.json) — upload ALL of these to the GitHub release; the
       installed app reads the feed from releases/latest/download directly.
    3. Copies the Velopack Setup.exe to installer\payload\ and compiles the
       Inno Setup classic installer around it (when ISCC is available).

.EXAMPLE
  .\pack-velopack.ps1 -Version 1.0.0
  .\pack-velopack.ps1 -Version 1.0.1 -PreviousReleasesDir .\Releases
    (point at the previous release folder so a delta package is produced)
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$PreviousReleasesDir = "",
    [switch]$SkipInno
)

$ErrorActionPreference = "Stop"
$RepoRoot   = Split-Path -Parent $PSScriptRoot
$AppProject = Join-Path $RepoRoot "src\App\PrayerTimes.App.csproj"
$PublishDir = Join-Path $RepoRoot "artifacts\publish"
$ReleasesDir = Join-Path $RepoRoot "artifacts\Releases"
$PayloadDir = Join-Path $PSScriptRoot "payload"
$PackId     = "PrayerTimes"
$MainExe    = "PrayerTimes.App.exe"
$IconPath   = Join-Path $RepoRoot "src\App\Assets\AppIcon.ico"

Write-Host "== Publish ($Configuration, $Runtime, self-contained) ==" -ForegroundColor Cyan
if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
# WinUI PRI generation needs the AppxPackage MSBuild tasks that ship with
# Visual Studio, not with the standalone .NET SDK, so prefer VS MSBuild
# when it is available (CI adds it via microsoft/setup-msbuild).
if (Get-Command msbuild.exe -ErrorAction SilentlyContinue) {
    msbuild $AppProject /restore /t:Publish /nologo /v:minimal `
        /p:Configuration=$Configuration `
        /p:RuntimeIdentifier=$Runtime `
        /p:SelfContained=true `
        /p:Version=$Version /p:InformationalVersion=$Version `
        /p:AssemblyVersion=$Version.0 /p:FileVersion=$Version.0 `
        /p:PublishDir="$PublishDir\"
    if ($LASTEXITCODE -ne 0) { throw "msbuild publish failed" }
} else {
    dotnet publish $AppProject -c $Configuration -r $Runtime --self-contained true `
        -p:Version=$Version -p:InformationalVersion=$Version `
        -p:AssemblyVersion=$Version.0 -p:FileVersion=$Version.0 `
        -o $PublishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
}

# PRI/XBF fix: MSBuild publish of this unpackaged WinUI app does not copy
# PrayerTimes.App.pri (nor the compiled .xbf files) into the publish folder.
# Without the PRI next to the exe, XAML resource loading throws inside
# InitializeComponent and the installed app dies on launch with no window —
# exactly what happened on the first user install. Copy them from the
# intermediate output (where PRI generation put them) before verifying.
$priInPublish = Join-Path $PublishDir "PrayerTimes.App.pri"
if (-not (Test-Path $priInPublish)) {
    $priSource = Get-ChildItem (Join-Path $RepoRoot "src\App\obj") -Recurse -Filter "PrayerTimes.App.pri" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $priSource) {
        $priSource = Get-ChildItem (Join-Path $RepoRoot "src\App\bin") -Recurse -Filter "PrayerTimes.App.pri" -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }
    if ($priSource) {
        Write-Host "Copying PRI from intermediate output: $($priSource.FullName)"
        Copy-Item $priSource.FullName $priInPublish -Force
        # Compiled XAML (.xbf) lives next to the PRI in intermediate output,
        # mirroring the project tree; copy any that publish left behind.
        $xbfRoot = $priSource.DirectoryName
        Get-ChildItem $xbfRoot -Recurse -Filter "*.xbf" -ErrorAction SilentlyContinue | ForEach-Object {
            $relative = $_.FullName.Substring($xbfRoot.Length).TrimStart('\')
            $target = Join-Path $PublishDir $relative
            if (-not (Test-Path $target)) {
                New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
                Copy-Item $_.FullName $target -Force
                Write-Host "Copied XBF: $relative"
            }
        }
    } else {
        Write-Host "WARNING: PrayerTimes.App.pri not found in obj/bin either"
    }
}

# Verify the publish output is truly self-contained before packing: a missing
# PRI / WinUI runtime file produces an installer whose app dies on launch with
# no window (exactly the failure this guards against).
$requiredPublishFiles = @(
    "PrayerTimes.App.exe",
    "PrayerTimes.App.pri",
    "App.xbf",
    "Microsoft.UI.Xaml.dll",
    "Assets\AppIcon.ico",
    "Assets\Languages\en.json",
    "Data\countries.json",
    "Data\cities.json",
    "Sounds\catalog.json",
    "Sounds\adhan-makkah.mp3",
    "Sounds\adhan-madinah.mp3",
    "Sounds\adhan-fajr-malmo.mp3",
    "Sounds\builtin-notification-chime.wav",
    "Sounds\builtin-reminder-soft.wav",
    "Sounds\builtin-iqamah-tone.wav"
)
$missingPublishFiles = @()
foreach ($file in $requiredPublishFiles) {
    $path = Join-Path $PublishDir $file
    if (Test-Path $path) {
        Write-Host "OK publish: $file"
    } else {
        $missingPublishFiles += $file
        # Where did it actually land? (layout drift shows up here)
        $leaf = Split-Path $file -Leaf
        $found = Get-ChildItem $PublishDir -Recurse -Filter $leaf -ErrorAction SilentlyContinue |
            ForEach-Object { $_.FullName.Substring($PublishDir.Length) }
        Write-Host "MISSING publish: $file (found elsewhere: $($found -join ', '))"
    }
}
if ($missingPublishFiles.Count -gt 0) {
    Write-Host "Publish top-level contents:"
    Get-ChildItem $PublishDir | ForEach-Object { Write-Host "  $($_.Name)" }
    throw "Publish output missing required file(s): $($missingPublishFiles -join ', ')"
}
$publishSize = (Get-ChildItem $PublishDir -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host ("Publish dir: {0} files, {1:N0} MB" -f (Get-ChildItem $PublishDir -Recurse -File).Count, ($publishSize / 1MB))

# Velopack CLI (vpk) — install once per machine/CI runner.
# vpk version must match the Velopack library version in the app csproj,
# otherwise the update feed format can drift from what the client reads.
$VpkVersion = "0.0.1298"
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    Write-Host "Installing Velopack CLI (vpk $VpkVersion)..." -ForegroundColor Cyan
    dotnet tool install -g vpk --version $VpkVersion
    if ($LASTEXITCODE -ne 0) { throw "vpk install failed" }
    $env:PATH += ";$env:USERPROFILE\.dotnet\tools"
}
Write-Host "vpk version: $(vpk --version)"

Write-Host "== Velopack pack $Version ==" -ForegroundColor Cyan
if (Test-Path $ReleasesDir) { Remove-Item $ReleasesDir -Recurse -Force }
New-Item -ItemType Directory -Force $ReleasesDir | Out-Null
$vpkArgs = @(
    "pack",
    "--packId", $PackId,
    "--packVersion", $Version,
    "--packDir", $PublishDir,
    "--mainExe", $MainExe,
    "--packTitle", "Muslim Prayer Times",
    "--packAuthors", "X-TREME CORPORATION",
    "--icon", $IconPath,
    "--outputDir", $ReleasesDir
)
# Delta packages: vpk diffs against the previous full package when present
# in the output dir; seed it from the previous release when asked.
if ($PreviousReleasesDir -and (Test-Path $PreviousReleasesDir)) {
    Copy-Item (Join-Path $PreviousReleasesDir "*-full.nupkg") $ReleasesDir -ErrorAction SilentlyContinue
}
& vpk @vpkArgs
if ($LASTEXITCODE -ne 0) { throw "vpk pack failed" }

# The Inno script embeds this bootstrapper as payload\MuslimPrayerTimes-Setup.exe
New-Item -ItemType Directory -Force $PayloadDir | Out-Null
$velopackSetup = Get-Item (Join-Path $ReleasesDir "$PackId-Setup.exe") -ErrorAction SilentlyContinue
if (-not $velopackSetup) {
    $velopackSetup = Get-ChildItem $ReleasesDir -Filter "*Setup.exe" | Select-Object -First 1
}
if (-not $velopackSetup) { throw "Velopack Setup.exe not found in $ReleasesDir" }
Copy-Item $velopackSetup.FullName (Join-Path $PayloadDir "MuslimPrayerTimes-Setup.exe") -Force
Write-Host "Velopack payload: $($velopackSetup.Name)" -ForegroundColor Green

if (-not $SkipInno) {
    $iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $iscc) {
        foreach ($candidate in @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe")) {
            if (Test-Path $candidate) { $iscc = $candidate; break }
        }
    }
    if ($iscc) {
        Write-Host "== Inno Setup compile ==" -ForegroundColor Cyan
        & $iscc "/DAppVersion=$Version" (Join-Path $PSScriptRoot "PrayerTimes.iss")
        if ($LASTEXITCODE -ne 0) { throw "Inno Setup compile failed" }
    } else {
        throw "ISCC.exe not found — Inno Setup 6.6+ is required (use -SkipInno to pack without the installer)."
    }
}

# Verify every expected output exists; a green build must mean a complete
# installer + update feed, not just whichever files happened to appear.
$expected = @(
    (Join-Path $ReleasesDir "releases.win.json"),
    (Join-Path $ReleasesDir "$PackId-$Version-full.nupkg")
)
if (-not $SkipInno) {
    $expected += Join-Path $PSScriptRoot "output\MuslimPrayerTimes-$Version-Setup.exe"
}
foreach ($file in $expected) {
    if (-not (Test-Path $file)) { throw "Expected output missing: $file" }
    Write-Host "OK: $file"
}

Write-Host ""
Write-Host "Done. Upload to the GitHub release (tag v$Version):" -ForegroundColor Green
Write-Host "  - installer\output\MuslimPrayerTimes-$Version-Setup.exe  (what users download)"
Write-Host "  - artifacts\Releases\releases.win.json + *.nupkg        (Velopack update feed)"
