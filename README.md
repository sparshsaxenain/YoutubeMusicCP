# CPYTMusic

A PowerToys Command Palette extension for searching YouTube Music from Command Palette.

## What it does

- Adds a `YouTube Music Search` top-level command to Command Palette.
- Uses a `DynamicListPage` so the page reacts as you type into the palette search box.
- Fetches live search suggestions from YouTube Music's current web suggestion endpoint.
- Keeps the exact query as the first result so pressing `Enter` opens the browser immediately.
- Includes quick links for YouTube Music Home, Explore, and Library when no query has been entered yet.
- Packages as an MSIX Command Palette extension for both `x64` and `ARM64`.

## Project shape

This scaffold follows the current PowerToys Command Palette extension template structure:

- MSIX-packaged desktop extension project
- COM server entry point registered through `-RegisterProcessAsComServer`
- `CommandProvider` for the top-level command
- `DynamicListPage` for query-driven search actions

## Build

The project targets `.NET 9` and builds successfully with the installed `dotnet` SDK.

Debug builds tested locally:

```powershell
dotnet build CPYTMusic.sln -c Debug -p:Platform=x64 -nologo
dotnet build CPYTMusic.sln -c Debug -p:Platform=ARM64 -nologo
```

Release MSIX package builds:

```powershell
dotnet build CPYTMusic\CPYTMusic.csproj -c Release -p:Platform=x64 -p:GenerateAppxPackageOnBuild=true -p:AppxBundle=Never -p:UapAppxPackageBuildMode=SideloadOnly -p:AppxPackageDir=AppPackages\x64\ -nologo
dotnet build CPYTMusic\CPYTMusic.csproj -c Release -p:Platform=ARM64 -p:GenerateAppxPackageOnBuild=true -p:AppxBundle=Never -p:UapAppxPackageBuildMode=SideloadOnly -p:AppxPackageDir=AppPackages\ARM64\ -nologo
```

Current signed package outputs:

- `CPYTMusic\AppPackages\x64\CPYTMusic_0.2.0.0_x64_Test\CPYTMusic_0.2.0.0_x64.msix`
- `CPYTMusic\AppPackages\ARM64\CPYTMusic_0.2.0.0_arm64_Test\CPYTMusic_0.2.0.0_arm64.msix`

## Manual install

Before installing:

1. Enable `Developer Mode` in Windows Settings.
2. Enable `Sudo` in Windows Settings.
3. Open an elevated PowerShell window for the install commands below.

For a typical Windows x64 machine, run these commands in an elevated PowerShell window:

```powershell
Import-Certificate -FilePath 'E:\Codes\CPYTMusic\CPYTMusic\AppPackages\x64\CPYTMusic_0.2.0.0_x64_Test\CPYTMusic_0.2.0.0_x64.cer' -CertStoreLocation Cert:\LocalMachine\TrustedPeople
Import-Certificate -FilePath 'E:\Codes\CPYTMusic\CPYTMusic\AppPackages\x64\CPYTMusic_0.2.0.0_x64_Test\CPYTMusic_0.2.0.0_x64.cer' -CertStoreLocation Cert:\LocalMachine\Root
Add-AppxPackage -Path 'E:\Codes\CPYTMusic\CPYTMusic\AppPackages\x64\CPYTMusic_0.2.0.0_x64_Test\CPYTMusic_0.2.0.0_x64.msix' -ForceUpdateFromAnyVersion -ForceApplicationShutdown
```

For ARM64, use the matching files from:

- `CPYTMusic\AppPackages\ARM64\CPYTMusic_0.2.0.0_arm64_Test\`

After installation:

1. Open PowerToys Command Palette.
2. Run `reload`, or restart PowerToys.
3. Launch `YouTube Music Search`.
4. Start typing and press `Enter` on the first row to open the browser immediately.
5. You can disable `Developer Mode` and `Sudo` again in Windows Settings after the extension is installed.

## Notes

- The package version is currently `0.2.0.0`.
- The package is signed with the local development certificate included beside the generated `.msix`.
- `Get-AuthenticodeSignature` may report `.msix` files inconsistently in PowerShell; package verification was checked with Windows SDK `signtool verify`.

## References used

- PowerToys Command Palette docs:
  - https://learn.microsoft.com/windows/powertoys/command-palette/extensibility-overview
  - https://learn.microsoft.com/windows/powertoys/command-palette/adding-commands
  - https://learn.microsoft.com/windows/powertoys/command-palette/extension-samples
- PowerToys official extension template from the Microsoft PowerToys repository
- `ytmusicapi` search suggestion request shape, used as a reference for the live suggestion endpoint
- `Microsoft.CommandPalette.Extensions` NuGet package `0.9.260303001`
  - latest stable version listed on NuGet as of 2026-03-03

## Before publishing

- Replace the placeholder `Publisher` in `CPYTMusic/Package.appxmanifest`.
- Replace the local development certificate and resign the package with your own publisher identity.
- Update the app identity/version metadata as needed.
- If you want full branded tiles, replace the remaining template MSIX tile images in `CPYTMusic/Assets`.
