// <copyright file="CombatExperience.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Range-check verdict for a spell against a target.</summary>
internal enum SpellRangeVerdict
{
    /// <summary>Target is within the spell's range.</summary>
    InRange,

    /// <summary>Target is beyond the spell's numeric range.</summary>
    OutOfRange,

    /// <summary>Spell requires a self/ally target but an enemy was evaluated.</summary>
    InvalidTarget,

    /// <summary>Spell range has no numeric distance cap.</summary>
    Unrestricted,

    /// <summary>Spell is marked unsupported by content metadata.</summary>
    Unsupported,
}

/// <summary>Result of evaluating a spell's range against a target distance.</summary>
/// <param name="Verdict">Verdict category.</param>
/// <param name="Summary">Player-facing explanation.</param>
internal readonly record struct SpellRangeCheck(SpellRangeVerdict Verdict, string Summary);

/// <summary>Preview of one candidate movement destination cell.</summary>
/// <param name="X">Grid X.</param>
/// <param name="Y">Grid Y.</param>
/// <param name="DistanceFeet">Chebyshev distance in feet.</param>
/// <param name="CostFeet">Movement cost in feet (difficult terrain doubles).</param>
/// <param name="IsDifficult">Whether destination is difficult terrain.</param>
/// <param name="IsBlocked">Whether destination terrain blocks movement.</param>
/// <param name="IsOccupied">Whether an alive combatant occupies the destination.</param>
/// <param name="OccupantName">Occupant name when occupied.</param>
/// <param name="Route">Simple step-by-step coordinate route preview.</param>
/// <param name="RouteWarning">Warning when the direct route crosses blocked/occupied cells.</param>
internal sealed record MovementCellPreview(
    int X,
    int Y,
    int DistanceFeet,
    int CostFeet,
    bool IsDifficult,
    bool IsBlocked,
    bool IsOccupied,
    string? OccupantName,
    string Route,
    string? RouteWarning);

/// <summary>Computed movement preview for a combatant.</summary>
/// <param name="Actor">Preview actor.</param>
/// <param name="Reachable">Reachable destinations within remaining movement.</param>
/// <param name="Blocked">Nearby blocked/occupied destinations.</param>
internal sealed record CombatMovementPreview(
    GameCombatantSnapshotMessage Actor,
    IReadOnlyList<MovementCellPreview> Reachable,
    IReadOnlyList<MovementCellPreview> Blocked);

/// <summary>Candidate origin/direction cell for an area spell with affected-target preview.</summary>
/// <param name="X">Cell X (origin for ranged areas, direction cell for self cones/lines).</param>
/// <param name="Y">Cell Y.</param>
/// <param name="Z">Cell Z.</param>
/// <param name="Label">Display label.</param>
/// <param name="AffectedSummary">Affected combatant names summary.</param>
/// <param name="HostileCount">Hostile combatants affected.</param>
/// <param name="AllyCount">Ally/self combatants affected.</param>
internal sealed record AreaOriginOption(
    int X,
    int Y,
    int Z,
    string Label,
    string AffectedSummary,
    int HostileCount,
    int AllyCount);

/// <summary>
/// Pure client-side tactical preview helpers matching the mechanics CombatRules actually enforces
/// (Chebyshev 5-ft grid distance, destination terrain blocked/difficult, occupied cells, spell range).
/// Server state remains authoritative.
/// </summary>
internal static class CombatTacticalPreview
{
    /// <summary>Computes Chebyshev grid distance in feet between two combatants.</summary>
    /// <param name="a">First combatant.</param>
    /// <param name="b">Second combatant.</param>
    /// <returns>Distance in feet (5 ft per square).</returns>
    public static int DistanceFeet(GameCombatantSnapshotMessage a, GameCombatantSnapshotMessage b)
        => ChebyshevTiles(a.X, a.Y, b.X, b.Y) * 5;

