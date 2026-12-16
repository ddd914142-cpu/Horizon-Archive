param([Parameter(Mandatory=$true)][string]$Executable, [ValidateSet('ru','en')][string]$Language = 'ru', [switch]$CloseToTray)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:TEMP ('horizon-missing-webview-' + [guid]::NewGuid().ToString('N'))
$profile = Join-Path $root 'profile'
New-Item -ItemType Directory -Path $profile -Force | Out-Null
@{SchemaVersion=1;Language=$Language;CloseAction=$(if ($CloseToTray) { 'tray' } else { 'exit' })} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $profile 'settings.json') -Encoding UTF8
$env:HORIZON_ARCHIVE_DATA_DIR = $profile
# WebView2 documents this per-process override. It simulates an invalid runtime path;
# the system's actual Runtime is not removed or modified.
$env:WEBVIEW2_BROWSER_EXECUTABLE_FOLDER = Join-Path $root 'missing-runtime'
$app = Start-Process -FilePath $Executable -WindowStyle Normal -PassThru
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$rootElement = [System.Windows.Automation.AutomationElement]::RootElement
$condition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $app.Id)
$expected = if ($Language -eq 'ru') { 'Не удалось найти Microsoft Edge WebView2 Runtime' } else { 'Microsoft Edge WebView2 Runtime could not be found' }
$found = $false
for ($i=0; $i -lt 100; $i++) {
    Start-Sleep -Milliseconds 400
    $app.Refresh(); if ($app.HasExited) { throw 'Application exited before showing the error.' }
    foreach ($window in $rootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $condition)) {
        foreach ($element in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
            if ($element.Current.Name.Contains($expected) -and $element.Current.Name.Contains('https://developer.microsoft.com/microsoft-edge/webview2/')) { $found = $true; break }
        }
        if ($found) { break }
    }
    if ($found) { break }
}
if (!$found) { throw "Expected WebView2 error not found; test PID $($app.Id)." }
$button = if ($Language -eq 'ru') { 'Понятно' } else { 'OK' }
& (Join-Path $PSScriptRoot 'invoke-backup-dialog.ps1') $app.Id $button
if (!$app.WaitForExit(30000)) { throw "Application did not close after acknowledgement; test PID $($app.Id)." }
Write-Output "WebView2 override: $Language message and clean exit verified; isolated profile: $root"
