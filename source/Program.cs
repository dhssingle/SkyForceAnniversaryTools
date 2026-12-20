using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

internal static class Program
{
    private const string ProductName = "Sky Force Anniversary Tools";
    private const string OriginalHash = "D22B40525227D79C1FCD8B117013C3E5F76B9E70135708362E55D302FCA9A073";
    private const string LegacyPatchHash = "BD811BFDF83D482E129E615292FEEDCB40E41DE323E29D76ADE6A9F5C806EE97";
    private const string PilotCountPatchHash = "731105FB7DF32EC808016EEF0C7797FE94876C7E5BFF82CE335F70F3D21FF3E7";
    private const string ProbabilityPatchHash = "48994D680FA0CC28F9AD459B95482F4B260911988F7F4C33C20D359E8AF42BDA";
    private const string StageTargetPatchHash = "84E5F84CDA0E185CC0B4AAB6FBF1C69E6574365A8EF50DAD56F181BC60145D77";
    private const string IniPatchHash = "AE2F45660E4C76C0E73785616F612A4E6E593D23141E724B74C75926A4D8410D";
    private const string RenamedPatchHash = "B34B095F02A8524F7FFD84A063F01C4DEE211333B367D9E59AE4773D6D1D281B";
    private const string PreCombatPatchHash = "87C57AC806D9B453495FCC72C474BA9AA4E594F0EBF1DA480047980A582B906A";

