using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities.Bank;

namespace MelvorBankOrganizer;

public sealed class BankPlanner
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly OrganizerConfig _config;
    private readonly string _folder;

    public BankPlanner(OrganizerConfig config, string folder)
    {
        _config = config;
        _folder = folder;
    }

    public BankPlan Build(Game game)
    {
        var bank = Bank(game);
        var current = bank.ExportConfiguration("整理前");
        var currentItems = current.ItemsInOrder.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var currentTabs = current.BankTabsInOrder.Select(t => t.Label).ToList();
        var quantities = bank.Stacks.ToDictionary(s => s.Item.Id, s => (long)s.Quantity, StringComparer.Ordinal);
        var items = new List<ItemExport>();
        var plannedItems = new List<BankConfiguration.BankItem>();
        var moves = 0;

        foreach (var item in game.Data.GetDataRegistryOutput<Item>().GetAllObjects().OrderBy(i => i.Id, StringComparer.Ordinal))
        {
            currentItems.TryGetValue(item.Id, out var existing);
            string currentTab = existing != null && existing.BankTabIndex >= 0 && existing.BankTabIndex < currentTabs.Count
                ? currentTabs[existing.BankTabIndex]
                : "";
            string target = _config.Classify(item, out string reason);
            if (reason != "物品例外规则" && currentTab.Length > 0
                && _config.PreserveExistingTabs.Contains(currentTab) && _config.Tabs.Contains(currentTab))
            {
                target = currentTab;
                reason = "保留人工归类";
            }

            int targetIndex = _config.Tabs.IndexOf(target);
            if (targetIndex < 0) throw new InvalidDataException($"目标标签未列入 tabs：{target}");
            if (existing != null && existing.BankTabIndex != targetIndex) moves++;
            quantities.TryGetValue(item.Id, out long quantity);
            items.Add(new ItemExport(
                item.Id,
                item.DisplayName.ToString(),
                item.Capabilities.Select(c => c.GetType().Name).ToList(),
                item.BankTags.Select(t => new ItemTag(t.BankTag.Id, t.BankTag.DisplayName.ToString(), t.IsProduct, t.IsIngredient)).ToList(),
                item.SellsFor?.Quantity ?? 0,
                target,
                reason,
                currentTab,
                quantity,
                existing?.IsLocked ?? false,
                existing?.IsPlaceholder ?? false));
            plannedItems.Add(new BankConfiguration.BankItem
            {
                Id = item.Id,
                BankTabIndex = targetIndex,
                IsLocked = existing?.IsLocked ?? false,
                IsPlaceholder = existing?.IsPlaceholder ?? false
            });
        }

        var targetTabs = _config.Tabs.Select(label => new BankConfiguration.BankTab
        {
            Label = label,
            IconItemId = current.BankTabsInOrder.FirstOrDefault(t => t.Label == label)?.IconItemId,
            Affinities = []
        }).ToList();
        foreach (var tab in targetTabs.Where(t => t.IconItemId == null))
            tab.IconItemId = items.FirstOrDefault(i => i.CurrentTab.Length > 0 && i.TargetTab == tab.Label)?.Id;

        var configuration = new BankConfiguration
        {
            DisplayName = "物品分类 · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            AutoSort = current.AutoSort,
            AutomaticItemPlaceholder = current.AutomaticItemPlaceholder,
            ItemSortingType = current.ItemSortingType,
            BankTabsInOrder = targetTabs,
            ItemsInOrder = plannedItems
        };
        var targets = _config.Tabs.ToDictionary(t => t, t => items.Count(i => i.TargetTab == t), StringComparer.Ordinal);
        return new BankPlan(configuration, items, new PreviewSummary(items.Count, currentItems.Count, moves, targets));
    }

    public void SavePlan(BankPlan plan)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "items.json"), JsonSerializer.Serialize(plan.Items, JsonOptions));
        File.WriteAllText(Path.Combine(_folder, "planned-bank-config.txt"), plan.Configuration.ToBase64String());
    }

    public int Apply(Game game, BankPlan plan)
    {
        var bank = Bank(game);
        Directory.CreateDirectory(_folder);
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string backup = bank.ExportConfiguration("应用分类前备份").ToBase64String();
        File.WriteAllText(Path.Combine(_folder, $"backup-{stamp}.txt"), backup);
        File.WriteAllText(Path.Combine(_folder, "last-backup.txt"), backup);
        bank.IsConfigurationLocked = false;
        bank.ImportConfiguration(plan.Configuration);
        return plan.Summary.Moves;
    }

    public bool Undo(Game game)
    {
        string path = Path.Combine(_folder, "last-backup.txt");
        if (!File.Exists(path)) return false;
        if (!BankConfiguration.TryParseBase64String(File.ReadAllText(path), out var backup))
            throw new InvalidDataException("上次备份无法读取");
        var bank = Bank(game);
        bank.IsConfigurationLocked = false;
        bank.ImportConfiguration(backup);
        return true;
    }

    private static BankInventoryComponent Bank(Game game) =>
        game.Entities.GetAllObjects().OfType<BankEntity>().FirstOrDefault()?.Inventory
        ?? throw new InvalidOperationException("没有找到银行，请先进入角色");
}

public sealed record BankPlan(BankConfiguration Configuration, List<ItemExport> Items, PreviewSummary Summary);
