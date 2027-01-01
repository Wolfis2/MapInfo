# Waystone strategies

Choose a strategy in the on-screen Map Filter. Green is good and purple is
great; purple takes precedence. Select **Edit criteria**, then **Edit good**
or **Edit great**, to adjust the checked stats, minimums, or weights. Changes
are saved per strategy. **Reset this strategy** restores its two defaults;
**Custom presets** returns to the existing preset system without changing it.

The figures are starting points, not verified prices or profit predictions.
The general score normalizes the typical reward range of each useful modifier
to roughly ten points, giving different stats comparable influence; its
thresholds and all green cutoffs are estimates, not measured loot values.
Waystone drop chance contributes only to the optional Sustain strategy, not
general loot. An eight-mod waystone is not automatically safe or valuable.
The separate colours on the individual stat numbers still use the global
stat-colour settings.

Waystone text automatically shrinks to fit smaller item slots. It does not
grow beyond the normal size, so existing layouts remain unchanged when the
text already fits.

Purple targets below are based on particular guides, not universal rules.
The extra minimum-mod requirements are filter choices; they are not claims
that every guide requires them. The filter cannot assess the build's dangerous
mods, map tier, corruption, tablets, atlas, biome, or market prices unless a
tier minimum is explicitly enabled.

| Strategy | Purple starting target | Source |
| --- | --- | --- |
| General | Six mods and balanced score 40 | [Loot mechanics and typical waystone reward ranges](https://poexile.com/farming/loot/) |
| Breach | Six mods, 50 item rarity and 20 effectiveness | [High-investment rare-monster Breach](https://maxroll.gg/poe2/currency/breach-rare-monster-farming-strategy) |
| Expedition | Eight mods and 40 effectiveness | [Grand Expedition, hardest corrupted-city variant](https://exilesbase.com/blog/poe2-expedition-farm-1-0) |
| Abyss | Six mods and 67 monster rarity | [High-investment Abyss currency](https://maxroll.gg/poe2/currency/200-delirium-abyss-farming-strategy) |
| Delirium | Six mods and 67 monster rarity | [Delirium boss and mirror farming](https://exile.codex-wiki.com/guides/poe2-1-0-delirium-farming-is-insane-right-now-delirium-boss) |
| Ritual | Six mods and 20 pack size | [Budget Ritual](https://exile.codex-wiki.com/guides/poe-2-1-0-how-i-farm-tons-of-divines-with-ritual-every) |
| Chests | Six mods and 50 item rarity | [Budget Expedition chest farming](https://exile.codex-wiki.com/guides/poe-2-1-0-expedition-farm-budget-divines-for-casual-players) |
| Sustain | Six mods and 100 waystone drop chance | A configurable heuristic for replenishing waystones, not general rewards. |

The Expedition monster target is deliberately demanding; the guide also
describes a cheaper six-mod version. Breach, Abyss and Delirium targets are
likewise tied to specific setups. The plugin does not test whether their other
requirements are met. Hover a strategy button for a short description.

## Tablet strategies

Use **Tablet presets** at the top of the filter window; **Map presets** returns
to the independent waystone settings. Both selections remain active at the
same time. Tablet highlights use the same green and purple borders as maps.
They can be disabled separately. If another tablet-highlighting plugin is
enabled, its borders may overlap these.

The eight tablet categories match the map categories, but their settings and
scores are independent. Identified tablets earn points for each matching
explicit modifier or recognized unique tablet. Green starts at 2 points and
purple at 3 for most strategies; purple wins.
Use **Edit tablet criteria** to change score cutoffs, minimum rolls and points
per modifier. Set a modifier's points to zero to ignore it. Some modifiers have
an additional high-roll bonus, so both entries may score. Reset restores the
selected tablet strategy without changing the map strategy.

Generic modifiers are considered on *every* tablet type, including Irradiated:
an additional map modifier scores 2, while a Rogue Exile, item rarity, monster
effectiveness, rare monsters or monster rarity can add 1 each. For example,
an Irradiated tablet with an extra map modifier and a qualifying rarity roll
is purple. Mechanic-specific bonuses add points only when present; a preset
does not require a particular tablet type. This lets users combine different
tablets rather than assuming a fixed mix. Unidentified tablets and unlisted
unique effects are not rated.

For General, item rarity alone is one point, not enough for green. For
example, item rarity paired only with increased Essence chance is not
highlighted: Essence chance is situational and increases the existing chance
rather than guaranteeing an Essence. See the
[1.0 tablet modifier guide](https://ninthskygames.com/en/poe2/guides/poe2-tablet-guide).

The Expedition preset focuses on the Grand Expedition setup: three Irradiated
tablets. Purple requires at least 4 points, an additional map modifier and two
qualifying bonuses among monster effectiveness, rare monsters, monster rarity
and item rarity. Two of those bonuses without the extra map modifier are green
as a cheaper option. Turn off the extra purple requirement in **Edit criteria**
if using a different Expedition setup, such as Expedition-specific tablets.

Recognized uniques include Freedom of Faith (purple for Ritual), Unforeseen
Consequences (purple for Abyss), Wraeclast Besieged (green for Breach, purple
with five additional rare Breach monsters), and Clear Skies (green for
Delirium). Their points can be adjusted in the corresponding preset. Unique
tablet bonuses depend on the activity and may carry downsides or limited uses.

These are adjustable sorting heuristics, not prices or promises of profit:

| Tablet strategy | Notable extra modifiers |
| --- | --- |
| General | Pack size, plus the generic modifiers above |
| Breach | Two extra rare Breach monsters; Hiveblood and Wombgifts |
| Expedition | Additional Verisium remnants and Runic modifiers |
| Abyss | Abyssal Depths and effectiveness per closed pit |
| Delirium | Simulacrum splinters, Fracturing Mirrors, bosses and shards |
| Ritual | Additional rerolls, Omens and tribute bonuses |
| Chests | Rare chests, Strongboxes and Expedition Strongboxes |
| Sustain | Waystone quantity; useful for the separate tablet-farming strategy |

Sources: [Maxroll's 1.0 tablet farming and crafting guide](https://maxroll.gg/poe2/currency/tablet-farming-strategy),
[Breach rare-monster farming](https://maxroll.gg/poe2/currency/breach-rare-monster-farming-strategy),
[Abyss currency farming](https://maxroll.gg/poe2/currency/200-delirium-abyss-farming-strategy)
and [Exiles Base's tablet-farming guide](https://exilesbase.com/blog/poe2-tablet-farm-1-0),
[Grand Expedition setup](https://exilesbase.com/blog/poe2-expedition-farm-1-0),
and [Ritual tablet setups](https://conquestcapped.com/guides/path-of-exile-2/ritual-farming/).
The guides describe different setups: for example, the tablet-drop strategy
uses three Irradiated tablets with waystone quantity and monster effectiveness,
whereas the Breach strategy uses specific Breach tablets. Waystone quantity is
included in Sustain because that guide reports it scales tablet drops; it is
not weighted for general loot. A highlighted tablet is not necessarily right
for the rest of a build, Atlas, budget, or tablet combination.
