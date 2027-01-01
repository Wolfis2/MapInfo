using DieselExileTools.Common;
using DieselExileTools.Common.Structs;
using DieselExileTools.ExileCore2;
using ExileCore2;
using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared.Cache;
using ExileCore2.Shared.Enums;
using ExileCore2.Shared.Helpers;
using ExileCore2.Shared.Interfaces;
using Hexa.NET.ImGui;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Vortice.Direct3D11;
using static DieselExileTools.DXT;
using static ItemFilterLibrary.ItemData;
using EC2_RectangleF = ExileCore2.Shared.RectangleF;
using SColor = System.Drawing.Color;
using SVector2 = System.Numerics.Vector2;


namespace MapInfo;

public class Plugin : BaseSettingsPlugin<Settings> {
    private readonly TimeCache<List<MapData>> _inventory_MapData;
    private TimeCache<List<MapData>> _stashTab_MapData;
    private (long Panel, int Tab, long Inventory, int? Page)? _stashContext;
    private readonly TimeCache<List<MapData>> _otherShop_MapData;
    private readonly TimeCache<List<MapData>> _myShop_MapData;
    private TimeCache<List<TabletData>> _tabletData;
    private (bool Inventory, bool Stash, bool OtherShop, bool MyShop, long Panel, int Tab, long InventoryAddress, int? Page)? _tabletContext;
    private bool IsStashVisible {
        get {
            var ui = GameController?.IngameState?.IngameUi;
            return ui?.StashElement?.IsVisible == true || ui?.GuildStashElement?.IsVisible == true;
        }
    }
    private bool IsInventoryVisible => GameController?.IngameState?.IngameUi?.InventoryPanel?.IsVisible == true;
    private bool IsMyShopVisible => GameController?.IngameState?.IngameUi?.OfflineMerchantPanel?.IsVisible == true;
    private bool IsOtherShopVisible => GameController?.IngameState?.IngameUi?.PurchaseWindowHideout?.IsVisible == true;

