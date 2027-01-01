namespace MapInfo;

public sealed class TabletRule {
    public string Name = "";
    public string Mod = "";
    public int Minimum = 1;
    public int Points = 1;

    public TabletRule() { }
    public TabletRule(string name, string mod, int minimum, int points) {
        Name = name;
        Mod = mod;
        Minimum = minimum;
        Points = points;
    }
}

public sealed class TabletStrategy {
    public string Name = "";
    public string Description = "";
    public int GoodScore = 2;
    public int GreatScore = 3;
    public bool GreatRequiresGrandExpeditionRolls;
    public List<TabletRule> Rules = [];

    public TabletStrategy() { }
    private TabletStrategy(string name, string description, params TabletRule[] rules) {
        Name = name;
        Description = description;
        Rules = [.. rules];
    }

    private static TabletRule R(string label, string mod, int minimum = 1, int points = 1) =>
        new(label, "Tower" + mod, minimum, points);
    private static TabletRule Unique(string name, int points) => new(name, "Unique:" + name, 1, points);
    private static TabletRule[] Common() => [
        R("Additional map mod", "MapAdditionalModifier", 1, 2),
        R("Rogue Exile", "AdditionalExile", 1, 1),
        R("Item rarity %", "DroppedItemRarityIncrease", 8, 1),
        R("Monster effectiveness %", "MonsterEffectiveness", 10, 1),
        R("Rare monsters %", "RarePackIncrease", 20, 1),
        R("Monster rarity %", "MonsterRarityIncrease", 15, 1)
    ];
    private static TabletStrategy Make(string name, string description, params TabletRule[] specific) =>
        new(name, description, [.. Common(), .. specific]);
    private static TabletStrategy Expedition() {
        var strategy = Make("Expedition", "Grand Expedition: Irradiated tablets, extra map mod and reward bonuses.",
            R("Verisium remnant chance %", "ExpeditionChanceForVerisiumRemnant", 30, 2),
            R("Extra Runic modifier %", "Expedition2RunicModPassoverChance", 25, 2),
            R("Frozen Expedition boss", "ExpeditionFrozenBosses", 1, 2),
            R("Unique rare modifier", "MapAdditionalUniqueMonsterModifier", 1, 2),
            R("Runic markers %", "ExpeditionRunicMonsters", 1, 1));
        strategy.GreatScore = 4;
        strategy.GreatRequiresGrandExpeditionRolls = true;
        return strategy;
    }

    public static List<TabletStrategy> Defaults() => [
        Make("General", "Alch-and-go: useful generic bonuses on any tablet.",
            R("Pack size %", "PackSizeIncrease", 3, 1)),
        Make("Breach", "Breach: extra rare monsters, Hiveblood and Wombgifts.",
            Unique("Wraeclast Besieged", 2),
            new("Wraeclast: 5 extra rares", "UniqueBreachUnstableAdditionalRares", 5, 1),
            R("Extra Breach rares", "BreachAdditionalRares", 1, 1),
            R("Two Breach rares bonus", "BreachAdditionalRares", 2, 2),
            R("Hiveblood %", "BreachHivebloodQuantity", 1, 1),
            R("High Hiveblood %", "BreachHivebloodQuantity", 50, 1),
            R("Wombgifts %", "BreachWombgiftQuantity", 1, 1),
            R("High Wombgifts %", "BreachWombgiftQuantity", 50, 1),
            R("Rare Breach effectiveness %", "BreachRareMonsterPotency", 1, 1),
            R("Breach density %", "BreachMonsterQuantity", 1, 1)),
        Expedition(),
        Make("Abyss", "Abyss: Depths, pit effectiveness and rare monsters.",
            Unique("Unforeseen Consequences", 3),
            R("Abyssal Depths chance %", "AbyssDepthsChance", 1, 2),
            R("Effectiveness per pit %", "AbyssEffectivenessPerChasm", 1, 2),
            R("Four extra Abysses chance %", "Abyss4AdditionalChance", 1, 1),
            R("Abyssal modifiers chance %", "AbyssExtraModifiers", 1, 1)),
        Make("Delirium", "Delirium: combine splinters, mirrors, shards and boss chance.",
            Unique("Clear Skies", 2),
            R("Simulacrum splinters %", "DeliriumMonsterSplinterIncrease", 1, 2),
            R("Fracturing Mirrors %", "DeliriumDoodadsIncrease", 1, 2),
            R("Delirium boss chance %", "DeliriumBossChance", 1, 2),
            R("Mirror Shards %", "DeliriumAdditionalShardsChance", 1, 2)),
        Make("Ritual", "Ritual: extra rerolls and Omens, with tribute bonuses.",
            Unique("Freedom of Faith", 3),
            R("Additional Ritual rerolls", "RitualAdditionalReroll", 1, 2),
            R("Extra reroll high roll", "RitualAdditionalReroll", 2, 1),
            R("Omen chance %", "RitualOmenChance", 1, 2),
            R("Reduced deferral cost %", "RitualDeferCostIncrease", 1, 1),
            R("Reduced reroll cost %", "RitualRerollCostIncrease", 1, 1),
            R("Tribute %", "RitualTributeIncrease", 1, 1)),
        Make("Chests", "Chest-focused mapping: strongboxes and rare chests.",
            R("Additional Strongbox", "AdditionalStrongbox", 1, 2),
            R("Rare Chests", "RareChestCount", 1, 2),
            R("Buried Strongboxes", "ExpeditionBuriedStrongboxes", 1, 2),
            R("Vaal Beacon chest rarity %", "IncursionRareChestChance", 1, 1)),
        Make("Sustain", "Tablet farming and sustain: waystone quantity plus effectiveness.",
            R("Waystone quantity %", "MapDroppedMapsIncrease", 30, 2))
    ];
}

