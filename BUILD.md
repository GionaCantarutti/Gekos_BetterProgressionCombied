# Building Geko's Better Progression

The mod is made of two DLLs.

## Server mod

Requires the .NET 10 SDK.

    dotnet build user/mods/Gekos_BetterProgression/src -c Release

Output: `user/mods/Gekos_BetterProgression/src/bin/Release/GekosBetterProgression/GekosBetterProgression.dll`

## Client plugin

Requires the .NET SDK (9 or newer) and an SPT 4.1 install that has been started through the launcher at least once.

    dotnet build Development/gekos_api/gekos_api.csproj -c Release -p:SptPath=/path/to/SPT

Output: `Development/gekos_api/bin/Release/gekos_api.dll`

## Release archive

The zip is extracted straight into the SPT folder, so it has no top level folder:

    SPT_Runtime/user/mods/gekos-progression/
        GekosBetterProgression.dll
        config.json5            (from user/mods/Gekos_BetterProgression/src)
        advancedConfig.json5    (from user/mods/Gekos_BetterProgression/src)
        LICENSE
    BepInEx/plugins/gekos-progression/
        gekos_api.dll
        Assets/skillsbutton.bundle    (from Development/gekos_api)
