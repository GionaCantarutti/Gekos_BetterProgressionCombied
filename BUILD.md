# Building Geko's Better Progression

The mod is made of two DLLs.

## Server mod

Requires the .NET 10 SDK.

    dotnet build user/mods/Gekos_BetterProgression/src -c Release

Output: `user/mods/Gekos_BetterProgression/src/bin/Release/GekosBetterProgression/GekosBetterProgression.dll`

### Dev mode

Debug builds (`-c Debug`) have a "Dev mode" switch in the settings page, to change the defaults (`config.json5`) and the presets that come with the mod. It changes the files in the source code, keeping their comments, and copies them to the installed mod.
Release builds don't have it and never look for the source code. Always ship those.

## Client plugin

Requires the .NET 10 SDK. The game and SPT assemblies come from the SP-Tushonka NuGet feed set up in `Development/gekos_api/nuget.config`, so no SPT install is needed.

    dotnet build Development/gekos_api/gekos_api.csproj -c Release

Output: `Development/gekos_api/bin/Release/gekos_api.dll`

### How it's organised

- `Game/` is the only code that knows how the game works internally: every patch, and helpers for anything that depends on private fields, IDs or the layout of the UI. Hooks don't decide anything, they tell whoever is listening what happened or ask for a value.
- `Features/` is what the mod does. It reacts to the hooks and never patches anything.
- `Logic/` is maths and rules without any game types, so it can be compiled and tested on its own.
- `Helpers/` is for the config that comes from the server, assets and the F12 menu.

### Updating to a new version of the game

1. Update the package versions in `gekos_api.csproj` to match the game.
2. Build. Errors are things that got renamed or removed, and warnings that start with `SPT` are patches that the game would never run. Both should only show up in `Game/`.
3. Fix the hook so that it reports the same thing as before. The features that use it don't have to change.
4. Start the game and look for `Geko's Better Progression` in `BepInEx/LogOutput.log`. Hooks that need each other are enabled together, and if one of them fails the feature stays off and the log says which one it was. Everything else keeps working.

A build without warnings only proves that the hooks run, not that the game still does the same around them. These are the ones that rely on it the most:

- `Game/Skills/LevelHooks.cs`: which methods need the level with or without skill points.
- `InertiaHook` in `Game/MovementHooks.cs`: that `BaseInertiaLimits` is only used to calculate inertia.
- `SpeedGainHook` and `SpeedLimiterHook` in `Game/MovementHooks.cs`: that the speed is calculated once per level change, and that the limiter works out the highest allowed speed on its own.
- `SpeedCalculation` in `Game/MovementHooks.cs`: that speed comes from the level of Strength and is calculated in those three methods.
- `AthleticsSkill.cs`: that the game still doesn't use the skill and bonus IDs that Athletics takes over. They are also in `AthleticsChanges.cs` on the server.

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
