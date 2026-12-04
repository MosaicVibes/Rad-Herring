namespace LocalSoup.RadHerring.Wrenches;

// One feature invocation, not a loader, CP replacement, compatibility database
// or error-log interpreter. The actual provider adapters still need to be made.
public sealed record PackDeclaration(string Id, string? ContentPackFor, IReadOnlyList<string> Dependencies);
public sealed record Feature(string Id, string DeclaredDependency, bool HasPreparedImplementation);
public enum ProviderCondition { NotYetProbed, Usable, Unavailable }
public enum FeatureOwner { None, Provider, Wrenches }
public enum TurnState {
    ContentPatcherRequired, ContentPackRequired, DependencyNotDeclared,
    WaitingForProbe, Provider, Wrenches, NoPreparedImplementation,
    AwaitingProviderRelease, Finished
}

// An admitted CP pack declares which feature provider it uses. A feature with
// no usable outside provider instead declares Wrenches itself. That declaration
// opens only an implementation we actually carry, never arbitrary new code.
public sealed class ProviderTurn
{
    public const string ContentPatcherId = "Pathoschild.ContentPatcher";
    public const string WrenchesId = "LocalSoup.RadHerring.Wrenches";
    public TurnState State { get; private set; }
    public FeatureOwner Owner { get; private set; }
    private readonly bool hasImplementation;

    public ProviderTurn(bool contentPatcherLoaded, PackDeclaration? pack,
        Feature feature, ProviderCondition condition)
    {
        hasImplementation = feature.HasPreparedImplementation;
        if (!contentPatcherLoaded) { State = TurnState.ContentPatcherRequired; return; }
        if (pack == null || string.IsNullOrWhiteSpace(pack.Id)
            || !string.Equals(pack.ContentPackFor, ContentPatcherId, StringComparison.OrdinalIgnoreCase))
        { State = TurnState.ContentPackRequired; return; }
        if (string.IsNullOrWhiteSpace(feature.Id) || string.IsNullOrWhiteSpace(feature.DeclaredDependency)
            || !pack.Dependencies.Contains(feature.DeclaredDependency, StringComparer.OrdinalIgnoreCase))
        { State = TurnState.DependencyNotDeclared; return; }
        if (string.Equals(feature.DeclaredDependency, WrenchesId, StringComparison.OrdinalIgnoreCase))
        { SelectPrepared(); return; }
        switch (condition)
        {
            case ProviderCondition.Usable:
                Owner = FeatureOwner.Provider; State = TurnState.Provider; break;
            case ProviderCondition.Unavailable:
                SelectPrepared(); break;
            default:
                State = TurnState.WaitingForProbe; break;
        }
    }

    public void ProbeCompleted(ProviderCondition condition)
    {
        if (State != TurnState.WaitingForProbe || condition == ProviderCondition.NotYetProbed) return;
        if (condition == ProviderCondition.Usable)
        { Owner = FeatureOwner.Provider; State = TurnState.Provider; }
        else SelectPrepared();
    }

    // Failure alone does not prove the previous owner stopped. The adapter must
    // release its actual operation before the prepared alternative can start.
    public void ProviderFailed(bool operationReleased)
    {
        if (State is not (TurnState.Provider or TurnState.AwaitingProviderRelease)) return;
        State = TurnState.AwaitingProviderRelease;
        if (operationReleased) ProviderReleased();
    }

    public void ProviderReleased()
    {
        if (State != TurnState.AwaitingProviderRelease) return;
        Owner = FeatureOwner.None;
        SelectPrepared();
    }

    public bool MayRun(FeatureOwner owner) => owner != FeatureOwner.None && Owner == owner
        && State is TurnState.Provider or TurnState.Wrenches;

    public void Finish()
    { Owner = FeatureOwner.None; State = TurnState.Finished; }

    private void SelectPrepared()
    {
        Owner = hasImplementation ? FeatureOwner.Wrenches : FeatureOwner.None;
        State = hasImplementation ? TurnState.Wrenches : TurnState.NoPreparedImplementation;
    }
}
