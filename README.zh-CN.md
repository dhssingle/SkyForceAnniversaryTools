# Sky Force Anniversary Tools 使用说明

[English](README.md) · **简体中文**

适用于 Windows x64 上的 Steam 版《Sky Force Anniversary》。工具可为 **Party Animal** 成就添加本地飞行员救援，可按需修改攻击力与攻击速度，也可以调整 VIP 出现概率与卡片掉落。发布版采用 .NET 11 Native AOT 编译，可直接运行 `SkyForceAnniversaryTools.exe`，无需另装 .NET。

## 找到游戏目录并安装

下载并解压 `SkyForceAnniversaryTools-win-x64.zip`。[最新版本](https://github.com/dhssingle/SkyForceAnniversaryTools/releases/latest)

1. 退出游戏。在 Steam 库中右键点击 **Sky Force Anniversary**，选择 **管理 → 浏览本地文件**（**Manage → Browse local files**）。打开的文件夹应包含 `Sky Force Anniversary.exe` 和 `Sky Force Anniversary_Data`。[Steam 支持](https://help.steampowered.com/en/faqs/view/4DBA-E6A9-1115-7852)
2. 将整个 `SkyForceAnniversaryTools` 文件夹放入 `Sky Force Anniversary_Data`，然后双击 `SkyForceAnniversaryTools.exe`。工具按自身所在位置查找游戏文件，Steam 库可以位于任意本地盘符，路径也可以包含空格或中文。[Steam 库位置说明](https://help.steampowered.com/en/faqs/view/4BD4-4528-6B2E-8327)
   - 默认 Steam 库下的游戏目录为 `C:\Program Files (x86)\Steam\steamapps\common\Sky Force Anniversary`。
   - 自定义 Steam 库下的游戏目录可以是 `D:\游戏库\Steam Library\steamapps\common\Sky Force Anniversary`。
3. 在英文菜单中选 `1  Install the latest game patch`。看到 `Installation complete.` 后，从 Steam 启动游戏。如果工具显示 `The latest game patch is installed.`，可以直接启动游戏。

放置后的目录结构如下。

```text
Sky Force Anniversary\
├─ Sky Force Anniversary.exe
└─ Sky Force Anniversary_Data\
   ├─ Managed\
   │  └─ Assembly-CSharp.dll
   └─ SkyForceAnniversaryTools\
      ├─ SkyForceAnniversaryTools.exe
      ├─ SkyForceAnniversaryTools.ini
      ├─ README.md
      └─ README.zh-CN.md
```

## 修改设置

可以使用英文菜单，也可以直接编辑与程序同目录的 `SkyForceAnniversaryTools.ini`。保留 `[SkyForceAnniversaryTools]` 节名。概率填写整数，例如 `25` 代表 25%，`Default` 使用游戏原有概率。攻击力和攻击速度填写游戏正常数值的百分比整数：`100` 为不修改，`200` 为两倍。

保存一项设置后，菜单会显示更新后的值，可以继续修改其他设置。选择 `0` 退出。

| 菜单 | INI 键 | 可填值 | 生效时机 |
| --- | --- | --- | --- |
| `3` | `PilotCount` | `1`–`20` | 下次开始战役第 1 关时生成对应数量的虚拟飞行员 |
| `4` | `VipChance` | `0`–`100` 或 `Default` | 下次启动游戏。需先完成第 4 关 |
| `5` | `CardChance` | `0`–`100` 或 `Default` | 下次开始战役关卡。只对能够掉落卡片的箱子生效 |
| `6` | `VipStage` | 已解锁的 `1`–`9` 或 `Random` | 下次启动游戏。`Random` 从已解锁关卡中选择 |
| `7` | `CardStage` | `1`–`9` 或 `All` | 下次开始战役关卡。`All` 将自定义掉率应用到所有战役关卡 |
| `9` | `AttackPower` | `10`–`100000` | 下次开始任意关卡时。按百分比放大你的武器伤害 |
| `10` | `AttackSpeed` | `10`–`1000` | 下次开始任意关卡时。按百分比提高主武器与导弹的自动射击频率 |

要推进 **Party Animal**，进入战役第 1 关，在游戏里逐个救援出现的虚拟飞行员。

自定义掉率在击破可掉卡的箱子时生效。只有当前关卡和难度还有未收集的卡片时才会掉落，每局最多掉一张。拾取卡片并完成关卡后，游戏才会将它记入收藏。启用自定义掉率时，关卡开始后可在 `Sky Force Anniversary_Data\output_log.txt` 查看符合条件的卡片数量。

选择菜单 `8  Show remaining card drops by stage and difficulty`，可按本机已保存的进度查看每个战役关卡、每种难度的可掉落卡片数量。尚未解锁的关卡和难度会标为 `Locked`。表格覆盖整个战役，自定义掉率按 INI 中指定的关卡生效。

攻击力在武器造成伤害时生效：适用于普通子弹、激光和 MegaBomb，并与游戏自身的升级和卡片加成叠加。攻击速度会加快主武器与导弹的自动射击计时。激光是持续光束，MegaBomb 需手动引爆，因此这两者不会加速。游戏每帧最多开火一次，设置得非常高时实际射速也会受此限制。敌人的伤害和生命值不会被修改。每次关卡开始时，实际生效的百分比会写入 `Sky Force Anniversary_Data\output_log.txt`；如果进入关卡后才编辑 INI，新值会在下一关开始时生效。

## 恢复原版与移动安装位置

- **恢复原版**。先退出游戏，再选 `2  Restore the original game files`。恢复会使用安装补丁时保存于 `Managed` 的原版备份，INI 会保留，重新安装补丁时可继续使用。
- **移动到其他 Steam 库或电脑**。如果旧位置已打补丁，先恢复原版。移动或安装好游戏后，用 Steam 的「浏览本地文件」打开新位置，将工具文件夹连同 INI 放进新位置的 `Sky Force Anniversary_Data`，再安装补丁。
- **从旧版 PartyAnimalRescue 升级**。要沿用旧设置，将旧工具文件夹留在同一个 `Sky Force Anniversary_Data` 下。如果新版目录里已经有 INI，先把该文件移到别处备份，再运行新版以迁移旧设置。

## 查看状态与排查问题

也可以在 PowerShell 中打开含有 `Sky Force Anniversary.exe` 的游戏目录，然后运行以下命令。每条命令可单独执行。

```powershell
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' status
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' cards
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' install
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' restore
```

`reset` 与 `restore` 相同，对应菜单 `2`。

- **找不到游戏程序集**。用 Steam 重新打开实际安装目录，按上面的结构检查工具文件夹位置。
- **无法写入游戏目录**。检查当前 Windows 账户是否拥有该 Steam 库目录的写入权限。
- **游戏文件版本不受支持，或原版备份缺失**。工具会停止替换文件。要让 Steam 恢复原版，可以在游戏的 **属性 → 已安装文件** 中选择 **验证游戏文件的完整性**。Steam 恢复原版后，如仍需使用工具，再运行 `status` 检查补丁状态。[Steam 验证文件说明](https://help.steampowered.com/en/faqs/view/21F5-8D5D-0141-7A5E)

## 从源码发布 Native AOT

源码目录结构如下。

```text
SkyForceAnniversaryTools\
├─ SkyForceAnniversaryTools.ini
├─ README.md
├─ README.zh-CN.md
└─ source\
   ├─ SkyForceAnniversaryTools.csproj
   ├─ Program.cs
   ├─ IniConfiguration.cs
   ├─ CardAvailability.cs
   ├─ RescuePatch.cs
   ├─ ProbabilityPatch.cs
   └─ CombatPatch.cs
```

构建机需要 .NET 11 SDK，以及 Visual Studio 的「使用 C++ 的桌面开发」工作负载和 Windows SDK。在包含 `source` 子目录的源码项目根目录中运行以下命令。[Microsoft Native AOT 文档](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/?tabs=windows)

```powershell
dotnet publish '.\source\SkyForceAnniversaryTools.csproj' -c Release -r win-x64 -o '.\publish'
```

将 `publish` 中的 `SkyForceAnniversaryTools.exe` 放入 `Sky Force Anniversary_Data` 下的工具安装目录。构建时 Mono.Cecil 可能报告调试符号解析相关的裁剪警告。游戏补丁流程无需读写调试符号。

如果本机没有 Visual Studio 的 C++ 工具链，可以使用不需要 C++ 链接器的框架依赖发布。运行这种发布需要 .NET 11 运行时，工具目录中还会包含 `SkyForceAnniversaryTools.dll`、运行时配置文件和 Mono.Cecil 程序集：

```powershell
dotnet publish '.\source\SkyForceAnniversaryTools.csproj' -c Release -p:PublishAot=false -p:SelfContained=false -p:PublishReadyToRun=false -o '.\publish-fd'
```
