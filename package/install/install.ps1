# Installs the RGB.NET Dynamic Lighting Proxy, or removes it with -Uninstall. Install.cmd and Uninstall.cmd start it.
#
# The package is signed with a self-signed certificate, Windows only installs it once the certificate is trusted. The script explains what
# that means and asks before it changes anything. It runs as the user, only adding or removing the certificate asks for administrator
# rights, so the app is installed for the user and not for the administrator account.
# ASCII only: Windows PowerShell reads scripts without a BOM in the codepage of the system.

param(
    [switch]$Uninstall
)

$ErrorActionPreference = "Stop"

$packageName = "RGBNET.DynamicLightingProxy"
$appId = "Proxy"
$appName = "RGB.NET Dynamic Lighting Proxy"
$defaultSubject = "CN=RGB.NET Dynamic Lighting Proxy"
$trustedPeople = "Cert:\LocalMachine\TrustedPeople"

function Confirm-Step([string]$question) {
    Write-Host ""
    $answer = Read-Host "$question"
    return "$answer".Trim()
}

# runs a command as administrator (Windows asks for it), false if that was declined or the command failed
function Invoke-Elevated([string]$command) {
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes("`$ErrorActionPreference = 'Stop'; $command"))
    try {
        $process = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile -NonInteractive -EncodedCommand $encoded"
    }
    catch {
        return $false
    }

    return $process.ExitCode -eq 0
}

function Get-OnlyFile([string]$filter, [string]$what) {
    $files = @(Get-ChildItem -Path $PSScriptRoot -Filter $filter -File)
    if ($files.Count -ne 1) { throw "Expected exactly one $what ($filter) next to the script, found $($files.Count). Extract the whole zip into an empty folder." }
    return $files[0]
}

function Install-Proxy {
    $msix = Get-OnlyFile "*.msix" "app package"
    $cerFile = Get-OnlyFile "*.cer" "certificate"
    $certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($cerFile.FullName)

    # the certificate that's trusted has to be the one the package is signed with
    $signer = (Get-AuthenticodeSignature -FilePath $msix.FullName).SignerCertificate
    if (($null -eq $signer) -or ($signer.Thumbprint -ne $certificate.Thumbprint)) {
        throw "$($msix.Name) isn't signed with $($cerFile.Name). The files don't belong together, download the zip again from the project."
    }

    $isTrusted = Test-Path (Join-Path $trustedPeople $certificate.Thumbprint)

    Write-Host ""
    Write-Host "$appName - installation"
    Write-Host "==============================================="
    Write-Host ""
    Write-Host "  Package:     $($msix.Name)"
    Write-Host "  Certificate: $($certificate.Subject)"
    Write-Host "  Thumbprint:  $($certificate.Thumbprint)"
    Write-Host "  Valid until: $($certificate.NotAfter.ToString('yyyy-MM-dd'))"
    Write-Host ""

    if (-not $isTrusted) {
        Write-Host "Windows only installs app packages that are signed with a certificate it trusts. Certificates that"
        Write-Host "Windows trusts on its own cost money every year, so this app is signed with a certificate of its own"
        Write-Host "(self-signed) instead. Before Windows installs the app, this computer has to trust that certificate."
        Write-Host ""
        Write-Host "What this script does:"
        Write-Host "  1. It adds the certificate above to 'Trusted People' of this computer. That needs administrator"
        Write-Host "     rights, Windows asks for them."
        Write-Host "  2. It installs the app for you and starts it. The app starts with Windows from then on, you can"
        Write-Host "     switch that off in its menu."
        Write-Host ""
        Write-Host "What trusting the certificate means:" -ForegroundColor Yellow
        Write-Host "  - Windows accepts every app package signed with this certificate as trustworthy, for all users of"
        Write-Host "    this computer. Such an app runs with your rights, like any other program you install."
        Write-Host "  - Only the developer has the private key that signs these packages. If it were ever stolen,"
        Write-Host "    someone could sign a harmful package that Windows accepts. You would still have to open and"
        Write-Host "    install such a package yourself."
        Write-Host "  - The certificate can only sign program code. It isn't added as a root certificate, so it can't"
        Write-Host "    vouch for websites or for other certificates."
        Write-Host "  - It stays trusted until you remove it. Uninstall.cmd removes the app and the certificate."
        Write-Host ""
        Write-Host "Only continue if you trust the developer of this app and the place you downloaded it from." -ForegroundColor Yellow
        Write-Host "Check that the thumbprint above is the same as the one in the Install section of the project's"
        Write-Host "README. If it isn't, stop: the files were changed."
    }
    else {
        Write-Host "This computer trusts the certificate already, from an earlier installation. Uninstall.cmd removes"
        Write-Host "the app and the certificate."
    }

    $question = if ($isTrusted) { "Type 'yes' to install the app (anything else cancels)" } else { "Type 'yes' to trust the certificate and install the app (anything else cancels)" }
    if ((Confirm-Step $question) -ne "yes") {
        Write-Host "Cancelled, nothing was changed."
        return
    }

    if (-not $isTrusted) {
        # the bytes shown above, not the file, which could be swapped in the meantime
        $bytes = [Convert]::ToBase64String($certificate.RawData)
        $command = "`$c = [Security.Cryptography.X509Certificates.X509Certificate2]::new([Convert]::FromBase64String('$bytes')); " +
                   "`$s = [Security.Cryptography.X509Certificates.X509Store]::new('TrustedPeople', 'LocalMachine'); " +
                   "`$s.Open('ReadWrite'); `$s.Add(`$c); `$s.Close()"
        Write-Host "Adding the certificate, Windows asks for administrator rights..."
        if (-not (Invoke-Elevated $command) -or -not (Test-Path (Join-Path $trustedPeople $certificate.Thumbprint))) {
            throw "The certificate wasn't added (the administrator rights were declined or it failed). Nothing was installed."
        }
    }

    Write-Host "Installing $($msix.Name)..."
    Add-AppxPackage -Path $msix.FullName -ForceApplicationShutdown

    $installed = Get-AppxPackage -Name $packageName | Where-Object { $_.Publisher -eq $certificate.Subject } | Select-Object -First 1
    if ($null -eq $installed) { throw "The app isn't installed after all." }

    # the first start also lets it start with Windows
    Start-Process "shell:AppsFolder\$($installed.PackageFamilyName)!$appId"

    Write-Host ""
    Write-Host "Installed $appName $($installed.Version), it runs now." -ForegroundColor Green
    Write-Host "Its icon is in the notification area of the taskbar (behind the arrow, if it's hidden)."
    Write-Host "Last step: pick 'RGB.NET' under Settings > Personalization > Dynamic Lighting > Background light control,"
    Write-Host "otherwise Windows doesn't show the colors apps send. The icon's menu opens these settings."
}

