# Puzzline More Cards

Version 0.2 loads user-defined cards from:

`Puzzline/BepInEx/config/puzzline-more-cards.json`

Each enabled definition can set:

- a stable alphanumeric key and Chinese/English display text;
- three left tabs and three right tabs (`true` = `O`, `false` = `X`);
- one or more original effect IDs, evaluated using their original operation type,
  timing, order, and delegates;
- one or more target deck names;
- an optional original `templateCardId` whose illustration and reference-card
  links are cloned.

The plugin also registers `CodexDraw2Self`, an `OnPlay` effect that makes only
the player who played the card draw two cards.

## Limits

- Configuration is loaded at process startup; fully restart Puzzline after a save.
- Some original effects compare the card's original name or rely on `RefCard`,
  field state, or a particular UI selection flow. The editor flags statically
  detectable cases, but arbitrary combinations can still be incompatible.
- Every participant in an online match must have the same plugin version and
  byte-identical JSON configuration. Version negotiation is not implemented yet.
