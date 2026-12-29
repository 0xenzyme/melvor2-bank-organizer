using System;
using System.IO;
using System.Linq;
using GamesByMalcs.Melvor2;
using Godot;
using MelvorModLoader;

namespace MelvorBankOrganizer;

public sealed class BankOrganizerMod : IMod
{
    private ModContext _ctx = null!;
    private CanvasLayer _layer = null!;
    private Label _summary = null!;
    private Label _status = null!;
    private Tree _table = null!;
    private CheckBox _changedOnly = null!;
    private Button _apply = null!;
    private Button _undo = null!;
    private BankPlanner? _planner;
    private BankPlan? _plan;
    private Game? _game;
    private bool _applyArmed;
    private bool _undoArmed;
    private int _frame;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        BuildWindow();
        ctx.AddWindow("物品分类", Toggle, Key.F10);
        ctx.Frame += OnFrame;
        ctx.Log("Ready. F10 opens Bank Organizer.");
    }

    private void BuildWindow()
    {
        _layer = new CanvasLayer { Layer = 100, Visible = false, Name = "MelvorBankOrganizer" };
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(1100, 650) };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.11f, 0.98f),
            BorderColor = new Color(0.9f, 0.75f, 0.35f)
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(8);
        style.SetContentMarginAll(16);
        panel.AddThemeStyleboxOverride("panel", style);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        var title = new Label { Text = "物品分类", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 22);
        column.AddChild(title);
        var explanation = new Label
        {
            Text = "生成一次性原生银行配置。先预览，再确认应用；不自动出售，不在后台移动物品。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        column.AddChild(explanation);
        _summary = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(_summary);

        _table = new Tree
        {
            Columns = 5,
            ColumnTitlesVisible = true,
            HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Row,
            CustomMinimumSize = new Vector2(0, 360),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        string[] headers = ["物品", "当前标签", "目标标签", "数量", "分类依据"];
        int[] widths = [280, 170, 170, 100, 260];
        for (int i = 0; i < headers.Length; i++)
        {
            _table.SetColumnTitle(i, headers[i]);
            _table.SetColumnCustomMinimumWidth(i, widths[i]);
            _table.SetColumnExpand(i, i is 0 or 4);
            _table.SetColumnClipContent(i, true);
        }
        column.AddChild(_table);

        _changedOnly = new CheckBox { Text = "仅显示需要移动的物品", ButtonPressed = true };
        _changedOnly.Toggled += _ => FillTable();
        column.AddChild(_changedOnly);
        _status = new Label
        {
            Text = "打开窗口后会生成预览；完整物品清单写入 Mod 目录的 items.json。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        column.AddChild(_status);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        var refresh = new Button { Text = "重新生成预览" };
        refresh.Pressed += Refresh;
        _apply = new Button { Text = "应用分类", Disabled = true };
        _apply.Pressed += Apply;
        _undo = new Button { Text = "撤销上次应用" };
        _undo.Pressed += Undo;
        var close = new Button { Text = "关闭" };
        close.Pressed += () => SetVisible(false);
        foreach (var button in new[] { refresh, _apply, _undo, close }) buttons.AddChild(button);
        column.AddChild(buttons);

        panel.AddChild(column);
        center.AddChild(panel);
        _layer.AddChild(center);
        _ctx.Tree.Root.AddChild(_layer);
    }

    private void Toggle()
    {
        if (_layer.Visible)
        {
            SetVisible(false);
            return;
        }
        if (GameAccess.CurrentGame is not { IsSaveLoaded: true } game)
        {
            _ctx.Log("Open a character before using Bank Organizer.");
            return;
        }
        _game = game;
        SetVisible(true);
        Refresh();
    }

    private void Refresh()
    {
        if (_game == null) return;
        try
        {
            string configPath = Path.Combine(_ctx.Directory, "bank-rules.json");
            var config = OrganizerConfig.Load(configPath);
            _planner = new BankPlanner(config, _ctx.Directory);
            _plan = _planner.Build(_game);
            _planner.SavePlan(_plan);
            _summary.Text = $"物品总数 {_plan.Summary.TotalItems:N0} · 银行已有 {_plan.Summary.OwnedItems:N0} · 需要移动 {_plan.Summary.Moves:N0}　"
                + string.Join("　", _plan.Summary.Targets.Select(t => $"{t.Key}: {t.Value:N0}"));
            _status.Text = $"预览已生成，完整清单位于 {_ctx.Directory}/items.json。应用前会自动备份当前银行配置。";
            _apply.Disabled = false;
            ResetConfirmation();
            FillTable();
            _ctx.Log($"Preview: {_plan.Summary.TotalItems} items, {_plan.Summary.Moves} moves.");
        }
        catch (Exception error)
        {
            _plan = null;
            _apply.Disabled = true;
            _status.Text = "生成预览失败：" + error.Message;
            _ctx.Log("Preview failed: " + error);
        }
    }

    private void FillTable()
    {
        _table.Clear();
        if (_plan == null) return;
        var root = _table.CreateItem();
        var rows = _plan.Items.Where(i => i.CurrentTab.Length > 0);
        if (_changedOnly.ButtonPressed)
            rows = rows.Where(i => i.CurrentTab != i.TargetTab);
        foreach (var item in rows.Take(1000))
        {
            var row = _table.CreateItem(root);
            row.SetText(0, item.Name);
            row.SetTooltipText(0, item.Id);
            row.SetText(1, item.CurrentTab);
            row.SetText(2, item.TargetTab);
            row.SetText(3, item.Quantity.ToString("N0"));
            row.SetText(4, item.Reason);
        }
    }

    private void Apply()
    {
        if (_game == null || _planner == null || _plan == null) return;
        if (!_applyArmed)
        {
            _applyArmed = true;
            _undoArmed = false;
            _apply.Text = "再次点击确认应用";
            _undo.Text = "撤销上次应用";
            _status.Text = $"将把 {_plan.Summary.Moves:N0} 个现有物品归位，并写入全部物品的默认标签。请再次点击确认。";
            return;
        }
        try
        {
            int moves = _planner.Apply(_game, _plan);
            _ctx.Log($"Applied bank organization: {moves} moves.");
            Refresh();
            _status.Text = $"分类已应用，{moves:N0} 个物品完成归位。原配置已备份，可使用“撤销上次应用”恢复。";
        }
        catch (Exception error)
        {
            _status.Text = "应用失败：" + error.Message;
            _ctx.Log("Apply failed: " + error);
            ResetConfirmation();
        }
    }

    private void Undo()
    {
        if (_game == null || _planner == null) return;
        if (!_undoArmed)
        {
            _undoArmed = true;
            _applyArmed = false;
            _undo.Text = "再次点击确认撤销";
            _apply.Text = "应用分类";
            _status.Text = "撤销会恢复本次应用前的标签、物品位置、锁定和占位符。请再次点击确认。";
            return;
        }
        try
        {
            if (!_planner.Undo(_game))
            {
                _status.Text = "还没有可撤销的备份。";
            }
            else
            {
                _ctx.Log("Restored the bank configuration from the last backup.");
                Refresh();
                _status.Text = "已恢复上次应用前的银行配置。";
            }
        }
        catch (Exception error)
        {
            _status.Text = "撤销失败：" + error.Message;
            _ctx.Log("Undo failed: " + error);
        }
        ResetConfirmation();
    }

    private void OnFrame()
    {
        if (!_layer.Visible || ++_frame % 30 != 0) return;
        var current = GameAccess.CurrentGame;
        if (current == null || current.IsSaveLoaded != true || !ReferenceEquals(current, _game))
        {
            SetVisible(false);
            _game = null;
            _plan = null;
        }
    }

    private void SetVisible(bool visible)
    {
        _layer.Visible = visible;
        if (!visible) ResetConfirmation();
    }

    private void ResetConfirmation()
    {
        _applyArmed = false;
        _undoArmed = false;
        _apply.Text = "应用分类";
        _undo.Text = "撤销上次应用";
    }
}
