param([Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$assets = Get-Content -LiteralPath (Join-Path $project 'obj\project.assets.json') -Raw | ConvertFrom-Json
$target = @($assets.targets.PSObject.Properties | Where-Object { $_.Name -match '/win-x64$' })
if ($target.Count -ne 1) { throw 'Expected one win-x64 dependency graph.' }
$packageRoots = @($assets.packageFolders.PSObject.Properties.Name)
$notices = Join-Path $Output 'licenses'
New-Item -ItemType Directory -Path $notices -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\LICENSE-GPL-3.0.txt') -Destination $notices
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\LICENSE-ForzaCryptoTool.txt') -Destination $notices
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\NOTICE.md') -Destination $notices
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\dependency-licenses') -Destination $notices -Recurse
$runtimeConfig = Join-Path $Output 'HorizonArchive.runtimeconfig.json'
if (Test-Path -LiteralPath (Join-Path $Output 'coreclr.dll') -PathType Leaf) {
    $runtime = Get-Content -LiteralPath $runtimeConfig -Raw | ConvertFrom-Json
    $included = @($runtime.runtimeOptions.includedFrameworks)
    foreach ($framework in @('Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App')) {
        $entries = @($included | Where-Object { $_.name -eq $framework })
        if ($entries.Count -ne 1 -or $entries[0].version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid included framework metadata: $framework" }
        $version = [string]$entries[0].version
        $id = ($framework + '.Runtime.win-x64').ToLowerInvariant()
        $pack = $null
        foreach ($base in $packageRoots) {
            $candidate = Join-Path (Join-Path $base $id) $version
            if (Test-Path -LiteralPath $candidate -PathType Container) { $pack = $candidate; break }
        }
        if (-not $pack) { throw "Runtime package not found for license collection: $id/$version" }
        $destination = Join-Path $notices ("$framework-runtime-$version")
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        $license = @(Get-ChildItem -LiteralPath $pack -File | Where-Object { $_.Name -match '^LICENSE(\.TXT)?$' })
        if ($license.Count -ne 1) { throw "Runtime license missing or ambiguous: $id/$version" }
        Copy-Item -LiteralPath $license[0].FullName -Destination $destination
        Get-ChildItem -LiteralPath $pack -File | Where-Object { $_.Name -match '^(THIRD-PARTY-NOTICES|ThirdPartyNotices)(\.TXT)?$' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $destination }
    }
}
$index = @('# Dependency metadata', '', 'NuGet metadata and any included license or notice files are reproduced in the matching folders.', 'License expressions link to SPDX-compatible terms through NuGet; individual packages may need additional attribution review.', '')
foreach ($entry in $target[0].Value.PSObject.Properties) {
    if ($entry.Value.type -ne 'package') { continue }
    $parts = $entry.Name -split '/', 2
    $folder = $null
    foreach ($base in $packageRoots) {
        $candidate = Join-Path (Join-Path $base $parts[0].ToLowerInvariant()) $parts[1].ToLowerInvariant()
        if (Test-Path -LiteralPath $candidate -PathType Container) { $folder = $candidate; break }
    }
    if (-not $folder) { throw "Package metadata unavailable: $($entry.Name)" }
    $nuspec = @(Get-ChildItem -LiteralPath $folder -Filter '*.nuspec' -File)
    if ($nuspec.Count -ne 1) { throw "Expected one nuspec for $($entry.Name)" }
    $destination = Join-Path $notices ($parts[0] + '-' + $parts[1])
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    Copy-Item -LiteralPath $nuspec[0].FullName -Destination $destination
    [xml]$spec = Get-Content -LiteralPath $nuspec[0].FullName -Raw
    $license = $spec.SelectSingleNode("//*[local-name()='metadata']/*[local-name()='license']")
    if (-not $license) { throw "License metadata missing: $($entry.Name)" }
    if ($license.type -eq 'file') {
        $licensePath = [IO.Path]::GetFullPath((Join-Path $folder $license.InnerText))
        $rootPath = [IO.Path]::GetFullPath($folder).TrimEnd('\') + '\'
        if (-not $licensePath.StartsWith($rootPath,[StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path -LiteralPath $licensePath -PathType Leaf)) { throw "Invalid license file: $($entry.Name)" }
        Copy-Item -LiteralPath $licensePath -Destination $destination -Force
    }
    Get-ChildItem -LiteralPath $folder -File | Where-Object { $_.Name -match '^(LICENSE|NOTICE)(\.|$)' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $destination -Force }
    $index += '- ' + $entry.Name + ': ' + $license.InnerText
}
Set-Content -LiteralPath (Join-Path $notices 'README.md') -Value $index -Encoding utf8

# Explicit source allowlist: never include profile data, caches, bin or obj.
$source = Join-Path $Output 'source'
$third = Join-Path $source 'ThirdParty\ForzaCryptoTool.Core'
New-Item -ItemType Directory -Path $third -Force | Out-Null
Get-ChildItem -LiteralPath $project -File | Where-Object { $_.Extension -in @('.cs','.csproj','.xaml') -or $_.Name -eq 'NuGet.Config' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $source }
Get-ChildItem -LiteralPath (Join-Path $project 'ThirdParty\ForzaCryptoTool.Core') -File | Where-Object { $_.Extension -in @('.cs','.csproj','.bin') } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $third }
Copy-Item -LiteralPath (Join-Path $project 'WebUI') -Destination $source -Recurse
Copy-Item -LiteralPath (Join-Path $project 'src') -Destination $source -Recurse
Copy-Item -LiteralPath (Join-Path $project 'docs') -Destination $source -Recurse
Copy-Item -LiteralPath (Join-Path $project 'docs\LOCALIZATION.md') -Destination (Join-Path $source 'docs')
Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination $source
Copy-Item -LiteralPath (Join-Path $project 'docs\USER-README.md') -Destination (Join-Path $source 'docs')
Copy-Item -LiteralPath (Join-Path $project 'LICENSE') -Destination $source
Copy-Item -LiteralPath (Join-Path $project 'docs\LICENSE-NOTICE.md') -Destination (Join-Path $source 'docs')
Copy-Item -LiteralPath (Join-Path $project 'docs\RELEASE-LICENSING-REVIEW.md') -Destination (Join-Path $source 'docs')
$sourceTools = Join-Path $source 'tools'; New-Item -ItemType Directory -Path $sourceTools -Force | Out-Null
foreach ($scriptName in @('publish-win-x64.ps1', 'package-notices.ps1')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $scriptName) -Destination $sourceTools
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'launcher') -Destination $sourceTools -Recurse
$testOutput = Join-Path $sourceTools 'tests'; New-Item -ItemType Directory -Path $testOutput -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -File | Where-Object { $_.Extension -in @('.js','.py','.ps1','.cmd','.c') } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $testOutput }
$probeOutput = Join-Path $sourceTools 'GarageProbe'; New-Item -ItemType Directory -Path $probeOutput -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'GarageProbe') -File | Where-Object { $_.Extension -in @('.cs','.csproj') } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $probeOutput }
[xml]$sourceMetadata = Get-Content -LiteralPath (Join-Path $project 'HorizonArchive.csproj') -Raw
$sourceVersion = [string]$sourceMetadata.Project.PropertyGroup.Version | Select-Object -First 1
$releaseNotes = Join-Path $project "docs\releases\RELEASE-$sourceVersion.md"
if (Test-Path -LiteralPath $releaseNotes -PathType Leaf) { Copy-Item -LiteralPath $releaseNotes -Destination (Join-Path $source 'docs\releases') }
$sourceData = Join-Path $source 'Data'; New-Item -ItemType Directory -Path $sourceData -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $project 'Assets') -Destination $source -Recurse
Copy-Item -LiteralPath (Join-Path $project 'Data\cars.public.json') -Destination $sourceData
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\LICENSE-GPL-3.0.txt') -Destination (Join-Path $source 'ThirdParty')
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\LICENSE-ForzaCryptoTool.txt') -Destination (Join-Path $source 'ThirdParty')
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\NOTICE.md') -Destination (Join-Path $source 'ThirdParty')
Copy-Item -LiteralPath (Join-Path $project 'ThirdParty\dependency-licenses') -Destination (Join-Path $source 'ThirdParty') -Recurse
$buildInstructions = @(
    '# Horizon Archive source',
    '',
    'Build on Windows with .NET SDK 10 and network access to the configured NuGet sources:',
    '',
    '    dotnet build HorizonArchive.csproj -c Release',
    '',
    'To publish and package a Windows x64 development build, install Visual C++ Build Tools and Windows SDK, then run in PowerShell:',
    '',
    '    ./tools/publish-win-x64.ps1',
    '    ./tools/publish-win-x64.ps1 -Deployment framework-dependent',
    '',
    'The default is self-contained; the second command requires .NET Desktop Runtime on the target. Both require WebView2 Runtime.',
    'The packaging script writes a versioned, deployment-specific directory and ZIP and refuses to overwrite existing output.',
    'Builds depend on the NuGet package versions resolved by restore; identical output bytes are not guaranteed.',
    '',
    'The game installation and player save are not included. The runtime catalog is Data/cars.public.json.',
    'Third-party notices are in ../licenses/ and ThirdParty/.'
)
Set-Content -LiteralPath (Join-Path $source 'docs\BUILD.md') -Value $buildInstructions -Encoding utf8
