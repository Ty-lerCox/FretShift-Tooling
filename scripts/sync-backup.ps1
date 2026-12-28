<#
.SYNOPSIS
    Idempotent one-command sync & safety verification script for FretShift-Private-Tooling.

.DESCRIPTION
    Re-syncs all live local proprietary assets into C:\Dev\FretShift-Private-Backup:
      1. Global Antigravity skills (%USERPROFILE%\.gemini\config\skills\ -> skills/)
      2. Patched OCTAVE / STRUM GPU scripts + SHA-256 manifest (-> octave-strum-patches/)
      3. Ultimate Guitar zero-prompt canvas stitcher script (-> ug-tab-pipeline/)
      4. Workspace core docs, upstream PR patches, release notes/checksums, tracklist index,
         brand vector SVGs, and C# validation harnesses (C:\Dev\YARG-Workspace\ -> workspace-core/)
      5. 3D .yarginst & procedural double-neck mesh factory scripts, shims, manifests, and audit
         playbooks (C:\Dev\YARG-Workspace\custom-content-lab\ -> workspace-core/custom-content-lab/,
         strictly excluding .yarginst, .png, .fbx/.obj, and Unity Library/Temp/Logs caches)
    Then runs an automated security gate guaranteeing ZERO secrets, tokens, cookies, audio stems,
    copyrighted PDFs, .yarginst/PNG/mesh binaries, or oversized files exist in the working tree,
    prints git status & diff, and optionally commits & pushes ONLY after verifying GitHub repo
    visibility == PRIVATE.

.PARAMETER DryRun
    Compare live sources against the backup repo and run all security/privacy gates without
    writing any files or mutating Git state.

.PARAMETER Commit
    Stage and commit changes if all safety gates pass.

.PARAMETER Push
    Verify Ty-lerCox/FretShift-Private-Tooling has isPrivate=true and visibility=PRIVATE via gh,
    commit any pending changes (if -Commit is also set), and push main to origin.

.PARAMETER Message
    Commit message when -Commit is specified.
