using LocalSoup.SingingHerring;

namespace LocalSoup.RadHerring.Wrenches;

// BETAS supplies the pull notification. Native Farmer.caughtFish supplies the
// accepted collection increment. Only the latter can commit the saved date.
public sealed class CatchDefinition
{
    public bool Enabled { get; set; } = true;
    public string ContentPackId { get; set; } = "";
    public string ProviderId { get; set; } = "Spiderbuttons.BETAS";
    public string FishId { get; set; } = "";
    public string LetterId { get; set; } = "";
    public string CatchDayKey { get; set; } = "";
    public int DelayDays { get; set; } = 2;
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ContentPackId) || !string.Equals(ProviderId, "Spiderbuttons.BETAS", StringComparison.OrdinalIgnoreCase)
            || !FishId.StartsWith("(O)", StringComparison.Ordinal) || FishId.Length <= 3
            || string.IsNullOrWhiteSpace(LetterId) || string.IsNullOrWhiteSpace(CatchDayKey) || DelayDays < 0)
            throw new InvalidDataException("catch.invalid.definition");
    }
    public HerringGift Gift(Func<string, string?> read, Action<string, string> write) =>
        new(read, write, FishId, CatchDayKey, DelayDays);
}

public sealed record PullNotice(int CountBefore, int Day);
public sealed record CatchResult(bool Recorded, FeatureOwner Source, TurnState State);

public static class AcceptedCatch
{
    public static CatchResult Commit(CatchDefinition definition, bool cpLoaded, PackDeclaration? pack,
        PullNotice? pull, string itemId, int before, int after, bool fromPond, int numberCaught, int day,
        Func<string, string?> read, Action<string, string> write)
    {
        definition.Validate();
        if (!definition.Enabled) return new(false, FeatureOwner.None, TurnState.Finished);
        // A declaration of Wrenches is needed for the accepted-catch/date join
        // even when the ordinary BETAS notification arrived successfully.
        var join = new ProviderTurn(cpLoaded,
            string.Equals(pack?.Id, definition.ContentPackId, StringComparison.OrdinalIgnoreCase) ? pack : null,
            new Feature("accepted-catch", ProviderTurn.WrenchesId, true), ProviderCondition.Usable);
        if (!join.MayRun(FeatureOwner.Wrenches)) return new(false, FeatureOwner.None, join.State);
        bool notified = pull != null && pull.Day == day && pull.CountBefore == before;
        var turn = new ProviderTurn(cpLoaded, pack,
            new Feature("catch-notification", definition.ProviderId, true),
            notified ? ProviderCondition.Usable : ProviderCondition.Unavailable);
        if (turn.Owner == FeatureOwner.None) return new(false, FeatureOwner.None, turn.State);
        bool recorded = definition.Gift(read, write).ObserveCatch(itemId, before, after, fromPond, numberCaught, day);
        return new(recorded, turn.Owner, turn.State);
    }
}
