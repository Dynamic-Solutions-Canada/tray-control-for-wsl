<#
Set up WSL 2 for the Store captures, in the capture session (ASCII only, for Windows PowerShell 5.1).

Installs WSL from its GitHub MSI (already copied to C:\apptest\wsl\wsl.msi), limits WSL's VM in
.wslconfig before the first import (the flyout's memory card shows that limit: 2 GB reads about half
full, 1 GB read full), imports stock Debian and Ubuntu as WSL 2 under C:\WSL, makes Ubuntu the default
and leaves Debian stopped, the state shots.ps1 expects. Run over SSH (app_test_ps) after Virtual
Machine Platform and the WSL feature are enabled and the guest has restarted. Safe to re-run.
#>
param(
    [string]$Memory = '2GB',
    [int]$Processors = 2
)
$ProgressPreference = 'SilentlyContinue'
if ($Memory -notmatch '^\d+(MB|GB)$') { throw "Memory must be a size such as 2GB, not '$Memory'" }

# wsl.exe writes UTF-16; drop the NULs so the output reads as text over SSH.
function Clean($lines) { $lines | ForEach-Object { "$_" -replace "`0", '' } }

# Download one distro image into C:\apptest\wsl unless a complete copy is already there.
function Get-DistroImage([string]$Name, [string]$Url) {
    $file = "C:\apptest\wsl\$Name.wsl"
    if (-not (Test-Path $file) -or (Get-Item $file).Length -lt 1000000) {
        & curl.exe -sSL -o $file $Url
    }
    if ((Get-Item $file).Length -lt 1000000) {
        throw "$Name image download failed ($((Get-Item $file).Length) bytes from $Url)"
    }
    $file
}

# Import one distro as WSL 2 under C:\WSL\<name>, unless it is already registered.
function Import-Distro([string]$Name, [string]$File) {
    $registered = Clean (& wsl.exe --list --quiet 2>&1)
    if ($registered -contains $Name) { return }
    New-Item -ItemType Directory -Force "C:\WSL\$Name" | Out-Null
    Clean (& wsl.exe --import $Name "C:\WSL\$Name" $File --version 2 2>&1)
    "import $Name exit $LASTEXITCODE"
}

if (-not (Test-Path 'C:\Program Files\WSL\wsl.exe')) {
    $p = Start-Process msiexec.exe -ArgumentList '/i', 'C:\apptest\wsl\wsl.msi', '/qn', '/norestart', '/l*v', 'C:\apptest\wsl\install.log' -Wait -PassThru
    "msiexec exit $($p.ExitCode)"
}

# The SSH account's profile is the one wsl.exe reads .wslconfig from, and the desktop user's too.
"[wsl2]`nmemory=$Memory`nprocessors=$Processors`n" | Set-Content -Encoding ascii "$env:USERPROFILE\.wslconfig"
".wslconfig: memory=$Memory processors=$Processors"

$debian = Get-DistroImage 'Debian' 'https://salsa.debian.org/debian/WSL/-/jobs/9606244/artifacts/raw/Debian_WSL_AMD64_v1.26.0.0.wsl'
$ubuntu = Get-DistroImage 'Ubuntu' 'https://releases.ubuntu.com/26.04.1/ubuntu-26.04.1-wsl-amd64.wsl'
Import-Distro 'Debian' $debian
Import-Distro 'Ubuntu' $ubuntu
Clean (& wsl.exe --set-default Ubuntu 2>&1) | Out-Null
Clean (& wsl.exe --terminate Debian 2>&1) | Out-Null
Clean (& wsl.exe --list --verbose 2>&1)
