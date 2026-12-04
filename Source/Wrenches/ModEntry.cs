using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Delegates;
using StardewValley.Triggers;
using LocalSoup.SingingHerring;

namespace LocalSoup.RadHerring.Wrenches;

// CP/BETAS catch notification, native confirmation and declared observer,
// beside the shared CP-defined in-place plaque owner. Provider receiving is
// separate from successfully compiling this adapter.
public sealed class ModEntry : Mod
{
    public const string DefinitionsAsset = "Mods/LocalSoup.RadHerring/Wrenches/Catches";
    public const string PullAction = "LocalSoup.RadHerring.Wrenches_PullNoticed";
    public const string DueQuery = "LocalSoup.RadHerring.Wrenches_GiftDue";
    public const string BetasTrigger = "Spiderbuttons.BETAS_FishCaught";
    private static ModEntry? instance;
    private Dictionary<string, CatchDefinition>? definitions;
    private readonly PerScreen<Dictionary<string, PullNotice>> pending = new(() => new(StringComparer.Ordinal));
    private readonly HashSet<string> warned = new(StringComparer.Ordinal);
    private readonly PerScreen<Dictionary<string, CatchResult>> lastResults = new(() => new(StringComparer.Ordinal));
    private bool supportPackPresent;
    private readonly PlaqueRuntime plaque = new();

