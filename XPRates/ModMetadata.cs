using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Web;
using Range = SemanticVersioning.Range;
using Version = SemanticVersioning.Version;

namespace XPRates;

/// <summary>
///     IModBlazorMetadata + HomePage is what puts the mod in the SIC "Mods" section
/// </summary>
public record ModMetadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = "com.local.xprates";
    public string Name { get; init; } = "XP Rates";
    public string Author { get; init; } = "Local";
    public List<string>? Contributors { get; init; }
    public Version Version { get; init; } = new("1.1.0");
    public Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";

    // No wwwroot folder: the page only uses MudBlazor, which SIC already serves
    public string? WWWRootUrl { get; init; }
    public string? HomePage { get; init; } = "/xprates";
    public string? HomePageDescription { get; init; } = "Set XP multipliers for quests, kills, searching, looting, healing and skills.";
}
