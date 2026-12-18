# Repository inventory and cleanup

Inventory of all 307 tracked files before this report was added. This is a file and build-dependency audit, not a proof that every line of code is necessary or that every feature works.

| Area | Files | Assessment |
| --- | ---: | --- |
| Root | 10 | Project file, WPF entry points, theme, NuGet configuration, README and license. |
| src | 53 | Application C# source moved from the root; included by the SDK project. |
| WebUI | 54 | Interface, styles, scripts, localizations and interface asset; retained. |
| Assets | 12 | App icons, original SVG and examples; the icon preview folder is a removable candidate. |
| Data | 1 | Public catalogue used by the build and runtime; retained. |
| ThirdParty | 45 | Dependency source, resources and notices; retained, subject to the existing licensing review. |
| tools | 123 | Packaging, native launcher, GarageProbe and 114 test scripts; retained. |
| docs | 9 | Guides, licensing review and release notes moved out of the root. |

## Cleanup decisions

- Moved 53 application source files into `src/`. WPF entry points and their code-behind remain beside the project file.
- Moved guides and release records into `docs/` and `docs/releases/`. Old internal release notes are kept as history.
- Updated the probe, documentation links and source packaging for the new paths.
- `Assets/Icon-preview-bold/HA-bold.svg` is byte-identical to `Assets/HorizonArchive.svg`; the preview folder contains six small comparison PNGs as well. No code references the folder. It can be removed after the owner decides whether to retain those design previews.
- The two GPL license-text files in `ThirdParty/` are byte-identical, but serve distinct dependency notice paths. Do not remove one merely because its bytes match.
- Tests and third-party files were not removed. Static searches do not establish that a file is dead: tests, dynamic paths, build tools and licensing can depend on files indirectly.

## Verification

The application and GarageProbe built successfully from the reorganized checkout. A generated source package contained the reorganized paths and built successfully; its probe passed the backup-consistency test. Catalogue localization, UI preference backup, and the in-memory startup-registration test passed. README and documentation local links were checked. Full GUI, all 114 test scripts and a published release package were not tested in this pass.
