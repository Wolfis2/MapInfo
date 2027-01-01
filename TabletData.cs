using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared.Enums;
using EC2_RectangleF = ExileCore2.Shared.RectangleF;

namespace MapInfo;

internal sealed class TabletData {
    public EC2_RectangleF Rectangle { get; }
    public Dictionary<string, int> Mods { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool Identified { get; }

    public TabletData(Entity entity, EC2_RectangleF rectangle) {
        Rectangle = rectangle;
        var mods = entity.GetComponent<Mods>();
        if (mods == null || !mods.Identified) return;
        Identified = true;
        if (mods.ItemRarity == ItemRarity.Unique && !string.IsNullOrWhiteSpace(mods.UniqueName))
            Mods["Unique:" + mods.UniqueName.Trim()] = 1;
        var itemMods = mods.ItemRarity == ItemRarity.Unique
            ? mods.ExplicitMods.Concat(mods.ImplicitMods).Concat(mods.ItemMods)
            : mods.ExplicitMods;
        foreach (var mod in itemMods) {
            var value = mod.Values.Count > 0 ? mod.Values[0] : 0;
            foreach (var name in new[] { mod.Name, mod.RawName, mod.ModRecord?.Key }) {
                if (string.IsNullOrEmpty(name)) continue;
                var key = TabletScoring.Normalize(name);
                if (!Mods.TryGetValue(key, out var previous) || value > previous) Mods[key] = value;
            }
        }
    }
}
