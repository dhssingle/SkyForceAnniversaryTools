using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;

internal static class CardAvailability
{
    private const string SaveKey = @"Software\Infinite Dreams\Sky Force Anniversary";
    private const int FinalCard = 24;
    private const int CompletedMission = 1;
    private const int CompletedStage = 3;

    private enum Difficulty { Normal, Hard, Insane }

    private readonly record struct CardRule(int Number, int FirstStage, Difficulty FirstDifficulty,
        int LastStage = RescuePatch.LastCampaignStage)
    {
        internal bool AppliesTo(int stage, Difficulty difficulty) =>
            stage >= FirstStage && stage <= LastStage && (int)difficulty >= (int)FirstDifficulty;
    }

    // Card definitions from the Windows Steam campaign. Each can be collected once.
    private static readonly CardRule[] CardRules =
    [
        new(1, 3, Difficulty.Normal),
        new(2, 4, Difficulty.Hard),
        new(3, 4, Difficulty.Hard),
        new(4, 3, Difficulty.Hard),
        new(5, 1, Difficulty.Hard),
        new(6, 3, Difficulty.Hard),
        new(7, 3, Difficulty.Hard),
        new(10, 4, Difficulty.Normal),
        new(11, 4, Difficulty.Hard),
        new(12, 5, Difficulty.Normal),
        new(13, 1, Difficulty.Insane),
        new(14, 2, Difficulty.Hard),
        new(15, 4, Difficulty.Hard),
        new(16, 3, Difficulty.Hard),
        new(17, 1, Difficulty.Normal),
        new(18, 1, Difficulty.Normal),
        new(19, 5, Difficulty.Hard),
        new(20, 1, Difficulty.Hard, LastStage: 8),
        new(21, 2, Difficulty.Hard),
        new(22, 3, Difficulty.Hard),
        new(23, 4, Difficulty.Hard),
        new(FinalCard, 5, Difficulty.Hard)
    ];

    // The game stores card keys and values as XORed UTF-16LE hex in Unity PlayerPrefs.
    private static ReadOnlySpan<byte> SaveMask => [122, 16, 44, 66, 50, 112];

    internal static void Show()
    {
        if (OperatingSystem.IsWindows())
            ShowWindowsSave();
        else
            Console.WriteLine("The local Steam save is available on Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static void ShowWindowsSave()
    {
        using RegistryKey? savedProgress = Registry.CurrentUser.OpenSubKey(SaveKey, writable: false);
        if (savedProgress == null)
        {
            Console.WriteLine("No local game save found. Complete campaign Stage 1 to unlock card drops.");
            return;
        }

        var storedNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in savedProgress.GetValueNames())
        {
            int suffix = name.LastIndexOf("_h", StringComparison.Ordinal);
            if (suffix >= 0 && uint.TryParse(name.AsSpan(suffix + 2), NumberStyles.None,
                CultureInfo.InvariantCulture, out _))
                storedNames[name[..suffix]] = name;
            else
                storedNames.TryAdd(name, name);
        }

        PrintReport(key => storedNames.TryGetValue(key, out string? storedName)
            ? savedProgress.GetValue(storedName, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
            : null);
    }

    private static void PrintReport(Func<string, object?> read)
    {
        Console.WriteLine();
        Console.WriteLine("Card availability in the saved campaign");
        if (read("Stage1Status") is not CompletedStage)
        {
            Console.WriteLine("Complete campaign Stage 1 to unlock card drops.");
            return;
        }

        CardRule[] uncollected = CardRules.Where(card => !HasCollected(read, card.Number)).ToArray();
        if (uncollected.Length == 0)
        {
            Console.WriteLine("All campaign cards have been collected.");
            return;
        }

        bool finalCardLocked = uncollected.Any(card => card.Number != FinalCard) &&
            uncollected.Any(card => card.Number == FinalCard);
        CardRule[] candidates = finalCardLocked
            ? uncollected.Where(card => card.Number != FinalCard).ToArray()
            : uncollected;

        Console.WriteLine($"{"Stage",-7} {"Normal",8} {"Hard",8} {"Insane",8}");
        for (int stage = 1; stage <= RescuePatch.LastCampaignStage; stage++)
        {
            bool stageUnlocked = read($"Stage{stage}Status") is int status && status is >= 2 and <= 5;
            string Count(Difficulty difficulty) => stageUnlocked &&
                (difficulty == Difficulty.Normal || UnlockedByMedals(read, stage, difficulty))
                ? candidates.Count(card => card.AppliesTo(stage, difficulty)).ToString(CultureInfo.InvariantCulture)
                : "Locked";

            Console.WriteLine($"{stage,-7} {Count(Difficulty.Normal),8} {Count(Difficulty.Hard),8} {Count(Difficulty.Insane),8}");
        }

        Console.WriteLine();
        Console.WriteLine("Each number is the count of eligible uncollected cards. The game can drop one per run.");
        Console.WriteLine($"Uncollected card numbers ({uncollected.Length}): {string.Join(", ", uncollected.Select(card => card.Number))}.");
        if (finalCardLocked)
            Console.WriteLine("Card 24 enters the drop pool after every other card has been collected.");
    }

    private static bool UnlockedByMedals(Func<string, object?> read, int stage, Difficulty difficulty)
    {
        int previous = (int)difficulty - 1;
        return Enumerable.Range(0, 4).All(medal => read($"MIS_{stage}_{medal}_{previous}") is CompletedMission);
    }

    private static bool HasCollected(Func<string, object?> read, int number)
    {
        byte[] key = Encoding.Unicode.GetBytes($"CCard{number}");
        ApplyMask(key);
        string? encoded = read(BitConverter.ToString(key)) switch
        {
            string text => text.TrimEnd('\0'),
            byte[] bytes => Encoding.ASCII.GetString(bytes).TrimEnd('\0'),
            _ => null
        };
        if (string.IsNullOrEmpty(encoded))
            return false;

        try
        {
            byte[] value = Convert.FromHexString(encoded.Replace("-", string.Empty, StringComparison.Ordinal));
            ApplyMask(value);
            return int.TryParse(Encoding.Unicode.GetString(value), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int count) && count > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void ApplyMask(Span<byte> bytes)
    {
        ReadOnlySpan<byte> mask = SaveMask;
        for (int index = 0; index < bytes.Length; index++)
            bytes[index] ^= mask[index % mask.Length];
    }
}
