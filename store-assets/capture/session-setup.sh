# Once-per-session setup hook for windows-build-tools' vm/app-test/capture-locales.sh (sourced there,
# with the app_test_* helpers loaded). Turns WSL 2 on in the throwaway session (one dism call, one
# restart), installs WSL and the stock distros (wsl-distros.ps1), then the Windows App Runtime and the
# newest dev package built from this repo (.artifacts/windows-build, or CAPTURE_MSIX).
here="$(dirname "${BASH_SOURCE[0]}")"
msix="${CAPTURE_MSIX:-$(ls -t .artifacts/windows-build/*/artifacts/*-x64.msix | head -1)}"
log "package $(basename "$msix")"

app_test_ssh 'dism /online /enable-feature /featurename:VirtualMachinePlatform /featurename:Microsoft-Windows-Subsystem-Linux /all /norestart' >/dev/null || true
app_test_restart 15
log "WSL features on; desktop ready in $(wait_desktop 10)"

app_test_ssh 'if not exist C:\apptest\wsl mkdir C:\apptest\wsl'
app_test_ssh 'curl.exe -sSL -o C:\apptest\wsl\wsl.msi https://github.com/microsoft/WSL/releases/download/3.0.5/wsl.3.0.5.0.x64.msi'
app_test_put "$here/wsl-distros.ps1"
# The flyout's memory card shows this limit, so a run with WSL's default (half the guest's memory)
# must stop here, not produce a set that reads "of 4 GB".
wsl_out="$(app_test_ps 'C:\apptest\wsl-distros.ps1' | tr -d '\r')"
echo "$wsl_out"
grep -q '^\.wslconfig: memory=2GB processors=2$' <<<"$wsl_out" || { log "the .wslconfig limit was not written"; return 1; }
if grep -q 'Invalid' <<<"$wsl_out"; then
    log "WSL rejected the .wslconfig"
    return 1
fi

app_test_put_runtime
app_test_put "$msix" app.msix
app_test_run '& C:\apptest\install-package.ps1 -Msix C:\apptest\app.msix' | tr -d '\r' | tail -2
app_test_put "$here/keep-ubuntu.ps1"
app_test_put "$here/shots.ps1"
