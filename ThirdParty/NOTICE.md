# Save reader notices

The small `forzacrypto` reader calls the FH6 profile and GameDB decryption
implementation from Forza Crypto Tool Core 4.0.0 by DVS-code. The core source,
including `Fh6Keys.bin`, is included in the release under
`source/ThirdParty/ForzaCryptoTool.Core/`; the GPL-3.0 license is under
`licenses/LICENSE-GPL-3.0.txt`. The upstream copyright and license notice is
`licenses/LICENSE-ForzaCryptoTool.txt`, from revision
`c987ceee4e4c267b55ea093977bd9a0141cc9a69` of
https://github.com/DVS-code/Forza-Crypto-Tool . At review time, 33 of the 34
local Core files matched that revision; `ForzaCryptoTool.Core.csproj` was
modified to add `InternalsVisibleTo` for the HorizonArchive assembly.

The FH6 `.str` format is also documented by Adrak2006's `strtool.py`:
https://github.com/Adrak2006/fh6-modding-tools/tree/main/herramientas
The current application's read-only parser is in `GarageMetadata.cs`.

`GameImages.cs` documents that its thumbnail-cache manifest layout is based on
the Forza Mod Tool `GarageThumbnailCache` implementation by HTTPJXRDN:
https://github.com/HTTPJXRDN/Forza-Mod-Tool
The exact upstream revision, extent of any copied material, and applicable
license for that material still require verification before public release.
