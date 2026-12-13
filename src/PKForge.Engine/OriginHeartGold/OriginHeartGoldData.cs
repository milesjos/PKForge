using System.Reflection;
using System.Text.Json;
using PKForge.Domain;
using PKHeX.Core;

namespace PKForge.Engine.OriginHeartGold;

/// <summary>
/// Names and species facts for Origin HeartGold. The hack publishes no tables, but its
/// records carry modern national ids (see <see cref="OriginHeartGoldFormat"/>), so names
/// come from PKHeX's current English lists. An id past those lists is shown as "Move #N"
/// rather than guessed. Base stats and growth rates are the hack's own, read from its ROM
/// (Data/README.md); types and abilities come from the latest main-series data for that
/// species (Ultra Sun/Moon through 807, Scarlet/Violet after).
/// </summary>
internal static class OriginHeartGoldData
{
    /// <summary>Species ids a record may name: PKHeX's national list (Pecharunt, 1025).</summary>
    public static int MaxStoredSpecies => Strings.specieslist.Length - 1;

    private static GameStrings Strings => GameInfo.GetStrings("en");

    public static string SpeciesName(int species) => Named(Strings.specieslist, species, "Species");
    public static string MoveName(int move) => move == 0 ? string.Empty : Named(Strings.movelist, move, "Move");
    public static string ItemName(int item) => item == 0 ? string.Empty : Named(Strings.itemlist, item, "Item");
    public static string AbilityName(int ability) => ability == 0 ? string.Empty : Named(Strings.abilitylist, ability, "Ability");

    private static string Named(string[] list, int id, string kind) =>
        id > 0 && id < list.Length && list[id].Length > 0 ? list[id] : $"{kind} #{id}";

    /// <summary>Every item id with its name (unnamed ids as "Item #N"), for the item picker.</summary>
    public static IReadOnlyList<string> ItemNames()
    {
        var list = Strings.itemlist;
        var names = new string[list.Length];
        for (var id = 0; id < list.Length; id++)
            names[id] = id == 0 ? "None" : ItemName(id);
        return names;
    }

    private static IPersonalInfo? Personal(int species, int form)
    {
        if (species <= 0 || species > MaxStoredSpecies)
            return null;
        return species <= PersonalTable.USUM.MaxSpeciesID
            ? PersonalTable.USUM.GetFormEntry((ushort)species, (byte)form)
            : PersonalTable.SV.GetFormEntry((ushort)species, (byte)form);
    }

    private sealed record SpeciesEntry(int[] Base, byte Growth);

    private static readonly Lazy<Dictionary<int, SpeciesEntry>> SpeciesTable = new(() => Load<int, SpeciesEntry>("species.json"));
    private static readonly Lazy<Dictionary<string, int>> FormTable = new(() => Load<string, int>("forms.json"));

    private static Dictionary<TKey, TValue> Load<TKey, TValue>(string file) where TKey : notnull
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"originheartgold.{file}")
            ?? throw new InvalidOperationException($"Missing originheartgold.{file}.");
        return JsonSerializer.Deserialize<Dictionary<TKey, TValue>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException($"originheartgold.{file} is empty.");
    }

    /// <summary>The hack's personal record for a species and stored form. A form the hack gives
    /// no record of its own (Unown's letters) takes its species' record, as the game does.</summary>
    private static SpeciesEntry? Entry(int species, int form)
    {
        if (species <= 0 || species > NationalSpeciesLast)
            return null;
        var record = form != 0 && FormTable.Value.TryGetValue($"{species}-{form}", out var formRecord) ? formRecord : species;
        return SpeciesTable.Value.GetValueOrDefault(record);
    }

    /// <summary>The last species id with a personal record of its own; past it come forms.</summary>
    private const int NationalSpeciesLast = 1025;

    /// <summary>The level an EXP total gives, or 0 when the species has no known growth rate.</summary>
    public static int LevelFor(int species, uint experience) =>
        Entry(species, 0) is { } entry ? PKHeX.Core.Experience.GetLevel(experience, entry.Growth) : 0;

    public static uint ExperienceAt(int species, int level) =>
        Entry(species, 0) is { } entry ? PKHeX.Core.Experience.GetEXP((byte)level, entry.Growth) : 0;

    public static IReadOnlyList<int> Types(int species, int form) =>
        Personal(species, form) is { } info
            ? info.Type1 == info.Type2 ? [info.Type1] : [info.Type1, info.Type2]
            : [0];

    public static bool HasBaseStats(int species, int form) => Entry(species, form) is not null;

    public static BaseStats BaseStatsOf(int species, int form = 0) =>
        Entry(species, form) is { Base: var b }
            ? new BaseStats(b[0], b[1], b[2], b[3], b[4], b[5])
            : new BaseStats(0, 0, 0, 0, 0, 0);

    /// <summary>The stats the game computes, in the app's order HP, Atk, Def, SpA, SpD, Spe, or
    /// null for a species without a record. Callers must not write a party record from null.</summary>
    public static int[]? ComputeStats(int species, int form, int level, int nature, IReadOnlyList<int> ivs, IReadOnlyList<int> evs)
    {
        if (Entry(species, form) is not { Base: var bases })
            return null;
        var stats = new int[6];
        for (var stat = 0; stat < 6; stat++)
        {
            var value = (2 * bases[stat] + ivs[stat] + evs[stat] / 4) * level / 100;
            stats[stat] = stat == 0 ? value + level + 10 : value + 5;
        }
        // Natures in the app's stat order: Atk, Def, Spe, SpA, SpD by nature / 5 and nature % 5.
        int[] natureStat = [1, 2, 5, 3, 4];
        int raised = natureStat[nature / 5], lowered = natureStat[nature % 5];
        if (raised != lowered)
        {
            stats[raised] = stats[raised] * 110 / 100;
            stats[lowered] = stats[lowered] * 90 / 100;
        }
        if (species == (int)Species.Shedinja)
            stats[0] = 1;
        return stats;
    }

    /// <summary>The abilities the latest games give this species (for the read-only ability picker).</summary>
    public static IReadOnlyList<int> Abilities(int species, int form)
    {
        if (Personal(species, form) is not PersonalInfo info)
            return [];
        var abilities = new List<int>();
        for (var i = 0; i < info.AbilityCount; i++)
        {
            var ability = info.GetAbilityAtIndex(i);
            if (ability != 0 && !abilities.Contains(ability))
                abilities.Add(ability);
        }
        return abilities;
    }
}
