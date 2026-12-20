# Sky Force Anniversary Tools

**English** · [简体中文](README.zh-CN.md)

A Windows x64 tool for the Steam version of Sky Force Anniversary. It adds local pilot rescues for the **Party Animal** achievement, optional attack power and attack speed modifiers, and lets you adjust VIP appearances and card drops. The published executable uses .NET 11 Native AOT and runs without a separate .NET installation.

## Install the game patch

Download `SkyForceAnniversaryTools-win-x64.zip` and extract it. [Latest release](https://github.com/dhssingle/SkyForceAnniversaryTools/releases/latest)

1. Close the game. In your Steam Library, right-click **Sky Force Anniversary** and choose **Manage → Browse local files**. The folder that opens should contain `Sky Force Anniversary.exe` and `Sky Force Anniversary_Data`. [Steam Support](https://help.steampowered.com/en/faqs/view/4DBA-E6A9-1115-7852)
2. Copy the `SkyForceAnniversaryTools` folder into `Sky Force Anniversary_Data` and run `SkyForceAnniversaryTools.exe`. The tool locates the game files relative to its executable. Steam libraries on other drives and paths with spaces or Chinese characters are supported. [Steam library locations](https://help.steampowered.com/en/faqs/view/4BD4-4528-6B2E-8327)
   - Default Steam library example `C:\Program Files (x86)\Steam\steamapps\common\Sky Force Anniversary`
   - Custom Steam library example `D:\游戏库\Steam Library\steamapps\common\Sky Force Anniversary`
3. Select `1  Install the latest game patch`. Once you see `Installation complete.`, launch the game from Steam. If you see `The latest game patch is installed.`, you can launch the game right away.

The game and tool folders should be arranged as follows.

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

## Change settings

Use the menu or edit `SkyForceAnniversaryTools.ini` next to the executable. Keep the `[SkyForceAnniversaryTools]` section name. Enter chances as whole numbers, so `25` means 25%. `Default` uses the game's original odds. Attack power and attack speed are whole-number percentages of the game's normal values: `100` leaves the game unchanged and `200` doubles the value.

After saving a setting, the menu shows the updated values and accepts another change. Select `0` to exit.

| Menu | INI key | Values | When it takes effect |
| --- | --- | --- | --- |
| `3` | `PilotCount` | `1`–`20` | The next time you start campaign Stage 1 |
| `4` | `VipChance` | `0`–`100` or `Default` | The next time you launch the game. Complete Stage 4 first. |
| `5` | `CardChance` | `0`–`100` or `Default` | The next time you start a campaign stage. Applies to boxes that can drop cards. |
| `6` | `VipStage` | An unlocked stage from `1` to `9`, or `Random` | The next time you launch the game. `Random` selects from unlocked stages. |
| `7` | `CardStage` | `1`–`9` or `All` | The next time you start a campaign stage. `All` applies custom odds to every campaign stage. |
| `9` | `AttackPower` | `10`–`100000` | The next time you start a stage. Scales damage dealt by your weapons. |
| `10` | `AttackSpeed` | `10`–`1000` | The next time you start a stage. Scales the auto-fire rate of your guns and Missile. |

To progress toward **Party Animal**, play campaign Stage 1 and rescue the pilots that appear.

The custom card chance applies when you destroy a box that can drop cards. The game needs an uncollected card eligible for that stage and difficulty, and it can drop one card per run. Pick up the card and complete the stage to keep it. When a custom chance is active, `Sky Force Anniversary_Data\output_log.txt` shows the number of eligible cards when the stage starts.

Select `8  Show remaining card drops by stage and difficulty` to see the number of eligible cards for each campaign stage and difficulty. The table uses your local saved progress and marks locked stages and difficulties. It covers the whole campaign. Custom odds follow the target stage in the INI.

Attack power is applied when your weapons deal damage: it covers normal bullets, the Laser beam and the MegaBomb, and stacks with the game's own upgrades and card bonuses. Attack speed accelerates the auto-fire timer for your guns and Missile. The Laser is a continuous beam and MegaBomb is manually triggered, so they are not sped up. The game fires at most once per frame, which caps the effective speed at very high settings. Enemy damage and health are not changed. The effective values are logged in `Sky Force Anniversary_Data\output_log.txt` at each stage start; if you edit the INI while in a stage, the new values apply from the next stage start.

## Restore, move, or upgrade

- **Restore the original game files.** Close the game and select `2  Restore the original game files`. The tool restores the backup saved in `Managed` during installation. Your INI settings are kept for the next install.
- **Move to another Steam library or PC.** Restore the original game files before moving a patched installation. After moving or installing the game, use **Browse local files** to open the new location, copy the tool folder and its INI into `Sky Force Anniversary_Data`, and install the patch again.
- **Upgrade from PartyAnimalRescue.** To migrate settings, leave the old tool folder inside the same `Sky Force Anniversary_Data`. If the new tool folder already contains an INI, move it elsewhere as a backup before running the new tool.

## Check status and troubleshoot

Open PowerShell in the folder containing `Sky Force Anniversary.exe`. Run any of these commands individually.

```powershell
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' status
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' cards
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' install
& '.\Sky Force Anniversary_Data\SkyForceAnniversaryTools\SkyForceAnniversaryTools.exe' restore
```

`reset` is an alias for `restore`. Both correspond to menu option `2`.

- **Game assembly could not be found.** Open the installed game's folder from Steam and compare the tool's location with the folder tree above.
- **Access denied.** Check that your Windows account can write to the game's Steam library folder.
- **Unsupported game file or missing original backup.** Steam can restore the original game files. Open **Properties → Installed Files → Verify integrity of game files**, then run `status` again to check the installation. [Steam file verification guide](https://help.steampowered.com/en/faqs/view/21F5-8D5D-0141-7A5E)

## Build from source

The source is organized as follows.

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

Install the .NET 11 SDK, the Visual Studio **Desktop development with C++** workload, and the Windows SDK. Run this command from the source project's root directory, which contains the `source` folder. [Microsoft Native AOT documentation](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/?tabs=windows)

```powershell
dotnet publish '.\source\SkyForceAnniversaryTools.csproj' -c Release -r win-x64 -o '.\publish'
```

Copy `SkyForceAnniversaryTools.exe` from `publish` into the installed tool folder under `Sky Force Anniversary_Data`. Mono.Cecil may emit trimming warnings about debug symbol loading. The patching workflow runs without debug symbols.

Without Visual Studio's C++ tools you can publish a framework-dependent build instead. It requires the .NET 11 runtime, and the tool folder then also contains `SkyForceAnniversaryTools.dll`, the runtime config files, and the Mono.Cecil assemblies:

```powershell
dotnet publish '.\source\SkyForceAnniversaryTools.csproj' -c Release -p:PublishAot=false -p:SelfContained=false -p:PublishReadyToRun=false -o '.\publish-fd'
```
