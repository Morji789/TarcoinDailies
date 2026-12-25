namespace TarcoinDailies;

using SPTarkov.Server.Core.Models.Spt.Mod;

/// <summary>
/// This is required for all mods.
/// This is where we define all the metadata associated with this mod.
/// You don't have to do anything with it, other than fill it out.
/// Properties you don't use may be left null.
/// It is read by the mod loader when this mod is loaded.
/// </summary>
public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.morji.tarcoindailies";

    public string Name { get; init; } = "Tarcoin Dailies";

    public string Author { get; init; } = "Morji";

    public List<string>? Contributors { get; init; }

    public SemanticVersioning.Version Version { get; init; } = new("1.0.0");

 
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");

    public List<string>? Incompatibilities { get; init; }

    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }

    public string? Url { get; init; } = "morji";

    public string License { get; init; } = "MIT";

    public bool HasPrepatcher { get; init; } = false;
}