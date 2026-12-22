<#
.SYNOPSIS
    Sign VIP-Sim.exe and its bundled native plug-ins for Windows distribution.

.DESCRIPTION
    Without a signature, SmartScreen shows "Windows protected your PC" on every download
    and the user has to click through "More info > Run anyway". For a tool distributed to
    study participants or sold, that is not acceptable -- most people stop at that screen.

    Signs every DLL and EXE in the build that is not already validly signed. Unity ships uWindowCapture and the
    MediaPipe natives as loose DLLs inside VIP-Sim_Data/Plugins; leaving those unsigned
    means the signed executable loads unsigned code, which some enterprise policies block
    outright even though the .exe itself verifies.

    Uses RFC 3161 timestamping. Without a timestamp the signature expires with the
    certificate and every previously shipped build stops validating; with one it stays
    valid after the certificate lapses.

.PARAMETER BuildDir
    Folder containing VIP-Sim.exe.

.PARAMETER Thumbprint
    SHA-1 thumbprint of a certificate in the Windows certificate store. Certificates issued
    since June 2023 are on a hardware token or in a cloud key store and cannot be exported as
    a .pfx; their driver puts them in this store. List them with
    Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert

.PARAMETER CertPath
    Path to a .pfx code-signing certificate, for certificates that still have one.

.PARAMETER CertPassword
    Password for the .pfx. Prompted for securely if omitted -- do not pass this on a
    command line you would rather not have in your shell history.

.EXAMPLE
    .\sign-windows.ps1 -BuildDir "C:\...\VIP-Sim-Windows-Build" -Thumbprint "0123456789ABCDEF0123456789ABCDEF01234567"

.EXAMPLE
    .\sign-windows.ps1 -BuildDir "C:\...\VIP-Sim-Windows-Build" -CertPath "C:\certs\vipsim.pfx"

.NOTES
    Requires signtool.exe from the Windows SDK.
    A certificate must be bought from a CA -- typically 200-400 USD/year. An EV
    certificate additionally carries instant SmartScreen reputation; a standard OV one
    accumulates reputation over time and downloads may still be warned about at first.
#>
[CmdletBinding(DefaultParameterSetName = "Store")]
param(
    [Parameter(Mandatory = $true)][string]$BuildDir,
    [Parameter(Mandatory = $true, ParameterSetName = "Store")][string]$Thumbprint,
    [Parameter(Mandatory = $true, ParameterSetName = "File")][string]$CertPath,
    [Parameter(ParameterSetName = "File")][SecureString]$CertPassword,
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"

$exe = Join-Path $BuildDir "VIP-Sim.exe"
if (-not (Test-Path $exe))   { throw "VIP-Sim.exe not found in $BuildDir" }
if ($CertPath -and -not (Test-Path $CertPath)) { throw "certificate not found: $CertPath" }

$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match "x64" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1 -ExpandProperty FullName
if (-not $signtool) { throw "signtool.exe not found. Install the Windows SDK (Signing Tools component)." }

if ($Thumbprint) {
    $certificate = @("/sha1", $Thumbprint)
    $name = "certificate $Thumbprint"
} else {
    if (-not $CertPassword) { $CertPassword = Read-Host "Certificate password" -AsSecureString }
    $certificate = @("/f", $CertPath, "/p", (New-Object PSCredential "pfx", $CertPassword).GetNetworkCredential().Password)
    $name = Split-Path $CertPath -Leaf
}

# Every DLL and EXE in the build that is not already validly signed. Plugins\ alone is not
# enough: an IL2CPP build keeps GameAssembly.dll and UnityPlayer.dll at the root, and an
# unsigned GameAssembly.dll is the one that carries all of VIP-Sim's own code. Files with a
# valid signature (Unity's own) are left alone. Executables go last so that verifying them
# also verifies a bundle whose dependencies are already signed.
$all = Get-ChildItem $BuildDir -Recurse -File -Include *.dll, *.exe
$targets = @($all | Where-Object { (Get-AuthenticodeSignature $_.FullName).Status -ne "Valid" } |
                    Sort-Object @{ Expression = { $_.Extension -eq ".exe" } }, FullName |
                    Select-Object -ExpandProperty FullName)

Write-Host "Signing $($targets.Count) file(s) with $name"
foreach ($t in $targets) {
    & $signtool sign @certificate /fd SHA256 /tr $TimestampUrl /td SHA256 /q $t
    if ($LASTEXITCODE -ne 0) { throw "signing failed: $t" }
}

Write-Host "Verifying"
& $signtool verify /pa /v $exe
if ($LASTEXITCODE -ne 0) { throw "verification failed" }

Write-Host ""
Write-Host "Done. $exe is signed and timestamped."
Write-Host "SmartScreen reputation builds over time on a standard certificate; an EV"
Write-Host "certificate carries it immediately."
