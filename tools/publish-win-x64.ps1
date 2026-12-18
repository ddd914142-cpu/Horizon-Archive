param(
    [string]$Dotnet = 'dotnet',
    [ValidateSet('self-contained', 'framework-dependent')]
    [string]$Deployment = 'self-contained'
)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
[xml]$metadata = Get-Content -LiteralPath (Join-Path $project 'HorizonArchive.csproj') -Raw
$version = [string]$metadata.Project.PropertyGroup.Version | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($version) -or $version -notmatch '^\d+\.\d+\.\d+(-[A-Za-z0-9.-]+)?$') { throw 'Invalid project version.' }
$output = Join-Path $project "bin\preview-$version-win-x64-$Deployment"
$archive = Join-Path $project "bin\HorizonArchive-$version-win-x64-$Deployment.zip"
if ((Test-Path -LiteralPath $output) -or (Test-Path -LiteralPath $archive)) { throw "Output already exists: $output or $archive" }
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio Build Tools with C++ and Windows SDK are required to build the launcher.' }
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ($LASTEXITCODE -ne 0 -or -not $vs) { throw 'Visual C++ Build Tools not found.' }
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
if (-not (Test-Path -LiteralPath $vcvars)) { throw 'vcvars64.bat not found.' }
$appOutput = Join-Path $output 'app'
$launcherBuild = Join-Path $project 'obj\launcher'
New-Item -ItemType Directory -Force -Path $launcherBuild | Out-Null
$selfContained = if ($Deployment -eq 'self-contained') { 'true' } else { 'false' }
& $Dotnet publish (Join-Path $project 'HorizonArchive.csproj') -c Release -r win-x64 --self-contained $selfContained -p:DebugType=none -p:DebugSymbols=false -p:PublishReferencesSymbols=false -p:PublishDocumentationFile=false -o $appOutput
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
foreach ($name in @('HorizonArchive.pdb', 'ForzaCryptoTool.Core.pdb', 'Microsoft.Web.WebView2.Core.xml', 'Microsoft.Web.WebView2.Wpf.xml', 'Microsoft.Web.WebView2.WinForms.xml')) {
    $file = Join-Path $appOutput $name
    if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file }
}
& (Join-Path $PSScriptRoot 'package-notices.ps1') -Output $appOutput
foreach ($directory in @('licenses', 'source')) { Move-Item -LiteralPath (Join-Path $appOutput $directory) -Destination (Join-Path $output $directory) }
$launcherScript = Join-Path $PSScriptRoot 'launcher\build.cmd'
$launcherOutput = Join-Path $output 'HorizonArchive.exe'
$command = '""{0}" "{1}" "{2}" "{3}""' -f $launcherScript, $vcvars, $launcherBuild, $launcherOutput
$buildProcess = Start-Process -FilePath $env:ComSpec -ArgumentList @('/d', '/s', '/c', $command) -WorkingDirectory $project -WindowStyle Hidden -PassThru
$buildProcess.WaitForExit()
if ($buildProcess.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $launcherOutput -PathType Leaf)) { throw 'Native launcher build failed.' }
Copy-Item -LiteralPath (Join-Path $project 'docs\USER-README.md') -Destination (Join-Path $output 'README.md')
Copy-Item -LiteralPath (Join-Path $project 'LICENSE') -Destination (Join-Path $output 'LICENSE')
Copy-Item -LiteralPath (Join-Path $project 'docs\LICENSE-NOTICE.md') -Destination (Join-Path $output 'LICENSE-NOTICE.md')
Copy-Item -LiteralPath (Join-Path $project 'docs\RELEASE-LICENSING-REVIEW.md') -Destination (Join-Path $output 'RELEASE-LICENSING-REVIEW.md')
$notes = Join-Path $project "docs\releases\RELEASE-$version.md"
if (Test-Path -LiteralPath $notes) { Copy-Item -LiteralPath $notes -Destination (Join-Path $output "RELEASE-$version.md") }
Compress-Archive -Path (Join-Path $output '*') -DestinationPath $archive
Write-Host "Published: $output"
Write-Host "Archive: $archive"
