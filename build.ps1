# Builds the proxy (NativeAOT, win-x64) and packages it.
#   .\build.ps1            out\RGB.NET.DynamicLightingProxy.msix, signed with a self-signed certificate (made once in CurrentUser\My).
#                          Trust it once in an admin prompt:  Import-Certificate -FilePath out\proxy.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
#                          Then:  Add-AppxPackage out\RGB.NET.DynamicLightingProxy.msix
#   .\build.ps1 -Register  registers out\layout instead, without a certificate. Needs Developer Mode, the proxy then runs from out\layout.
#   .\build.ps1 -Layout    only out\layout, the unsigned files of the package (what CI uploads).
# The version comes from the csproj, the publisher (and so the subject of the certificate) from package\AppxManifest.xml.
# Run it with: powershell -ExecutionPolicy Bypass -File build.ps1

param(
    [string]$Configuration = "Release",
    [switch]$Register,
    [switch]$Layout
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$project = Join-Path $root "src\RGB.NET.DynamicLightingProxy"
$out = Join-Path $root "out"
$publish = Join-Path $out "publish"
$layoutDir = Join-Path $out "layout"
$msix = Join-Path $out "RGB.NET.DynamicLightingProxy.msix"
$cer = Join-Path $out "proxy.cer"

# NativeAOT finds the C++ build tools through vswhere, which is only in the folder of the VS installer
$installer = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer"
if (Test-Path (Join-Path $installer "vswhere.exe")) { $env:PATH = "$installer;$env:PATH" }

$version = (dotnet msbuild $project -getProperty:Version | Out-String).Trim()
if ($LASTEXITCODE -ne 0) { throw "Reading the version failed." }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "The version '$version' of the csproj isn't major.minor.patch." }

# a registered layout runs from out\layout, it has to be closed before the folder goes
Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($layoutDir, [StringComparison]::OrdinalIgnoreCase) } | Stop-Process -Force

foreach ($folder in @($publish, $layoutDir)) {
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
}
New-Item -ItemType Directory -Force $layoutDir | Out-Null

dotnet publish $project -c $Configuration -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

# the pdb stays in out\publish
Get-ChildItem $publish -Exclude *.pdb | Copy-Item -Destination $layoutDir -Recurse
Copy-Item (Join-Path $root "package\Images") (Join-Path $layoutDir "Images") -Recurse

[xml]$manifest = Get-Content (Join-Path $root "package\AppxManifest.xml") -Raw -Encoding UTF8
$manifest.Package.Identity.Version = "$version.0"
$manifest.Save((Join-Path $layoutDir "AppxManifest.xml"))
$publisher = $manifest.Package.Identity.Publisher

# the public folder of the app extension, makeappx drops empty folders
New-Item -ItemType Directory -Force (Join-Path $layoutDir "public") | Out-Null
Set-Content (Join-Path $layoutDir "public\README.txt") "Public folder of the com.microsoft.windows.lighting app extension."

if ($Layout) {
    Write-Host "Layout $version`: $layoutDir"
    return
}

if ($Register) {
    Add-AppxPackage -Register (Join-Path $layoutDir "AppxManifest.xml") -ForceApplicationShutdown -ForceUpdateFromAnyVersion
    Write-Host "Registered $version from $layoutDir"
    return
}

$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory | Where-Object { Test-Path (Join-Path $_.FullName "x64\makeappx.exe") } | Sort-Object Name -Descending | Select-Object -First 1
if ($null -eq $sdk) { throw "No Windows SDK with makeappx.exe found." }
$makeappx = Join-Path $sdk.FullName "x64\makeappx.exe"
$signtool = Join-Path $sdk.FullName "x64\signtool.exe"

& $makeappx pack /o /d $layoutDir /p $msix
if ($LASTEXITCODE -ne 0) { throw "makeappx failed." }

$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $publisher } | Select-Object -First 1
if ($null -eq $cert) {
    $cert = New-SelfSignedCertificate -Type Custom -Subject $publisher -KeyUsage DigitalSignature -FriendlyName "RGB.NET Dynamic Lighting Proxy (local builds)" `
        -CertStoreLocation Cert:\CurrentUser\My -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
}
Export-Certificate -Cert $cert -FilePath $cer | Out-Null

& $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $msix
if ($LASTEXITCODE -ne 0) { throw "signtool failed." }

Write-Host "Package $version`: $msix"
Write-Host "Certificate: $cer"
