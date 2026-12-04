namespace LocalSoup.SingingHerring;

// CP supplies this complete object. There is no private English scene or
// substitute JSON loader in either runtime; the active encounter keeps its
// loaded definition until it ends or its asset is explicitly invalidated.
public sealed class PlaqueDefinition
{
    public const string AssetName = "Mods/LocalSoup.RadHerring/PlaqueScene";
    public bool Enabled { get; set; } = true;
    public string ContentPackId { get; set; } = "";
    public string ProviderId { get; set; } = "";
    public string[] FurnitureIds { get; set; } = Array.Empty<string>();
    public string TextureAsset { get; set; } = "";
    public string AnimationAsset { get; set; } = "";
    public string SongCue { get; set; } = "";
    public string PrankCue { get; set; } = "";
    public string QuietCue { get; set; } = "";
    public string SwitchCue { get; set; } = "";
    public string[] EarnedSongs { get; set; } = Array.Empty<string>();
    public ModConfig Playback { get; set; } = new();
    public SceneWords Words { get; set; } = new();
    public SceneTiming Timing { get; set; } = new();
    public string Completion { get; set; } = "all-distinct";
    public SceneCheck[] Checks { get; set; } = Array.Empty<SceneCheck>();
    public int BrokenEmote { get; set; } = 12;
    public int StartleEmote { get; set; } = 16;
    public float StartleJump { get; set; } = 4;
    public bool FacePlaqueBeforeQuestion { get; set; } = true;
    public int[] MissEmotes { get; set; } = new[] { 8, 12 };

    public void Validate()
    {
        if (Blank(ContentPackId) || Blank(ProviderId) || FurnitureIds == null || FurnitureIds.Length == 0
            || FurnitureIds.Any(Blank) || FurnitureIds.Distinct(StringComparer.Ordinal).Count() != FurnitureIds.Length
            || Blank(TextureAsset) || Blank(AnimationAsset) || Blank(SongCue) || Blank(PrankCue)
            || Blank(QuietCue) || Blank(SwitchCue) || EarnedSongs == null || EarnedSongs.Length == 0 || EarnedSongs.Any(Blank))
            throw new InvalidDataException("scene.invalid.references");
        if (Completion != "all-distinct" || Checks == null || Checks.Length < 1
            || Checks.Any(c => c == null || Blank(c.Id) || c.Id is "Leave" or "Toggle" || Blank(c.Label) || Blank(c.Miss)
                || c.Facing is not ("none" or "plaque" or "clockwise" or "opposite" or "down"))
            || Checks.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count() != Checks.Length)
            throw new InvalidDataException("scene.invalid.checks");
        if (Words == null || Words.Values().Any(Blank)) throw new InvalidDataException("scene.invalid.words");
        if (Timing == null || !Finite(Timing.StartleAtMs) || !Finite(Timing.QuestionAtMs)
            || !Finite(Timing.AfterDanceMs) || Timing.QuestionAtMs < Timing.StartleAtMs)
            throw new InvalidDataException("scene.invalid.timing");
        if (BrokenEmote < 0 || StartleEmote < 0 || !float.IsFinite(StartleJump) || StartleJump < 0
            || MissEmotes == null || MissEmotes.Length == 0 || MissEmotes.Any(i => i < 0))
            throw new InvalidDataException("scene.invalid.reactions");
        if (Playback == null) throw new InvalidDataException("scene.invalid.playback");
        try { Playback.Validate(); }
        catch (InvalidDataException) { throw new InvalidDataException("scene.invalid.playback"); }
    }

    public PlaqueFumble CreateFumble() => new(Checks.Select(c => c.Id));
    public SceneCheck Check(string id) => Checks.Single(c => c.Id == id);
    private static bool Blank(string? text) => string.IsNullOrWhiteSpace(text);
    private static bool Finite(double value) => double.IsFinite(value) && value >= 0;
}

public sealed class SceneTiming
{
    public double StartleAtMs { get; set; } = 350;
    public double QuestionAtMs { get; set; } = 1800;
    public double AfterDanceMs { get; set; } = 3000;
}

public sealed class SceneCheck
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Miss { get; set; } = "";
    public string Facing { get; set; } = "none";
}

public sealed class SceneWords
{
    public string Description { get; set; } = "";
    public string SwitchQuestion { get; set; } = "";
    public string RevealedSwitchQuestion { get; set; } = "";
    public string StateOn { get; set; } = "";
    public string StateOff { get; set; } = "";
    public string SwitchOn { get; set; } = "";
    public string SwitchOff { get; set; } = "";
    public string SwitchLeave { get; set; } = "";
    public string Broken { get; set; } = "";
    public string Question { get; set; } = "";
    public string Leave { get; set; } = "";
    public string Muted { get; set; } = "";
    internal IEnumerable<string> Values() => new[] { Description, SwitchQuestion, RevealedSwitchQuestion,
        StateOn, StateOff, SwitchOn, SwitchOff, SwitchLeave, Broken, Question, Leave, Muted };
}
