<#
.SYNOPSIS
  Gives MonnyNotch permission to read Windows notifications.
  Run once. No administrator rights needed.
#>
$ErrorActionPreference = 'Stop'

$pkgDir   = Join-Path $PSScriptRoot 'pkg'
$manifest = Join-Path $pkgDir 'AppxManifest.xml'
$exeDir   = Join-Path $env:LOCALAPPDATA 'Programs\MonnyNotch'

Write-Host "Setting up Windows notification access for MonnyNotch..." -ForegroundColor Cyan

# Step 1: create or reuse a self-signed cert in CurrentUser\My
$certSubject = 'CN=MonnyNotch'
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $certSubject } | Select-Object -First 1
if (-not $cert) {
    Write-Host "Creating a signing certificate..." -ForegroundColor Yellow
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $certSubject `
        -KeyUsage DigitalSignature -FriendlyName "MonnyNotch" `
        -CertStoreLocation "Cert:\CurrentUser\My" `
        -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3","2.5.29.19={text}")
    Write-Host "Certificate created." -ForegroundColor Green
}

# Step 2: trust the cert in TrustedPeople (shows a Windows security dialog)
$trusted = Get-ChildItem Cert:\CurrentUser\TrustedPeople | Where-Object { $_.Subject -eq $certSubject } | Select-Object -First 1
if (-not $trusted) {
    Write-Host ""
    Write-Host "Windows will now ask you to trust this certificate." -ForegroundColor Yellow
    Write-Host "Click Yes to allow MonnyNotch to read your notifications." -ForegroundColor Yellow
    Write-Host ""
    $cer = Join-Path $env:TEMP 'MonnyNotch.cer'
    Export-Certificate -Cert $cert -FilePath $cer -Force | Out-Null
    Import-Certificate -FilePath $cer -CertStoreLocation 'Cert:\CurrentUser\TrustedPeople' | Out-Null
    Remove-Item $cer -Force -ErrorAction SilentlyContinue
    Write-Host "Certificate trusted." -ForegroundColor Green
}

# Step 3: sign the manifest using signtool (comes with Windows SDK) or certutil
$thumb = $cert.Thumbprint
$signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
if ($signtool) {
    & signtool.exe sign /fd SHA256 /sha1 $thumb $manifest | Out-Null
    Write-Host "Manifest signed." -ForegroundColor Green
} else {
    # Fallback: skip signing and attempt unsigned (developer mode must be on)
    Write-Host "signtool.exe not found. Attempting unsigned registration (requires Developer Mode)." -ForegroundColor Yellow
}

# Step 4: register the sparse package
# Try the simpler Add-AppxPackage route first (works without WinRT interop in PS)
try {
    Add-AppxPackage -Path $manifest -ExternalLocation $exeDir -ErrorAction Stop
    Write-Host "Sparse package registered." -ForegroundColor Green
} catch {
    # Fallback: WinRT PackageManager
    Write-Host "Add-AppxPackage failed, trying PackageManager WinRT API..." -ForegroundColor Yellow
    try {
        Add-Type -AssemblyName "Windows.Management.Deployment, ContentType=WindowsRuntime"
        $pm = [Windows.Management.Deployment.PackageManager]::new()
        $opts = [Windows.Management.Deployment.AddPackageOptions]::new()
        $opts.ExternalLocationUri = [Uri]::new($exeDir)
        $result = $pm.AddPackageByUriAsync([Uri]::new($manifest), $opts).GetAwaiter().GetResult()
        if ($result.Status -eq [Windows.Management.Deployment.DeploymentStatus]::Success) {
            Write-Host "Sparse package registered." -ForegroundColor Green
        } else {
            throw $result.ErrorText
        }
    } catch {
        Write-Warning "Package registration failed: $_"
        Write-Host "If you see 'certificate not trusted', re-run this script." -ForegroundColor Yellow
        exit 1
    }
}

Write-Host ""
Write-Host "Done! Restart MonnyNotch and it will ask for notification access." -ForegroundColor Green
Write-Host "Look for the notification permission prompt in the island." -ForegroundColor Cyan
