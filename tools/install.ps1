# Installs Prayer Times for the current user. No administrator rights needed.
#   .\tools\install.ps1            tray app and desktop widget
#   .\tools\install.ps1 -Widgets   also the Win+W widget (requires Developer Mode)
param([switch]$Widgets)
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$target = Join-Path $env:LOCALAPPDATA 'Programs\PrayerTimes'
$platform = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'ARM64' } else { 'x64' }
$dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'

if ($Widgets) {
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
    $enabled = (Get-ItemProperty $key -ErrorAction SilentlyContinue).AllowDevelopmentWithoutDevLicense
    if ($enabled -ne 1) {
        throw 'Turn on Developer Mode first: Settings > System > For developers.'
    }
}

Get-Process PrayerTimes -ErrorAction SilentlyContinue | Stop-Process -Force
Get-AppxPackage -Name PrayerTimes | Remove-AppxPackage

$arguments = @('build', "$root\src\Adhan.App", '-c', 'Release', "-p:Platform=$platform")
if (-not $Widgets) { $arguments += '-p:WindowsPackageType=None' }
# A previous build of the other kind would leave stale files behind.
Remove-Item "$root\src\Adhan.App\bin", "$root\src\Adhan.App\obj" -Recurse -Force -ErrorAction SilentlyContinue
& $dotnet @arguments
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$output = (Get-ChildItem "$root\src\Adhan.App\bin" -Recurse -Filter PrayerTimes.exe | Select-Object -First 1).DirectoryName
if (Test-Path $target) { Remove-Item $target -Recurse -Force }
Copy-Item $output $target -Recurse

$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'Prayer Times.lnk'
if ($Widgets) {
    # The package brings its own Start menu entry.
    Remove-Item $shortcutPath -ErrorAction SilentlyContinue
    Add-AppxPackage -Register (Join-Path $target 'AppxManifest.xml')
    # The widget service caches providers; restarted so the new one shows up.
    Get-Process Widgets, WidgetService -ErrorAction SilentlyContinue | Stop-Process -Force
    $family = (Get-AppxPackage -Name PrayerTimes).PackageFamilyName
    Start-Process "shell:AppsFolder\$family!App"
    Write-Host 'Installed. Press Win+W and add the Prayer Times widget.'
}
else {
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)
    $shortcut.TargetPath = Join-Path $target 'PrayerTimes.exe'
    $shortcut.Save()
    Start-Process $shortcut.TargetPath
    Write-Host 'Installed. Find Prayer Times in the Start menu and the notification area.'
}
