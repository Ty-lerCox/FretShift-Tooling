<#
.SYNOPSIS
    Applies FretShift's proprietary OCTAVE / STRUM GPU vocal, DTW, MIDI-sort, and perc96 patches.

.DESCRIPTION
    1. Verifies the 4 backed-up Python patch files in <RepoRoot>\octave-strum-patches\ against
       octave-strum-patches\manifest.json (SHA-256 integrity check).
    2. Backs up any differing vanilla/existing OCTAVE files to %APPDATA%\octave\patch-backups\<timestamp>\.
    3. Applies patched copies to BOTH OCTAVE strum_worker.py mirrors (app.asar.unpacked + resources)
       and %APPDATA%\octave\cache\strum\strum-source\scripts\ (chart_enhancer.py, batch_pipeline.py,
       vocals_charter.py) without touching requirements.txt (.octave-bootstrap.json hash stays intact).
    4. Executes chart_song.py --check-patches via OCTAVE's bootstrapped CUDA Python runtime to prove
       100% patch integrity.

.PARAMETER OctaveInstallDir
    OCTAVE installation directory. Defaults to %LOCALAPPDATA%\Programs\octave.

.PARAMETER OctaveAppDataDir
    OCTAVE roaming AppData directory. Defaults to %APPDATA%\octave.

.PARAMETER DryRun
    Compare hashes and preview patch actions without writing to OCTAVE directories.

.PARAMETER VerifyOnly
    Verify SHA-256 hashes of live OCTAVE files against manifest.json and run chart_song.py --check-patches.
#>
[CmdletBinding()]
param(
    [string]$OctaveInstallDir = (Join-Path $env:LOCALAPPDATA "Programs\octave"),
    [string]$OctaveAppDataDir = (Join-Path $env:APPDATA "octave"),
    [switch]$DryRun,
    [switch]$VerifyOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$PatchDir = Join-Path $RepoRoot "octave-strum-patches"
$ManifestPath = Join-Path $PatchDir "manifest.json"

if (-not (Test-Path $ManifestPath)) {
    throw "Patch manifest not found: $ManifestPath"
}

$manifest = Get-Content -Path $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json

Write-Host "=== FretShift OCTAVE / STRUM Proprietary Patch Installer ===" -ForegroundColor Cyan
Write-Host "OCTAVE Install : $OctaveInstallDir"
Write-Host "OCTAVE AppData : $OctaveAppDataDir"
if ($DryRun) {
    Write-Host "Mode           : DRY RUN (no OCTAVE files will be modified)" -ForegroundColor Yellow
} elseif ($VerifyOnly) {
    Write-Host "Mode           : VERIFY ONLY" -ForegroundColor Yellow
}

if (-not (Test-Path (Join-Path $OctaveInstallDir "octave.exe"))) {
    throw "OCTAVE executable not found at '$OctaveInstallDir\octave.exe'. Install OCTAVE v1.0.32+ first (see docs/DISASTER_RECOVERY.md)."
}

$strumScriptsDir = Join-Path $OctaveAppDataDir "cache\strum\strum-source\scripts"
if (-not (Test-Path $strumScriptsDir)) {
    throw "OCTAVE STRUM cache not initialized at '$strumScriptsDir'. Launch OCTAVE once to finish CUDA Python + STRUM bootstrap, close OCTAVE, and re-run apply-octave-patches.ps1."
}

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$backupDir = Join-Path $OctaveAppDataDir "patch-backups\$stamp"
$appliedCount = 0
$alreadyOkCount = 0
$mismatchCount = 0

foreach ($entry in $manifest.files) {
    $srcPath = Join-Path $PatchDir $entry.backupFile
    if (-not (Test-Path $srcPath)) {
        throw "Missing backed-up patch file: $srcPath"
    }
    $srcHash = (Get-FileHash -Path $srcPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($srcHash -ne $entry.sha256.ToLowerInvariant()) {
        throw "Backup manifest SHA-256 mismatch for '$($entry.backupFile)': expected $($entry.sha256), got $srcHash"
    }

    foreach ($targetSpec in $entry.targets) {
        $baseDir = if ($targetSpec.root -eq "OctaveInstallDir") { $OctaveInstallDir } else { $OctaveAppDataDir }
        $dstPath = Join-Path $baseDir $targetSpec.relativePath

        $dstExists = Test-Path $dstPath
        $dstHash = if ($dstExists) { (Get-FileHash -Path $dstPath -Algorithm SHA256).Hash.ToLowerInvariant() } else { "" }

        if ($dstExists -and ($dstHash -eq $srcHash)) {
            Write-Host ("  [OK - MATCHED] {0}" -f $dstPath) -ForegroundColor Green
            $alreadyOkCount++
            continue
        }

        if ($VerifyOnly) {
            Write-Host ("  [MISMATCH]     {0} (live={1})" -f $dstPath, $(if ($dstExists) { $dstHash.Substring(0, 12) } else { "MISSING" })) -ForegroundColor Red
            $mismatchCount++
            continue
        }

        if ($DryRun) {
            Write-Host ("  [DRY-RUN APPLY] {0} <- {1}" -f $dstPath, $entry.backupFile) -ForegroundColor Yellow
            $appliedCount++
            continue
        }

        if ($dstExists) {
            New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
            $safeBackupName = ($targetSpec.root + "__" + ($targetSpec.relativePath -replace '[\\/]', '__'))
            Copy-Item -Path $dstPath -Destination (Join-Path $backupDir $safeBackupName) -Force
        } else {
            $dstParent = Split-Path $dstPath -Parent
            if (-not (Test-Path $dstParent)) {
                New-Item -ItemType Directory -Path $dstParent -Force | Out-Null
            }
        }

        Copy-Item -Path $srcPath -Destination $dstPath -Force
        $verifyHash = (Get-FileHash -Path $dstPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($verifyHash -ne $srcHash) {
            throw "Post-copy SHA-256 verification failed for $dstPath"
        }
        Write-Host ("  [APPLIED]      {0}" -f $dstPath) -ForegroundColor Green
        $appliedCount++
    }
}

if ($VerifyOnly -and $mismatchCount -gt 0) {
    throw "Verification failed: $mismatchCount OCTAVE target file(s) did not match patched SHA-256 hashes."
}

if (-not $DryRun) {
    $pyExe = Join-Path $OctaveAppDataDir "python-runtime\python\python.exe"
    $installedCharter = Join-Path $env:USERPROFILE ".gemini\config\skills\yarg-song-charter\scripts\chart_song.py"
    $repoCharter = Join-Path $RepoRoot "skills\yarg-song-charter\scripts\chart_song.py"
    $charterScript = if (Test-Path $installedCharter) { $installedCharter } else { $repoCharter }

    if ((Test-Path $pyExe) -and (Test-Path $charterScript)) {
        Write-Host ""
        Write-Host "Running chart_song.py --check-patches ..." -ForegroundColor Cyan
        & $pyExe $charterScript --check-patches
        if ($LASTEXITCODE -ne 0) {
            throw "chart_song.py --check-patches failed with exit code $LASTEXITCODE"
        }
    } else {
        Write-Warning "Skipped chart_song.py --check-patches (Python runtime or chart_song.py not found)."
    }
}

Write-Host ""
Write-Host "Summary: $appliedCount target(s) $(if ($DryRun) { 'would be patched' } else { 'patched' }), $alreadyOkCount already matched." -ForegroundColor Cyan
if ((-not $DryRun) -and (Test-Path $backupDir)) {
    Write-Host "Vanilla backups saved to: $backupDir" -ForegroundColor Yellow
}
