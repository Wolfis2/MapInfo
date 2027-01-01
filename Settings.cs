using DieselExileTools.Common;
using DieselExileTools.ExileCore2;
using ExileCore2.Shared.Attributes;
using ExileCore2.Shared.Interfaces;
using ExileCore2.Shared.Nodes;
using Newtonsoft.Json;
using SColor = System.Drawing.Color;

namespace MapInfo;

public class MapFilterSettings {
    public string Name;

    public bool Tier = false;
    public int Tier_Value = 0;

    public bool ModCount = false;
    public int ModCount_Value = 0;

    public bool Count = false;
    public int Count_Value = 0;

    public bool Weight = false;
    public int Weight_Value = 0;

    public bool ItemRarity = false;
    public int ItemRarity_Value = 0;
    public float ItemRarity_Weight = 1;

    public bool PackSize = false;
    public int PackSize_Value = 0;
    public float PackSize_Weight = 1;

    public bool MonsterRarity = false;
    public int MonsterRarity_Value = 0;
    public float MonsterRarity_Weight = 1;

    public bool MonsterEffectiveness = false;
    public int MonsterEffectiveness_Value = 0;
    public float MonsterEffectiveness_Weight = 1;

    public bool WaystoneDropChance = false;
    public int WaystoneDropChance_Value = 0;
    public float WaystoneDropChance_Weight = 1;

    [JsonConstructor]
    public MapFilterSettings(string name) {
        Name = name;
    }

}

public sealed class StrategyFilter {
    public string Name;
    public string Description;
    public MapFilterSettings Good;
    public MapFilterSettings Great;

    [JsonConstructor]
    public StrategyFilter(string name, string description, MapFilterSettings good, MapFilterSettings great) {
        Name = name;
        Description = description;
        Good = good;
        Great = great;
    }

    private static MapFilterSettings Threshold(string name, int mods, string stat, int value) {
        var filter = new MapFilterSettings(name) { ModCount = true, ModCount_Value = mods };
        switch (stat) {
            case "PackSize": filter.PackSize = true; filter.PackSize_Value = value; break;
            case "ItemRarity": filter.ItemRarity = true; filter.ItemRarity_Value = value; break;
            case "MonsterRarity": filter.MonsterRarity = true; filter.MonsterRarity_Value = value; break;
            case "MonsterEffectiveness": filter.MonsterEffectiveness = true; filter.MonsterEffectiveness_Value = value; break;
            case "WaystoneDropChance": filter.WaystoneDropChance = true; filter.WaystoneDropChance_Value = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(stat));
        }
        return filter;
    }

    private static MapFilterSettings General(int mods, int score) => new("General") {
        ModCount = true, ModCount_Value = mods,
        Weight = true, Weight_Value = score,
        PackSize = true, PackSize_Weight = 1.3f,
        ItemRarity = true, ItemRarity_Weight = 0.8f,
        MonsterRarity = true, MonsterRarity_Weight = 0.5f,
        MonsterEffectiveness = true, MonsterEffectiveness_Weight = 0.7f
    };

    public static List<StrategyFilter> Defaults() {
        var breachGood = Threshold("Breach good", 4, "ItemRarity", 25);
        breachGood.MonsterEffectiveness = true;
        breachGood.MonsterEffectiveness_Value = 13;
        breachGood.Count = true;
        breachGood.Count_Value = 1;
        var breachGreat = Threshold("Breach great", 6, "ItemRarity", 50);
        breachGreat.MonsterEffectiveness = true;
        breachGreat.MonsterEffectiveness_Value = 20;

        return [
            new("General", "Alch-and-go: balanced reward bonuses; no tier requirement.", General(4, 20), General(6, 40)),
            new("Breach", "Rare-monster Breach: the guide targets 50 item rarity and 20 effectiveness.", breachGood, breachGreat),
            new("Expedition", "High-end monster Expedition: the guide targets 8 mods and 40 effectiveness.", Threshold("Expedition good", 6, "MonsterEffectiveness", 26), Threshold("Expedition great", 8, "MonsterEffectiveness", 40)),
            new("Abyss", "Abyss currency farming: the guide targets 67 monster rarity.", Threshold("Abyss good", 4, "MonsterRarity", 36), Threshold("Abyss great", 6, "MonsterRarity", 67)),
            new("Delirium", "Delirium boss and mirror farming: the guide targets 67 monster rarity.", Threshold("Delirium good", 4, "MonsterRarity", 36), Threshold("Delirium great", 6, "MonsterRarity", 67)),
            new("Ritual", "Ritual tribute: the guide targets at least 20 pack size.", Threshold("Ritual good", 4, "PackSize", 14), Threshold("Ritual great", 6, "PackSize", 20)),
            new("Chests", "Budget Expedition chests: the guide targets 50 item rarity and 6 mods.", Threshold("Chests good", 4, "ItemRarity", 25), Threshold("Chests great", 6, "ItemRarity", 50)),
            new("Sustain", "Waystone sustain: prioritize waystone drop chance; thresholds are starting points.", Threshold("Sustain good", 4, "WaystoneDropChance", 60), Threshold("Sustain great", 6, "WaystoneDropChance", 100))
        ];
    }
}