# the proxy runs in the background, it's closed before its package goes
function Stop-PackageProcesses($package) {
    $location = $package.InstallLocation
    if (-not $location) { return }

    Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($location, [StringComparison]::OrdinalIgnoreCase) } | Stop-Process -Force
}

function Uninstall-Proxy {
    $cerFiles = @(Get-ChildItem -Path $PSScriptRoot -Filter "*.cer" -File)
    $subject = if ($cerFiles.Count -eq 1) { [Security.Cryptography.X509Certificates.X509Certificate2]::new($cerFiles[0].FullName).Subject } else { $defaultSubject }

    $packages = @(Get-AppxPackage -Name $packageName)
    $certificates = @(Get-ChildItem $trustedPeople | Where-Object { $_.Subject -eq $subject })

    Write-Host ""
    Write-Host "$appName - removal"
    Write-Host "=========================================="
    Write-Host ""

    if (($packages.Count -eq 0) -and ($certificates.Count -eq 0)) {
        Write-Host "Neither the app nor its certificate is installed, nothing to remove."
        return
    }

    if ($packages.Count -gt 0) {
        Write-Host "The app, for your user:"
        foreach ($package in $packages) { Write-Host "  $($package.Name) $($package.Version) ($($package.Publisher))" }
    }

    if ($certificates.Count -gt 0) {
        Write-Host "The certificate in 'Trusted People' of this computer (needs administrator rights):"
        foreach ($certificate in $certificates) { Write-Host "  $($certificate.Subject), thumbprint $($certificate.Thumbprint)" }
        Write-Host ""
        Write-Host "If other users of this computer use the app too, keep the certificate: they need it for the app and"
        Write-Host "its updates. Without it Windows doesn't trust the packages signed with it anymore."
    }

    $question = if ($certificates.Count -gt 0) { "Type 'yes' to remove the app and the certificate, 'app' to remove only the app (anything else cancels)" } else { "Type 'yes' to remove the app (anything else cancels)" }
    $answer = Confirm-Step $question
    if (($answer -ne "yes") -and (($answer -ne "app") -or ($certificates.Count -eq 0))) {
        Write-Host "Cancelled, nothing was changed."
        return
    }

    foreach ($package in $packages) {
        Write-Host "Removing $($package.Name) $($package.Version)..."
        Stop-PackageProcesses $package
        Remove-AppxPackage -Package $package.PackageFullName
    }

    if (($answer -eq "yes") -and ($certificates.Count -gt 0)) {
        $escaped = $subject.Replace("'", "''")
        $command = "Get-ChildItem '$trustedPeople' | Where-Object { `$_.Subject -eq '$escaped' } | Remove-Item"
        Write-Host "Removing the certificate, Windows asks for administrator rights..."
        if (-not (Invoke-Elevated $command) -or (@(Get-ChildItem $trustedPeople | Where-Object { $_.Subject -eq $subject }).Count -gt 0)) {
            throw "The certificate wasn't removed (the administrator rights were declined or it failed). Remove it with certlm.msc > Trusted People > Certificates."
        }
    }

    Write-Host ""
    Write-Host "Removed." -ForegroundColor Green
}

try {
    if ($Uninstall) { Uninstall-Proxy } else { Install-Proxy }
}
catch {
    Write-Host ""
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
