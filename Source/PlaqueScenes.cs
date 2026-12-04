using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

namespace LocalSoup.SingingHerring;

public sealed partial class PlaqueRuntime
{
    private static PlaqueStory Story(Furniture plaque) => new(
        key => plaque.modData.TryGetValue(key, out string? value) ? value : null,
        (key, value) => plaque.modData[key] = value,
        key => plaque.modData.Remove(key));
    private static bool ActionPrefix(Furniture __instance, Farmer who, bool justCheckingForActivity, ref bool __result)
    {
        PlaqueRuntime? mod = instance;
        if (mod == null || !mod.config.Enabled || !IsPlaque(__instance)
            || !Context.IsWorldReady || who != Game1.player || !who.currentLocation.furniture.Contains(__instance))
            return true;
        __result = true;
        if (!justCheckingForActivity && mod.screens.Value.Scene == null && Context.IsPlayerFree)
            mod.AskSwitch(__instance, who);
        return false;
    }

    private void AskSwitch(Furniture plaque, Farmer who)
    {
        PlaqueDefinition data = definition!;
        var story = Story(plaque);
        bool enable = !story.SoundOn;
        string question = (story.Revealed ? data.Words.RevealedSwitchQuestion : data.Words.SwitchQuestion)
            .Replace("@state", story.SoundOn ? data.Words.StateOn : data.Words.StateOff, StringComparison.Ordinal);
        string choice = enable ? data.Words.SwitchOn : data.Words.SwitchOff;
        GameLocation location = who.currentLocation;
        ScreenState screen = screens.Value;
        location.createQuestionDialogue(question,
            new[] { new Response("Toggle", choice), new Response("Leave", data.Words.SwitchLeave) },
            (Farmer actor, string answer) =>
            {
                if (assetsDirty || !ReferenceEquals(definition, data) || answer != "Toggle"
                    || actor.currentLocation != location || !location.furniture.Contains(plaque)) return;
                bool wasOn = Story(plaque).SoundOn;
                bool firstAttempt = Story(plaque).SetSwitch(enable, Game1.Date.TotalDays);
                Monitor.Log(Helper.Translation.Get("runtime.switch.changed", new
                { position = plaque.TileLocation, wasOn, enabled = enable, revealed = Story(plaque).Revealed }), LogLevel.Debug);
                if (!enable)
                {
                    ReleaseSound(screen, SoundKey(location, plaque));
                    if (screen.Plaques.TryGetValue(plaque, out Playback? playing)) playing.Mute();
                }
                else if (screen.Plaques.TryGetValue(plaque, out Playback? existing))
                    existing.EnableSound();
                // The physical switch click follows the cut, rather than hiding beneath it.
                Game1.playSound(data.SwitchCue);
                if (firstAttempt) screen.PendingBroken = plaque;
            });
        screen.SwitchPlaque = plaque;
        screen.SwitchMenu = Game1.activeClickableMenu;
    }

    // Only this plaque's own sound question shares its running performance.
    // An inventory, unrelated dialogue, pause or event still pauses it.
    private static bool SwitchMayAdvance(ScreenState screen, Furniture? plaque) =>
        !Game1.paused && !Game1.eventUp && screen.SwitchMenu != null && screen.SwitchPlaque != null
        && ReferenceEquals(Game1.activeClickableMenu, screen.SwitchMenu)
        && (plaque == null || ReferenceEquals(plaque, screen.SwitchPlaque));

    private void BeginScene(ScreenState screen, Furniture plaque, bool ambush)
    {
        Farmer farmer = Game1.player;
        screen.Scene = new PlaqueScene(plaque, farmer, farmer.currentLocation, ambush, definition!);
        if (ambush && animation != null)
            screen.Plaques[plaque] = new Playback(animation, config, animation.PrankSongDurationMs, holdForScene: true);
        farmer.Halt();
        if (!ambush) farmer.doEmote(definition!.BrokenEmote, nextEventCommand: false);
    }

