<#
Builds the source release for one helper version: the helper's own source and the complete source of the six
OBS Studio files it runs (README, "Source releases"). With -Publish it uploads them as the GitHub release
v<version>, which SOURCE.txt points to.

  ./scripts/build-source-release.ps1             # into artifacts/source-release/v<version>
  ./scripts/build-source-release.ps1 -Publish    # and create the GitHub release

Needs the tag v<version> and a filled hook/ (scripts/fetch-obs-hook.ps1).
#>
param(
    [string]$Version,
    [string]$Out,
    [switch]$Publish,
    [string]$Repository = 'RootPlatform/RootApp.GameCapture'
)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))

$obsVersion = '33.0.3'
$obsSources = "OBS-Studio-$obsVersion-Sources.tar.gz"
$obsSourcesUrl = "https://github.com/obsproject/obs-studio/releases/download/$obsVersion/$obsSources"
$obsSourcesSha256 = '784879e4ce0c5cc69a34bb6ae0ed7f0a7c5fad59950ba04c3b43614f1df41a0c'
$depsTag = '2026-10-23'
$detoursCommit = 'e4bfd6b03e50de46b47abfbd1e46b384f0c5f833'
$vulkanHeaders = '1.3.216'
$archives = [ordered]@{
    "obs-deps-$depsTag.tar.gz"             = "https://github.com/obsproject/obs-deps/archive/refs/tags/$depsTag.tar.gz"
    "Detours-$detoursCommit.tar.gz"        = "https://github.com/microsoft/Detours/archive/$detoursCommit.tar.gz"
    "Vulkan-Headers-$vulkanHeaders.tar.gz" = "https://github.com/KhronosGroup/Vulkan-Headers/archive/refs/tags/v$vulkanHeaders.tar.gz"
}

function Get-Sha256([string]$path) {
    (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()
}

if (-not $Version) {
    $project = [xml](Get-Content -Raw -LiteralPath (Join-Path $root 'src\RootGameCapture\RootGameCapture.csproj'))
    $Version = @($project.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
}
$tag = "v$Version"

$sourceText = Get-Content -Raw -LiteralPath (Join-Path $root 'SOURCE.txt')
if (-not $sourceText.Contains("releases/tag/$tag")) {
    throw "SOURCE.txt does not point to $tag; update it with the version"
}
foreach ($name in @($obsSources) + @($archives.Keys)) {
    if (-not $sourceText.Contains($name)) {
        throw "SOURCE.txt does not list $name"
    }
}

git -C $root rev-parse -q --verify "refs/tags/$tag" | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "There is no tag $tag; tag the commit Root ships first"
}

$hook = Join-Path $root 'hook'
$hookFiles = @(Get-ChildItem -LiteralPath $hook -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.dll', '.exe' } | Sort-Object Name)
if ($hookFiles.Count -ne 6) {
    throw "$hook should hold the 6 hook files; run scripts/fetch-obs-hook.ps1"
}

if (-not $Out) {
    $Out = Join-Path $root "artifacts\source-release\$tag"
}
$Out = [IO.Path]::GetFullPath($Out)
if (Test-Path -LiteralPath $Out) {
    Remove-Item -Recurse -Force -LiteralPath $Out
}
New-Item -ItemType Directory -Force -Path $Out | Out-Null

$helperSource = Join-Path $Out "RootApp.GameCapture-$tag-source.tar.gz"
git -C $root archive --format=tar.gz --prefix="RootApp.GameCapture-$tag/" -o $helperSource $tag
if ($LASTEXITCODE -ne 0) {
    throw "git archive failed for $tag"
}
Write-Host "ok  $(Split-Path -Leaf $helperSource)"

$cached = Join-Path ([IO.Path]::GetTempPath()) $obsSources
if (-not (Test-Path -LiteralPath $cached) -or (Get-Sha256 $cached) -ne $obsSourcesSha256) {
    Write-Host "Downloading $obsSourcesUrl"
    Invoke-WebRequest -Uri $obsSourcesUrl -OutFile $cached
}
$actual = Get-Sha256 $cached
if ($actual -ne $obsSourcesSha256) {
    throw "$obsSources is not the OBS Studio $obsVersion source release (sha256 $actual)"
}
Copy-Item -LiteralPath $cached -Destination (Join-Path $Out $obsSources)
Write-Host "ok  $obsSources"

foreach ($name in $archives.Keys) {
    Write-Host "Downloading $($archives[$name])"
    Invoke-WebRequest -Uri $archives[$name] -OutFile (Join-Path $Out $name)
    Write-Host "ok  $name"
}

$sums = [System.Collections.Generic.List[string]]::new()
foreach ($file in $hookFiles) {
    $sums.Add("$(Get-Sha256 $file.FullName)  hook/$($file.Name)")
}
foreach ($file in Get-ChildItem -LiteralPath $Out -File | Sort-Object Name) {
    $sums.Add("$(Get-Sha256 $file.FullName)  $($file.Name)")
}
[IO.File]::WriteAllLines((Join-Path $Out 'SHA256SUMS'), $sums)
Write-Host "ok  SHA256SUMS"

if ($Publish) {
    $notes = "Complete source code for Root Game Capture Helper $Version and the six OBS Studio $obsVersion files it runs, as listed in SOURCE.txt next to the helper. SHA256SUMS has the hash of each hook file and archive."
    $assets = @(Get-ChildItem -LiteralPath $Out -File | ForEach-Object { $_.FullName })
    gh release create $tag --repo $Repository --verify-tag --title "Root Game Capture Helper $Version" --notes $notes @assets
    if ($LASTEXITCODE -ne 0) {
        throw "gh release create failed"
    }
    Write-Host "Published https://github.com/$Repository/releases/tag/$tag"
}
else {
    Write-Host "Source release $tag is in $Out (add -Publish to upload it)"
}
