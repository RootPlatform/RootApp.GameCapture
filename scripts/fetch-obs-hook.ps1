param(
    [string]$Zip,
    [string]$Destination = (Join-Path $PSScriptRoot '..\hook')
)

$ErrorActionPreference = 'Stop'

$version = '33.0.3'
$zipName = "OBS-Studio-$version-Windows-x64.zip"
$zipUrl = "https://github.com/obsproject/obs-studio/releases/download/$version/$zipName"
$zipSha256 = '18a68c325adbda6f6082d5281021a8d1e35a6432842800618e8690b71925c107'
$entryFolder = 'core/win-capture/data/'
$signer = 'CN="OBS Project, LLC"'
$files = [ordered]@{
    'graphics-hook64.dll'        = '1261cf476829354a3831e97bc77b9af6a1340832e3ed4e079dc2b98b79857d2a'
    'graphics-hook32.dll'        = 'e51b81645df3b06458547d9433eaa6b679b1e8feb214ec14ecdfeb23e2a34b66'
    'inject-helper64.exe'        = '4ecc338f9232817f19a3f0228bd3de4fb8bddabffa65a94b9227c02a1545bb0d'
    'inject-helper32.exe'        = '2bcd432d538ef4a9999ff9be5be1cd9079dff94eb60c7e1ad0886bf6a822d122'
    'get-graphics-offsets64.exe' = '46aa1bd9b246d5165a27b597b791b3b6d5e8bf6a1b4008f510bc9995cccebdac'
    'get-graphics-offsets32.exe' = 'd761a8abfc2afb8392d561766a06a7d44d072558c49996dc78952ca221b6ad13'
    'obs-vulkan64.json'          = '7b6b0813fb58b276847a8583eb5c3f94aee7d7ad0ae3a1ef6133d5d8771f20f4'
    'obs-vulkan32.json'          = 'c16e0707ae66ad71e8a0720aeb6e6997a1017f19762333452aef692115a9ab41'
}

if (-not $Zip) {
    $Zip = Join-Path ([IO.Path]::GetTempPath()) $zipName
    if (-not (Test-Path $Zip)) {
        Write-Host "Downloading $zipUrl"
        Invoke-WebRequest -Uri $zipUrl -OutFile $Zip
    }
}

$actualZip = (Get-FileHash -Algorithm SHA256 -LiteralPath $Zip).Hash.ToLowerInvariant()
if ($actualZip -ne $zipSha256) {
    throw "$Zip is not the pinned OBS $version release (sha256 $actualZip)"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$Destination = [IO.Path]::GetFullPath($Destination)
New-Item -ItemType Directory -Force -Path $Destination | Out-Null

$archive = [IO.Compression.ZipFile]::OpenRead($Zip)
try {
    foreach ($name in $files.Keys) {
        $entry = $archive.GetEntry("$entryFolder$name")
        if (-not $entry) {
            throw "$name is not in $zipName"
        }
        $target = Join-Path $Destination $name
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
        $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $target).Hash.ToLowerInvariant()
        if ($actual -ne $files[$name]) {
            Remove-Item -LiteralPath $target
            throw "$name does not match its pinned hash (sha256 $actual)"
        }
        if ($name -notlike '*.json') {
            $signature = Get-AuthenticodeSignature -LiteralPath $target
            if ($signature.Status -ne 'Valid' -or -not $signature.SignerCertificate.Subject.StartsWith($signer)) {
                Remove-Item -LiteralPath $target
                throw "$name is not validly signed by the OBS Project ($($signature.Status), $($signature.SignerCertificate.Subject))"
            }
        }
        Write-Host "ok  $name"
    }
}
finally {
    $archive.Dispose()
}

Write-Host "OBS $version hook files are in $Destination"
