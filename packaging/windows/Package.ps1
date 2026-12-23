<#
.SYNOPSIS
  Builds the MSIX package of Akarui for Windows.

.DESCRIPTION
  Publishes the WinUI app self-contained, adds the package images (made from the app icon) and
  the manifest, packs the folder with makeappx and, when a certificate is given, signs it.

  .\packaging\windows\Package.ps1 -Version 3.0.0.0 -Architecture x64
  .\packaging\windows\Package.ps1 -CertificatePath my.pfx -CertificatePassword (Read-Host -AsSecureString)

  Needs the .NET 10 SDK and the Windows SDK (makeappx.exe, signtool.exe). For local testing a
  self-signed certificate works once it is trusted on the machine (Trusted People store).
#>
param(
    [string]$Version = "3.0.0.0",
    [ValidateSet("x64", "arm64")] [string]$Architecture = "x64",
    [string]$Publisher = "CN=Akarui",
    [string]$CertificatePath = "",
    [SecureString]$CertificatePassword
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Resolve-Path "$PSScriptRoot\..\.."
$outputRoot = Join-Path $repositoryRoot "build-msix"
$packageFolder = Join-Path $outputRoot "Akarui-$Architecture"
$packagePath = Join-Path $outputRoot "Akarui-$Version-$Architecture.msix"

function Find-WindowsSdkTool([string]$name) {
    $kitsRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    $candidates = Get-ChildItem -Path $kitsRoot -Recurse -Filter $name -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -like "*\x64\*" } |
        Sort-Object FullName -Descending

    if (-not $candidates) {
        throw "$name was not found. Install the Windows SDK."
    }

    return $candidates[0].FullName
}

function Publish-App {
    if (Test-Path $packageFolder) {
        Remove-Item -Recurse -Force $packageFolder
    }

    $project = Join-Path $repositoryRoot "apps\dotnet\Akarui.Windows\Akarui.Windows.csproj"
    dotnet publish $project -c Release -r "win-$Architecture" --self-contained -o $packageFolder -nologo

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed."
    }
}

function Save-ResizedImage([System.Drawing.Image]$source, [int]$width, [int]$height, [string]$path) {
    $canvas = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($canvas)
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.Clear([System.Drawing.Color]::Transparent)

    # The icon sits in the middle at its largest square size, as Windows expects for wide tiles.
    $side = [Math]::Min($width, $height)
    $left = [int](($width - $side) / 2)
    $top = [int](($height - $side) / 2)
    $graphics.DrawImage($source, $left, $top, $side, $side)

    $canvas.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $canvas.Dispose()
}

function Add-PackageImages {
    Add-Type -AssemblyName System.Drawing
    $assetFolder = Join-Path $packageFolder "Assets"
    New-Item -ItemType Directory -Force $assetFolder | Out-Null

    $icon = [System.Drawing.Image]::FromFile((Join-Path $repositoryRoot "public\icons\icon-512.png"))
    $images = @{
        "StoreLogo.png" = @(50, 50)
        "Square44x44Logo.png" = @(44, 44)
        "Square44x44Logo.targetsize-256_altform-unplated.png" = @(256, 256)
        "Square150x150Logo.png" = @(150, 150)
        "SmallTile.png" = @(71, 71)
        "LargeTile.png" = @(310, 310)
        "Wide310x150Logo.png" = @(310, 150)
        "SplashScreen.png" = @(620, 300)
    }

    foreach ($name in $images.Keys) {
        $size = $images[$name]
        Save-ResizedImage $icon $size[0] $size[1] (Join-Path $assetFolder $name)
    }

    $icon.Dispose()
}

function Write-Manifest {
    $template = Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot "AppxManifest.template.xml")
    $manifest = $template.Replace("{{Version}}", $Version).Replace("{{Architecture}}", $Architecture).Replace("{{Publisher}}", $Publisher)
    $utf8WithoutBom = New-Object System.Text.UTF8Encoding $false
    [System.IO.File]::WriteAllText((Join-Path $packageFolder "AppxManifest.xml"), $manifest, $utf8WithoutBom)
}

function New-Package {
    $makeAppx = Find-WindowsSdkTool "makeappx.exe"
    & $makeAppx pack /o /d $packageFolder /p $packagePath

    if ($LASTEXITCODE -ne 0) {
        throw "makeappx failed."
    }
}

function Add-Signature {
    if ($CertificatePath -eq "") {
        Write-Host "Not signed: pass -CertificatePath to sign. Windows installs only signed packages."
        return
    }

    $signTool = Find-WindowsSdkTool "signtool.exe"
    $plainPassword = [System.Net.NetworkCredential]::new("", $CertificatePassword).Password
    & $signTool sign /fd SHA256 /f $CertificatePath /p $plainPassword $packagePath

    if ($LASTEXITCODE -ne 0) {
        throw "signtool failed."
    }
}

Publish-App
Add-PackageImages
Write-Manifest
New-Package
Add-Signature
Write-Host "Built $packagePath"
