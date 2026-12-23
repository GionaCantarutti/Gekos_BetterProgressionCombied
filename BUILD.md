# Building Geko's Better Progression

The mod is made of two DLLs.

## Server mod

Requires the .NET 10 SDK.

    dotnet build user/mods/Gekos_BetterProgression/src -c Release

Output: `user/mods/Gekos_BetterProgression/src/bin/Release/GekosBetterProgression/GekosBetterProgression.dll`

## Client plugin

Requires the .NET 10 SDK. The game and SPT assemblies come from the SP-Tushonka NuGet feed set up in `Development/gekos_api/nuget.config`, so no SPT install is needed.

    dotnet build Development/gekos_api/gekos_api.csproj -c Release

When the game client updates, update the package versions in `gekos_api.csproj` to match. The build warns about patches that the game would never run.

Output: `Development/gekos_api/bin/Release/gekos_api.dll`

## Release archive

The zip is extracted straight into the SPT folder, so it has no top level folder:

    SPT_Runtime/user/mods/gekos-progression/
        GekosBetterProgression.dll
        config.json5            (from user/mods/Gekos_BetterProgression/src)
        advancedConfig.json5    (from user/mods/Gekos_BetterProgression/src)
        presets/                (from user/mods/Gekos_BetterProgression/src)
        LICENSE
    BepInEx/plugins/gekos-progression/
        gekos_api.dll
        Assets/skillsbutton.bundle    (from Development/gekos_api)

The `GekosBetterProgression.staticwebassets.*.json` files that the build creates aren't needed, the settings page is all inside of the DLL.

Never add a `userConfig.json5` or a `userPresets` folder to the archive, they would replace the settings and presets of whoever installs it.
