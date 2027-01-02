# Building Geko's Better Progression

The mod is made of two DLLs.

## Server mod

Requires the .NET 10 SDK.

    dotnet build user/mods/Gekos_BetterProgression/src -c Release

Output: `user/mods/Gekos_BetterProgression/src/bin/Release/GekosBetterProgression/GekosBetterProgression.dll`

### Dev mode

Debug builds (`-c Debug`) have a "Dev mode" switch in the settings page, to change the defaults (`config.json5`) and the presets that come with the mod. It changes the files in the source code, keeping their comments, and copies them to the installed mod.
"Edit texts" in dev mode changes what's written on the page. Tooltips are the comments of `config.json5`, names of options and everything else are in `texts.json5`. Those changes are saved right away, are in use without building again, and get shipped with the next build. In the code, texts are written as `<Say Id="..." />` or `Texts.Of("...")`.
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

Hooks call their listeners with `Hooks.Try` or `Hooks.Raise`, because an exception that gets back into the game interrupts whatever it was doing. Anything that depends on the game goes inside, such as `__instance.MovementContext._player`.

`Assets/skillsbutton.bundle` has only the + and - of its font left, which get replaced with the game's font anyway. Exporting it from Unity again brings the whole font back, 350 KB of it.

### Updating to a new version of the game

1. Update the package versions in `gekos_api.csproj` to match the game.
2. Build. Errors are things that got renamed or removed, and warnings that start with `SPT` are patches that the game would never run. Both should only show up in `Game/`.
3. Fix the hook so that it reports the same thing as before. The features that use it don't have to change.
4. Start the game and look for `Geko's Better Progression` in `BepInEx/LogOutput.log`. Hooks that need each other are enabled together, and if one of them fails the feature stays off and the log says which one it was. Everything else keeps working.

A build without warnings only proves that the hooks run, not that the game still does the same around them. These are the ones that rely on it the most:

- `Game/Skills/LevelHooks.cs`: which methods need the level with or without skill points.
- `InertiaHook` in `Game/MovementHooks.cs`: that `BaseInertiaLimits` is only used to calculate inertia.
- `SpeedGainHook` and `SpeedLimiterHook` in `Game/MovementHooks.cs`: that the speed is calculated once per level change, and that the limiter works out the highest allowed speed on its own.
- `ItemOptionsHook` in `Game/ItemMenuHooks.cs`: that `ItemUiContext.UnpackItem` works with items that aren't crates.
- `SpeedCalculation` in `Game/MovementHooks.cs`: that speed comes from the level of Strength and is calculated in those three methods.
- `Game/Modifiers/`: the layout of the Modifiers tab and of the character creation screen, where the bars of the shop, the prestige theme page and the notes on the cards are added.
- `Game/SearchHook.cs`: that searching still goes through the same steps, this replaces the waits between them with its own.
- `Game/SoundHooks.cs`: that the sounds of the player's steps only matter for the speakers, and that bots still have a hearing range of 1.
- `QuickThrowHook` in `Game/GrenadeHooks.cs`: that the grenade key still ends up in `Player.SetItemInHands`, and that the callback it uses does nothing.
- `GrenadeSpeed` in `Game/GrenadeHooks.cs`: that `Spawn` of the two grenade controllers still gets the speed of the animations. The one they are based on never gets reached.
- Helpers that extend the game's own classes, such as `Player.AddHealth`: if the game adds a method with the same name and parameters, then that one gets called instead without any warning.
- `SkillBonusMultipliers.cs`: which bonuses the game subtracts from 1. Those can't go past 100%.
- `AthleticsSkill.cs`: that the game still doesn't use the skill and bonus IDs that Athletics takes over. They are also in `AthleticsChanges.cs` on the server.
- `SkillImprovements.cs`: same as above for the improved skills. Their texts are in `SkillTexts.cs` on the server.

## Loading and other mods

`Loading/ChangeSteps.cs` on the server has everything the mod changes, in order, and when each part happens. To add a change put it there instead of making a new loader. A part that fails doesn't stop the others, and things that other mods add later get changed at the end without touching anything twice.

- `Loading/SvmChanges.cs` compares the data from before and after SVM, so it knows what SVM changed without a list of its options.
- `Loading/KnownMods.cs` tells which of the mods in "Other mods" are installed, by their ID.
- `SkillPoints/AllocatedPoints.cs` makes skill points count for what the server calculates. The client sends them, and they're saved in the profile.
- `Changes/ServerBonuses.cs` has the skill bonuses that the server calculates, and keeps them from going past 100%.

## Season modifiers and Seasonal Character

The modifiers and the shop only work with the Seasonal Character mod, which has no API for other mods. `Seasons/SeasonalCharacterMod.cs` on the server and `Features/Modifiers/SeasonalCharacterClient.cs` in the client are the only code that knows how it works inside, and they find everything by name when the game starts. If an update renames something, the feature turns itself off and the log says what's missing. Neither DLL needs the mod to build.

## Seasonal events

Events are turned on by SPT's own code. `Events/DataSnapshot.cs` remembers the data they change and puts it back, so an event added by SPT or by another mod works without changes here. Events of other mods are tested when the server starts, and the ones that can't be turned off again are left out and logged.

The weather season is picked on the same screen. `Events/SeasonMods.cs` looks at what the code of the other mods uses to find the ones that change the season. If there's one that isn't in `seasonModsToIgnore`, seasons can't be picked.

## Release archive

The zip is extracted straight into the SPT folder, so it has no top level folder:

    SPT_Runtime/user/mods/gekos-progression/
        GekosBetterProgression.dll
        config.json5            (from user/mods/Gekos_BetterProgression/src)
        advancedConfig.json5    (from user/mods/Gekos_BetterProgression/src)
        bundles.json            (from user/mods/Gekos_BetterProgression/src)
        bundles/                (from user/mods/Gekos_BetterProgression/src)
        presets/                (from user/mods/Gekos_BetterProgression/src, without Debugging.json5)
        images/                 (from user/mods/Gekos_BetterProgression/src)
        LICENSE
    BepInEx/plugins/gekos-progression/
        gekos_api.dll
        Assets/skillsbutton.bundle    (from Development/gekos_api)

The `GekosBetterProgression.staticwebassets.*.json` files that the build creates aren't needed, the settings page is all inside of the DLL.

Never add a `userConfig.json5` or a `userPresets` folder to the archive, they would replace the settings and presets of whoever installs it.
