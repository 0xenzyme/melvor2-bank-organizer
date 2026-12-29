using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GamesByMalcs.Melvor2.Data.Items;

namespace MelvorBankOrganizer;

public sealed class OrganizerConfig
{
    public List<string> Tabs { get; set; } = ["Inbox", "Equipment & Tools", "Materials", "Consumables", "Box", "Sell Pile"];
    public List<string> PreserveExistingTabs { get; set; } = ["Sell Pile"];
    public List<string> MaterialSkillTags { get; set; } = [];
    public List<string> ConsumableProductTags { get; set; } = [];
    public Dictionary<string, string> Overrides { get; set; } = new(StringComparer.Ordinal);

    public static OrganizerConfig Load(string path)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        var config = JsonSerializer.Deserialize<OrganizerConfig>(File.ReadAllText(path), options)
            ?? throw new InvalidDataException("配置文件为空");
        if (config.Tabs.Count == 0 || config.Tabs[0] != "Inbox")
            throw new InvalidDataException("tabs 的第一项必须是 Inbox");
        if (config.Tabs.Distinct(StringComparer.Ordinal).Count() != config.Tabs.Count)
            throw new InvalidDataException("tabs 不能包含重名标签");
        if (config.Tabs.Count > 50)
            throw new InvalidDataException("游戏最多支持 50 个标签");
        foreach (string required in new[] { "Equipment & Tools", "Materials", "Consumables", "Box" })
            if (!config.Tabs.Contains(required))
                throw new InvalidDataException($"tabs 缺少必需标签：{required}");
        return config;
    }

    public string Classify(Item item, out string reason)
    {
        if (TryOverride(item, out string target))
        {
            reason = "物品例外规则";
            return target;
        }

        var capabilities = item.Capabilities.Select(c => c.GetType().Name).ToList();
        var tags = item.BankTags.Select(t => new ItemTag(t.BankTag.Id, t.BankTag.DisplayName.ToString(), t.IsProduct, t.IsIngredient)).ToList();
        if (capabilities.Any(c => c is "EquipmentCapability" or "WeaponCapability"))
        {
            reason = "装备能力";
            return "Equipment & Tools";
        }
        if (capabilities.Contains("OpenableCapability"))
        {
            reason = "宝箱、鸟巢或其他可开启物品";
            return "Box";
        }
        if (capabilities.Any(c => c is "FishingBaitCapability" or "BuryCapability"))
        {
            reason = "可直接使用";
            return "Consumables";
        }
        if (tags.Any(t => t.IsProduct && Matches(t, ConsumableProductTags)))
        {
            reason = "烹饪或药水等制成品";
            return "Consumables";
        }
        if (capabilities.Any(c => c is "ToolbeltCapability" or "HuntingTrapCapability"))
        {
            reason = "技能工具能力";
            return "Equipment & Tools";
        }
        if (tags.Any(t => Matches(t, MaterialSkillTags)))
        {
            reason = "原材料技能标签";
            return "Materials";
        }
        if (capabilities.Contains("FoodCapability"))
        {
            reason = "可直接食用";
            return "Consumables";
        }

        reason = "未匹配，留在收件箱";
        return "Inbox";
    }

    private bool TryOverride(Item item, out string target)
    {
        string localId = item.Id.Contains(':') ? item.Id[(item.Id.IndexOf(':') + 1)..] : item.Id;
        if (Overrides.TryGetValue(item.Id, out target!) || Overrides.TryGetValue(localId, out target!))
        {
            if (!Tabs.Contains(target))
                throw new InvalidDataException($"{item.Id} 的目标标签不存在：{target}");
            return true;
        }
        target = "";
        return false;
    }

    private static bool Matches(ItemTag tag, List<string> configured) =>
        configured.Any(name => tag.Id.Equals(name, StringComparison.OrdinalIgnoreCase)
            || tag.Id.EndsWith(":" + name, StringComparison.OrdinalIgnoreCase)
            || tag.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}

public sealed record ItemTag(string Id, string Name, bool IsProduct, bool IsIngredient);

public sealed record ItemExport(
    string Id,
    string Name,
    List<string> Capabilities,
    List<ItemTag> Tags,
    long SellPrice,
    string TargetTab,
    string Reason,
    string CurrentTab,
    long Quantity,
    bool IsLocked,
    bool IsPlaceholder);

public sealed record PreviewSummary(int TotalItems, int OwnedItems, int Moves, Dictionary<string, int> Targets);