    public override void Entry(IModHelper helper)
    {
        instance = this;
        helper.Events.GameLoop.GameLaunched += (_, _) => {
            supportPackPresent = helper.ModRegistry.IsLoaded("LocalSoup.SingingHerring");
            if (supportPackPresent) Warn("support", "support.present", new { });
            else plaque.Start(helper, Monitor, ModManifest.UniqueID, gate: SceneAdmitted,
                statusCommand: "wrenches_scene_status");
        };
        TriggerActionManager.RegisterAction(PullAction, PullNoticed);
        GameStateQuery.Register(DueQuery, GiftDue);
        var harmony = new Harmony(ModManifest.UniqueID);
        harmony.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.caughtFish),
            new[] { typeof(string), typeof(int), typeof(bool), typeof(int) }),
            prefix: new HarmonyMethod(typeof(ModEntry), nameof(BeforeCatch)),
            postfix: new HarmonyMethod(typeof(ModEntry), nameof(AfterCatch)));
        helper.Events.Content.AssetsInvalidated += (_, e) => {
            if (e.NamesWithoutLocale.Any(n => n.IsEquivalentTo(DefinitionsAsset))) { definitions = null; pending.ResetAllScreens(); }
        };
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => { pending.ResetAllScreens(); lastResults.ResetAllScreens(); definitions = null; };
        helper.Events.GameLoop.DayEnding += (_, _) => pending.ResetAllScreens();
        helper.Events.Player.Warped += (_, e) => { if (e.IsLocalPlayer) pending.Value.Clear(); };
        helper.Events.GameLoop.UpdateTicked += (_, _) => {
            if (!Context.IsWorldReady || !Game1.player.UsingTool) pending.Value.Clear();
        };
        helper.ConsoleCommands.Add("wrenches_status", helper.Translation.Get("status.help"), (_, _) => {
            Monitor.Log(helper.Translation.Get("status.scope"), LogLevel.Info);
            foreach ((string id, CatchResult result) in lastResults.Value)
                Monitor.Log(helper.Translation.Get("status.catch", new { id, result.Source, result.State, result.Recorded }), LogLevel.Info);
        });
    }

    private Dictionary<string, CatchDefinition> Definitions()
    {
        if (definitions != null) return definitions;
        try
        {
            var loaded = Helper.GameContent.Load<Dictionary<string, CatchDefinition>>(DefinitionsAsset);
            foreach (CatchDefinition definition in loaded.Values) definition.Validate();
            return definitions = loaded;
        }
        catch (Exception error)
        {
            string detail = error.Message == "catch.invalid.definition"
                ? Helper.Translation.Get(error.Message).ToString() : error.Message;
            Warn("definitions", "definitions.failed", new { detail });
            // Nothing supplied by CP means no service. Never load private fallback JSON.
            return new Dictionary<string, CatchDefinition>();
        }
    }

    private PackDeclaration? Pack(CatchDefinition definition)
        => Pack(definition.ContentPackId);

    private PackDeclaration? Pack(string contentPackId)
    {
        IModInfo? info = Helper.ModRegistry.Get(contentPackId);
        if (info?.IsContentPack != true) return null;
        IManifest manifest = info.Manifest;
        return new(manifest.UniqueID, manifest.ContentPackFor?.UniqueID,
            manifest.Dependencies.Select(d => d.UniqueID).ToArray());
    }

    private bool SceneAdmitted(PlaqueDefinition definition)
    {
        // This is the specific uncovered in-place scene, not an arbitrary
        // provider identifier promoted to a replacement implementation.
        if (definition.ProviderId != ProviderTurn.WrenchesId) return false;
        var turn = new ProviderTurn(Helper.ModRegistry.IsLoaded(ProviderTurn.ContentPatcherId),
            Pack(definition.ContentPackId), new Feature("plaque-scene", ProviderTurn.WrenchesId, true),
            ProviderCondition.Usable);
        return turn.MayRun(FeatureOwner.Wrenches);
    }

    private static int Count(Farmer farmer, string itemId) =>
        farmer.fishCaught.TryGetValue(itemId, out int[]? record) && record.Length > 0 ? record[0] : 0;

    private static bool PullNoticed(string[] args, TriggerActionContext context, out string error)
    {
        error = null!;
        ModEntry? mod = instance;
        if (mod == null || mod.supportPackPresent || !Context.IsWorldReady) return true;
        if (args.Length != 2 || context.Trigger != BetasTrigger
            || !mod.Definitions().TryGetValue(args[1], out CatchDefinition? definition))
        {
            error = mod.Helper.Translation.Get("action.invalid");
            return false;
        }
        if (!definition.Enabled) return true;
        // The CP trigger's native ITEM_ID condition selects the fish. This is an
        // ephemeral notice, never a durable catch date or a mail award.
        mod.pending.Value[args[1]] = new(Count(Game1.player, definition.FishId), Game1.Date.TotalDays);
        return true;
    }

    private static void BeforeCatch(Farmer __instance, string itemId, out int __state) =>
        __state = Count(__instance, ItemRegistry.QualifyItemId(itemId));

    private static void AfterCatch(Farmer __instance, string itemId, bool from_fish_pond, int numberCaught, int __state)
    {
        ModEntry? mod = instance;
        if (mod == null || mod.supportPackPresent || !Context.IsWorldReady || !ReferenceEquals(__instance, Game1.player)) return;
        string qualified = ItemRegistry.QualifyItemId(itemId);
        int after = Count(__instance, qualified);
        // A rejected native registration is not a provider-health probe either.
        if (after <= __state || from_fish_pond || numberCaught <= 0) return;
        foreach ((string id, CatchDefinition definition) in mod.Definitions())
        {
            if (!definition.Enabled || definition.FishId != qualified) continue;
            if (__instance.hasOrWillReceiveMail(definition.LetterId)) { mod.pending.Value.Remove(id); continue; }
            mod.pending.Value.Remove(id, out PullNotice? notice);
            CatchResult result = AcceptedCatch.Commit(definition,
                mod.Helper.ModRegistry.IsLoaded(ProviderTurn.ContentPatcherId), mod.Pack(definition), notice,
                qualified, __state, after, from_fish_pond, numberCaught, Game1.Date.TotalDays,
                key => __instance.modData.TryGetValue(key, out string? value) ? value : null,
                (key, value) => __instance.modData[key] = value);
            mod.lastResults.Value[id] = result;
            if (result.Recorded)
                mod.Monitor.Log(mod.Helper.Translation.Get(result.Source == FeatureOwner.Provider ? "catch.normal" : "catch.fallback", new { id }),
                    result.Source == FeatureOwner.Provider ? LogLevel.Debug : LogLevel.Warn);
            else if (result.State is TurnState.ContentPackRequired or TurnState.DependencyNotDeclared)
                mod.Warn(id + result.State, "pack.required", new { pack = definition.ContentPackId, dependency = definition.ProviderId });
        }
    }

    private static bool GiftDue(string[] query, GameStateQueryContext context)
    {
        ModEntry? mod = instance;
        if (mod == null || mod.supportPackPresent || !Context.IsWorldReady || query.Length != 2
            || !mod.Definitions().TryGetValue(query[1], out CatchDefinition? definition) || !definition.Enabled) return false;
        PackDeclaration? pack = mod.Pack(definition);
        var gate = new ProviderTurn(mod.Helper.ModRegistry.IsLoaded(ProviderTurn.ContentPatcherId), pack,
            new Feature("gift-clock", ProviderTurn.WrenchesId, true), ProviderCondition.Usable);
        if (!gate.MayRun(FeatureOwner.Wrenches)) return false;
        Farmer farmer = context.Player ?? Game1.player;
        return definition.Gift(key => farmer.modData.TryGetValue(key, out string? value) ? value : null,
            (_, _) => throw new InvalidOperationException(mod.Helper.Translation.Get("query.readOnly"))).IsDue(Game1.Date.TotalDays);
    }

    private void Warn(string identity, string key, object values)
    { if (warned.Add(identity)) Monitor.Log(Helper.Translation.Get(key, values), LogLevel.Warn); }
}