    private enum Installation { Original, LegacyPatch, CurrentPatch }
    private sealed class ProgramError(string message) : Exception(message) { }

    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        bool interactive = args.Length == 0 && !Console.IsInputRedirected;
        try
        {
            string gameData = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
            string assembly = Path.Combine(gameData, "Managed", "Assembly-CSharp.dll");
            string backup = assembly + ".PartyAnimalRescue.original";
            string configPath = Path.Combine(gameData, IniConfiguration.RelativePath);
            string command = args.Length == 0 ? "status" : args[0].ToLowerInvariant();

            bool validCommand = command switch
            {
                "count" or "vip" or "card" or "vip-stage" or "card-stage" or "attack-power" or "attack-speed" => args.Length == 2,
                "status" or "install" or "restore" or "reset" or "cards" => args.Length <= 1,
                _ => false
            };
            if (!validCommand)
                throw new ProgramError("Invalid command. Run SkyForceAnniversaryTools.exe with status, install, restore (alias reset), cards, count <1-20>, " +
                    "vip <0-100|default>, card <0-100|default>, vip-stage <1-9|random>, card-stage <1-9|all>, " +
                    "attack-power <10-100000>, or attack-speed <10-1000>.");

            using var installationLock = new Mutex(false, @"Local\SkyForceAnniversary.PartyAnimalRescue");
            string? input = args.Length == 2 ? args[1] : null;
            Installation RunLocked(string operation, bool showStatus)
            {
                return WithInstallationLock(installationLock, () =>
                {
                    Installation state = DetectInstallation(assembly, backup);
                    IniConfiguration.Initialize(configPath, gameData);
                    if (showStatus)
                        PrintStatus(state, File.ReadAllText(configPath));
                    RunCommand(operation, assembly, backup, configPath, state, interactive, input);
                    return state;
                });
            }

            if (!interactive)
            {
                RunLocked(command, showStatus: true);
                return 0;
            }

            Console.Title = ProductName;
            Console.WriteLine(ProductName);
            while (true)
            {
                Installation state = RunLocked("status", showStatus: true);
                PrintMenu(state);
                string? selection = Console.ReadLine()?.Trim();
                if (selection is null or "0")
                    return 0;
                if (selection.Length == 0)
                    continue;

                string? operation = selection switch
                {
                    "1" when state != Installation.CurrentPatch => "install",
                    "2" when state != Installation.Original => "restore",
                    "3" => "count",
                    "4" => "vip",
                    "5" => "card",
                    "6" => "vip-stage",
                    "7" => "card-stage",
                    "8" => "cards",
                    "9" => "attack-power",
                    "10" => "attack-speed",
                    _ => null
                };
                if (operation == null)
                {
                    Console.WriteLine("Invalid option. Choose a number shown in the menu.");
                    continue;
                }

                try
                {
                    RunLocked(operation, showStatus: false);
                }
                catch (Exception error) when (error is ProgramError or IOException or UnauthorizedAccessException)
                {
                    PrintError(error);
                }
                if (operation == "cards")
                {
                    Console.WriteLine("Press Enter to return to the menu.");
                    Console.ReadLine();
                }
                Console.WriteLine();
            }
        }
        catch (Exception error)
        {
            PrintError(error);
            if (interactive)
            {
                Console.WriteLine("Press Enter to close this window.");
                Console.ReadLine();
            }
            return 1;
        }
    }

    private static Installation WithInstallationLock(Mutex installationLock, Func<Installation> action)
    {
        try
        {
            if (!installationLock.WaitOne(TimeSpan.FromSeconds(5)))
                throw new ProgramError($"{ProductName} is already running.");
        }
        catch (AbandonedMutexException)
        {
            // This process now owns the mutex and can verify the on-disk files.
        }

        try
        {
            return action();
        }
        finally
        {
            installationLock.ReleaseMutex();
        }
    }

    private static void PrintStatus(Installation state, string config)
    {
        Console.WriteLine(state switch
        {
            Installation.CurrentPatch => "The latest game patch is installed.",
            Installation.LegacyPatch => "An older game patch is installed. Update it to use the latest settings.",
            _ => "The original game files are in use."
        });
        int pilotCount = ReadSavedNumber(config, IniConfiguration.PilotCount, RescuePatch.DefaultCount, RescuePatch.MinCount, RescuePatch.MaxCount);
        Console.WriteLine($"Virtual pilots per run: {pilotCount} (allowed range {RescuePatch.MinCount}-{RescuePatch.MaxCount}).");
        Console.WriteLine($"VIP appearance chance: {FormatChance(ReadSavedNumber(config, IniConfiguration.VipChance, RescuePatch.DefaultChance, 0, 100))}.");
        Console.WriteLine($"VIP target stage: {FormatStage(ReadSavedNumber(config, IniConfiguration.VipStage, 0, 1, RescuePatch.LastCampaignStage), "Random unlocked stage")}.");
        Console.WriteLine($"Card drop chance: {FormatChance(ReadSavedNumber(config, IniConfiguration.CardChance, RescuePatch.DefaultChance, 0, 100))}.");
        Console.WriteLine($"Card drop target: {FormatStage(ReadSavedNumber(config, IniConfiguration.CardStage, 0, 1, RescuePatch.LastCampaignStage), "All campaign stages")}.");
        Console.WriteLine($"Attack power: {ReadSavedNumber(config, IniConfiguration.AttackPower, RescuePatch.DefaultAttackPowerPercent, RescuePatch.MinAttackPowerPercent, RescuePatch.MaxAttackPowerPercent)}% of the game's normal damage.");
        Console.WriteLine($"Attack speed: {ReadSavedNumber(config, IniConfiguration.AttackSpeed, RescuePatch.DefaultAttackSpeedPercent, RescuePatch.MinAttackSpeedPercent, RescuePatch.MaxAttackSpeedPercent)}% of the game's normal auto-fire rate.");
    }

    private static void PrintMenu(Installation state)
    {
        if (state != Installation.CurrentPatch)
            Console.WriteLine("1  Install the latest game patch");
        if (state != Installation.Original)
            Console.WriteLine("2  Restore the original game files");
        Console.WriteLine("3  Set the number of pilots per run");
        Console.WriteLine("4  Set VIP appearance chance");
        Console.WriteLine("5  Set card drop chance");
        Console.WriteLine("6  Set VIP target stage");
        Console.WriteLine("7  Set card drop target stage");
        Console.WriteLine("8  Show remaining card drops by stage and difficulty");
        Console.WriteLine("9  Set attack power percentage");
        Console.WriteLine("10 Set attack speed percentage");
        Console.WriteLine("0  Exit");
        Console.Write("Choose an option: ");
    }

    private static void RunCommand(string command, string assembly, string backup, string configPath,
        Installation state, bool interactive, string? input)
    {
        switch (command)
        {
            case "install" when state != Installation.CurrentPatch:
                ReplaceAssembly(assembly, backup, state, Installation.CurrentPatch);
                break;
            case "restore" or "reset" when state != Installation.Original:
                ReplaceAssembly(assembly, backup, state, Installation.Original);
                break;
            case "count":
                SetCount(configPath, interactive, input, state);
                break;
            case "vip":
                SetChance(configPath, IniConfiguration.VipChance, interactive, input, state, "VIP appearance chance",
                    "The change applies the next time you launch the game. Complete Stage 4 first.");
                break;
            case "card":
                SetChance(configPath, IniConfiguration.CardChance, interactive, input, state, "Card drop chance",
                    "The change applies the next time you start a campaign stage. An uncollected card must be available for the stage and difficulty.");
                break;
            case "vip-stage":
                SetStage(configPath, IniConfiguration.VipStage, interactive, input, state, "VIP target stage", "Random", "Random unlocked stage",
                    "The change applies the next time you launch the game. The target stage must be unlocked.");
                break;
            case "card-stage":
                SetStage(configPath, IniConfiguration.CardStage, interactive, input, state, "Card drop target", "All", "All campaign stages",
                    "The change applies the next time you start a campaign stage. An uncollected card must be available for the stage and difficulty.");
                break;
            case "cards":
                CardAvailability.Show();
                break;
            case "attack-power":
                SetPercent(configPath, IniConfiguration.AttackPower, interactive, input, state, "Attack power",
                    RescuePatch.MinAttackPowerPercent, RescuePatch.MaxAttackPowerPercent);
                break;
            case "attack-speed":
                SetPercent(configPath, IniConfiguration.AttackSpeed, interactive, input, state, "Attack speed",
                    RescuePatch.MinAttackSpeedPercent, RescuePatch.MaxAttackSpeedPercent);
                break;
        }
    }

    private static void SetPercent(string path, string key, bool interactive, string? text, Installation state,
        string name, int minimum, int maximum)
    {
        int? percent = ReadSetting(interactive, text, minimum, maximum);
        if (!percent.HasValue)
            return;

        IniConfiguration.Write(path, key, percent.Value.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine($"{name} set to {percent.Value}% of the game's normal value. " + (state == Installation.CurrentPatch
            ? "The change applies the next time you start a stage."
            : "Install the latest game patch to use this setting."));
    }

    private static void PrintError(Exception error)
    {
        // Exception messages from Windows and .NET may use the system language.
        Console.Error.WriteLine(error switch
        {
            ProgramError => error.Message,
            UnauthorizedAccessException => "Access denied. Check your permissions for the game folder.",
            _ => $"The operation failed ({error.GetType().Name}, error 0x{error.HResult:X8})."
        });
    }

    private static int ReadSavedNumber(string config, string key, int fallback, int minimum, int maximum) =>
        TryNumber(IniConfiguration.Read(config, key), minimum, maximum, out int value) ? value : fallback;

    private static bool TryNumber(string? text, int minimum, int maximum, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) &&
        value >= minimum && value <= maximum;

    private static bool TrySetting(string? input, int minimum, int maximum, string? resetKeyword, out int value)
    {
        if (resetKeyword != null && string.Equals(input?.Trim(), resetKeyword, StringComparison.OrdinalIgnoreCase))
        {
            value = minimum - 1;
            return true;
        }

        return TryNumber(input, minimum, maximum, out value);
    }

    private static void SetCount(string path, bool interactive, string? text, Installation state)
    {
        int? count = ReadSetting(interactive, text, RescuePatch.MinCount, RescuePatch.MaxCount);
        if (!count.HasValue)
            return;

        IniConfiguration.Write(path, IniConfiguration.PilotCount, count.Value.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine($"Pilot count set to {count.Value}. " + (state == Installation.CurrentPatch
            ? "The change applies the next time you start Stage 1."
            : "Install the latest game patch to use this setting."));
    }

    private static void SetChance(string path, string key, bool interactive, string? text, Installation state, string name, string activation)
    {
        int? percent = ReadSetting(interactive, text, 0, 100, "Default");
        if (!percent.HasValue)
            return;

        string value = percent.Value == RescuePatch.DefaultChance ? "default" : percent.Value.ToString(CultureInfo.InvariantCulture);
        IniConfiguration.Write(path, key, value);
        Console.WriteLine($"{name} set to {FormatChance(percent.Value)}. " + (state == Installation.CurrentPatch
            ? activation
            : "Install the latest game patch to use this setting."));
    }

    private static string FormatChance(int percent) =>
        percent == RescuePatch.DefaultChance ? "Default (game odds)" : percent.ToString(CultureInfo.InvariantCulture) + "%";

    private static string FormatStage(int stage, string fallback) => stage == 0 ? fallback : $"Stage {stage}";

    private static void SetStage(string path, string key, bool interactive, string? text, Installation state,
        string name, string resetKeyword, string fallback, string activation)
    {
        int? stage = ReadSetting(interactive, text, 1, RescuePatch.LastCampaignStage, resetKeyword);
        if (!stage.HasValue)
            return;

        string value = stage.Value == 0 ? resetKeyword.ToLowerInvariant() : stage.Value.ToString(CultureInfo.InvariantCulture);
        IniConfiguration.Write(path, key, value);
        Console.WriteLine($"{name} set to {FormatStage(stage.Value, fallback)}. " + (state == Installation.CurrentPatch
            ? activation
            : "Install the latest game patch to use this setting."));
    }

    private static int? ReadSetting(bool interactive, string? text, int minimum, int maximum, string? resetKeyword = null)
    {
        string validInput = $"a whole number from {minimum} to {maximum}" + (resetKeyword != null ? $" or {resetKeyword}" : "");
        if (interactive)
        {
            Console.WriteLine($"Enter {validInput}. Press Enter on a blank line to cancel.");
            while (true)
            {
                text = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(text))
                    return null;
                if (TrySetting(text, minimum, maximum, resetKeyword, out int entered))
                    return entered;
                Console.WriteLine($"Invalid input. Enter {validInput}.");
            }
        }

        if (TrySetting(text, minimum, maximum, resetKeyword, out int value))
            return value;
        throw new ProgramError($"Invalid input. Enter {validInput}.");
    }

    private static Installation DetectInstallation(string assembly, string backup)
    {
        if (!File.Exists(assembly))
            throw new ProgramError("The game assembly could not be found. Keep this program in the SkyForceAnniversaryTools folder inside the game's data folder.");

        bool hasBackup = File.Exists(backup);
        if (hasBackup && Hash(backup) != OriginalHash)
            throw new ProgramError("The original backup failed verification. The operation was canceled.");

        string currentHash = Hash(assembly);
        if (currentHash == OriginalHash)
            return Installation.Original;

        if (hasBackup && (currentHash is LegacyPatchHash or PilotCountPatchHash or ProbabilityPatchHash or
            StageTargetPatchHash or IniPatchHash or RenamedPatchHash or PreCombatPatchHash))
            return Installation.LegacyPatch;
        if (hasBackup && currentHash == Convert.ToHexString(SHA256.HashData(RescuePatch.Create(backup))))
            return Installation.CurrentPatch;

        throw new ProgramError("The game assembly does not match a version supported by this patch. The operation was canceled.");
    }

    private static void ReplaceAssembly(string assembly, string backup, Installation current, Installation desired)
    {
        EnsureGameClosed();
        bool installing = desired == Installation.CurrentPatch;
        string original = current == Installation.Original ? assembly : backup;
        byte[] image = installing ? RescuePatch.Create(original) : File.ReadAllBytes(backup);
        string temporary = assembly + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, image);
            EnsureGameClosed();
            if (DetectInstallation(assembly, backup) != current)
                throw new ProgramError("The game files changed during the operation. The operation was canceled.");

            File.Replace(temporary, assembly, installing && !File.Exists(backup) ? backup : null);
            if (DetectInstallation(assembly, backup) != desired)
                throw new ProgramError("The game assembly failed verification after replacement.");

            Console.WriteLine(installing ? "Installation complete. Launch the game from Steam." : "The original game files have been restored.");
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static void EnsureGameClosed()
    {
        Process[] processes = Process.GetProcessesByName("Sky Force Anniversary");
        foreach (Process process in processes)
            process.Dispose();
        if (processes.Length != 0)
            throw new ProgramError("Close Sky Force Anniversary first.");
    }

    private static string Hash(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file));
    }
}
