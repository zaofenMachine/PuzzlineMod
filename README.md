# PuzzlineMod

An experimental, unofficial BepInEx mod and card editor for **Puzzline**.

The project can inject user-defined cards at runtime, combine existing card
effects, edit the three left/right connection tabs, add localized text, and
place cards into selected built-in decks.

> This project is not affiliated with or endorsed by the developers or
> publisher of Puzzline. You must own and install the game yourself. No game
> executable, assembly, asset, or decompiled game source is distributed here.

## Current features

- JSON-based definitions for multiple custom cards.
- Visual Windows editor for names, descriptions, tabs, effects, effect order,
  target decks, and optional illustration templates.
- 179 selectable built-in card effects plus the custom `CodexDraw2Self` effect.
- Static warnings for effects that appear to depend on fixed card names,
  reference cards, field state, or interactive selection flows.
- Chinese and English card localization.

## Repository layout

- `src/Puzzline.MoreCards/` — BepInEx runtime plugin source.
- `tools/Puzzline.CardEditor/` — Windows card editor source and effect metadata.
- `analysis/` — project-authored inspection and catalog-generation scripts only.
- `docs/` — user documentation and reverse-engineering notes.
- `examples/` — example card configuration.

## Requirements

- A legally obtained Windows installation of Puzzline.
- BepInEx 5 x64 installed into your own game directory.
- .NET SDK 8 to build the editor.
- A .NET SDK capable of building `netstandard2.1` to build the plugin.

The plugin project defaults to finding the game in the ignored local directory
`Puzzline/`. You may instead pass the real game location during the build:

```powershell
dotnet build src/Puzzline.MoreCards/Puzzline.MoreCards.csproj `
  -c Release `
  -p:PuzzlineGameDir="F:\SteamLibrary\steamapps\common\Puzzline"
```

Build the editor with:

```powershell
dotnet publish tools/Puzzline.CardEditor/Puzzline.CardEditor.csproj `
  -c Release `
  -o artifacts/CardEditor
```

See [editor usage](docs/editor-usage.zh-CN.md) and the
[effect/timing reference](docs/effects-and-timings.zh-CN.md).

## Configuration

The plugin loads:

```text
BepInEx/config/puzzline-more-cards.json
```

Start from [`examples/puzzline-more-cards.example.json`](examples/puzzline-more-cards.example.json),
or use the visual editor. Configuration is loaded at process startup, so fully
restart Puzzline after saving changes.

## Multiplayer warning

Puzzline executes card logic on every participant. All players in a modded
match must use the same plugin build and byte-identical card configuration, or
the game can desynchronize. Automatic version/configuration negotiation has not
been implemented. Test new combinations offline first.

## Compatibility warning

Original effects are not guaranteed to be reusable building blocks. Some
inspect fixed card names, use reference-card fields, manipulate field state, or
open a specific choice UI. The editor shows detectable warnings but cannot
prove that an arbitrary combination is safe.

## License

No open-source license has been selected yet. Source is published for review,
but no redistribution or modification rights are granted until a license is
added.
