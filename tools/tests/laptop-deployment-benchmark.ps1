param(
    [Parameter(Mandatory=$true)][ValidateSet('self-contained','framework-dependent')][string]$Deployment,
    [Parameter(Mandatory=$true)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [ValidateRange(60,1200)][int]$TimeoutSeconds = 600
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Join-Path $env:PUBLIC 'HorizonArchive-test-ed16e53ba51041fba05529c641106a55'
$output = Join-Path $root ("result-$Version-$Deployment.json")
$result = [ordered]@{deployment=$Deployment; timeoutSeconds=$TimeoutSeconds; ready=$false; error=$null; windowSeconds=$null; readySeconds=$null; rootWorkingSetMiB=$null; treeWorkingSetMiB=$null; screenshot=$null}
$app = $null; $socket = $null; $deadline = $null
function Capture-Screen {
    Add-Type -AssemblyName System.Windows.Forms; Add-Type -AssemblyName System.Drawing
    $bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds; $bitmap=[Drawing.Bitmap]::new($bounds.Width,$bounds.Height); $graphics=[Drawing.Graphics]::FromImage($bitmap)
    try { $graphics.CopyFromScreen($bounds.Location,[Drawing.Point]::Empty,$bounds.Size); $file=Join-Path $root ("screen-$Version-$Deployment.png"); $bitmap.Save($file,[Drawing.Imaging.ImageFormat]::Png); return $file } finally { $graphics.Dispose(); $bitmap.Dispose() }
}
try {
    $env:HORIZON_ARCHIVE_DATA_DIR = Join-Path $root ("profile-$Version-$Deployment")
    $env:DOTNET_ROOT = if ($Deployment -eq 'framework-dependent') { Join-Path $root 'runtime' } else { '' }
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=49301 --remote-allow-origins=*'
    $test = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,49301)
    try { $test.Start() } finally { $test.Stop() }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $app = Start-Process -FilePath (Join-Path $root "unpack-$Version-$Deployment\HorizonArchive.exe") -WindowStyle Normal -PassThru
    $target = $null
    while ($clock.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        Start-Sleep -Seconds 2
        $app.Refresh()
        if ($app.HasExited) { throw "Application exited before readiness: $($app.ExitCode)" }
        if ($null -eq $result.windowSeconds -and $app.MainWindowHandle -ne 0) { $result.windowSeconds = [math]::Round($clock.Elapsed.TotalSeconds,1) }
        try {
            $pages = Invoke-RestMethod -Uri 'http://127.0.0.1:49301/json' -TimeoutSec 2
            $target = $pages | Where-Object { $_.type -eq 'page' -and $_.url -like '*horizon-archive.localhost*' -and $_.webSocketDebuggerUrl } | Select-Object -First 1
            if ($target) { break }
        } catch { }
    }
    if (!$target) { throw "WebView page did not become available within $TimeoutSeconds seconds" }
    $socket = [Net.WebSockets.ClientWebSocket]::new()
    $remaining = [Math]::Max(1, $TimeoutSeconds - $clock.Elapsed.TotalSeconds)
    $deadline = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds($remaining))
    $socket.ConnectAsync([Uri]$target.webSocketDebuggerUrl,$deadline.Token).GetAwaiter().GetResult()
    $buffer = [byte[]]::new(32768); $id = 0
    while ($clock.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $id++
        $message = @{id=$id; method='Runtime.evaluate'; params=@{expression='document.querySelectorAll("#rows tr").length'; returnByValue=$true}} | ConvertTo-Json -Compress
        $bytes = [Text.Encoding]::UTF8.GetBytes($message)
        $socket.SendAsync([ArraySegment[byte]]::new($bytes),[Net.WebSockets.WebSocketMessageType]::Text,$true,$deadline.Token).GetAwaiter().GetResult()
        do {
            $data = [IO.MemoryStream]::new()
            do { $part=$socket.ReceiveAsync([ArraySegment[byte]]::new($buffer),$deadline.Token).GetAwaiter().GetResult(); $data.Write($buffer,0,$part.Count) } while (!$part.EndOfMessage)
            $response=[Text.Encoding]::UTF8.GetString($data.ToArray()) | ConvertFrom-Json; $data.Dispose()
        } while ($response.id -ne $id)
        if ($response.result.result.value -gt 0) { $result.ready=$true; $result.readySeconds=[math]::Round($clock.Elapsed.TotalSeconds,1); $result['rows']=$response.result.result.value; break }
        Start-Sleep -Seconds 2
    }
    if (!$result.ready) { throw "Catalogue did not render within $TimeoutSeconds seconds" }
    $app.Refresh(); $result.rootWorkingSetMiB = [math]::Round($app.WorkingSet64/1MB,1)
    try {
        $processes = @(Get-CimInstance Win32_Process)
        $ids = [Collections.Generic.HashSet[int]]::new(); [void]$ids.Add($app.Id)
        do { $changed=$false; foreach($p in $processes){if($ids.Contains([int]$p.ParentProcessId) -and $ids.Add([int]$p.ProcessId)){$changed=$true}} } while($changed)
        $sum=0; foreach($id2 in $ids){try{$sum+=(Get-Process -Id $id2 -ErrorAction Stop).WorkingSet64}catch{}}
        $result.treeWorkingSetMiB=[math]::Round($sum/1MB,1); $result['processCount']=$ids.Count
    } catch { $result['memoryError'] = $_.Exception.Message }
    try {
        $result.screenshot=Capture-Screen
    } catch { $result['screenshotError']=$_.Exception.Message }
} catch {
    $result.error=$_.Exception.Message
    if($app){try{$app.Refresh();if(!$app.HasExited){$result.rootWorkingSetMiB=[math]::Round($app.WorkingSet64/1MB,1)}}catch{}}
    try {$result.screenshot=Capture-Screen} catch {$result['screenshotError']=$_.Exception.Message}
}
finally {
    if($socket){$socket.Dispose()}
    if($deadline){$deadline.Dispose()}
    if($app){$app.Refresh();if(!$app.HasExited -and $app.MainWindowHandle -ne 0){[void]$app.CloseMainWindow()}}
    $result | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $output -Encoding UTF8
}
