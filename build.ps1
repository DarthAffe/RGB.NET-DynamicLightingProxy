# Builds the proxy (NativeAOT, win-x64) and packages it.
#   .\build.ps1            the release: out\release (what the zip holds) and out\RGB.NET.DynamicLightingProxy_<version>.zip with
#                          - the package, signed with the self-signed certificate of the releases and timestamped,
#                          - the certificate (.cer, without its key),
#                          - Install.cmd / Uninstall.cmd (package\install), which explain the certificate and ask before they change anything.
#                          Publish the thumbprint it prints in the README (Install) when the certificate is new.
#   .\build.ps1 -Register  registers out\layout instead, without a certificate. Needs Developer Mode, the proxy then runs from out\layout.
#   .\build.ps1 -Layout    only out\layout, the unsigned files of the package (what CI uploads).
#
# The certificate is made once in CurrentUser\My, its subject is the Publisher of package\AppxManifest.xml. Its key is what users trust:
# back it up (Export-PfxCertificate with a password, kept offline) and never commit or upload it. A new certificate (lost key, expired)
# means every user has to trust the new one with Install.cmd again.
# The version comes from the csproj.
# Needs the .NET 10 SDK, the Windows SDK (makeappx, signtool) and the C++ build tools of Visual Studio (NativeAOT).
# Run it with: powershell -ExecutionPolicy Bypass -File build.ps1

param(
    [string]$Configuration = "Release",
    [switch]$Register,
    [switch]$Layout,
    # the signature stays valid after the certificate expired, but only with a timestamp. Only sends the hash of the signature.
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$project = Join-Path $root "src\RGB.NET.DynamicLightingProxy"
$out = Join-Path $root "out"
$publish = Join-Path $out "publish"
$layoutDir = Join-Path $out "layout"
$release = Join-Path $out "release"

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

# the certificate of the releases: the one that's valid the longest
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { ($_.Subject -eq $publisher) -and $_.HasPrivateKey -and ($_.NotAfter -gt (Get-Date)) } |
        Sort-Object NotAfter -Descending | Select-Object -First 1
if ($null -eq $cert) {
    $cert = New-SelfSignedCertificate -Type Custom -Subject $publisher -KeyUsage DigitalSignature -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 `
        -NotAfter (Get-Date).AddYears(5) -FriendlyName "RGB.NET Dynamic Lighting Proxy (releases)" -CertStoreLocation Cert:\CurrentUser\My `
        -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
    Write-Warning "Made a new certificate ($($cert.Thumbprint)). Users have to trust it with Install.cmd again: put its thumbprint into the README and back up its key."
}

if (Test-Path $release) { Remove-Item $release -Recurse -Force }
New-Item -ItemType Directory -Force $release | Out-Null
$msix = Join-Path $release "RGB.NET.DynamicLightingProxy_$version.msix"
$cer = Join-Path $release "RGB.NET.DynamicLightingProxy.cer"

& $makeappx pack /o /d $layoutDir /p $msix
if ($LASTEXITCODE -ne 0) { throw "makeappx failed." }

if ($TimestampUrl) {
    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint /tr $TimestampUrl /td SHA256 $msix
}
else {
    Write-Warning "The package isn't timestamped, it can't be installed anymore once the certificate expired ($($cert.NotAfter))."
    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $msix
}
if ($LASTEXITCODE -ne 0) { throw "signtool failed." }

Export-Certificate -Cert $cert -FilePath $cer | Out-Null
Copy-Item (Join-Path $root "package\install\*") $release

$zip = Join-Path $out "RGB.NET.DynamicLightingProxy_$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $release "*") -DestinationPath $zip

Write-Host "Release $version`: $zip"
Write-Host "Certificate: $($cert.Subject), thumbprint $($cert.Thumbprint), valid until $($cert.NotAfter.ToString('yyyy-MM-dd'))"