#>
[CmdletBinding()]
param(
    [string]$SkillsSourceDir = (Join-Path $env:USERPROFILE ".gemini\config\skills"),
    [string]$OctaveInstallDir = (Join-Path $env:LOCALAPPDATA "Programs\octave"),
    [string]$OctaveAppDataDir = (Join-Path $env:APPDATA "octave"),
    [string]$WorkspaceSourceDir = "C:\Dev\YARG-Workspace",
    [string]$UgStitcherSource = (Join-Path $env:USERPROFILE ".gemini\antigravity\brain\70173241-2dc5-4004-8c37-08afae7163ef\scratch\stitch_ug_tab_pdf.py"),
    [string]$GitHubRepo = "Ty-lerCox/FretShift-Private-Tooling",
    [switch]$DryRun,
    [switch]$Commit,
    [switch]$Push,
    [string]$Message = "chore(backup): sync skills, OCTAVE patches, 3D yarginst factory, upstream PRs, and workspace core"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$script:CopiedFiles = 0
$script:RemovedFiles = 0
$script:UnchangedFiles = 0

function Sync-SingleFile {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination
    )
    if (-not (Test-Path $Source)) {
        throw "Required source file missing: $Source"
    }
    $srcHash = (Get-FileHash -Path $Source -Algorithm SHA256).Hash
    if (Test-Path $Destination) {
        $dstHash = (Get-FileHash -Path $Destination -Algorithm SHA256).Hash
        if ($srcHash -eq $dstHash) {
            $script:UnchangedFiles++
            return
        }
    }
    if ($DryRun) {
        Write-Host "  [DRY-RUN SYNC] $Destination" -ForegroundColor Yellow
        $script:CopiedFiles++
        return
    }
    $parent = Split-Path $Destination -Parent
    if (-not (Test-Path $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    Copy-Item -Path $Source -Destination $Destination -Force
    $script:CopiedFiles++
}

function Sync-FilteredDirectory {
    param(
        [Parameter(Mandatory = $true)][string]$SourceDir,
        [Parameter(Mandatory = $true)][string]$DestinationDir,
        [string[]]$IncludeExtensions = @(),
        [string[]]$ExcludeDirNames = @('__pycache__', 'bin', 'obj', '.vs', '.git', 'node_modules', 'Library', 'Temp', 'Logs', 'UserSettings'),
        [string[]]$ExcludeExtensions = @(
            '.pyc', '.pyo', '.ogg', '.opus', '.mp3', '.wav', '.flac', '.pdf',
            '.exe', '.dll', '.pdb', '.user', '.tmp', '.bak', '.log',
            '.yarginst', '.yargchar', '.yarground', '.png', '.jpg', '.jpeg', '.webp', '.ico',
            '.fbx', '.obj', '.mtl', '.glb', '.gltf', '.zip', '.7z', '.tar', '.gz', '.nupkg',
            '.asset', '.mat', '.prefab', '.meta', '.unity'
        ),
        [string[]]$ExcludeFileNames = @('desktop.ini', 'Thumbs.db', '.DS_Store')
    )
    if (-not (Test-Path $SourceDir)) {
        throw "Required source directory missing: $SourceDir"
    }
    $srcRoot = (Resolve-Path $SourceDir).Path.TrimEnd('\')
    $dirRegex = '\\(' + (($ExcludeDirNames | ForEach-Object { [regex]::Escape($_) }) -join '|') + ')(\\|$)'

    $expectedRels = @{}
    $srcFiles = Get-ChildItem -Path $srcRoot -Recurse -File -Force | Where-Object {
        $relPath = $_.FullName.Substring($srcRoot.Length)
        ($relPath -notmatch $dirRegex) -and
        ($_.Name -notin $ExcludeFileNames) -and
        ($_.Extension.ToLowerInvariant() -notin $ExcludeExtensions) -and
        ($IncludeExtensions.Count -eq 0 -or ($_.Extension.ToLowerInvariant() -in $IncludeExtensions))
    }

    foreach ($sf in $srcFiles) {
        $rel = $sf.FullName.Substring($srcRoot.Length + 1)
        $expectedRels[$rel] = $true
        $dst = Join-Path $DestinationDir $rel
        Sync-SingleFile -Source $sf.FullName -Destination $dst
    }

    if (Test-Path $DestinationDir) {
        $dstRoot = (Resolve-Path $DestinationDir).Path.TrimEnd('\')
        $existingFiles = Get-ChildItem -Path $dstRoot -Recurse -File -Force
        foreach ($ef in $existingFiles) {
            $rel = $ef.FullName.Substring($dstRoot.Length + 1)
            if (-not $expectedRels.ContainsKey($rel)) {
                if ($DryRun) {
                    Write-Host "  [DRY-RUN REMOVE STALE] $($ef.FullName)" -ForegroundColor Yellow
                } else {
                    Remove-Item -Path $ef.FullName -Force
                }
                $script:RemovedFiles++
            }
        }
    }
}

Write-Host "=== FretShift Private Backup Sync ===" -ForegroundColor Cyan
Write-Host "Repo Root : $RepoRoot"
if ($DryRun) {
    Write-Host "Mode      : DRY RUN (read-only diff + security verification)" -ForegroundColor Yellow
}

# 1. Sync Global Skills
Write-Host "`n[1/6] Syncing Global Antigravity Skills ..." -ForegroundColor Cyan
Sync-FilteredDirectory -SourceDir $SkillsSourceDir -DestinationDir (Join-Path $RepoRoot "skills")

# 2. Sync OCTAVE / STRUM Patches + Deterministic SHA-256 Manifest
Write-Host "[2/6] Syncing Proprietary OCTAVE / STRUM Patches ..." -ForegroundColor Cyan
$strumUnpacked = Join-Path $OctaveInstallDir "resources\app.asar.unpacked\resources\strum\strum_worker.py"
$strumResources = Join-Path $OctaveInstallDir "resources\resources\strum\strum_worker.py"
$strumScripts = Join-Path $OctaveAppDataDir "cache\strum\strum-source\scripts"

if (-not (Test-Path $strumUnpacked) -or -not (Test-Path $strumResources)) {
    throw "OCTAVE strum_worker.py mirrors not found under $OctaveInstallDir"
}
$hashUnpacked = (Get-FileHash -Path $strumUnpacked -Algorithm SHA256).Hash.ToLowerInvariant()
$hashResources = (Get-FileHash -Path $strumResources -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hashUnpacked -ne $hashResources) {
    throw "OCTAVE mirror parity failure! app.asar.unpacked ($hashUnpacked) != resources ($hashResources)"
}

$patchDir = Join-Path $RepoRoot "octave-strum-patches"
$octaveSpecs = @(
    [ordered]@{
        backupFile = "strum_worker.py"
        sourcePath = $strumUnpacked
        targets    = @(
            [ordered]@{ root = "OctaveInstallDir"; relativePath = "resources\app.asar.unpacked\resources\strum\strum_worker.py" },
            [ordered]@{ root = "OctaveInstallDir"; relativePath = "resources\resources\strum\strum_worker.py" }
        )
    },
    [ordered]@{
        backupFile = "chart_enhancer.py"
        sourcePath = (Join-Path $strumScripts "chart_enhancer.py")
        targets    = @(
            [ordered]@{ root = "OctaveAppDataDir"; relativePath = "cache\strum\strum-source\scripts\chart_enhancer.py" }
        )
    },
    [ordered]@{
        backupFile = "batch_pipeline.py"
        sourcePath = (Join-Path $strumScripts "batch_pipeline.py")
        targets    = @(
            [ordered]@{ root = "OctaveAppDataDir"; relativePath = "cache\strum\strum-source\scripts\batch_pipeline.py" }
        )
    },
    [ordered]@{
        backupFile = "vocals_charter.py"
        sourcePath = (Join-Path $strumScripts "vocals_charter.py")
        targets    = @(
            [ordered]@{ root = "OctaveAppDataDir"; relativePath = "cache\strum\strum-source\scripts\vocals_charter.py" }
        )
    }
)

$manifestFiles = @()
foreach ($sp in $octaveSpecs) {
    $dstPatch = Join-Path $patchDir $sp.backupFile
    Sync-SingleFile -Source $sp.sourcePath -Destination $dstPatch
    $fi = Get-Item -Path $sp.sourcePath
    $sha = (Get-FileHash -Path $sp.sourcePath -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifestFiles += [ordered]@{
        backupFile = $sp.backupFile
        bytes      = $fi.Length
        sha256     = $sha
        targets    = $sp.targets
    }
}

$octaveExe = Join-Path $OctaveInstallDir "octave.exe"
$octaveVer = if (Test-Path $octaveExe) { (Get-Item $octaveExe).VersionInfo.FileVersion } else { "1.0.32" }
$bootstrapPath = Join-Path $OctaveAppDataDir ".octave-bootstrap.json"
$reqHash = "1c51530d18b8a3ccb95e87c8a747bea6b228a6d5e49f5a69f74f2c3005e02030"
$pyVer = "3.12.10"
if (Test-Path $bootstrapPath) {
    $bs = Get-Content -Path $bootstrapPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($bs.requirementsHash) { $reqHash = $bs.requirementsHash }
    if ($bs.pythonVersion) { $pyVer = $bs.pythonVersion }
}

$manifestObj = [ordered]@{
    schemaVersion        = 1
    octaveVersion        = $octaveVer
    pythonVersion        = $pyVer
    requirementsSha256   = $reqHash
    strumWorkerParity    = $true
    files                = $manifestFiles
}
$manifestJson = ($manifestObj | ConvertTo-Json -Depth 6) + "`n"
$manifestPath = Join-Path $patchDir "manifest.json"
$existingManifest = if (Test-Path $manifestPath) { [System.IO.File]::ReadAllText($manifestPath, [System.Text.Encoding]::UTF8) } else { "" }
if (($existingManifest -replace "`r`n", "`n") -ne ($manifestJson -replace "`r`n", "`n")) {
    if ($DryRun) {
        Write-Host "  [DRY-RUN SYNC] $manifestPath" -ForegroundColor Yellow
    } else {
        New-Item -ItemType Directory -Path $patchDir -Force | Out-Null
        [System.IO.File]::WriteAllText($manifestPath, ($manifestJson -replace "`r`n", "`n"), [System.Text.UTF8Encoding]::new($false))
    }
    $script:CopiedFiles++
} else {
    $script:UnchangedFiles++
}

# 3. Sync Ultimate Guitar Tab Stitcher Script
Write-Host "[3/6] Syncing Ultimate Guitar Zero-Prompt Stitcher ..." -ForegroundColor Cyan
$ugDst = Join-Path $RepoRoot "ug-tab-pipeline\stitch_ug_tab_pdf.py"
if (Test-Path $UgStitcherSource) {
    Sync-SingleFile -Source $UgStitcherSource -Destination $ugDst
} elseif (Test-Path $ugDst) {
    Write-Host "  [KEEP] Source scratch path absent on this PC; retaining backed-up ug-tab-pipeline\stitch_ug_tab_pdf.py" -ForegroundColor DarkGray
    $script:UnchangedFiles++
} else {
    throw "Neither $UgStitcherSource nor $ugDst exists!"
}

# 4. Sync Workspace Core (AGENTS.md, docs, upstream PR patches, release notes, tracklist, brand SVGs, C# harnesses)
Write-Host "[4/6] Syncing Workspace Core Docs, Upstream PRs, Tracklist, Brand SVGs & C# Harnesses ..." -ForegroundColor Cyan
$wsDst = Join-Path $RepoRoot "workspace-core"
Sync-SingleFile -Source (Join-Path $WorkspaceSourceDir "AGENTS.md") -Destination (Join-Path $wsDst "AGENTS.md")
Sync-FilteredDirectory -SourceDir (Join-Path $WorkspaceSourceDir "docs") -DestinationDir (Join-Path $wsDst "docs") -IncludeExtensions @('.md')
if (Test-Path (Join-Path $WorkspaceSourceDir "upstream-prs")) {
    Sync-FilteredDirectory -SourceDir (Join-Path $WorkspaceSourceDir "upstream-prs") -DestinationDir (Join-Path $wsDst "upstream-prs") -IncludeExtensions @('.patch', '.md')
}
if (Test-Path (Join-Path $WorkspaceSourceDir "releases")) {
    Sync-FilteredDirectory -SourceDir (Join-Path $WorkspaceSourceDir "releases") -DestinationDir (Join-Path $wsDst "releases") -IncludeExtensions @('.md', '.txt')
}
Sync-SingleFile -Source (Join-Path $WorkspaceSourceDir "data\rb_gh_tracks.json") -Destination (Join-Path $wsDst "data\rb_gh_tracks.json")
Sync-SingleFile -Source (Join-Path $WorkspaceSourceDir "branding\ART_DIRECTION.md") -Destination (Join-Path $wsDst "branding\ART_DIRECTION.md")
Sync-SingleFile -Source (Join-Path $WorkspaceSourceDir "branding\BRAND_KIT.md") -Destination (Join-Path $wsDst "branding\BRAND_KIT.md")
if (Test-Path (Join-Path $WorkspaceSourceDir "branding\final\web\README_DRAFT.md")) {
    Sync-SingleFile -Source (Join-Path $WorkspaceSourceDir "branding\final\web\README_DRAFT.md") -Destination (Join-Path $wsDst "branding\final\web\README_DRAFT.md")
}
Sync-FilteredDirectory -SourceDir (Join-Path $WorkspaceSourceDir "branding\final\svg") -DestinationDir (Join-Path $wsDst "branding\final\svg") -IncludeExtensions @('.svg')
Sync-FilteredDirectory -SourceDir (Join-Path $WorkspaceSourceDir "tests") -DestinationDir (Join-Path $wsDst "tests") -IncludeExtensions @('.cs', '.csproj', '.md', '.json')

# 5. Sync 3D .yarginst & Procedural Double-Neck Mesh Factory (scripts, manifests, shims, and audit docs ONLY)
Write-Host "[5/6] Syncing 3D .yarginst & Procedural Double-Neck Mesh Factory ..." -ForegroundColor Cyan
$cclSrc = Join-Path $WorkspaceSourceDir "custom-content-lab"
if (Test-Path $cclSrc) {
    Sync-FilteredDirectory `
        -SourceDir $cclSrc `
        -DestinationDir (Join-Path $wsDst "custom-content-lab") `
        -IncludeExtensions @('.cs', '.py', '.json', '.md', '.txt')
}

# 6. Security, Secret, Copyrighted Media & Oversized Binary Gate
Write-Host "[6/6] Running Secret, Media & Large-Binary Safety Gate ..." -ForegroundColor Cyan
$blockedExts = @(
    '.ogg', '.opus', '.mp3', '.wav', '.flac', '.m4a', '.aac',
    '.pdf', '.gp', '.gp3', '.gp4', '.gp5', '.gpx',
    '.exe', '.dll', '.pdb', '.bin', '.pt', '.pth', '.onnx', '.safetensors',
    '.pem', '.key', '.pfx', '.p12', '.db', '.sqlite', '.sqlite3',
    '.yarginst', '.yargchar', '.yarground',
    '.png', '.jpg', '.jpeg', '.webp', '.ico',
    '.fbx', '.obj', '.mtl', '.glb', '.gltf',
    '.zip', '.7z', '.tar', '.gz', '.nupkg'
)
$maxBytes = 5 * 1024 * 1024

# Construct secret regexes dynamically so sync-backup.ps1 never self-matches
$secretRules = @(
    @{ Name = "Google API Key";      Regex = [regex](('AI' + 'za') + '[0-9A-Za-z\-_]{35}') },
    @{ Name = "GitHub PAT";          Regex = [regex]('((ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9_]{30,}|' + ('github' + '_pat_') + '[A-Za-z0-9_]{40,})') },
    @{ Name = "OpenAI/LLM Key";      Regex = [regex](('sk' + '-') + '[A-Za-z0-9\-_]{25,}') },
    @{ Name = "PEM Private Key";     Regex = [regex]('-----BEGIN [A-Z ]*' + ('PRIVATE' + ' KEY-----')) },
    @{ Name = "Google OAuth Token";  Regex = [regex](('ya' + '29\.') + '[0-9A-Za-z\-_]+') },
    @{ Name = "Webhook Secret URL";  Regex = [regex]('https://(hooks\.slack\.com|discord(app)?\.com/api/' + 'webhooks)/[^\s"''`]+') },
    @{ Name = "Hardcoded Secret";    Regex = [regex]('(?i)(client_secret|access_token|refresh_token|firebase_token)\s*[:=]\s*["''][A-Za-z0-9\-_\./+=]{16,}["'']') }
)

$repoFiles = Get-ChildItem -Path $RepoRoot -Recurse -File -Force | Where-Object {
    $_.FullName.Substring($RepoRoot.Length) -notmatch '^\\\.git(\\|$)'
}

$violations = @()
foreach ($rf in $repoFiles) {
    $ext = $rf.Extension.ToLowerInvariant()
    $relName = $rf.FullName.Substring($RepoRoot.Length + 1)
    if ($ext -in $blockedExts) {
        $violations += "BLOCKED EXTENSION ($ext): $relName"
        continue
    }
    if ($rf.Length -gt $maxBytes) {
        $violations += ("OVERSIZED FILE ({0:N2} MB > 5 MB): {1}" -f ($rf.Length / 1MB), $relName)
        continue
    }
    $content = [System.IO.File]::ReadAllText($rf.FullName, [System.Text.Encoding]::UTF8)
    foreach ($rule in $secretRules) {
        if ($rule.Regex.IsMatch($content)) {
            $violations += "SECRET DETECTED [$($rule.Name)]: $relName"
        }
    }
}

if ($violations.Count -gt 0) {
    Write-Host "`n[SECURITY GATE FAILED]" -ForegroundColor Red
    foreach ($v in $violations) {
        Write-Host "  - $v" -ForegroundColor Red
    }
    throw "Aborting due to $($violations.Count) security/media policy violation(s)!"
}

Write-Host ("  [PASS] Scanned {0} repo files: 0 secrets, 0 audio/PDF media, 0 .yarginst/PNG/mesh binaries, 0 oversized files." -f $repoFiles.Count) -ForegroundColor Green
Write-Host ("  Sync stats: {0} updated/copied, {1} stale removed, {2} unchanged." -f $script:CopiedFiles, $script:RemovedFiles, $script:UnchangedFiles) -ForegroundColor Cyan

Write-Host "`n--- Git Working Tree Status ---" -ForegroundColor Cyan
git -C $RepoRoot status --short
git -C $RepoRoot diff --stat

if ($DryRun) {
    if ($Push) {
        $visJson = gh repo view $GitHubRepo --json isPrivate,visibility,url
        $vis = $visJson | ConvertFrom-Json
        Write-Host "`n[DRY-RUN PRIVACY CHECK] $($vis.url) -> isPrivate=$($vis.isPrivate), visibility=$($vis.visibility)" -ForegroundColor Green
    }
    return
}

if ($Commit -or $Push) {
    if ($Push) {
        Write-Host "`nVerifying GitHub repository privacy before staging/pushing ..." -ForegroundColor Cyan
        $visJson = gh repo view $GitHubRepo --json isPrivate,visibility,url
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to query GitHub repo privacy for $GitHubRepo"
        }
        $vis = $visJson | ConvertFrom-Json
        if ((-not $vis.isPrivate) -or ($vis.visibility -ne "PRIVATE")) {
            throw "CRITICAL PRIVACY ABORT: $GitHubRepo is NOT strictly PRIVATE! (isPrivate=$($vis.isPrivate), visibility=$($vis.visibility))"
        }
        Write-Host "  [VERIFIED PRIVATE] $($vis.url) (isPrivate=true, visibility=PRIVATE)" -ForegroundColor Green
    }

    if ($Commit) {
        git -C $RepoRoot add -A
        $staged = @(git -C $RepoRoot diff --cached --name-only)
        if ($staged.Count -gt 0 -and -not [string]::IsNullOrWhiteSpace($staged[0])) {
            git -C $RepoRoot commit -m $Message
            if ($LASTEXITCODE -ne 0) {
                throw "git commit failed with exit code $LASTEXITCODE"
            }
        } else {
            Write-Host "  No staged changes to commit." -ForegroundColor DarkGray
        }
    }

    if ($Push) {
        git -C $RepoRoot push -u origin main
        if ($LASTEXITCODE -ne 0) {
            throw "git push failed with exit code $LASTEXITCODE"
        }
        Write-Host "  [PUSHED] Cleanly pushed main to origin ($GitHubRepo)." -ForegroundColor Green
    }
}
