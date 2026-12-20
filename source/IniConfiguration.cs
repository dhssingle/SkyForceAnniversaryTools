using System.Globalization;
using System.Text.RegularExpressions;

internal static class IniConfiguration
{
    internal const string Section = "SkyForceAnniversaryTools";
    internal const string RelativePath = Section + "/" + Section + ".ini";
    internal const string PilotCount = "PilotCount";
    internal const string VipChance = "VipChance";
    internal const string VipStage = "VipStage";
    internal const string CardChance = "CardChance";
    internal const string CardStage = "CardStage";
    internal const string AttackPower = "AttackPower";
    internal const string AttackSpeed = "AttackSpeed";
    internal const RegexOptions MatchOptions = RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant;

    private const string LegacySection = "PartyAnimalRescue";
    private const string SectionEnd = @"\][ \t]*(?:[;#][^\r\n]*)?\r?$";
    private const string SectionPattern = @"^[ \t]*\[" + Section + SectionEnd;

    internal static string ValuePattern(string key) =>
        SectionPattern + @"(?:(?!^[ \t]*\[)[\s\S])*?^[ \t]*" + key + @"[ \t]*=[ \t]*([^;#\r\n]*)";

    internal static void Initialize(string path, string gameData)
    {
        if (ReadIfPresent(path) is string existing)
        {
            EnsureCombatSettings(path, existing);
            return;
        }

        string legacyFolder = Path.Combine(gameData, LegacySection);
        string? legacyDocument = ReadIfPresent(Path.Combine(legacyFolder, LegacySection + ".ini"));
        if (legacyDocument != null)
        {
            string migrated = Regex.Replace(legacyDocument, @"(^[ \t]*\[)" + LegacySection +
                "(?=" + SectionEnd + ")", match => match.Groups[1].Value + Section, MatchOptions);
            Replace(path, migrated);
            EnsureCombatSettings(path, migrated);
            return;
        }

        string LegacyValue(string key, string fallback, int minimum, int maximum)
        {
            string? value = ReadIfPresent(Path.Combine(legacyFolder, key + ".txt"));
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) &&
                number >= minimum && number <= maximum ? number.ToString(CultureInfo.InvariantCulture) : fallback;
        }

        var lines = new[]
        {
            $"[{Section}]",
            $"; {PilotCount} accepts 1-20.",
            $"{PilotCount}={LegacyValue(PilotCount, RescuePatch.DefaultCount.ToString(CultureInfo.InvariantCulture), RescuePatch.MinCount, RescuePatch.MaxCount)}",
            $"; {VipChance} and {CardChance} accept 0-100 or Default.",
            $"{VipChance}={LegacyValue(VipChance, "Default", 0, 100)}",
            $"; {VipStage} accepts 1-9 or Random.",
            $"{VipStage}={LegacyValue(VipStage, "Random", 1, RescuePatch.LastCampaignStage)}",
            $"{CardChance}={LegacyValue(CardChance, "Default", 0, 100)}",
            $"; {CardStage} accepts 1-9 or All.",
            $"{CardStage}={LegacyValue(CardStage, "All", 1, RescuePatch.LastCampaignStage)}",
            $"; {AttackPower} accepts {RescuePatch.MinAttackPowerPercent}-{RescuePatch.MaxAttackPowerPercent} percent (100 = game default).",
            $"{AttackPower}={RescuePatch.DefaultAttackPowerPercent}",
            $"; {AttackSpeed} accepts {RescuePatch.MinAttackSpeedPercent}-{RescuePatch.MaxAttackSpeedPercent} percent (100 = game default).",
            $"{AttackSpeed}={RescuePatch.DefaultAttackSpeedPercent}",
            ""
        };
        Replace(path, string.Join(Environment.NewLine, lines));
    }

    // Existing installations keep their settings; only add the combat keys when absent.
    private static void EnsureCombatSettings(string path, string document)
    {
        if (string.IsNullOrEmpty(Read(document, AttackPower)))
            Write(path, AttackPower, RescuePatch.DefaultAttackPowerPercent.ToString(CultureInfo.InvariantCulture));
        if (string.IsNullOrEmpty(Read(document, AttackSpeed)))
            Write(path, AttackSpeed, RescuePatch.DefaultAttackSpeedPercent.ToString(CultureInfo.InvariantCulture));
    }

    internal static string Read(string document, string key) =>
        Regex.Match(document, ValuePattern(key), MatchOptions).Groups[1].Value.Trim();

    internal static void Write(string path, string key, string value)
    {
        string document = ReadIfPresent(path) ?? string.Empty;
        Match setting = Regex.Match(document, ValuePattern(key), MatchOptions);
        if (setting.Success)
        {
            Group current = setting.Groups[1];
            int valueLength = current.Value.TrimEnd().Length;
            document = document.Remove(current.Index, valueLength).Insert(current.Index, value);
        }
        else
        {
            Match header = Regex.Match(document, SectionPattern, MatchOptions);
            if (header.Success)
            {
                int lineEnd = header.Index + header.Length;
                if (lineEnd < document.Length && document[lineEnd] == '\n')
                    document = document.Insert(lineEnd + 1, $"{key}={value}{Environment.NewLine}");
                else
                    document += $"{Environment.NewLine}{key}={value}{Environment.NewLine}";
            }
            else
            {
                document = document.TrimEnd() + $"{Environment.NewLine}[{Section}]{Environment.NewLine}{key}={value}{Environment.NewLine}";
            }
        }
        Replace(path, document);
    }

    private static string? ReadIfPresent(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static void Replace(string path, string content)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, content);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
