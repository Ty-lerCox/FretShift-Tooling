<#
.SYNOPSIS
    Restores all backed-up global Antigravity skills into %USERPROFILE%\.gemini\config\skills\.

.DESCRIPTION
    Cleanly installs every skill directory from <RepoRoot>\skills\ into the local user's
    global Antigravity skills directory (%USERPROFILE%\.gemini\config\skills\), backing up
    any existing modified skill folders before overwriting unless -NoBackup is passed.

.PARAMETER TargetSkillsDir
    Destination directory for global skills. Defaults to %USERPROFILE%\.gemini\config\skills.

.PARAMETER DryRun
    Preview planned skill installations and diffs without modifying any files on disk.

.PARAMETER NoBackup
    Overwrite existing target skill folders in place without creating a timestamped backup folder.
#>
[CmdletBinding()]
param(
    [string]$TargetSkillsDir = (Join-Path $env:USERPROFILE ".gemini\config\skills"),
    [switch]$DryRun,
    [switch]$NoBackup
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$SourceSkillsDir = Join-Path $RepoRoot "skills"

if (-not (Test-Path $SourceSkillsDir)) {
    throw "Backed-up skills directory not found: $SourceSkillsDir"
}

function Get-TreeSnapshot {
    param([string]$RootPath)
    $map = @{}
    if (-not (Test-Path $RootPath)) {
        return $map
    }
    $rootResolved = (Resolve-Path $RootPath).Path.TrimEnd('\')
    $files = Get-ChildItem -Path $rootResolved -Recurse -File -Force | Where-Object {
        $_.FullName -notmatch '\\__pycache__(\\|$)' -and
        $_.Extension -notin @('.pyc', '.pyo', '.tmp', '.bak') -and
        $_.Name -notin @('desktop.ini', 'Thumbs.db', '.DS_Store')
    }
    foreach ($f in $files) {
        $rel = $f.FullName.Substring($rootResolved.Length + 1)
        $map[$rel] = (Get-FileHash -Path $f.FullName -Algorithm SHA256).Hash
    }
    return $map
}

function Test-TreesEqual {
    param([hashtable]$A, [hashtable]$B)
    if ($A.Count -ne $B.Count) { return $false }
    foreach ($k in $A.Keys) {
        if (-not $B.ContainsKey($k) -or $A[$k] -ne $B[$k]) {
            return $false
        }
    }
    return $true
}

$skillDirs = Get-ChildItem -Path $SourceSkillsDir -Directory | Sort-Object Name
if ($skillDirs.Count -eq 0) {
    throw "No skill directories found in $SourceSkillsDir"
}

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$backupRoot = Join-Path (Split-Path $TargetSkillsDir -Parent) "skills.backup-$stamp"
$restoredCount = 0
$unchangedCount = 0
$backedUpCount = 0

Write-Host "=== FretShift Global Skills Restore ===" -ForegroundColor Cyan
Write-Host "Source : $SourceSkillsDir"
Write-Host "Target : $TargetSkillsDir"
if ($DryRun) {
    Write-Host "Mode   : DRY RUN (no files will be written)" -ForegroundColor Yellow
}

if (-not $DryRun -and -not (Test-Path $TargetSkillsDir)) {
    New-Item -ItemType Directory -Path $TargetSkillsDir -Force | Out-Null
}

foreach ($sd in $skillDirs) {
    $skillMd = Join-Path $sd.FullName "SKILL.md"
    if (-not (Test-Path $skillMd)) {
        Write-Warning "Skipping '$($sd.Name)' (missing SKILL.md)"
        continue
    }

    $dstSkill = Join-Path $TargetSkillsDir $sd.Name
    $srcSnap = Get-TreeSnapshot -RootPath $sd.FullName
    $dstSnap = Get-TreeSnapshot -RootPath $dstSkill

    if ((Test-Path $dstSkill) -and (Test-TreesEqual -A $srcSnap -B $dstSnap)) {
        Write-Host ("  [OK - UNCHANGED] {0,-26} ({1} file(s))" -f $sd.Name, $srcSnap.Count) -ForegroundColor DarkGray
        $unchangedCount++
        continue
    }

    $actionLabel = if (Test-Path $dstSkill) { "UPDATE" } else { "INSTALL" }
    if ($DryRun) {
        Write-Host ("  [DRY-RUN {0,-7}] {1,-26} ({2} file(s))" -f $actionLabel, $sd.Name, $srcSnap.Count) -ForegroundColor Yellow
        $restoredCount++
        continue
    }

    if ((Test-Path $dstSkill) -and (-not $NoBackup)) {
        New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
        $bakDest = Join-Path $backupRoot $sd.Name
        Copy-Item -Path $dstSkill -Destination $bakDest -Recurse -Force
        $backedUpCount++
    }

    if (Test-Path $dstSkill) {
        Get-ChildItem -Path $dstSkill -Force | Where-Object { $_.Name -ne '__pycache__' } | Remove-Item -Recurse -Force
    } else {
        New-Item -ItemType Directory -Path $dstSkill -Force | Out-Null
    }

    foreach ($rel in ($srcSnap.Keys | Sort-Object)) {
        $srcFile = Join-Path $sd.FullName $rel
        $dstFile = Join-Path $dstSkill $rel
        $dstParent = Split-Path $dstFile -Parent
        if (-not (Test-Path $dstParent)) {
            New-Item -ItemType Directory -Path $dstParent -Force | Out-Null
        }
        Copy-Item -Path $srcFile -Destination $dstFile -Force
    }

    Write-Host ("  [{0,-14}] {1,-26} ({2} file(s))" -f $actionLabel, $sd.Name, $srcSnap.Count) -ForegroundColor Green
    $restoredCount++
}

Write-Host ""
Write-Host "Summary: $restoredCount skill(s) $(if ($DryRun) { 'would be installed/updated' } else { 'installed/updated' }), $unchangedCount already up-to-date." -ForegroundColor Cyan
if ($backedUpCount -gt 0) {
    Write-Host "Previous copies backed up to: $backupRoot" -ForegroundColor Yellow
}
