param([Parameter(Mandatory=$true)][int]$TargetPid, [Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WindowIconProbe {
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
}
'@
$process=Get-Process -Id $TargetPid
$process.Refresh()
if($process.MainWindowHandle -eq 0){throw 'Window handle unavailable'}
$handle=[WindowIconProbe]::SendMessage($process.MainWindowHandle,0x7f,[IntPtr]1,[IntPtr]::Zero)
if($handle -eq [IntPtr]::Zero){throw 'Window icon unavailable'}
$icon=[System.Drawing.Icon]::FromHandle($handle)
$bitmap=$icon.ToBitmap()
try { $bitmap.Save($Output,[System.Drawing.Imaging.ImageFormat]::Png) } finally { $bitmap.Dispose(); $icon.Dispose() }
