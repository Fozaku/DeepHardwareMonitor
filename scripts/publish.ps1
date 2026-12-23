param(
    [string]$Runtime = "win-x64",
    [string]$Configuration = "Release",
    [string]$SignCertificateThumbprint = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\HardwareMonitor.App\HardwareMonitor.App.csproj"
$artifactDir = Join-Path $root "artifacts"
$publishDir = Join-Path $artifactDir "publish"

if (-not (Test-Path $artifactDir)) {
    New-Item -ItemType Directory -Path $artifactDir | Out-Null
}

if (Test-Path $publishDir) {
    Remove-Item $publishDir -Recurse -Force
}

dotnet publish $project `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    --output $publishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$exe = Join-Path $publishDir "DeepHardwareMonitor.exe"
if (-not (Test-Path $exe)) {
    throw "Published executable was not found at $exe."
}

Get-ChildItem $publishDir -Filter "*.pdb" | Remove-Item -Force
Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.md") $publishDir -Force
Copy-Item (Join-Path $root "README.md") $publishDir -Force

if ($SignCertificateThumbprint) {
    $signtool = (Get-Command "signtool.exe" -ErrorAction SilentlyContinue).Source
    if (-not $signtool) {
        $kitsRoot = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
        if (Test-Path $kitsRoot) {
            $signtool = Get-ChildItem $kitsRoot -Directory |
                Sort-Object Name -Descending |
                ForEach-Object { Join-Path $_.FullName "x64\signtool.exe" } |
                Where-Object { Test-Path $_ } |
                Select-Object -First 1
        }
    }

    if (-not $signtool) {
        throw "signtool.exe was not found. Install the Windows SDK or sign the executable manually."
    }

    & $signtool sign /sha1 $SignCertificateThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $exe
    if ($LASTEXITCODE -ne 0) {
        throw "Code signing failed with exit code $LASTEXITCODE."
    }
}

$zip = Join-Path $artifactDir "DeepHardwareMonitor-$Runtime.zip"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}

Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zip -Force

Write-Output "Published: $exe"
Write-Output "Archive:   $zip"
if ($SignCertificateThumbprint) {
    Write-Output "Signed with certificate thumbprint $SignCertificateThumbprint."
} else {
    Write-Output "No certificate thumbprint supplied; the executable is unsigned."
}
