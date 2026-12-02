# Builds the proxy as a signed MSIX for local testing.
# The package is signed with a self-signed certificate (created once in CurrentUser\My). To install it, the certificate has to be
# trusted once, in an admin prompt:  Import-Certificate -FilePath out\proxy.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
# Then:  Add-AppxPackage out\RGB.NET.DynamicLightingProxy.msix

param([string]$Configuration = "Release")

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$out = Join-Path $root "out"
$layout = Join-Path $out "layout"
$msix = Join-Path $out "RGB.NET.DynamicLightingProxy.msix"
$cer = Join-Path $out "proxy.cer"
$subject = "CN=RGB.NET Dynamic Lighting Proxy Prototype"

$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory | Where-Object { Test-Path (Join-Path $_.FullName "x64\makeappx.exe") } | Sort-Object Name -Descending | Select-Object -First 1
if ($null -eq $sdk) { throw "No Windows SDK with makeappx.exe found." }
$makeappx = Join-Path $sdk.FullName "x64\makeappx.exe"
$signtool = Join-Path $sdk.FullName "x64\signtool.exe"

if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
New-Item -ItemType Directory -Force $layout | Out-Null

dotnet publish (Join-Path $root "src\RGB.NET.DynamicLightingProxy") -c $Configuration -o $layout
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Copy-Item (Join-Path $root "package\AppxManifest.xml") $layout
Copy-Item (Join-Path $root "package\Images") (Join-Path $layout "Images") -Recurse

# the public folder of the app extension, makeappx drops empty folders
New-Item -ItemType Directory -Force (Join-Path $layout "public") | Out-Null
Set-Content (Join-Path $layout "public\README.txt") "Public folder of the com.microsoft.windows.lighting app extension."

& $makeappx pack /o /d $layout /p $msix
if ($LASTEXITCODE -ne 0) { throw "makeappx failed." }

$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $subject } | Select-Object -First 1
if ($null -eq $cert) {
    $cert = New-SelfSignedCertificate -Type Custom -Subject $subject -KeyUsage DigitalSignature -FriendlyName "RGB.NET Dynamic Lighting Proxy Prototype" `
        -CertStoreLocation Cert:\CurrentUser\My -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
}
Export-Certificate -Cert $cert -FilePath $cer | Out-Null

& $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $msix
if ($LASTEXITCODE -ne 0) { throw "signtool failed." }

Write-Host "Package: $msix"
Write-Host "Certificate: $cer"
