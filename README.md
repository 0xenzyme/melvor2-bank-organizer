# Melvor Bank Organizer

《Melvor Idle 2》的物品分类 Mod。读取游戏当前的物品数据库，生成原生银行配置，先预览，再由玩家确认应用。

## 功能

- 默认建立 `Inbox`、`Equipment & Tools`、`Materials`、`Consumables`、`Box`、`Sell Pile` 六个标签。
- 读取物品 ID、能力、技能产物与原料标签，不依赖物品名称猜测分类。
- 种子、原作物和制作原料进入 `Materials`；熟食、药水等进入 `Consumables`；宝箱、鸟巢和种子包等进入 `Box`。
- 显示现有物品的当前位置、目标位置、数量和分类依据。
- 二次点击确认应用，自动备份，并支持撤销上次应用。
- 保留物品的锁定和占位符状态。
- 支持通过 JSON 指定物品例外规则。
- 不自动出售物品，不在后台反复移动物品。

已在 macOS Apple Silicon、游戏 `0.11.9-alpha.7`、Astrolabe Loader `0.5.17` 上验证。

## 安装

需要 Astrolabe Loader 或与其 API 兼容的 Melvor Mod Loader。macOS Apple Silicon 使用 [Astrolabe Loader](https://github.com/Astrolabe-Melvor/loader)；Windows 安装方式未实测。

1. 关闭游戏并备份存档。
2. 安装 Mod Loader。
3. 从 [Releases](../../releases/latest) 下载最新的 `MelvorBankOrganizer-v<版本>.zip`。
4. 将压缩包解压到游戏目录，确保文件路径为：

   ```text
   mods/MelvorBankOrganizer/MelvorBankOrganizer.dll
   mods/MelvorBankOrganizer/bank-rules.json
   ```

5. 启动游戏，进入角色后按 `F10`。

macOS 默认游戏目录为：

```text
~/Library/Application Support/Steam/steamapps/common/Melvor Idle 2
```

也可在终端中安装，替换下面的版本号为实际下载版本：

```bash
ditto -x -k ~/Downloads/MelvorBankOrganizer-v0.2.0.zip \
  "$HOME/Library/Application Support/Steam/steamapps/common/Melvor Idle 2"
```

在 Windows 上，可通过 Steam 的“Melvor Idle 2 → 管理 → 浏览本地文件”打开游戏目录，再将 ZIP 解压到该目录。

## 使用

1. 进入角色，按 `F10`。
2. 检查标签统计和物品移动预览。
3. 取消勾选“仅显示需要移动的物品”，可查看银行中的全部现有物品。
4. 点击“重新生成预览”可读取最新的银行状态和 JSON 配置。
5. 点击“应用分类”，阅读提示后再次点击确认。

每个角色只需应用一次。分类结果保存在角色的银行配置中，重启游戏不需要重新应用。之后手动移动物品也仍然有效。

完整物品清单和本次原生配置会写入：

```text
mods/MelvorBankOrganizer/items.json
mods/MelvorBankOrganizer/planned-bank-config.txt
```

应用前会生成带时间戳的备份，`last-backup.txt` 用于“撤销上次应用”。撤销本身不会删除已有的时间戳备份。

游戏更新引入的全新物品会进入 `Inbox`。如需为它们生成默认分类，可更新 Mod 后重新预览并应用。

## 默认分类

| 标签 | 内容 |
| --- | --- |
| `Inbox` | 未识别物品和无法匹配规则的物品 |
| `Equipment & Tools` | 武器、防具、技能工具、陷阱等 |
| `Materials` | 种子、原作物、矿石、木材、符文、制作原料等 |
| `Consumables` | 熟食、药水、诱饵和其他直接消耗品 |
| `Box` | 宝箱、鸟巢、种子包和其他具有 `OpenableCapability` 的物品 |
| `Sell Pile` | 玩家自行指定的待出售物品；Mod 不会自动出售 |

分类优先使用具体物品例外，其次识别装备、可开启物、制成品、工具、原料和食物能力。`preserveExistingTabs` 中的现有人工归类也会保留，默认包含 `Sell Pile`。

## JSON 配置

源码目录和安装目录中都有 `bank-rules.json`。游戏实际读取安装目录中的文件。

```json
{
  "tabs": [
    "Inbox",
    "Equipment & Tools",
    "Materials",
    "Consumables",
    "Box",
    "Sell Pile"
  ],
  "preserveExistingTabs": ["Sell Pile"],
  "overrides": {
    "MelvorBase:ItemId": "Sell Pile"
  }
}
```

`overrides` 支持完整物品 ID 或省略命名空间的本地 ID。物品 ID 可在生成的 `items.json` 中查找，目标标签必须已经列入 `tabs`。

`tabs` 第一项必须是 `Inbox`。当前分类器还要求保留 `Equipment & Tools`、`Materials`、`Consumables` 和 `Box`。如需修改标签结构，请同时调整这些配置。

修改后点击“重新生成预览”。只有主动应用时，配置才会写入银行；如果不再应用，之前的 JSON 修改不会影响游戏。

## 从源码构建

需要 .NET 10 SDK、已安装的 Steam 版游戏和 Mod Loader。

在默认 macOS 游戏目录下：

```bash
dotnet build -c Release
```

输出文件位于 `bin/Release/net10.0/`。将 `MelvorBankOrganizer.dll` 和 `bank-rules.json` 复制到游戏目录的 `mods/MelvorBankOrganizer` 即可。

自定义游戏、游戏数据或 Loader 路径时：

```bash
dotnet build -c Release \
  -p:GameDir="/path/to/Melvor Idle 2" \
  -p:GameData="/path/to/data_GamesByMalcs.Melvor2" \
  -p:LoaderDir="/path/to/data_MelvorModLoader"
```

## 卸载

关闭游戏，删除 `mods/MelvorBankOrganizer` 文件夹。银行中已有的标签和物品位置会保留；如需恢复整理前的布局，请先在游戏内使用撤销功能，或保留应用前的时间戳备份。

本项目是非官方社区 Mod，与 Games by Malcs 和 Jagex 无关。