    private void UpdateScene(ScreenState screen, double deltaMs)
    {
        if (screen.Scene == null && screen.PendingBroken is Furniture pending && Context.IsPlayerFree)
        {
            screen.PendingBroken = null;
            if (Game1.currentLocation.furniture.Contains(pending)) BeginScene(screen, pending, ambush: false);
        }
        PlaqueScene? scene = screen.Scene;
        if (scene == null) return;
        if (Game1.currentLocation != scene.Location || !scene.Location.furniture.Contains(scene.Plaque) || Game1.eventUp)
        {
            CancelScene(screen);
            return;
        }
        // No event/map reload, fade, actor clone, warp or durable CanMove edit.
        // Renew only a short native freeze while this small interaction owns its farmer.
        if (!SceneMayAdvance(scene)) return;
        scene.Farmer.freezePause = Math.Max(scene.Farmer.freezePause, 70);
        scene.Elapsed += deltaMs;
        if (!scene.Ambush)
        {
            if (!scene.Farmer.IsEmoting)
            {
                CancelScene(screen);
                Game1.drawObjectDialogue(scene.Definition.Words.Broken);
            }
            return;
        }
        switch (scene.Step)
        {
            case 0:
                if (scene.Elapsed < scene.Definition.Timing.StartleAtMs || scene.Farmer.IsEmoting) break;
                scene.Farmer.jump(scene.Definition.StartleJump);
                scene.Farmer.doEmote(scene.Definition.StartleEmote, nextEventCommand: false);
                scene.Step = 1;
                break;
            case 1:
                if (scene.Elapsed < scene.Definition.Timing.QuestionAtMs || scene.Farmer.IsEmoting) break;
                if (scene.Definition.FacePlaqueBeforeQuestion) FacePlaque(scene);
                AskFumble(screen, scene);
                break;
            case 2:
                // Closing a question without an answer is cancellation, not a win.
                if (Game1.activeClickableMenu == null) CancelScene(screen);
                break;
            case 3:
                if (!scene.ReactionStarted)
                {
                    if (scene.Farmer.IsEmoting) break;
                    string facing = scene.Definition.Check(scene.LastPlace).Facing;
                    if (facing != "none") FacePlaque(scene);
                    switch (facing)
                    {
                        case "clockwise": scene.Farmer.faceDirection((scene.Farmer.FacingDirection + 1) % 4); break;
                        case "opposite": scene.Farmer.faceDirection((scene.Farmer.FacingDirection + 2) % 4); break;
                        case "down": scene.Farmer.faceDirection(2); break;
                    }
                    scene.Farmer.doEmote(scene.Definition.MissEmotes[Math.Min(scene.Fumble.Attempts - 1,
                        scene.Definition.MissEmotes.Length - 1)], nextEventCommand: false);
                    scene.ReactionStarted = true;
                }
                else if (!scene.Farmer.IsEmoting)
                {
                    Game1.drawObjectDialogue(scene.Definition.Check(scene.LastPlace).Miss);
                    scene.OwnedMenu = Game1.activeClickableMenu;
                    scene.Step = 4;
                }
                break;
            case 4:
                if (Game1.activeClickableMenu == null)
                {
                    scene.OwnedMenu = null;
                    scene.Step = 1;
                }
                break;
            case 5:
                if (!scene.FinalShown)
                {
                    FacePlaque(scene);
                    Game1.drawObjectDialogue(scene.Definition.Words.Muted);
                    scene.OwnedMenu = Game1.activeClickableMenu;
                    scene.FinalShown = true;
                }
                else if (Game1.activeClickableMenu == null) EndScene(screen, finalDismissal: true);
                break;
        }
    }

    private static bool SceneMayAdvance(PlaqueScene scene) => !Game1.paused
        && (Game1.activeClickableMenu == null || ReferenceEquals(Game1.activeClickableMenu, scene.OwnedMenu));