internal static class TabletScoring {
    internal static string Normalize(string name) {
        int end = name.Length;
        while (end > 0 && char.IsDigit(name[end - 1])) end--;
        return name[..end];
    }

    internal static int Score(TabletStrategy strategy, IReadOnlyDictionary<string, int> mods) {
        int score = 0;
        foreach (var rule in strategy.Rules) {
            if (rule.Points > 0 && mods.TryGetValue(rule.Mod, out var value) && value >= rule.Minimum)
                score += rule.Points;
        }
        return score;
    }

    internal static bool IsGreat(TabletStrategy strategy, IReadOnlyDictionary<string, int> mods, int score) {
        if (score < Math.Max(1, strategy.GreatScore)) return false;
        if (!strategy.GreatRequiresGrandExpeditionRolls) return true;
        if (!mods.TryGetValue("TowerMapAdditionalModifier", out var value) || value < 1) return false;
        string[] rewards = [
            "TowerMonsterEffectiveness", "TowerRarePackIncrease",
            "TowerMonsterRarityIncrease", "TowerDroppedItemRarityIncrease"
        ];
        return strategy.Rules.Count(rule => rewards.Contains(rule.Mod, StringComparer.OrdinalIgnoreCase) &&
            rule.Points > 0 && mods.TryGetValue(rule.Mod, out var roll) && roll >= rule.Minimum) >= 2;
    }

    internal static void AddNewUniqueRules(List<TabletStrategy> strategies) {
        var defaults = TabletStrategy.Defaults();
        foreach (var strategy in strategies) {
            var current = defaults.FirstOrDefault(d => d.Name == strategy.Name);
            if (current == null) continue;
            foreach (var rule in current.Rules.Where(r =>
                r.Mod.StartsWith("Unique:", StringComparison.Ordinal) ||
                r.Mod == "UniqueBreachUnstableAdditionalRares")) {
                if (!strategy.Rules.Any(r => r.Mod == rule.Mod)) strategy.Rules.Add(rule);
            }
        }
    }

    internal static void UpgradeGrandExpedition(List<TabletStrategy> strategies) {
        var saved = strategies.FirstOrDefault(s => s.Name == "Expedition");
        var current = TabletStrategy.Defaults().First(s => s.Name == "Expedition");
        if (saved == null) return;
        const string oldDescription = "Expedition monsters: Verisium remnants and Runic modifiers.";
        if (saved.Description == oldDescription) saved.Description = current.Description;
        bool unchanged = saved.GoodScore == 2 && saved.GreatScore == 3 &&
            saved.Rules.Count == current.Rules.Count &&
            saved.Rules.Zip(current.Rules).All(pair =>
                pair.First.Mod == pair.Second.Mod && pair.First.Minimum == pair.Second.Minimum &&
                pair.First.Points == pair.Second.Points);
        if (unchanged) {
            saved.GreatScore = current.GreatScore;
            saved.GreatRequiresGrandExpeditionRolls = current.GreatRequiresGrandExpeditionRolls;
        }
    }
}
