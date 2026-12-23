# Local publish script for ArrowDeck self-contained Windows releases.
# Reuses upstream Glyph's self-contained single-file publish settings, then stages a clean
# ArrowDeck/ zip root with LICENSE, THIRD-PARTY-NOTICES.md and README.txt and SHA256 checksums.
# Pure ASCII content for compatibility with Windows PowerShell 5.1.
[CmdletBinding()]
param(
    [string]$Version = "0.1.0-alpha.1",
    [ValidateSet("win-x64", "win-arm64")]
    [string]$Runtime = "win-x64",
    [string]$OutDir = ""
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "artifacts"
}
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$project = Join-Path $repoRoot "src\Glyph.App\Glyph.App.csproj"
$publishDir = Join-Path $repoRoot ("artifacts\publish-raw\" + $Runtime)
$stagingBase = Join-Path $repoRoot ("artifacts\package-staging-" + $Runtime)
$pkgDir = Join-Path $stagingBase "ArrowDeck"

Write-Output "=== Publishing ArrowDeck $Version for $Runtime (self-contained single-file) ==="
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
if (Test-Path $stagingBase) { Remove-Item $stagingBase -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
New-Item -ItemType Directory -Force -Path $pkgDir | Out-Null

& dotnet publish $project -c Release -r $Runtime --self-contained true -o $publishDir `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:IncludeAllContentForSelfExtract=true

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$exePath = Join-Path $publishDir "ArrowDeck.exe"
if (-not (Test-Path $exePath)) {
    throw "Publish output ArrowDeck.exe not found at $exePath"
}

# Copy runtime publish files into package ArrowDeck/ folder
Copy-Item -Path (Join-Path $publishDir '*') -Destination $pkgDir -Recurse -Force

# Required documentation and license files at package root (inside ArrowDeck/)
Copy-Item -Path (Join-Path $repoRoot "LICENSE") -Destination (Join-Path $pkgDir "LICENSE") -Force
Copy-Item -Path (Join-Path $repoRoot "THIRD-PARTY-NOTICES.md") -Destination (Join-Path $pkgDir "THIRD-PARTY-NOTICES.md") -Force
Copy-Item -Path (Join-Path $repoRoot "packaging\release\README.txt") -Destination (Join-Path $pkgDir "README.txt") -Force

# Remove debug symbols from public zip to keep it tidy (optional; keep if present? remove pdb)
Get-ChildItem $pkgDir -Filter "*.pdb" -File | Remove-Item -Force -ErrorAction SilentlyContinue

# Safety checks: no local-only assets, no user SVG overrides, no unverified game SVGs, no leftover upstream Glyph binaries
$allEntries = Get-ChildItem $pkgDir -Recurse -Force
foreach ($item in $allEntries) {
    $rel = $item.FullName.Substring($pkgDir.Length).TrimStart('\')
    if ($rel -match 'local-only' -or $rel -match 'Stratagem_Arrow_' -or $rel -match 'keymaps\.yaml' -or
        $rel -match 'YamlDotNet\.dll' -or $rel -match 'Glyph\.Actions\.dll' -or $rel -match '\\arrows\\') {
        throw "Forbidden item found in package staging: $rel"
    }
}

foreach ($required in @("ArrowDeck.exe", "LICENSE", "THIRD-PARTY-NOTICES.md", "README.txt")) {
    if (-not (Test-Path (Join-Path $pkgDir $required))) {
        throw "Required package file missing: $required"
    }
}

$zipName = "ArrowDeck-$Runtime-v$Version.zip"
$zipPath = Join-Path $OutDir $zipName
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$fs = [System.IO.File]::Open($zipPath, [System.IO.FileMode]::Create)
try {
    $archive = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $filesToAdd = Get-ChildItem -Path $pkgDir -Recurse -File
        foreach ($file in $filesToAdd) {
            $relative = $file.FullName.Substring($stagingBase.Length).TrimStart('\').Replace('\', '/')
            $entry = $archive.CreateEntry($relative, [System.IO.Compression.CompressionLevel]::Optimal)
            $srcStream = $file.OpenRead()
            try {
                $dstStream = $entry.Open()
                try { $srcStream.CopyTo($dstStream) } finally { $dstStream.Dispose() }
            } finally {
                $srcStream.Dispose()
            }
        }
    } finally {
        $archive.Dispose()
    }
} finally {
    $fs.Dispose()
}

# Verify zip structure entries before computing hash
$zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    $entryFullNames = @($zip.Entries | ForEach-Object { $_.FullName })
    foreach ($requiredEntry in @("ArrowDeck/ArrowDeck.exe", "ArrowDeck/LICENSE", "ArrowDeck/THIRD-PARTY-NOTICES.md", "ArrowDeck/README.txt")) {
        if ($entryFullNames -notcontains $requiredEntry) {
            throw "Zip verification failed: missing entry $requiredEntry. Actual entries: $($entryFullNames -join ', ')"
        }
    }
    foreach ($n in $entryFullNames) {
        if ($n -match 'local-only' -or $n -match 'Stratagem_Arrow_' -or $n -match '\.svg$') {
            throw "Zip verification failed: forbidden entry in archive: $n"
        }
    }
    $entryCount = $entryFullNames.Count
} finally {
    $zip.Dispose()
}

$hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$sumsFile = Join-Path $OutDir "SHA256SUMS-$Runtime.txt"
"$hash  $zipName" | Out-File -FilePath $sumsFile -Encoding ascii

# Also update combined SHA256SUMS.txt (append or replace entry for same zipName)
$combinedFile = Join-Path $OutDir "SHA256SUMS.txt"
$existingLines = @()
if (Test-Path $combinedFile) {
    $existingLines = @(Get-Content $combinedFile -Encoding ascii | Where-Object { -not [string]::IsNullOrWhiteSpace($_) -and (-not $_.EndsWith("  $zipName")) })
}
$newLines = @($existingLines) + "$hash  $zipName"
$newLines | Out-File -FilePath $combinedFile -Encoding ascii

$zipSizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
Write-Output "=== Package created successfully ==="
Write-Output "Zip:       $zipPath"
Write-Output "Size (MB): $zipSizeMb"
Write-Output "Entries:   $entryCount"
Write-Output "SHA256:    $hash"
