# Horizon Archive source

Build on Windows with .NET SDK 10 and network access to the configured NuGet sources:

    dotnet build HorizonArchive.csproj -c Release

To publish and package a Windows x64 development build, install Visual C++ Build Tools and Windows SDK, then run in PowerShell:

    ./tools/publish-win-x64.ps1
    ./tools/publish-win-x64.ps1 -Deployment framework-dependent

The default is self-contained; the second command requires .NET Desktop Runtime on the target. Both require WebView2 Runtime.
The packaging script writes a versioned, deployment-specific directory and ZIP and refuses to overwrite existing output.
Builds depend on the NuGet package versions resolved by restore; identical output bytes are not guaranteed.

The game installation and player save are not included. The runtime catalog is Data/cars.public.json.
Third-party notices are in ../licenses/ and ThirdParty/.