    private void AskFumble(ScreenState screen, PlaqueScene scene)
    {
        var responses = scene.Fumble.Remaining
            .Select(place => new Response(place, scene.Definition.Check(place).Label))
            .Append(new Response("Leave", scene.Definition.Words.Leave)).ToArray();
        scene.Step = 2;
        scene.Location.createQuestionDialogue(scene.Definition.Words.Question, responses,
            (Farmer actor, string answer) =>
            {
                if (assetsDirty || !ReferenceEquals(definition, scene.Definition)
                    || !ReferenceEquals(screen.Scene, scene) || actor != scene.Farmer
                    || actor.currentLocation != scene.Location || !scene.Location.furniture.Contains(scene.Plaque)) return;
                scene.OwnedMenu = null;
                if (answer == "Leave" || !scene.Fumble.TryCheck(answer, out bool muted))
                {
                    CancelScene(screen);
                    return;
                }
                scene.LastPlace = answer;
                if (!muted)
                {
                    scene.ReactionStarted = false;
                    scene.Step = 3;
                    return;
                }
                // The successful last physical check completes the encounter.
                // No sound-start, failed attempt or cancellation grants the songs.
                scene.Muted = true;
                Story(scene.Plaque).FinishAmbush();
                UnlockJukebox(actor);
                ReleaseSound(screen, SoundKey(scene.Location, scene.Plaque));
                // Keep this same held dance through both final thought pages;
                // reading time must not consume the joke after their dismissal.
                if (screen.Plaques.TryGetValue(scene.Plaque, out Playback? playing)) playing.Mute();
                Game1.playSound(scene.Definition.SwitchCue);
                scene.Step = 5;
                Monitor.Log(Helper.Translation.Get("runtime.scene.completed"), LogLevel.Debug);
            });
        scene.OwnedMenu = Game1.activeClickableMenu;
    }

    private static void FacePlaque(PlaqueScene scene)
    {
        Vector2 delta = scene.Plaque.TileLocation * 64 - scene.Farmer.Position;
        scene.Farmer.faceDirection(Math.Abs(delta.X) > Math.Abs(delta.Y) ? (delta.X > 0 ? 1 : 3) : (delta.Y > 0 ? 2 : 0));
    }

    private void CancelScene(ScreenState screen) => EndScene(screen, finalDismissal: false);

    private void EndScene(ScreenState screen, bool finalDismissal)
    {
        if (screen.Scene is PlaqueScene scene)
        {
            if (scene.Ambush)
            {
                // Cancellation keeps readiness; only the actual final mute step reveals it.
                ReleaseSound(screen, SoundKey(scene.Location, scene.Plaque));
                if (scene.Muted && finalDismissal)
                {
                    if (screen.Plaques.ContainsKey(scene.Plaque))
                        screen.AfterDances[scene.Plaque] = scene.Definition.Timing.AfterDanceMs;
                }
                else
                {
                    if (!scene.Muted) screen.CancelledAmbushes.Add(scene.Plaque);
                    screen.Plaques.Remove(scene.Plaque);
                    screen.AfterDances.Remove(scene.Plaque);
                }
            }
            // Native Farmer.Update restores CanMove when its positive timer expires.
            // Zeroing it here would skip that release and strand the farmer (and
            // world time). Let the final short freeze expire normally; an
            // independently longer freeze also remains the native owner's to end.
        }
        screen.Scene = null;
        screen.PendingBroken = null;
    }

    // The owned final menu is gone, but its last native freeze can still be
    // expiring. None of the maker's after-dance is spent until movement is ready.
    private static HashSet<Furniture> ReleaseAfterDances(ScreenState screen, bool movementReady)
    {
        var released = new HashSet<Furniture>();
        if (!movementReady) return released;
        foreach ((Furniture plaque, double duration) in screen.AfterDances.ToArray())
        {
            if (screen.Plaques.TryGetValue(plaque, out Playback? playing))
            {
                playing.ReleaseSceneHold(duration);
                released.Add(plaque);
            }
            screen.AfterDances.Remove(plaque);
        }
        return released;
    }

    private void CancelAllScenes()
    {
        foreach (var pair in screens.GetActiveValues()) CancelScene(pair.Value);
    }

    private sealed class PlaqueScene
    {
        public readonly Furniture Plaque;
        public readonly Farmer Farmer;
        public readonly GameLocation Location;
        public readonly bool Ambush;
        public double Elapsed;
        public int Step;
        public readonly PlaqueDefinition Definition;
        public readonly PlaqueFumble Fumble;
        public IClickableMenu? OwnedMenu;
        public bool Muted;
        public string LastPlace = "";
        public bool ReactionStarted;
        public bool FinalShown;
        public PlaqueScene(Furniture plaque, Farmer farmer, GameLocation location, bool ambush, PlaqueDefinition definition)
        {
            Plaque = plaque; Farmer = farmer; Location = location; Ambush = ambush;
            Definition = definition; Fumble = definition.CreateFumble();
        }
    }
}