public sealed class Settings : ISettings {
    public ToggleNode Enable { get; set; } = new(true);

    [IgnoreMenu]
    public DXTSettings DXT { get; set; } = new();
    public bool Debug = false;

    public bool MapQuickFilter = true;
    public bool OverlayOnTooltips = false;
    public SColor FilterMatch_Color = SColor.FromArgb(118, 255, 3);
    public string AccentPresetName = "";
    public SColor AccentFilterMatch_Color = SColor.FromArgb(190, 80, 255);
    public int FilterMatch_Thickness = 2;
    public int FilterMatch_Rounding = 4;

    [IgnoreMenu, JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<MapFilterSettings> Presets { get; set; } = [ new MapFilterSettings("Default") ];
    [IgnoreMenu]
    public string ActivePresetName { get; set; } = "Default";
    [IgnoreMenu, JsonIgnore]
    public MapFilterSettings ActivePreset => Presets.FirstOrDefault(p => p.Name == ActivePresetName) ?? Presets[0];
    [IgnoreMenu, JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<StrategyFilter> Strategies { get; set; } = StrategyFilter.Defaults();
    [IgnoreMenu]
    public string SelectedStrategyName { get; set; } = "";
    [IgnoreMenu, JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<TabletStrategy> TabletStrategies { get; set; } = TabletStrategy.Defaults();
    [IgnoreMenu]
    public string SelectedTabletStrategyName { get; set; } = "General";
    [IgnoreMenu]
    public bool TabletHighlights { get; set; } = true;
    [IgnoreMenu]
    public int TabletStrategyVersion { get; set; }

    public SColor BG_Color = SColor.FromArgb(200, 0, 0, 0);
    public SColor LabelText_Color = SColor.FromArgb(207, 216, 220);

    public SColor ValueText_Color = SColor.FromArgb(255, 61, 0);
    public SColor ValueGoodText_Color = SColor.FromArgb(255, 214, 0);
    public SColor ValueVeryGoodText_Color = SColor.FromArgb(118, 255, 3);

    public SColor Magic_Color = SColor.FromArgb(0, 145, 234);
    public SColor Rare_Color = SColor.FromArgb(255, 214, 0);
    public SColor RareMaxMods_Color = SColor.FromArgb(255, 111, 0);
    public SColor Corrupt_Color = SColor.FromArgb(221, 44, 0);

    public bool PackSizePCT = true;
    public bool ItemRarityPCT = true;
    public bool MonsterRarityPCT = true;
    public bool MonsterEffectivenessPCT = true;
    public bool WaystoneDropChancePCT = true;

    public int GoodPackSizePCT = 20;
    public int GoodItemRarityPCT = 20;
    public int GoodMonsterRarityPCT = 20;
    public int GoodMonsterEffectivenessPCT = 20;
    public int GoodWaystoneDropChancePCT = 100;

    public int VeryGoodPackSizePCT = 30;
    public int VeryGoodItemRarityPCT = 30;
    public int VeryGoodMonsterRarityPCT = 30;
    public int VeryGoodMonsterEffectivenessPCT = 30;
    public int VeryGoodWaystoneDropChancePCT = 150;



}