    /// <summary>Computes Chebyshev grid distance in tiles between two coordinates.</summary>
    /// <param name="ax">First X.</param>
    /// <param name="ay">First Y.</param>
    /// <param name="bx">Second X.</param>
    /// <param name="by">Second Y.</param>
    /// <returns>Distance in tiles.</returns>
    public static int ChebyshevTiles(int ax, int ay, int bx, int by)
        => Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));

    /// <summary>Returns ascending spell slot levels with remaining slots that can cast a spell of the given base level.</summary>
    /// <param name="remainingSlots">Remaining slots keyed by level.</param>
    /// <param name="spellLevel">Spell base level.</param>
    /// <returns>Available slot levels (empty for cantrips or when none remain).</returns>
    public static IReadOnlyList<int> GetAvailableSlotLevels(
        IReadOnlyDictionary<int, int> remainingSlots,
        int spellLevel)
    {
        if (spellLevel <= 0 || remainingSlots is null)
        {
            return Array.Empty<int>();
        }

        return remainingSlots
            .Where(pair => pair.Key >= spellLevel && pair.Value > 0)
            .Select(pair => pair.Key)
            .OrderBy(level => level)
            .ToArray();
    }

    /// <summary>Evaluates spell range against a target distance using server-provided range metadata.</summary>
    /// <param name="spell">Spell option.</param>
    /// <param name="distanceFeet">Distance to target in feet.</param>
    /// <param name="targetIsSelfOrAlly">Whether the selected target is self or an ally.</param>
    /// <returns>Range verdict and summary text.</returns>
    public static SpellRangeCheck CheckSpellRange(
        GameSpellOptionMessage spell,
        int distanceFeet,
        bool targetIsSelfOrAlly)
    {
        if (spell.Unsupported)
        {
            return new SpellRangeCheck(
                SpellRangeVerdict.Unsupported,
                $"UNSUPPORTED: {spell.UnsupportedReason ?? "not implemented in this engine"}");
        }

        var kind = spell.RangeKind;
        if (string.IsNullOrWhiteSpace(kind))
        {
            return spell.RangeFeet is { } fallbackRange
                ? CompareDistance(distanceFeet, fallbackRange)
                : new SpellRangeCheck(SpellRangeVerdict.Unrestricted, $"range {spell.Range}");
        }

        if (string.Equals(kind, "Self", StringComparison.OrdinalIgnoreCase))
        {
            return targetIsSelfOrAlly
                ? new SpellRangeCheck(SpellRangeVerdict.InRange, "self/ally target (no distance limit)")
                : new SpellRangeCheck(SpellRangeVerdict.InvalidTarget, $"only self or allies are valid targets ({distanceFeet} ft away)");
        }

        if (string.Equals(kind, "Touch", StringComparison.OrdinalIgnoreCase))
        {
            return CompareDistance(distanceFeet, 5);
        }

        if (string.Equals(kind, "Feet", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kind, "Miles", StringComparison.OrdinalIgnoreCase))
        {
            return spell.RangeFeet is { } rangeFeet && rangeFeet > 0
                ? CompareDistance(distanceFeet, rangeFeet)
                : new SpellRangeCheck(SpellRangeVerdict.Unrestricted, $"range {spell.Range} (no distance cap)");
        }

        if (string.Equals(kind, "Sight", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kind, "Unlimited", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kind, "Special", StringComparison.OrdinalIgnoreCase))
        {
            return new SpellRangeCheck(SpellRangeVerdict.Unrestricted, $"{kind} range (no distance cap enforced)");
        }

        return spell.RangeFeet is { } numericRange
            ? CompareDistance(distanceFeet, numericRange)
            : new SpellRangeCheck(SpellRangeVerdict.Unrestricted, $"range {spell.Range}");
    }

    /// <summary>Formats an attack range check against distance.</summary>
    /// <param name="distanceFeet">Distance to target in feet.</param>
    /// <param name="attackRangeFeet">Available attack range in feet.</param>
    /// <returns>In/out of range summary.</returns>
    public static string DescribeAttackRange(int distanceFeet, int attackRangeFeet)
        => distanceFeet <= attackRangeFeet
            ? $"in range ({distanceFeet} ft <= {attackRangeFeet} ft)"
            : $"OUT OF RANGE ({distanceFeet} ft > {attackRangeFeet} ft)";

    /// <summary>Formats spell targeting/area metadata for pickers and details.</summary>
    /// <param name="spell">Spell option.</param>
    /// <returns>Targeting summary line.</returns>
    public static string FormatSpellTargeting(GameSpellOptionMessage spell)
    {
        var kind = string.IsNullOrWhiteSpace(spell.TargetingKind)
            ? (spell.TargetsSelfOrAlly ? "Self/Ally" : "Single target")
            : spell.TargetingKind;
        var area = string.Empty;
        if (!string.IsNullOrWhiteSpace(spell.AreaShape) || spell.AreaSizeFeet is > 0)
        {
            area = $" {spell.AreaShape ?? "Area"}{(spell.AreaSizeFeet is > 0 ? $" {spell.AreaSizeFeet.Value} ft" : string.Empty)}";
        }

        return $"Targeting: {kind}{area}";
    }

    /// <summary>Formats spell range/target verdict details for cast/spellbook panels.</summary>
    /// <param name="spell">Spell option.</param>
    /// <param name="distanceFeet">Optional distance to the currently selected target.</param>
    /// <param name="targetIsSelfOrAlly">Whether the selected target is self or an ally.</param>
    /// <param name="inCombat">Whether combat is active.</param>
    /// <returns>Range summary line.</returns>
    public static string FormatSpellRangeDetail(
        GameSpellOptionMessage spell,
        int? distanceFeet,
        bool targetIsSelfOrAlly,
        bool inCombat)
    {
        var summary = $"Range: {spell.Range}";
        if (spell.Unsupported)
        {
            return $"{summary} | UNSUPPORTED: {spell.UnsupportedReason ?? "not implemented in this engine"}";
        }

        if (inCombat && distanceFeet is { } distance)
        {
            var check = CheckSpellRange(spell, distance, targetIsSelfOrAlly);
            summary += $" | vs target ({distance} ft): {check.Summary}";
        }

        return summary;
    }

    /// <summary>Builds candidate origin/direction cells for an area spell with affected-target previews.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="actor">Casting combatant.</param>
    /// <param name="spell">Area spell option.</param>
    /// <param name="maxOptions">Maximum options to return.</param>
    /// <returns>Ordered candidate options.</returns>
    public static IReadOnlyList<AreaOriginOption> BuildAreaOriginOptions(
        GameSnapshotResponse snapshot,
        GameCombatantSnapshotMessage actor,
        GameSpellOptionMessage spell,
        int maxOptions = 24)
    {
        if (snapshot.Combat is null)
        {
            return Array.Empty<AreaOriginOption>();
        }

        var shape = string.IsNullOrWhiteSpace(spell.AreaShape) ? "Sphere" : spell.AreaShape;
        var sizeFeet = spell.AreaSizeFeet ?? 5;
        var sizeSquares = Math.Max(1, (int)Math.Ceiling(sizeFeet / 5.0));
        var candidates = new List<(int X, int Y)>();
        if (spell.RangeKind == "Self" &&
            (string.Equals(shape, "Cone", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(shape, "Line", StringComparison.OrdinalIgnoreCase)))
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx != 0 || dy != 0)
                    {
                        candidates.Add((actor.X + dx, actor.Y + dy));
                    }
                }
            }
        }
        else if (spell.RangeKind == "Self")
        {
            candidates.Add((actor.X, actor.Y));
        }
        else
        {
            var rangeSquares = spell.RangeFeet is { } rangeFeet && rangeFeet > 0 ? Math.Max(1, rangeFeet / 5) : 8;
            foreach (var combatant in snapshot.Combat.Combatants.Where(c => !c.IsDead && c.Hp > 0))
            {
                for (var dy = -sizeSquares; dy <= sizeSquares; dy++)
                {
                    for (var dx = -sizeSquares; dx <= sizeSquares; dx++)
                    {
                        var x = combatant.X + dx;
                        var y = combatant.Y + dy;
                        if (ChebyshevTiles(actor.X, actor.Y, x, y) <= rangeSquares &&
                            !candidates.Contains((x, y)))
                        {
                            candidates.Add((x, y));
                        }
                    }
                }
            }
        }

        var options = new List<AreaOriginOption>();
        foreach (var (x, y) in candidates)
        {
            var affected = snapshot.Combat.Combatants
                .Where(combatant => !combatant.IsDead &&
                    combatant.Hp > 0 &&
                    !(combatant.Id == actor.Id &&
                      spell.RangeKind == "Self" &&
                      (string.Equals(shape, "Cone", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(shape, "Line", StringComparison.OrdinalIgnoreCase))) &&
                    IsCellInArea(shape, sizeSquares, actor, x, y, combatant.X, combatant.Y))
                .ToArray();
            var hostiles = affected.Count(combatant => !string.Equals(combatant.Team, actor.Team, StringComparison.OrdinalIgnoreCase));
            var allies = affected.Length - hostiles;
            var names = affected.Length == 0
                ? "no combatants"
                : string.Join(", ", affected.Select(combatant =>
                    $"{combatant.Name} ({(string.Equals(combatant.Team, actor.Team, StringComparison.OrdinalIgnoreCase) ? "ally" : "hostile")})"));
            options.Add(new AreaOriginOption(
                x,
                y,
                actor.Z,
                $"({x},{y})",
                names,
                hostiles,
                allies));
        }

        return options
            .OrderByDescending(option => option.HostileCount)
            .ThenBy(option => option.AllyCount)
            .ThenBy(option => ChebyshevTiles(actor.X, actor.Y, option.X, option.Y))
            .ThenBy(option => option.Y)
            .ThenBy(option => option.X)
            .Take(maxOptions)
            .ToArray();
    }

    private static bool IsCellInArea(string shape, int sizeSquares, GameCombatantSnapshotMessage actor, int originX, int originY, int targetX, int targetY)
    {
        if (string.Equals(shape, "Sphere", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shape, "Cylinder", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shape, "Emanation", StringComparison.OrdinalIgnoreCase))
        {
            return ChebyshevTiles(originX, originY, targetX, targetY) <= sizeSquares;
        }

        if (string.Equals(shape, "Cube", StringComparison.OrdinalIgnoreCase))
        {
            return ChebyshevTiles(originX, originY, targetX, targetY) <= sizeSquares / 2.0;
        }

        if (string.Equals(shape, "Cone", StringComparison.OrdinalIgnoreCase))
        {
            var dx = Math.Sign(originX - actor.X);
            var dy = Math.Sign(originY - actor.Y);
            var vx = targetX - actor.X;
            var vy = targetY - actor.Y;
            if (dx == 0 && dy == 0 || vx == 0 && vy == 0 || ChebyshevTiles(actor.X, actor.Y, targetX, targetY) > sizeSquares)
            {
                return false;
            }

            var length = Math.Sqrt((vx * vx) + (vy * vy));
            var directionLength = Math.Sqrt((dx * dx) + (dy * dy));
            var cosine = ((vx * dx) + (vy * dy)) / (length * directionLength);
            return cosine >= Math.Cos(Math.PI / 4) - 1e-9;
        }

        if (string.Equals(shape, "Line", StringComparison.OrdinalIgnoreCase))
        {
            var dx = Math.Sign(originX - actor.X);
            var dy = Math.Sign(originY - actor.Y);
            var vx = targetX - actor.X;
            var vy = targetY - actor.Y;
            if (dx == 0 && dy == 0 || vx == 0 && vy == 0 || ChebyshevTiles(actor.X, actor.Y, targetX, targetY) > sizeSquares)
            {
                return false;
            }

            return (vx * dy) - (vy * dx) == 0;
        }

        return false;
    }

    /// <summary>Builds movement destination preview from snapshot terrain codes and combatant positions.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="actor">Combatant whose movement is previewed.</param>
    /// <param name="maxReachable">Maximum reachable destinations to return.</param>
    /// <param name="maxBlocked">Maximum blocked/occupied destinations to return.</param>
    /// <returns>Movement preview.</returns>
    public static CombatMovementPreview BuildMovementPreview(
        GameSnapshotResponse snapshot,
        GameCombatantSnapshotMessage actor,
        int maxReachable = 12,
        int maxBlocked = 6)
    {
        var reachable = new List<MovementCellPreview>();
        var blocked = new List<MovementCellPreview>();
        var radius = Math.Max(0, actor.MovementFeet / 5);
        if (radius == 0 || snapshot.TerrainRows.Length == 0 && snapshot.TerrainCodes.Length == 0)
        {
            return new CombatMovementPreview(actor, reachable, blocked);
        }

        var occupants = new Dictionary<(int X, int Y), string>();
        if (snapshot.Combat is not null)
        {
            foreach (var combatant in snapshot.Combat.Combatants)
            {
                if (combatant.Id == actor.Id || combatant.IsDead || combatant.Z != actor.Z)
                {
                    continue;
                }

                occupants[(combatant.X, combatant.Y)] = combatant.Name;
            }
        }

        for (var y = actor.Y - radius; y <= actor.Y + radius; y++)
        {
            for (var x = actor.X - radius; x <= actor.X + radius; x++)
            {
                var tiles = ChebyshevTiles(actor.X, actor.Y, x, y);
                if (tiles == 0 || tiles > radius || !IsInBounds(snapshot, x, y))
                {
                    continue;
                }

                var code = GetTerrainCode(snapshot, x, y);
                var isBlocked = code == '#';
                var isDifficult = code == '~';
                var isOccupied = occupants.TryGetValue((x, y), out var occupantName);
                var distanceFeet = tiles * 5;
                var costFeet = distanceFeet * (isDifficult ? 2 : 1);
                var route = BuildRoute(actor.X, actor.Y, x, y, out var routeWarning, snapshot, occupants);
                var cell = new MovementCellPreview(
                    x,
                    y,
                    distanceFeet,
                    costFeet,
                    isDifficult,
                    isBlocked,
                    isOccupied,
                    occupantName,
                    route,
                    routeWarning);
                if (isBlocked || isOccupied)
                {
                    blocked.Add(cell);
                    continue;
                }

                if (costFeet <= actor.MovementFeet)
                {
                    reachable.Add(cell);
                }
            }
        }

        return new CombatMovementPreview(
            actor,
            reachable
                .OrderBy(cell => cell.CostFeet)
                .ThenBy(cell => cell.DistanceFeet)
                .ThenBy(cell => cell.Y)
                .ThenBy(cell => cell.X)
                .Take(maxReachable)
                .ToArray(),
            blocked
                .OrderBy(cell => cell.DistanceFeet)
                .ThenBy(cell => cell.Y)
                .ThenBy(cell => cell.X)
                .Take(maxBlocked)
                .ToArray());
    }

    /// <summary>Builds plain-text lines for the combat tactical preview screen.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="actorId">Active/controlled combatant id.</param>
    /// <param name="selectedTargetId">Optional selected target combatant id.</param>
    /// <param name="maxLocations">Maximum movement destinations to show.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildPreviewLines(
        GameSnapshotResponse snapshot,
        Guid actorId,
        Guid? selectedTargetId,
        int maxLocations = 10)
    {
        var lines = new List<string>
        {
            "Tactical preview - compare distances, attack ranges, and reachable movement for your controlled character. Nothing here spends actions or moves anyone; press Enter to return.",
            string.Empty,
        };
        var actor = snapshot.Combat?.Combatants.FirstOrDefault(combatant => combatant.Id == actorId);
        if (actor is null)
        {
            lines.Add("No active combatant available for preview. If combat started unexpectedly with no visible enemies, you may be in an unseen encounter (see #126).");
            return lines;
        }

        lines.Add("ACTOR AND TURN RESOURCES");
        lines.Add($"- {actor.Name} ({actor.Team}) | HP {actor.Hp}/{actor.MaxHp} AC {actor.ArmorClass} | Position ({actor.X},{actor.Y},Z={actor.Z})");
        lines.Add($"- Actions {actor.Actions} | Bonus {actor.BonusActions} | Reaction {actor.Reactions} | Movement {actor.MovementFeet} ft | Attack range {actor.AttackRangeFeet} ft");
        if (!actor.IsCurrentTurn)
        {
            lines.Add("- Turn: NOT this character's turn. Resources shown are what remains from their own turn; movement/actions can only be spent on their turn.");
        }
        else
        {
            lines.Add("- Turn: this character's turn is active.");
        }

        if (actor.Actions <= 0)
        {
            lines.Add("- Action: already spent this turn (common after attacking, dashing, disengaging, or searching).");
        }

        if (actor.MovementFeet <= 0)
        {
            lines.Add("- Movement: 0 ft remaining (already spent this turn).");
        }

        lines.Add(string.Empty);
        lines.Add("COMBATANTS AND RANGE (visible opponents/allies)");
        var others = snapshot.Combat?.Combatants.Where(combatant => combatant.Id != actor.Id).ToArray()
            ?? Array.Empty<GameCombatantSnapshotMessage>();
        if (others.Length == 0)
        {
            lines.Add("- No other combatants are visible in your snapshot. That can happen in an unseen/hidden encounter; try Search/Study or flee once available.");
        }
        else
        {
            foreach (var combatant in others)
            {
                var distance = DistanceFeet(actor, combatant);
                var marker = selectedTargetId == combatant.Id ? " [TARGET]" : string.Empty;
                var status = TuiApplication.FormatCombatantStatusSummary(combatant);
                var statusTag = string.IsNullOrWhiteSpace(status) ? string.Empty : $" | {status}";
                var rangeCheck = DescribeAttackRange(distance, actor.AttackRangeFeet);
                var rangeTag = selectedTargetId == combatant.Id
                    ? $" | attack range {actor.AttackRangeFeet} ft: {rangeCheck}"
                    : string.Empty;
                lines.Add($"- {combatant.Name} ({combatant.Team}) HP {combatant.Hp}/{combatant.MaxHp} AC {combatant.ArmorClass} at ({combatant.X},{combatant.Y},Z={combatant.Z}){marker} | Distance {distance} ft ({rangeCheck}){rangeTag}{statusTag}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("MOVEMENT (reachable destinations)");
        lines.Add("- Grid distance uses square (Chebyshev) steps: orthogonal and diagonal steps both count as one 5-ft square. Difficult terrain costs 2x movement. Cover is not modeled in this list.");
        lines.Add($"- Movement remaining: {actor.MovementFeet} ft. Each line is: destination (x,y), straight-line distance, movement cost, and route from your current cell. Showing up to {maxLocations} destinations.");
        var movement = BuildMovementPreview(snapshot, actor, maxReachable: maxLocations);
        if (movement.Reachable.Count == 0)
        {
            var reason = !actor.IsCurrentTurn
                ? "Not this character's turn, so movement cannot be previewed as spendable right now."
                : actor.MovementFeet <= 0
                    ? "Movement is already spent for this turn."
                    : "No reachable destinations are available from this cell.";
            lines.Add($"  {reason}");
        }
        else
        {
            foreach (var cell in movement.Reachable)
            {
                var terrain = cell.IsDifficult ? " | difficult terrain (x2)" : string.Empty;
                var warning = string.IsNullOrWhiteSpace(cell.RouteWarning) ? string.Empty : $" | WARNING: {cell.RouteWarning}";
                lines.Add($"  ({cell.X},{cell.Y}) {cell.DistanceFeet} ft -> cost {cell.CostFeet} ft{terrain} | route {cell.Route}{warning}");
            }
        }

        if (movement.Blocked.Count > 0)
        {
            lines.Add("BLOCKED / OCCUPIED NEARBY (adjacent cells you cannot enter)");
            foreach (var cell in movement.Blocked)
            {
                var reason = cell.IsBlocked
                    ? "blocked terrain"
                    : $"occupied by {cell.OccupantName ?? "combatant"}";
                lines.Add($"  ({cell.X},{cell.Y}) {reason}");
            }
        }

        return lines;
    }

    private static SpellRangeCheck CompareDistance(int distanceFeet, int maxRangeFeet)
        => distanceFeet <= maxRangeFeet
            ? new SpellRangeCheck(SpellRangeVerdict.InRange, $"in range ({distanceFeet} ft <= {maxRangeFeet} ft)")
            : new SpellRangeCheck(SpellRangeVerdict.OutOfRange, $"OUT OF RANGE ({distanceFeet} ft > {maxRangeFeet} ft)");

    private static bool IsInBounds(GameSnapshotResponse snapshot, int x, int y)
    {
        if (snapshot.TerrainCodes.Length > 0)
        {
            return y >= 0 && y < snapshot.TerrainCodes.Length && x >= 0 && x < snapshot.TerrainCodes[y].Length;
        }

        if (snapshot.TerrainRows.Length > 0)
        {
            return y >= 0 && y < snapshot.TerrainRows.Length && x >= 0 && x < snapshot.TerrainRows[y].Length;
        }

        return false;
    }

    private static char GetTerrainCode(GameSnapshotResponse snapshot, int x, int y)
    {
        if (snapshot.TerrainCodes.Length > 0)
        {
            if (y >= 0 && y < snapshot.TerrainCodes.Length && x >= 0 && x < snapshot.TerrainCodes[y].Length)
            {
                return snapshot.TerrainCodes[y][x];
            }

            return '#';
        }

        if (y >= 0 && y < snapshot.TerrainRows.Length && x >= 0 && x < snapshot.TerrainRows[y].Length)
        {
            var glyph = snapshot.TerrainRows[y][x];
            if (glyph == '#')
            {
                return '#';
            }

            return glyph is '~' or 'w' or 'W' ? '~' : '.';
        }

        return '#';
    }

    private static string BuildRoute(
        int startX,
        int startY,
        int targetX,
        int targetY,
        out string? warning,
        GameSnapshotResponse snapshot,
        IReadOnlyDictionary<(int X, int Y), string> occupants)
    {
        warning = null;
        var points = new List<string> { $"({startX},{startY})" };
        var x = startX;
        var y = startY;
        var stepX = Math.Sign(targetX - startX);
        var stepY = Math.Sign(targetY - startY);
        while (x != targetX || y != targetY)
        {
            if (x != targetX)
            {
                x += stepX;
            }

            if (y != targetY)
            {
                y += stepY;
            }

            points.Add($"({x},{y})");
            if (x == targetX && y == targetY)
            {
                continue;
            }

            if (GetTerrainCode(snapshot, x, y) == '#')
            {
                warning ??= $"route crosses blocked terrain at ({x},{y})";
            }
            else if (occupants.ContainsKey((x, y)))
            {
                warning ??= $"route crosses occupied cell ({x},{y})";
            }
        }

        return string.Join(" -> ", points);
    }
}

/// <summary>Player-facing combat action/bonus-action descriptions matching current rules behavior.</summary>
internal static class CombatUiText
{
    /// <summary>Returns the description text for a special combat action id.</summary>
    /// <param name="actionId">Action id (dash, dodge, disengage, help, shove, grapple).</param>
    /// <returns>Description text.</returns>
    public static string DescribeSpecialAction(string actionId) => actionId switch
    {
        "dash" => "Gain extra movement equal to your Speed for the current turn.",
        "dodge" => "Until your next turn, attacks against you have Disadvantage.",
        "disengage" => "Take the Disengage action. Your movement does not provoke Opportunity Attacks this turn.",
        "flee" => "Attempt to withdraw from the encounter (Action). Succeeds automatically if no pursuers are visible; otherwise roll Dexterity vs DC 12. Ending combat this way does not clear the site.",
        "hide" => "Make a DC 15 Dexterity (Stealth) check while concealed or behind cover and out of enemy line of sight to become Hidden.",
        "help" => "Grant an ally Advantage on their next attack roll.",
        "stand" => "Stand up from Prone by spending movement equal to half your Speed (no action). Moving while Prone costs double movement to crawl.",
        "shove" => "Use an Unarmed Strike to push the target 5 feet away or knock it Prone.",
        "grapple" => "Use an Unarmed Strike to impose the Grappled condition (Speed becomes 0).",
        _ => "Combat action.",
    };

    /// <summary>Returns the description text for a bonus action id.</summary>
    /// <param name="actionId">Bonus action id.</param>
    /// <returns>Description text.</returns>
    public static string DescribeBonusAction(string actionId) => actionId switch
    {
        "second-wind" => "Regain Hit Points equal to 1d10 + your Fighter level as a Bonus Action.",
        "cunning-dash" => "Take the Dash action as a Bonus Action, gaining extra movement equal to your Speed this turn.",
        "cunning-disengage" => "Take the Disengage action as a Bonus Action. Your movement does not provoke Opportunity Attacks this turn.",
        "cunning-hide" => "Take the Hide action as a Bonus Action using Cunning Action.",
        "steady-aim" => "As a Bonus Action gain Advantage on your next attack roll this turn; your Speed becomes 0 until the end of the turn.",
        "offhand-attack" => "Light-property extra attack: attack once with a different equipped Light weapon in your off hand (ability modifier added to damage only with Two-Weapon Fighting).",
        _ => "Class or feature Bonus Action.",
    };

    /// <summary>Returns the display label for a known bonus action id.</summary>
    /// <param name="actionId">Bonus action id.</param>
    /// <returns>Display label.</returns>
    public static string FormatBonusActionLabel(string actionId) => actionId switch
    {
        "second-wind" => "Second Wind",
        "cunning-dash" => "Cunning Action: Dash",
        "cunning-disengage" => "Cunning Action: Disengage",
        "cunning-hide" => "Cunning Action: Hide",
        "steady-aim" => "Steady Aim",
        "offhand-attack" => "Off-hand Light Attack",
        _ => actionId,
    };
}
