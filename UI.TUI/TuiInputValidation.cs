namespace UI.TUI;

using System.Globalization;

internal static class TuiInputValidation
{
    private static readonly string[] AbilityNames =
    {
        "Strength",
        "Dexterity",
        "Constitution",
        "Intelligence",
        "Wisdom",
        "Charisma",
    };

    public static bool TryParseBaseAbilityScores(
        int method,
        string? raw,
        out Dictionary<string, int> scores,
        out string? error)
    {
        scores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        error = null;
        var tokens = (raw ?? string.Empty).Split(',');
        if (tokens.Length != AbilityNames.Length)
        {
            error = "Enter exactly six ability scores separated by commas (Str,Dex,Con,Int,Wis,Cha). Example: 15,14,13,12,10,8.";
            return false;
        }

        var values = new int[AbilityNames.Length];
        for (var i = 0; i < tokens.Length; i++)
        {
            if (!int.TryParse(tokens[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
            {
                error = $"'{tokens[i].Trim()}' is not a whole number. Enter six numbers separated by commas, for example 15,14,13,12,10,8.";
                return false;
            }
        }

        if (method == 0)
        {
            var expected = new[] { 8, 10, 12, 13, 14, 15 };
            if (!values.OrderBy(value => value).SequenceEqual(expected))
            {
                error = "Standard Array must use 15, 14, 13, 12, 10, and 8 exactly once each.";
                return false;
            }
        }
        else if (method == 1)
        {
            var cost = 0;
            foreach (var value in values)
            {
                if (value < 8 || value > 15)
                {
                    error = "Point Buy scores must each be between 8 and 15.";
                    return false;
                }

                cost += PointBuyCost(value);
            }

            if (cost > 27)
            {
                error = $"Point Buy cost {cost} exceeds the 27-point budget.";
                return false;
            }
        }

        for (var i = 0; i < AbilityNames.Length; i++)
        {
            scores[AbilityNames[i]] = values[i];
        }

        return true;
    }

    public static bool TryParseBackgroundIncreases(
        string? raw,
        IReadOnlyList<string> allowedAbilities,
        out Dictionary<string, int> increases,
        out string? error)
    {
        increases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        error = null;
        var tokens = (raw ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            error = $"Use Ability:Amount entries for only: {string.Join(", ", allowedAbilities)}. Example: {allowedAbilities.FirstOrDefault() ?? "Strength"}:2,{allowedAbilities.Skip(1).FirstOrDefault() ?? "Constitution"}:1";
            return false;
        }

        foreach (var token in tokens)
        {
            var parts = token.Split(':', 2);
            if (parts.Length != 2 ||
                !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount) ||
                amount < 0)
            {
                error = $"'{token}' must be formatted as Ability:Amount with a non-negative number.";
                return false;
            }

            var ability = allowedAbilities.FirstOrDefault(candidate =>
                string.Equals(candidate, parts[0].Trim(), StringComparison.OrdinalIgnoreCase));
            if (ability is null)
            {
                error = $"Use Ability:Amount entries for only: {string.Join(", ", allowedAbilities)}.";
                return false;
            }

            if (increases.ContainsKey(ability))
            {
                error = $"List each ability only once: '{ability}' was repeated.";
                return false;
            }

            increases[ability] = amount;
        }

        var pattern = increases.Values.Where(value => value > 0).OrderBy(value => value).ToArray();
        if (!pattern.SequenceEqual(new[] { 1, 1, 1 }) && !pattern.SequenceEqual(new[] { 1, 2 }))
        {
            error = "Background increases must be +2/+1 or +1/+1/+1 across the background's abilities.";
            return false;
        }

        return true;
    }

    public static bool TryValidateSaveDisplayName(string? displayName, out string normalized, out string? error)
    {
        normalized = (displayName ?? string.Empty).Trim();
        error = null;
        if (normalized.Length == 0)
        {
            error = "Save display name cannot be blank.";
            return false;
        }

        if (normalized.Length > 80)
        {
            error = "Save display name must be 80 characters or fewer.";
            return false;
        }

        return true;
    }

    public static bool TryValidateSaveTag(string? raw, out string normalized, out string? error)
    {
        normalized = (raw ?? string.Empty).Trim();
        error = null;
        if (normalized.Length > 32)
        {
            error = "Save tag must be 32 characters or fewer.";
            return false;
        }

        return true;
    }

    public static string GenerateSaveSlotId(string displayName, DateTime utcNow, Guid? suffix = null)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var character in (displayName ?? string.Empty).Trim().ToLowerInvariant())
        {
            if (character is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-')
            {
                builder.Append(character);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var stem = builder.ToString().Trim('-', '.', '_');
        if (stem.Length == 0)
        {
            stem = "save";
        }

        if (stem.Length > 32)
        {
            stem = stem[..32].Trim('-', '.', '_');
        }

        var stamp = utcNow.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var unique = (suffix ?? Guid.NewGuid()).ToString("N")[..6];
        return $"{stem}-{stamp}-{unique}";
    }

    private static int PointBuyCost(int score)
        => score switch
        {
            8 => 0,
            9 => 1,
            10 => 2,
            11 => 3,
            12 => 4,
            13 => 5,
            14 => 7,
            15 => 9,
            _ => 0,
        };
}
