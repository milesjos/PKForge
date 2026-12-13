# Origin HeartGold data pack

Base stats and growth rates for Pokémon Origin HeartGold (an hg-engine hack of HeartGold),
read from the patched ROM by `tools/OriginTables/generate.py`. Embedded as
`originheartgold.<name>.json` by `PKForge.Engine.csproj`.

## Source pin

Origin HeartGold **v4.0.3** with the English patch **1.0.0-rc8** (game code `IPKJ`, ROM SHA-1
`a54a647599d59ed0060dfc4375c289d6e041318a`). The script refuses any other ROM. A newer
patch may change stats or move records, so each version gets regenerated and checked again.

- `a/0/0/2` personal data, 52-byte records: base stats at 0-5, growth rate at 0x13
- the ARM9's form table at 0x020FEDC0 (0x19F entries of species, personal record, form)

## Ids

- **Species**: the save's own species ids, which are the national ones (1-1025). Records
  1026-1440 are forms. The hack reworked many base stats (Pikachu is 40/60/50/60/50/110),
  so these tables replace PKHeX's for every stat PKForge computes.
- **Forms**: `species-form` (the form number the save stores) to the personal record that
  holds its stats. A form without an entry, such as Unown's letters, uses its species'
  record, as the game does.

## Files

- `species.json`: personal record → `{base[HP,Atk,Def,SpA,SpD,Spe], growth}`. `growth` is
  the game's growth rate index, which is PKHeX's `EXPGrowth`.
- `forms.json`: `species-form` → personal record

## Source

These tables are numbers extracted from the hack so PKForge can compute the stats its saves
store. The pin above reproduces the pack exactly. Credit goes to the hack's authors.