    private List<MapData> GetInventoryMaps() {
        var inventoryItems = new List<MapData>();

        if (!IsInventoryVisible) return inventoryItems;

        var inventory = GameController?.Game?.IngameState?.Data?.ServerData?.PlayerInventories?[0]?.Inventory;
        var items = inventory?.InventorySlotItems;

        if (items == null) return inventoryItems;

        foreach (var item in items) {
            if (item?.Item == null || item.Address == 0) continue;

            var itemEntity = item.Item;
            if (itemEntity == null || !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            inventoryItems.Add(mapData);
        }

        return inventoryItems;
    }
    private List<MapData> GetStashItems(Inventory visibleStash) {
        var stashItems = new List<MapData>();

        var items = visibleStash.VisibleInventoryItems;
        if (items == null) return stashItems;
        foreach (var item in items) {
            if (item is not { Address: not 0 }) continue;
            var itemEntity = item.Item;
            if (itemEntity is not { Address: not 0, IsValid: true } ||
                !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            stashItems.Add(mapData);
        }

        return stashItems;
    }
    private List<MapData> GetOtherShopItems() {
        var items = new List<MapData>();

        if (!IsOtherShopVisible) return items;
        var inventoryItems = GameController?.Game?.IngameState?.IngameUi?.PurchaseWindowHideout?.TabContainer?.VisibleStash?.VisibleInventoryItems;
        if (inventoryItems == null || inventoryItems.Count < 1) return items;

        foreach (var item in inventoryItems) {
            if (item?.Item == null || item.Address == 0) continue;

            var itemEntity = item.Item;
            if (itemEntity == null || !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            items.Add(mapData);
        }

        return items;
    }
    private List<MapData> GetMyShopItems() {
        var items = new List<MapData>();

        if (!IsMyShopVisible) return items;
        var inventoryItems = GameController?.Game?.IngameState?.IngameUi?.OfflineMerchantPanel?.VisibleStash?.VisibleInventoryItems;
        if (inventoryItems == null || inventoryItems.Count < 1) return items;

        foreach (var item in inventoryItems) {
            if (item?.Item == null || item.Address == 0) continue;

            var itemEntity = item.Item;
            if (itemEntity == null || !itemEntity.HasComponent<Map>() || !itemEntity.HasComponent<Mods>()) continue;

            var mapData = new MapData(itemEntity, item.GetClientRect());

            items.Add(mapData);
        }

        return items;
    }

    private List<TabletData> GetVisibleTablets() {
        var tablets = new List<TabletData>();
        var seen = new HashSet<long>();
        void Add(Entity? entity, EC2_RectangleF rect) {
            if (entity is not { Address: not 0, IsValid: true } ||
                entity.Metadata?.Contains("TowerAugment", StringComparison.OrdinalIgnoreCase) != true ||
                !entity.HasComponent<Mods>() || rect.Width <= 4 || rect.Height <= 4 || !seen.Add(entity.Address)) return;
            tablets.Add(new TabletData(entity, rect));
        }
        void AddInventory(Inventory? inventory) {
            if (inventory?.VisibleInventoryItems is not { } items) return;
            foreach (var item in items)
                if (item is { Address: not 0 }) Add(item.Item, item.GetClientRect());
        }

        var ui = GameController?.IngameState?.IngameUi;
        if (IsInventoryVisible) {
            var slots = GameController?.IngameState?.Data?.ServerData?.PlayerInventories;
            if (slots is { Count: > 0 } && slots[0].Inventory?.InventorySlotItems is { } items)
                foreach (var item in items)
                    if (item is { Address: not 0 }) Add(item.Item, item.GetClientRect());
        }
        if (IsStashVisible) {
            var panel = ui?.StashElement?.IsVisible == true ? ui.StashElement : ui?.GuildStashElement;
            var inventory = panel?.VisibleStash;
            bool usedSpecialSlots = false;
            bool fragmentTab = panel?.TabListButtons is { } tabs &&
                panel.IndexVisibleStash >= 0 && panel.IndexVisibleStash < tabs.Count &&
                HasFragmentTabIcon(tabs[panel.IndexVisibleStash], 4);
            if (fragmentTab || inventory?.InvType is InventoryType.FragmentStash or InventoryType.InvalidInventory) {
                var root = panel?.StashInventoryPanel;
                foreach (var index in new[] { panel?.IndexVisibleStash ?? -1, 0, 0, 0, 1, 0, 0, 0 }) {
                    if (root?.Children is not { } children || index < 0 || index >= children.Count) {
                        root = null;
                        break;
                    }
                    root = children[index];
                }
                if (root is { IsVisible: true, Children: { } slots }) {
                    usedSpecialSlots = true;
                    foreach (var slot in slots)
                        if (slot is { IsVisibleLocal: true }) Add(slot.Entity, slot.GetClientRectCache);
                }
            }
            if (!usedSpecialSlots && inventory?.IsNestedInventory == true && inventory.NestedVisibleInventoryIndex is int page &&
                inventory.SubInventories is { } subs && page >= 0 && page < subs.Count &&
                subs[page] is { IsVisible: true } sub && sub.Address != inventory.Address)
                AddInventory(sub);
            else if (!usedSpecialSlots) AddInventory(inventory);
        }
        if (IsOtherShopVisible) AddInventory(ui?.PurchaseWindowHideout?.TabContainer?.VisibleStash);
        if (IsMyShopVisible) AddInventory(ui?.OfflineMerchantPanel?.VisibleStash);
        return tablets;
    }

    private static bool HasFragmentTabIcon(ExileCore2.PoEMemory.Element? element, int depth) {
        if (element == null) return false;
        if (element.TextureName?.EndsWith("FragmentTabIcon.dds", StringComparison.OrdinalIgnoreCase) == true) return true;
        return depth > 0 && element.Children is { } children &&
            children.Any(child => HasFragmentTabIcon(child, depth - 1));
    }
    private ExileCore2.PoEMemory.Element? _tooltipShownWhileAltHeld;
    private EC2_RectangleF? GetVisibleTooltipRect() {
        var state = GameController?.IngameState;
        if (state == null) return null;

        bool altHeld = ExileCore2.Input.IsKeyDown(System.Windows.Forms.Keys.Menu);
        // The game can keep an advanced tooltip open after the hovered element changes.
        if (altHeld && _tooltipShownWhileAltHeld is { Address: not 0, IsVisible: true } heldTooltip) {
            var heldRect = heldTooltip.GetClientRect();
            if (heldRect.Right > heldRect.Left && heldRect.Bottom > heldRect.Top) return heldRect;
        }

        foreach (var hover in new[] { state.UIHover, state.UIHoverElement }) {
            var tooltip = hover?.Tooltip;
            if (tooltip is not { Address: not 0, IsVisible: true }) continue;
            var rect = tooltip.GetClientRect();
            if (rect.Right <= rect.Left || rect.Bottom <= rect.Top) continue;
            _tooltipShownWhileAltHeld = altHeld ? tooltip : null;
            return rect;
        }

        _tooltipShownWhileAltHeld = null;
        return null;
    }
    private bool MapFilterMatch(MapData mapData, MapFilterSettings activePresetSettings) {
        var filters = new List<(bool Enabled, int MapValue, int Threshold, float Weight)> {
            (activePresetSettings.ItemRarity, mapData.ItemRarityPCT, activePresetSettings.ItemRarity_Value, activePresetSettings.ItemRarity_Weight),
            (activePresetSettings.PackSize, mapData.PackSizePCT, activePresetSettings.PackSize_Value, activePresetSettings.PackSize_Weight),
            (activePresetSettings.MonsterRarity, mapData.MonsterRarityPCT, activePresetSettings.MonsterRarity_Value, activePresetSettings.MonsterRarity_Weight),
            (activePresetSettings.MonsterEffectiveness, mapData.MonsterEffectivenessPCT, activePresetSettings.MonsterEffectiveness_Value, activePresetSettings.MonsterEffectiveness_Weight),
            (activePresetSettings.WaystoneDropChance, mapData.WaystoneDropChancePCT, activePresetSettings.WaystoneDropChance_Value, activePresetSettings.WaystoneDropChance_Weight)
        };

        if(activePresetSettings.Tier && mapData.Tier <= activePresetSettings.Tier_Value) return false;
        if (activePresetSettings.ModCount && mapData.NumImplicits < activePresetSettings.ModCount_Value) return false;

        if (!filters.Any(f => f.Enabled))
            return activePresetSettings.ModCount && !activePresetSettings.Count && !activePresetSettings.Weight;

        float totalWeightedScore = 0f;
        int passedCount = 0;
        bool allEnabledPass = true;

        foreach (var filter in filters) {
            if (filter.Enabled) {
                totalWeightedScore += (filter.MapValue * filter.Weight);
                if (filter.MapValue < filter.Threshold) {
                    allEnabledPass = false;
                }
                else {
                    passedCount++;
                }
            }
        }

        if (activePresetSettings.Count) return passedCount >= activePresetSettings.Count_Value;
        if (activePresetSettings.Weight) return totalWeightedScore >= activePresetSettings.Weight_Value;

        return allEnabledPass;
    }

    //--| Constructor |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public Plugin() {
        _inventory_MapData = new TimeCache<List<MapData>>(GetInventoryMaps, 500);
        _stashTab_MapData = new TimeCache<List<MapData>>(() => [], 500);
        _otherShop_MapData = new TimeCache<List<MapData>>(GetOtherShopItems, 500);
        _myShop_MapData = new TimeCache<List<MapData>>(GetMyShopItems, 500);
        _tabletData = new TimeCache<List<TabletData>>(GetVisibleTablets, 500);

        if (!Drawers.Any(d => d.Name == "MapInfo Settings"))
            Drawers.Add(new SettingsHolder { Name = "MapInfo Settings", ID = -1000000, Type = SettingsHolderTypes.Custom, DrawDelegate = DrawSettings });
    }

    public override bool Initialise() {
        CanUseMultiThreading = true;
        Settings.DXT ??= new DXTSettings();
        Settings.DXT.DBug ??= new DBugSettings();
        if (Settings.TabletStrategyVersion < 1) {
            TabletScoring.UpgradeGrandExpedition(Settings.TabletStrategies);
            Settings.TabletStrategyVersion = 1;
        }
        TabletScoring.AddNewUniqueRules(Settings.TabletStrategies);

        Initialise_DXT();


        return base.Initialise();
    }
    private void Initialise_DXT() {
        //DBug.AdditionalTools.Add(new DXT.FloatingToolbar.Button {
        //    Label = "BGLog",
        //    Tooltip = DXT.Tooltip.BasicOptions("Toggle Background Action Logging"),
        //    SetChecked = (bool state) => { Settings.LogInBackground = state; },
        //    GetChecked = () => Settings.LogInBackground,
        //});

        DXT.Initialise(new DXT.Config
        {
            PluginName = Name,
            PluginDirectory = DirectoryFullName,
            GameController = GameController,
            Graphics = Graphics,
            Settings = Settings.DXT,
        });
        DBug.LogHeader = (width, height) => {
            //DXT.Button.Draw($"{Name}Friendly", ref Settings.DebugFriendlyIcon, new DXT.Button.Options { Label = "Friendly", Width = 80, Height = 22 }); ImGui.SameLine();
        };
    }
    //--| Draw Settings |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public override void DrawSettings() {
        if (Settings.DXT?.DBug != null)
            DXT.Button.Draw("ShowDBug", ref Settings.DXT.DBug.ShowToolbar, new DXT.Button.Options { Label = "DBug", Width = 100, Height = 22 });

        ImGui.Separator();

        DXT.Checkbox.Draw($"Enable Map Quick Filter", ref Settings.MapQuickFilter);
        var tabletHighlights = Settings.TabletHighlights;
        if (DXT.Checkbox.Draw("TabletHighlights", "Enable tablet highlights", ref tabletHighlights))
            Settings.TabletHighlights = tabletHighlights;
        DXT.Checkbox.Draw("OverlayOnTooltips", "Keep waystone overlays visible over item tooltips", ref Settings.OverlayOnTooltips);
        ImGui.SameLine();
        ImGui.Text("Show overlays over item tooltips");

        DXT.ColorSelect.Draw($"FilterMatch_Color", "Map Quick Filter Match Color", ref Settings.FilterMatch_Color);
        ImGui.SameLine();
        ImGui.Text($"Filter Match Color");

        var accentPresets = new List<string> { "(Disabled)" };
        accentPresets.AddRange(Settings.Presets.Select(p => p.Name));
        int accentIndex = Settings.Presets.FindIndex(p => p.Name == Settings.AccentPresetName) + 1;
        if (DXT.Select.Draw("AccentPreset", ref accentIndex, new DXT.Select.Options { Width = 170, Items = accentPresets }))
            Settings.AccentPresetName = accentIndex == 0 ? "" : accentPresets[accentIndex];
        ImGui.SameLine();
        ImGui.Text("Accent preset (within active filter)");

        DXT.ColorSelect.Draw("AccentFilterMatch_Color", "Accent Filter Match Color", ref Settings.AccentFilterMatch_Color);
        ImGui.SameLine();
        ImGui.Text("Accent Filter Match Color");

        DXT.Slider.Draw($"FilterMatch_Thickness", ref Settings.FilterMatch_Thickness, new DXT.Slider.Options { Width = 100, Min = 1, Max = 5 });
        ImGui.SameLine();
        ImGui.Text("Filter Match Border Thickness");

        DXT.Slider.Draw($"FilterMatch_Rounding", ref Settings.FilterMatch_Rounding, new DXT.Slider.Options { Width = 100, Min = 1, Max = 10 });
        ImGui.SameLine();
        ImGui.Text("Filter Match Border Rounding");

        ImGui.Separator();

        DXT.ColorSelect.Draw($"BG_Color", "BG Color", ref Settings.BG_Color);
        ImGui.SameLine();
        ImGui.Text($"Label Background Color");

        DXT.ColorSelect.Draw($"LabelText_Color", "Label Text Color", ref Settings.LabelText_Color);
        ImGui.SameLine();
        ImGui.Text($"Label Text Color");

        ImGui.Separator();

        DXT.ColorSelect.Draw($"Corrupt_Color", "Mod Count Color: if Corrupt", ref Settings.Corrupt_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Corrupt");

        DXT.ColorSelect.Draw($"Magic_Color", "Mod Count Color: if Magic", ref Settings.Magic_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Magic");

        DXT.ColorSelect.Draw($"Rare_Color", "Mod Count Color: if Rare and empty affixes", ref Settings.Rare_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Rare and empty affixes");

        DXT.ColorSelect.Draw($"RareMaxMods_Color", "Mod Count Color: if Rare and max affixes", ref Settings.RareMaxMods_Color);
        ImGui.SameLine();
        ImGui.Text($"Mod Count Color: if Rare and max affixes");

        ImGui.Separator();

        DXT.ColorSelect.Draw($"ValueText_Color", "Value Text Color", ref Settings.ValueText_Color);
        ImGui.SameLine();
        ImGui.Text($"Default Value Text Color");

        DXT.ColorSelect.Draw($"ValueGoodText_Color", "Good Value Text Color", ref Settings.ValueGoodText_Color);
        ImGui.SameLine();
        ImGui.Text($"Good Value Text Color");

        DXT.ColorSelect.Draw($"ValueVeryGoodText_Color", "Very Good Value Text Color", ref Settings.ValueVeryGoodText_Color);
        ImGui.SameLine();
        ImGui.Text($"Very Good Value Text Color");

        ImGui.Separator();

        DrawMapTextOption("Packsize", ref Settings.PackSizePCT, ref Settings.GoodPackSizePCT, ref Settings.VeryGoodPackSizePCT);
        DrawMapTextOption("Item Rarity", ref Settings.ItemRarityPCT, ref Settings.GoodItemRarityPCT, ref Settings.VeryGoodItemRarityPCT);
        DrawMapTextOption("Monster Rarity", ref Settings.MonsterRarityPCT, ref Settings.GoodMonsterRarityPCT, ref Settings.VeryGoodMonsterRarityPCT);
        DrawMapTextOption("Monster Effectiveness", ref Settings.MonsterEffectivenessPCT, ref Settings.GoodMonsterEffectivenessPCT, ref Settings.VeryGoodMonsterEffectivenessPCT);
        DrawMapTextOption("Waystone Drop Chance", ref Settings.WaystoneDropChancePCT, ref Settings.GoodWaystoneDropChancePCT, ref Settings.VeryGoodWaystoneDropChancePCT);
    }
    
    private void DrawMapTextOption(string label, ref bool enable, ref int goodPCT, ref int veryGoodPCT) {
        DXT.Checkbox.Draw($"##Enable_{label}", $"Enable {label} Text", ref enable);
        ImGui.SameLine();
        DXT.Slider.Draw($"{label}GoodSlider", ref goodPCT, new DXT.Slider.Options { Width = 100, Min = 10, Max = 200 });
        ImGui.SameLine();
        ImGui.Text("Good");
        ImGui.SameLine();
        DXT.Slider.Draw($"{label}VeryGoodSlider", ref veryGoodPCT, new DXT.Slider.Options { Width = 100, Min = 10, Max = 200 });
        ImGui.SameLine();
        ImGui.Text($"Very Good | {label}");
    }
    //--| Tick |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public override void Tick() { }
    //--| Render |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    public override void Render() {
        DBug.Render();

        var drawMapFilter = false;
        var tooltipRect = Settings.OverlayOnTooltips ? null : GetVisibleTooltipRect();

        if (IsInventoryVisible) {
            drawMapFilter = true;
            foreach (var mapData in _inventory_MapData.Value) {
                RenderMap(mapData, tooltipRect);
            }
        }
        if (IsStashVisible) {
            drawMapFilter = true;
            var ui = GameController.IngameState.IngameUi;
            var panel = ui.StashElement?.IsVisible == true ? ui.StashElement : ui.GuildStashElement;
            var stash = panel?.VisibleStash;
            if (panel is { Address: not 0 } && stash is { Address: not 0 }) {
                var context = (panel.Address, panel.IndexVisibleStash, stash.Address,
                    stash.IsNestedInventory ? stash.NestedVisibleInventoryIndex : null);
                if (_stashContext != context) {
                    _stashContext = context;
                    _stashTab_MapData = new TimeCache<List<MapData>>(() => GetStashItems(stash), 500);
                }
                foreach (var mapData in _stashTab_MapData.Value) {
                    RenderMap(mapData, tooltipRect);
                }
            }
            else {
                _stashContext = null;
            }
        }
        else _stashContext = null;
        if (IsOtherShopVisible) {
            drawMapFilter = true;
            foreach (var mapData in _otherShop_MapData.Value) {
                RenderMap(mapData, tooltipRect);
            }
        }
        if (IsMyShopVisible) {
            drawMapFilter = true;
            foreach (var mapData in _myShop_MapData.Value) {
                RenderMap(mapData, tooltipRect);
            }
        }
        var visiblePanel = GameController?.IngameState?.IngameUi?.StashElement?.IsVisible == true
            ? GameController.IngameState.IngameUi.StashElement
            : GameController?.IngameState?.IngameUi?.GuildStashElement?.IsVisible == true
                ? GameController.IngameState.IngameUi.GuildStashElement : null;
        var visibleInventory = visiblePanel?.VisibleStash;
        var tabletContext = (IsInventoryVisible, IsStashVisible, IsOtherShopVisible, IsMyShopVisible,
            visiblePanel?.Address ?? 0, visiblePanel?.IndexVisibleStash ?? -1, visibleInventory?.Address ?? 0,
            visibleInventory?.IsNestedInventory == true ? visibleInventory.NestedVisibleInventoryIndex : null);
        if (_tabletContext != tabletContext) {
            _tabletContext = tabletContext;
            _tabletData = new TimeCache<List<TabletData>>(GetVisibleTablets, 500);
        }
        if (Settings.MapQuickFilter && Settings.TabletHighlights && drawMapFilter)
            foreach (var tablet in _tabletData.Value) RenderTablet(tablet, tooltipRect);
        if (Settings.MapQuickFilter && drawMapFilter) RenderMapFilterWindow();
    }

    private SColor GetValueColor(int value, int goodThreshold, int veryGoodThreshold) {
        if (value >= veryGoodThreshold) return Settings.ValueVeryGoodText_Color;
        if (value >= goodThreshold) return Settings.ValueGoodText_Color;
        return Settings.ValueText_Color;
    }
    private SColor? GetFilterMatchColor(MapData mapData, out bool accent) {
        accent = false;
        if (!Settings.MapQuickFilter) return null;
        var strategy = Settings.Strategies.FirstOrDefault(s => s.Name == Settings.SelectedStrategyName);
        if (strategy != null) {
            accent = MapFilterMatch(mapData, strategy.Great);
            if (!accent && !MapFilterMatch(mapData, strategy.Good)) return null;
            return accent ? Settings.AccentFilterMatch_Color : Settings.FilterMatch_Color;
        }
        if (!MapFilterMatch(mapData, Settings.ActivePreset)) return null;
        var accentPreset = Settings.Presets.FirstOrDefault(p => p.Name == Settings.AccentPresetName);
        accent = accentPreset != null && MapFilterMatch(mapData, accentPreset);
        return accent
            ? Settings.AccentFilterMatch_Color
            : Settings.FilterMatch_Color;
    }

    private static EC2_RectangleF AccentFrameRect(EC2_RectangleF rect, int normalThickness, int accentThickness) {
        float maxInset = Math.Max(0, Math.Min(rect.Right - rect.Left, rect.Bottom - rect.Top) / 4f);
        float inset = Math.Min((normalThickness + accentThickness + 2) / 2f + 1, maxInset);
        return new EC2_RectangleF { Left = rect.Left + inset, Top = rect.Top + inset, Right = rect.Right - inset, Bottom = rect.Bottom - inset };
    }

    private void DrawHighlight(EC2_RectangleF rect, SColor color, bool accent) {
        if (accent) {
            int thickness = Math.Clamp(Settings.FilterMatch_Thickness, 1, 2);
            var frame = AccentFrameRect(rect, Settings.FilterMatch_Thickness, thickness);
            Graphics.DrawFrame(frame, color, Settings.FilterMatch_Rounding, thickness, 0);
            Graphics.DrawFrame(AccentFrameRect(frame, 0, thickness), color, Settings.FilterMatch_Rounding, thickness, 0);
        }
        else Graphics.DrawFrame(rect, color, Settings.FilterMatch_Rounding, Settings.FilterMatch_Thickness, 0);
    }

    private void RenderTablet(TabletData tablet, EC2_RectangleF? tooltipRect) {
        var strategy = Settings.TabletStrategies.FirstOrDefault(s => s.Name == Settings.SelectedTabletStrategyName);
        if (!tablet.Identified || strategy == null) return;
        int score = TabletScoring.Score(strategy, tablet.Mods);
        bool great = TabletScoring.IsGreat(strategy, tablet.Mods, score);
        if (!great && score < Math.Max(1, strategy.GoodScore)) return;
        var color = great ? Settings.AccentFilterMatch_Color : Settings.FilterMatch_Color;
        var rect = tablet.Rectangle;
        if (tooltipRect is not { } tooltip || !rect.Intersects(tooltip)) {
            DrawHighlight(rect, color, great);
            return;
        }
        foreach (var region in UncoveredRegions(rect, tooltip))
            using (Graphics.BeginRectClip(region, true)) DrawHighlight(rect, color, great);
    }

    public void RenderMap(MapData mapData) => RenderMap(mapData, Settings.OverlayOnTooltips ? null : GetVisibleTooltipRect());

    private void RenderMap(MapData mapData, EC2_RectangleF? tooltipRect) {
        float scale = GetMapTextScale(mapData);
        using var textScale = scale < 1f ? Graphics.SetTextScale(scale) : null;
        if (tooltipRect is not { } tooltip) {
            DrawMap(mapData);
            return;
        }

        var rect = mapData.ClientRectangle;
        float textHeight = Graphics.MeasureText("X").Y;
        float textWidth = new[] {
            Graphics.MeasureText("PS").X + Graphics.MeasureText($"{mapData.PackSizePCT}").X,
            Graphics.MeasureText("IR").X + Graphics.MeasureText($"{mapData.ItemRarityPCT}").X,
            Graphics.MeasureText("MR").X + Graphics.MeasureText($"{mapData.MonsterRarityPCT}").X,
            Graphics.MeasureText("ME").X + Graphics.MeasureText($"{mapData.MonsterEffectivenessPCT}").X,
            Graphics.MeasureText("WC").X + Graphics.MeasureText($"{mapData.WaystoneDropChancePCT}").X
        }.Max();
        float countWidth = Graphics.MeasureText($"{mapData.NumImplicits}").X;
        var bounds = new EC2_RectangleF {
            Left = Math.Min(rect.Left, rect.Right - countWidth - 4) - 8,
            Top = rect.Top - 8,
            Right = Math.Max(rect.Right, rect.Left + 2 + textWidth) + 8,
            Bottom = Math.Max(rect.Bottom, rect.Top + 5 * textHeight) + 8
        };
        if (!bounds.Intersects(tooltip)) {
            DrawMap(mapData);
            return;
        }

        foreach (var region in UncoveredRegions(bounds, tooltip)) {
            using (Graphics.BeginRectClip(region, true)) {
                DrawMap(mapData);
            }
        }
    }

    private float GetMapTextScale(MapData mapData) {
        var rect = mapData.ClientRectangle;
        if (rect.Width <= 0 || rect.Height <= 0) return 1f;

        float maxWidth = 0;
        float firstWidth = 0;
        int lines = 0;
        void AddStat(bool enabled, string label, int value) {
            if (!enabled) return;
            float width = Graphics.MeasureText(label).X + Graphics.MeasureText($"{value}").X;
            if (lines == 0) firstWidth = width;
            maxWidth = Math.Max(maxWidth, width);
            lines++;
        }

        AddStat(Settings.PackSizePCT, "PS", mapData.PackSizePCT);
        AddStat(Settings.ItemRarityPCT, "IR", mapData.ItemRarityPCT);
        AddStat(Settings.MonsterRarityPCT, "MR", mapData.MonsterRarityPCT);
        AddStat(Settings.MonsterEffectivenessPCT, "ME", mapData.MonsterEffectivenessPCT);
        AddStat(Settings.WaystoneDropChancePCT, "WC", mapData.WaystoneDropChancePCT);

        return FitMapTextScale(rect.Width, rect.Height, Graphics.MeasureText("X").Y, maxWidth,
            firstWidth, Graphics.MeasureText($"{mapData.NumImplicits}").X, lines);
    }

    private static float FitMapTextScale(float width, float height, float fontHeight,
        float maxStatWidth, float firstStatWidth, float countWidth, int lines) {
        float scale = 1f;
        if (lines > 0 && fontHeight > 0) {
            float heightPerLine = (height - 2 + 3 * (lines - 1)) / lines;
            scale = Math.Min(scale, heightPerLine / fontHeight);
        }
        if (maxStatWidth > 0) scale = Math.Min(scale, (width - 4) / maxStatWidth);
        if (firstStatWidth + countWidth > 0)
            scale = Math.Min(scale, (width - 8) / (firstStatWidth + countWidth));
        return Math.Clamp(scale, 0.01f, 1f);
    }

    private static IEnumerable<EC2_RectangleF> UncoveredRegions(EC2_RectangleF bounds, EC2_RectangleF tooltip) {
        float left = Math.Clamp(tooltip.Left, bounds.Left, bounds.Right);
        float right = Math.Clamp(tooltip.Right, bounds.Left, bounds.Right);
        float top = Math.Clamp(tooltip.Top, bounds.Top, bounds.Bottom);
        float bottom = Math.Clamp(tooltip.Bottom, bounds.Top, bounds.Bottom);

        if (top > bounds.Top) yield return new EC2_RectangleF { Left = bounds.Left, Top = bounds.Top, Right = bounds.Right, Bottom = top };
        if (bottom < bounds.Bottom) yield return new EC2_RectangleF { Left = bounds.Left, Top = bottom, Right = bounds.Right, Bottom = bounds.Bottom };
        if (left > bounds.Left && bottom > top) yield return new EC2_RectangleF { Left = bounds.Left, Top = top, Right = left, Bottom = bottom };
        if (right < bounds.Right && bottom > top) yield return new EC2_RectangleF { Left = right, Top = top, Right = bounds.Right, Bottom = bottom };
    }

    private void DrawMap(MapData mapData) {
        var filterColor = GetFilterMatchColor(mapData, out var accent);
        if (filterColor.HasValue) DrawHighlight(mapData.ClientRectangle, filterColor.Value, accent);

        int startX = (int)mapData.ClientRectangle.Left + 2;
        int startY = (int)mapData.ClientRectangle.Top - 1;
        var textHeight = Graphics.MeasureText("X").Y - 3;
        var coloredTextOptions = new ColoredTextOptions { Padding = new DXTPadding(0, -3, 0, 0), BgColor = Settings.BG_Color };

        var implicitCountColor = Settings.LabelText_Color;
        if (mapData.IsCorrupted) implicitCountColor = Settings.Corrupt_Color;
        else if (mapData.Rarity == ItemRarity.Magic) implicitCountColor = Settings.Magic_Color;
        else if (mapData.Rarity == ItemRarity.Rare) implicitCountColor = mapData.NumImplicits >= 6 ? Settings.RareMaxMods_Color : Settings.Rare_Color;

        // Mod count
        var modCount_ColoredText = new ColoredText(Graphics, $"{mapData.NumPrefix + mapData.NumSuffix}", implicitCountColor );
        modCount_ColoredText.Draw(new SVector2(mapData.ClientRectangle.Right - modCount_ColoredText.Width - 4, startY), coloredTextOptions);

        var lineCount = 0;
        // Packsize   
        if (Settings.PackSizePCT) {
            var packsize_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("PS", Settings.LabelText_Color),
                new($"{mapData.PackSizePCT}", GetValueColor(mapData.PackSizePCT, Settings.GoodPackSizePCT, Settings.VeryGoodPackSizePCT)),
            });
            packsize_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Item Rarity
        if (Settings.ItemRarityPCT) {
            var itemRarity_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("IR", Settings.LabelText_Color),
                new($"{mapData.ItemRarityPCT}", GetValueColor(mapData.ItemRarityPCT, Settings.GoodItemRarityPCT, Settings.VeryGoodItemRarityPCT)),
            });
            itemRarity_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Monster Rarity
        if (Settings.MonsterRarityPCT) {
            var monsterRarity_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("MR", Settings.LabelText_Color),
                new($"{mapData.MonsterRarityPCT}",GetValueColor(mapData.MonsterRarityPCT, Settings.GoodMonsterRarityPCT, Settings.VeryGoodMonsterRarityPCT) ),
            });
            monsterRarity_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Monster Effectiveness
        if (Settings.MonsterEffectivenessPCT) {
            var monsterEffectiveness_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("ME", Settings.LabelText_Color),
                new($"{mapData.MonsterEffectivenessPCT}", GetValueColor(mapData.MonsterEffectivenessPCT, Settings.GoodMonsterEffectivenessPCT, Settings.VeryGoodMonsterEffectivenessPCT)),
            });
            monsterEffectiveness_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
            lineCount += 1;
        }
        // Waystone Drop Chance
        if (Settings.WaystoneDropChancePCT) {
            var waystoneDropChance_ColoredText = new ColoredText(Graphics, new List<ColorSegment> {
                new("WC", Settings.LabelText_Color),
                new($"{mapData.WaystoneDropChancePCT}", GetValueColor(mapData.WaystoneDropChancePCT, Settings.GoodWaystoneDropChancePCT, Settings.VeryGoodWaystoneDropChancePCT)),
            });
            waystoneDropChance_ColoredText.Draw(new SVector2(startX, startY + (textHeight * lineCount)), coloredTextOptions);
        }
    }

    private bool DrawWeightedFilterOption(string name, ref bool enable, ref float value, string? tooltip = null) {
        bool changed = DXT.Checkbox.Draw($"##{name}Checkbox", $"Enable {name}", ref enable);
        ImGui.SameLine();
        if (DXT.Slider.Draw($"##{name}WeightSlider", ref value, new DXT.Slider.Options { Max = 10, Step = .1f, Width = 100, Format = "%.1f", Tooltip = DXT.Tooltip.BasicOptions($"{name} weight") }))
            value = (float)Math.Round(value * 10f) / 10f;
        ImGui.SameLine();
        ImGui.TextColored(DXTC.Colors.Text.ToImguiVec4(), name);
        return changed;
    }
    private bool DrawFilterOption(string name, ref bool enable, ref int value, int sliderMax, int step, string format, string tooltip) {
        bool changed = DXT.Checkbox.Draw($"##{name}Checkbox", $"Enable {name}", ref enable);
        ImGui.SameLine();
        DXT.Slider.Draw($"##{name}Slider", ref value, new DXT.Slider.Options { Max=sliderMax, Step=step, Format=format, Width=100, Tooltip=DXT.Tooltip.BasicOptions(tooltip) });
        ImGui.SameLine();
        ImGui.TextColored(DXTC.Colors.Text.ToImguiVec4(), name);
        return changed;
    }
    private bool DrawFilterOption(string name, ref bool check, ref int value, int sliderMax, string tooltip) => DrawFilterOption(name, ref check, ref value, sliderMax, 1, null, tooltip);
    private bool DrawFilterOption(string name, ref bool check, ref int value) => DrawFilterOption(name, ref check, ref value, 200, 1, null, name);

    private string _renameBuffer = "";
    public void PresetRenamePopup() {
        DXTPadding padding = new(10, 10, 10, 10);
        if (DXT.PopupWindow.Begin("Rename Preset", new DXT.PopupWindow.Options { Title="Rename Preset",  Size = new SVector2(padding.Left + 200 + padding.Right, 80) })) {
            ImGui.Indent(padding.Left + 1);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new SVector2(4, 4));

            ImGui.Dummy(new(0, padding.Top));

            DXT.Input.Draw("##renamePresetInput", ref _renameBuffer, new DXT.Input.Options { Width = 200 });

            if (DXT.Button.Draw("##renamePresetOK", new DXT.Button.Options { Label = "OK", Width = 98 })) {
                if (!string.IsNullOrWhiteSpace(_renameBuffer) &&
                    !Settings.Presets.Any(p => p.Name == _renameBuffer)) {
                    if (Settings.AccentPresetName == Settings.ActivePreset.Name) Settings.AccentPresetName = _renameBuffer;
                    Settings.ActivePreset.Name = _renameBuffer;
                    Settings.ActivePresetName = _renameBuffer;
                    ImGui.CloseCurrentPopup();
                }
            }
            ImGui.SameLine();
            if (DXT.Button.Draw("##renamePresetCancel", new DXT.Button.Options { Label = "Cancel", Width = 98 })) {
                ImGui.CloseCurrentPopup();
            }

            ImGui.PopStyleVar();
            ImGui.Unindent(padding.Left + 1);
            DXT.PopupWindow.End();
        }
    }
    private bool _editStrategy;
    private bool _editGreat;
    private string _confirmStrategyReset = "";
    private bool _showTabletPresets;
    private bool _editTabletStrategy;
    private string _confirmTabletReset = "";

    private void DrawTabletPresets() {
        for (int i = 0; i < Settings.TabletStrategies.Count; i++) {
            var option = Settings.TabletStrategies[i];
            bool selected = option.Name == Settings.SelectedTabletStrategyName;
            if (DXT.Button.Draw($"tablet_strategy_{option.Name}", ref selected, new DXT.Button.Options {
                Label = option.Name, Width = 146, Tooltip = DXT.Tooltip.BasicOptions(option.Description)
            })) Settings.SelectedTabletStrategyName = option.Name;
            if (i % 2 == 0 && i + 1 < Settings.TabletStrategies.Count) ImGui.SameLine();
        }
        var strategy = Settings.TabletStrategies.FirstOrDefault(s => s.Name == Settings.SelectedTabletStrategyName);
        if (strategy == null) {
            ImGui.TextWrapped("Select a tablet strategy above.");
            return;
        }
        bool enabled = Settings.TabletHighlights;
        if (DXT.Button.Draw("tablet_highlights_window", ref enabled, new DXT.Button.Options {
            Label = enabled ? "Highlights on" : "Highlights off", Width = 146,
            Tooltip = DXT.Tooltip.BasicOptions("Toggle tablet highlights without changing map highlights")
        })) Settings.TabletHighlights = enabled;
        ImGui.SameLine();
        DXT.Button.Draw("tablet_edit", ref _editTabletStrategy, new DXT.Button.Options { Label = "Edit criteria", Width = 146 });
        ImGui.PushStyleColor(ImGuiCol.Text, Settings.FilterMatch_Color.ToImguiVec4());
        ImGui.Text($"Good: {strategy.GoodScore}+ points");
        ImGui.PopStyleColor();
        ImGui.PushStyleColor(ImGuiCol.Text, Settings.AccentFilterMatch_Color.ToImguiVec4());
        ImGui.TextWrapped(strategy.GreatRequiresGrandExpeditionRolls
            ? $"Great: {strategy.GreatScore}+ points, +map mod and 2 rewards"
            : $"Great: {strategy.GreatScore}+ points");
        ImGui.PopStyleColor();
        if (!_editTabletStrategy) return;

        ImGui.TextWrapped("Each matching modifier earns points. Set points to 0 to ignore it. Minimum is the rolled value.");
        if (strategy.Name == "Expedition") {
            DXT.Checkbox.Draw("tablet_expedition_require_map_mod", "Require +map mod and two rewards for great", ref strategy.GreatRequiresGrandExpeditionRolls);
            ImGui.SameLine();
            ImGui.Text("Require +map & 2 rewards");
        }
        DXT.Slider.Draw("tablet_good_score", ref strategy.GoodScore, new DXT.Slider.Options { Width = 100, Min = 1, Max = 30 });
        ImGui.SameLine(); ImGui.Text("Good points");
        DXT.Slider.Draw("tablet_great_score", ref strategy.GreatScore, new DXT.Slider.Options { Width = 100, Min = 1, Max = 30 });
        ImGui.SameLine(); ImGui.Text("Great points");
        if (ImGui.BeginChild("tablet_rule_list", new SVector2(0, 240), ImGuiChildFlags.None)) {
            for (int i = 0; i < strategy.Rules.Count; i++) {
                var rule = strategy.Rules[i];
                ImGui.TextUnformatted(rule.Name);
                if (!rule.Mod.StartsWith("Unique:", StringComparison.Ordinal)) {
                    DXT.Slider.Draw($"tablet_min_{i}", ref rule.Minimum, new DXT.Slider.Options {
                        Width = 100, Min = 1, Max = 100, Tooltip = DXT.Tooltip.BasicOptions("Minimum rolled value")
                    });
                    ImGui.SameLine(); ImGui.Text("Min");
                    ImGui.SameLine();
                }
                DXT.Slider.Draw($"tablet_points_{i}", ref rule.Points, new DXT.Slider.Options {
                    Width = 100, Min = 0, Max = 10, Tooltip = DXT.Tooltip.BasicOptions("Points awarded; 0 disables this modifier")
                });
                ImGui.SameLine(); ImGui.Text("Pts");
            }
        }
        ImGui.EndChild();
        if (_confirmTabletReset == strategy.Name) {
            if (DXT.Button.Draw("tablet_confirm_reset", new DXT.Button.Options { Label = "Confirm reset", Width = 146 })) {
                var index = Settings.TabletStrategies.IndexOf(strategy);
                Settings.TabletStrategies[index] = TabletStrategy.Defaults().First(s => s.Name == strategy.Name);
                _confirmTabletReset = "";
            }
            ImGui.SameLine();
            if (DXT.Button.Draw("tablet_cancel_reset", new DXT.Button.Options { Label = "Cancel", Width = 146 })) _confirmTabletReset = "";
        }
        else if (DXT.Button.Draw("tablet_reset", new DXT.Button.Options { Label = "Reset this strategy" }))
            _confirmTabletReset = strategy.Name;
    }

    private static string DescribeFilter(MapFilterSettings filter) {
        var parts = new List<string>();
        if (filter.Tier) parts.Add($"tier > {filter.Tier_Value}");
        if (filter.ModCount) parts.Add($"{filter.ModCount_Value}+ mods");
        if (filter.Weight) {
            parts.Add($"score >= {filter.Weight_Value}");
        }
        else {
            var stats = new List<string>();
            if (filter.PackSize) stats.Add($"PS {filter.PackSize_Value}+");
            if (filter.ItemRarity) stats.Add($"IR {filter.ItemRarity_Value}+");
            if (filter.MonsterRarity) stats.Add($"MR {filter.MonsterRarity_Value}+");
            if (filter.MonsterEffectiveness) stats.Add($"ME {filter.MonsterEffectiveness_Value}+");
            if (filter.WaystoneDropChance) stats.Add($"WC {filter.WaystoneDropChance_Value}+");
            if (stats.Count > 0) {
                var separator = filter.Count && filter.Count_Value == 1 ? " or " : ", ";
                parts.Add(string.Join(separator, stats));
                if (filter.Count && filter.Count_Value > 1) parts.Add($"at least {filter.Count_Value} stats");
            }
        }
        return parts.Count == 0 ? "no criteria" : string.Join("; ", parts);
    }

    private void DrawFilterControls(MapFilterSettings activePresetSettings) {
        DrawFilterOption("Map Tier", ref activePresetSettings.Tier, ref activePresetSettings.Tier_Value, 16, 1, ">%d", "Filter by map tier");
        DrawFilterOption("Minimum Mods", ref activePresetSettings.ModCount, ref activePresetSettings.ModCount_Value, 8, "Minimum number of explicit modifiers");

        ImGui.Separator();
        if (DrawFilterOption("Count", ref activePresetSettings.Count, ref activePresetSettings.Count_Value, 5, "Filter by count of enabled filters"))
            if (activePresetSettings.Count) activePresetSettings.Weight = false;
        if (DrawFilterOption("Weight", ref activePresetSettings.Weight, ref activePresetSettings.Weight_Value, 1000, 1, null, "Filter by weight of enabled filters"))
            if (activePresetSettings.Weight) activePresetSettings.Count = false;

        ImGui.Separator();
        if (activePresetSettings.Weight) {
            DrawWeightedFilterOption("Pack Size", ref activePresetSettings.PackSize, ref activePresetSettings.PackSize_Weight);
            DrawWeightedFilterOption("Item Rarity", ref activePresetSettings.ItemRarity, ref activePresetSettings.ItemRarity_Weight);
            DrawWeightedFilterOption("Monster Rarity", ref activePresetSettings.MonsterRarity, ref activePresetSettings.MonsterRarity_Weight);
            DrawWeightedFilterOption("Monster Effectiveness", ref activePresetSettings.MonsterEffectiveness, ref activePresetSettings.MonsterEffectiveness_Weight);
            DrawWeightedFilterOption("Waystone Drop Chance", ref activePresetSettings.WaystoneDropChance, ref activePresetSettings.WaystoneDropChance_Weight);
        }
        else {
            DrawFilterOption("Pack Size", ref activePresetSettings.PackSize, ref activePresetSettings.PackSize_Value);
            DrawFilterOption("Item Rarity", ref activePresetSettings.ItemRarity, ref activePresetSettings.ItemRarity_Value);
            DrawFilterOption("Monster Rarity", ref activePresetSettings.MonsterRarity, ref activePresetSettings.MonsterRarity_Value);
            DrawFilterOption("Monster Effectiveness", ref activePresetSettings.MonsterEffectiveness, ref activePresetSettings.MonsterEffectiveness_Value);
            DrawFilterOption("Waystone Drop Chance", ref activePresetSettings.WaystoneDropChance, ref activePresetSettings.WaystoneDropChance_Value);
        }
    }

    private float _filterWindowHeight = 100;
    public void RenderMapFilterWindow() {
        if (DXT.Window.Begin("MapQuickFilter", ref Settings.MapQuickFilter, new DXT.Window.Options { Title = "Map & Tablet Filter", LockWidth = 311, LockHeight = _filterWindowHeight })) {
            var startingPos = ImGui.GetCursorScreenPos();
            ImGui.Indent(3);

            if (DXT.Panel.Begin("MapFilterContents", new DXT.Panel.Options { Width = -3})) {
                ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new SVector2(3, 3));

                bool mapsSelected = !_showTabletPresets;
                if (DXT.Button.Draw("show_map_presets", ref mapsSelected, new DXT.Button.Options { Label = "Map presets", Width = 146 })) _showTabletPresets = false;
                ImGui.SameLine();
                bool tabletsSelected = _showTabletPresets;
                if (DXT.Button.Draw("show_tablet_presets", ref tabletsSelected, new DXT.Button.Options { Label = "Tablet presets", Width = 146 })) _showTabletPresets = true;
                ImGui.TextWrapped(_showTabletPresets
                    ? $"Active map preset: {(string.IsNullOrEmpty(Settings.SelectedStrategyName) ? Settings.ActivePresetName : Settings.SelectedStrategyName)}"
                    : $"Active tablet preset: {(Settings.TabletHighlights ? Settings.SelectedTabletStrategyName : "Off")}");
                ImGui.Separator();
                if (_showTabletPresets) DrawTabletPresets();
                else {
                for (int i = 0; i < Settings.Strategies.Count; i++) {
                    var option = Settings.Strategies[i];
                    bool selected = option.Name == Settings.SelectedStrategyName;
                    if (DXT.Button.Draw($"strategy_{option.Name}", ref selected, new DXT.Button.Options {
                        Label = option.Name, Width = 146, Tooltip = DXT.Tooltip.BasicOptions(option.Description)
                    })) {
                        Settings.SelectedStrategyName = option.Name;
                    }
                    if (i % 2 == 0 && i + 1 < Settings.Strategies.Count) ImGui.SameLine();
                }
                var strategy = Settings.Strategies.FirstOrDefault(s => s.Name == Settings.SelectedStrategyName);
                bool customSelected = strategy == null;
                if (DXT.Button.Draw("strategy_custom", ref customSelected, new DXT.Button.Options {
                    Label = "Custom presets", Width = 146, Tooltip = DXT.Tooltip.BasicOptions("Use your existing custom presets")
                })) {
                    Settings.SelectedStrategyName = "";
                    strategy = null;
                }
                if (strategy != null) {
                    ImGui.SameLine();
                    DXT.Button.Draw("strategy_edit", ref _editStrategy, new DXT.Button.Options { Label = "Edit criteria", Width = 146 });
                    ImGui.PushStyleColor(ImGuiCol.Text, Settings.FilterMatch_Color.ToImguiVec4());
                    ImGui.TextWrapped($"Good: {DescribeFilter(strategy.Good)}");
                    ImGui.PopStyleColor();
                    ImGui.PushStyleColor(ImGuiCol.Text, Settings.AccentFilterMatch_Color.ToImguiVec4());
                    ImGui.TextWrapped($"Great: {DescribeFilter(strategy.Great)}");
                    ImGui.PopStyleColor();
                    if (_editStrategy) {
                        bool editingGood = !_editGreat;
                        if (DXT.Button.Draw("edit_good", ref editingGood, new DXT.Button.Options { Label = "Edit good", Width = 146 })) _editGreat = false;
                        ImGui.SameLine();
                        bool editingGreat = _editGreat;
                        if (DXT.Button.Draw("edit_great", ref editingGreat, new DXT.Button.Options { Label = "Edit great", Width = 146 })) _editGreat = true;
                        ImGui.TextWrapped("Tick stats to use them; adjust values with the sliders. Great takes priority.");
                        ImGui.TextWrapped("Count = how many stat minimums must pass. Weight = sum of stats x weights.");
                        DrawFilterControls(_editGreat ? strategy.Great : strategy.Good);
                        if (_confirmStrategyReset == strategy.Name) {
                            if (DXT.Button.Draw("confirm_strategy_reset", new DXT.Button.Options { Label = "Confirm reset", Width = 146 })) {
                                var defaults = StrategyFilter.Defaults().First(s => s.Name == strategy.Name);
                                strategy.Good = defaults.Good;
                                strategy.Great = defaults.Great;
                                _confirmStrategyReset = "";
                            }
                            ImGui.SameLine();
                            if (DXT.Button.Draw("cancel_strategy_reset", new DXT.Button.Options { Label = "Cancel", Width = 146 })) _confirmStrategyReset = "";
                        }
                        else if (DXT.Button.Draw("reset_strategy", new DXT.Button.Options {
                            Label = "Reset this strategy",
                            Tooltip = DXT.Tooltip.BasicOptions("Restore both good and great criteria for this strategy")
                        })) {
                            _confirmStrategyReset = strategy.Name;
                        }
                    }
                }
                else {
                if (!Settings.Presets.Any(p => p.Name == Settings.ActivePresetName)) Settings.ActivePresetName = Settings.Presets[0].Name;
                int currentIndex = Settings.Presets.FindIndex(p => p.Name == Settings.ActivePresetName);

                if (DXT.Select.Draw("SelectedPreset", ref currentIndex, new DXT.Select.Options { Width = 170, Items = Settings.Presets.Select(p => p.Name).ToList() })) {
                    Settings.ActivePresetName = Settings.Presets[currentIndex].Name;
                }
                ImGui.SameLine();
                if (DXT.Button.Draw("New", new DXT.Button.Options { Label = "New", Width = 40, Tooltip = DXT.Tooltip.BasicOptions("Add a new preset") })) {
                    var newPreset = new MapFilterSettings("New Preset");
                    Settings.Presets.Add(newPreset);
                    Settings.ActivePresetName = "New Preset";
                }
                ImGui.SameLine();
                if (DXT.Button.Draw("Rename", new DXT.Button.Options { Label = "Ren", Width = 40, Tooltip = DXT.Tooltip.BasicOptions("Rename the selected preset") })) {
                    _renameBuffer = Settings.ActivePreset.Name;
                    DXT.PopupWindow.Open("Rename Preset");
                    //ImGui.OpenPopup("Rename Preset");
                }
                ImGui.SameLine();
                if (DXT.Button.Draw("Delete", new DXT.Button.Options { Label = "Del", Width = 40, Tooltip = DXT.Tooltip.BasicOptions("Delete the selected preset") })) {
                    if (Settings.Presets.Count > 1) {
                        if (Settings.AccentPresetName == Settings.Presets[currentIndex].Name) Settings.AccentPresetName = "";
                        Settings.Presets.RemoveAt(currentIndex);
                        Settings.ActivePresetName = Settings.Presets[0].Name;
                    }
                }
                PresetRenamePopup();
                DrawFilterControls(Settings.ActivePreset);
                }
                }

                ImGui.PopStyleVar();
                ImGui.Dummy(new SVector2(0, 0)); // Panel Bottom Padding
                DXT.Panel.End("MapFilterContents");
            }

            ImGui.Unindent(3);
            ImGui.Dummy(new SVector2(0, 3)); // Window Bottom Padding
            _filterWindowHeight = (ImGui.GetCursorScreenPos().Y - startingPos.Y) + 20;
            DXT.Window.End();
        }
    }

}
