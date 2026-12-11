# Keep the Ubuntu distro running for the screenshots: WSL stops an instance once nothing runs in it. Run in
# the desktop session (app_test_ui) after every guest restart.
Start-Process -FilePath wsl.exe -ArgumentList '-d', 'Ubuntu', '-u', 'root', '--', 'sleep', 'infinity' -WindowStyle Hidden
Start-Sleep -Seconds 5
& wsl.exe --list --verbose 2>&1 | ForEach-Object { "$_" -replace "`0", '' }
