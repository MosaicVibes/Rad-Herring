using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.GameData;
using StardewValley.Menus;
using StardewValley.Objects;

namespace LocalSoup.SingingHerring;

public sealed partial class PlaqueRuntime
{
    internal const string ItemId = "(F)MosaicVibes.MosaicBay_RadHerring";
    internal const string LegacyItemId = "(F)LocalSoup.SingingHerring_Herring";
    internal const string TextureAsset = "Mods/MosaicVibes.MosaicBay/RadHerring";
    internal const string LegacyTextureAsset = "Mods/LocalSoup.SingingHerring/Herring";
    internal const string SongId = "LocalSoup.SingingHerring_Song";
    internal const string PrankSongId = "MosaicVibes.MosaicBay_RadHerringPrank";
    internal const string HappyJukeboxId = "LocalSoup.SingingHerring_Jukebox";
    internal const string UnapologeticJukeboxId = "LocalSoup.SingingHerring_UnapologeticFish";
    internal const string QuietMusicId = "LocalSoup.SingingHerring_Quiet";
    private static PlaqueRuntime? instance;
    private IModHelper Helper = null!;
    private IMonitor Monitor = null!;
    private PlaqueDefinition? definition;
    private ModConfig? configurationOverride;
    private Func<PlaqueDefinition, bool> admitted = _ => true;
    private string QuietCue => definition?.QuietCue ?? QuietMusicId;
    private readonly PerScreen<ScreenState> screens = new(() => new());
    private readonly Dictionary<string, ICue> sounds = new();
    private ModConfig config = new();
    private AnimationData? animation;
    private Texture2D? texture;
    private string? requestedTexture;
    private string? requestedAnimation;
    private bool assetsDirty = true;
    private static bool IsPlaque(Furniture furniture) =>
        instance?.definition?.FurnitureIds.Contains(furniture.QualifiedItemId, StringComparer.Ordinal) == true;

    private void UnlockJukebox(Farmer farmer)
    {
        foreach (string song in definition!.EarnedSongs) farmer.songsHeard.Add(song);
    }

    public void Start(IModHelper helper, IMonitor monitor, string harmonyId,
        ModConfig? configurationOverride = null, Func<PlaqueDefinition, bool>? gate = null,
        string statusCommand = "herring_status")
    {
        instance = this;
        Helper = helper;
        Monitor = monitor;
        this.configurationOverride = configurationOverride;
        admitted = gate ?? (_ => true);
        config = configurationOverride ?? new ModConfig();
        helper.Events.GameLoop.UpdateTicked += OnUpdate;
        helper.Events.GameLoop.DayEnding += (_, _) =>
        {
            CancelAllScenes();
            Utility.ForEachLocation(location =>
            {
                foreach (Furniture f in location.furniture.Where(IsPlaque))
                    Story(f).HungOvernight(Game1.Date.TotalDays);
                return true;
            });
        };
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => ResetAll();
        helper.Events.Player.Warped += (_, e) => { if (e.IsLocalPlayer) ResetScreen(); };
        helper.Events.Content.AssetsInvalidated += (_, e) =>
        {
            if (e.NamesWithoutLocale.Any(n => n.IsEquivalentTo(PlaqueDefinition.AssetName)
                || requestedTexture != null && n.IsEquivalentTo(requestedTexture)
                || requestedAnimation != null && n.IsEquivalentTo(requestedAnimation)))
                assetsDirty = true;
        };
        var harmony = new Harmony(harmonyId);
        harmony.Patch(
            AccessTools.Method(typeof(Furniture), nameof(Furniture.draw), new[] { typeof(SpriteBatch), typeof(int), typeof(int), typeof(float) }),
            prefix: new HarmonyMethod(typeof(PlaqueRuntime), nameof(DrawPrefix)));
        harmony.Patch(
            AccessTools.Method(typeof(Furniture), nameof(Furniture.checkForAction), new[] { typeof(Farmer), typeof(bool) }),
            prefix: new HarmonyMethod(typeof(PlaqueRuntime), nameof(ActionPrefix)));
        harmony.Patch(
            AccessTools.Method(typeof(Furniture), "loadDescription"),
            prefix: new HarmonyMethod(typeof(PlaqueRuntime), nameof(DescriptionPrefix)));
        helper.ConsoleCommands.Add(statusCommand, helper.Translation.Get("runtime.status.help"), (_, _) => LogStatus());
    }

    private void LogStatus()
    {
        Monitor.Log(Helper.Translation.Get("runtime.status.world", new
        { worldReady = Context.IsWorldReady, enabled = config.Enabled, assetsLoaded = animation != null && texture != null }), LogLevel.Info);
        if (!Context.IsWorldReady) return;
        ScreenState screen = screens.Value;
        bool mayStart = Context.IsPlayerFree && !Game1.eventUp;
        string none = Helper.Translation.Get("runtime.value.none");
        Monitor.Log(Helper.Translation.Get("runtime.status.location", new
        {
            location = Game1.currentLocation.NameOrUniqueName, playerFree = Context.IsPlayerFree,
            timeAdvancing = Game1.shouldTimePass() && !Game1.paused,
            menu = Game1.activeClickableMenu?.GetType().Name ?? none, scene = screen.Scene?.Step.ToString() ?? none
        }), LogLevel.Info);
        Monitor.Log(Helper.Translation.Get("runtime.status.movement", new
        {
            canMove = Game1.player.CanMove, freezePause = Game1.player.freezePause, usingTool = Game1.player.UsingTool,
            paused = Game1.paused, freezeControls = Game1.freezeControls, timePaused = Game1.isTimePaused,
            overlay = Game1.overlayMenu?.GetType().Name ?? none
        }), LogLevel.Info);
        Monitor.Log(Helper.Translation.Get("runtime.status.music", new
        {
            held = screen.MusicHeld, returnMs = screen.MusicReturnMs.ToString("F0"),
            musicRequest = Game1.getMusicTrackName(MusicContext.MusicPlayer), selectedRequest = Game1.requestedMusicTrack,
            pending = Game1.requestedMusicDirty, currentSong = Game1.currentSong?.Name ?? none
        }), LogLevel.Info);
        foreach (Furniture plaque in Game1.currentLocation.furniture.Where(IsPlaque))
        {
            double distance = DistanceToPlaque(plaque);
            PlaqueStory story = Story(plaque);
            screen.Plaques.TryGetValue(plaque, out Playback? playback);
            sounds.TryGetValue(SoundKey(Game1.currentLocation, plaque), out ICue? cue);
            string cueState = Helper.Translation.Get("runtime.cueState." +
                (cue == null ? "absent" : cue.IsPlaying ? "playing" : cue.IsPaused ? "paused" : cue.IsStopped ? "stopped" : "other"));
            Monitor.Log(Helper.Translation.Get("runtime.status.plaque", new
            {
                position = plaque.TileLocation, sound = story.SoundOn ? definition!.Words.StateOn : definition!.Words.StateOff,
                revealed = story.Revealed, readyForPrank = story.CanAmbush(Game1.Date.TotalDays),
                distance = distance.ToString("F2"), radius = config.TriggerRadiusTiles.ToString("F2"),
                animationPlaying = playback?.IsPlaying.ToString() ?? "", frame = playback?.FrameIndex.ToString() ?? "",
                audibleIntent = playback?.OwnsAudio.ToString() ?? "", canStart = playback?.CanStart(distance, mayStart).ToString() ?? "",
                cue = cueState, volume = config.Volume.ToString("F2")
            }), LogLevel.Info);
        }
    }

    private static double DistanceToPlaque(Furniture plaque)
    {
        Rectangle bounds = plaque.boundingBox.Value;
        return Vector2.Distance(Game1.player.getStandingPosition(), new Vector2(bounds.Center.X, bounds.Center.Y)) / 64d;
    }

    private void OnUpdate(object? sender, UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady) return;
        if (assetsDirty)
        {
            assetsDirty = false;
            ResetAll();
            definition = null;
            try
            {
                var supplied = Helper.GameContent.Load<Dictionary<string, PlaqueDefinition>>(PlaqueDefinition.AssetName)["Herring"];
                supplied.Validate();
                if (!supplied.Enabled || !admitted(supplied)) { animation = null; texture = null; return; }
                config = configurationOverride ?? supplied.Playback;
                config.Validate();
                requestedAnimation = supplied.AnimationAsset;
                requestedTexture = supplied.TextureAsset;
                animation = Helper.GameContent.Load<AnimationData>(requestedAnimation);
                texture = Helper.GameContent.Load<Texture2D>(requestedTexture);
                animation.Validate(texture.Width, texture.Height);
                definition = supplied;
            }
            catch (Exception error)
            {
                animation = null;
                texture = null;
                string detail = (error.Message.StartsWith("scene.", StringComparison.Ordinal)
                    || error.Message.StartsWith("runtime.invalid.", StringComparison.Ordinal))
                    ? Helper.Translation.Get(error.Message).ToString() : error.Message;
                Monitor.Log(Helper.Translation.Get("runtime.assets.failed", new { detail }), LogLevel.Error);
            }
        }
        if (definition == null || animation == null || texture == null || !config.Enabled) return;
        ScreenState screen = screens.Value;
        GameLocation location = Game1.currentLocation;
        if (!ReferenceEquals(screen.Location, location))
        {
            ResetScreen();
            screen.Location = location;
        }
        var present = location.furniture.Where(IsPlaque).ToHashSet();
        if (screen.SwitchMenu != null && (!ReferenceEquals(Game1.activeClickableMenu, screen.SwitchMenu)
            || screen.SwitchPlaque == null || !present.Contains(screen.SwitchPlaque)))
        {
            screen.SwitchMenu = null;
            screen.SwitchPlaque = null;
        }
        screen.CancelledAmbushes.RemoveWhere(f => !present.Contains(f) || DistanceToPlaque(f) > config.RearmRadiusTiles);
        foreach (Furniture removed in screen.Plaques.Keys.Where(f => !present.Contains(f)).ToArray())
        {
            if (screen.PlacementKeys.Remove(removed, out string? removedKey)) ReleaseSound(screen, removedKey);
            screen.Plaques.Remove(removed);
            screen.AfterDances.Remove(removed);
        }
        bool advancing = Game1.shouldTimePass() && !Game1.paused;
        bool mayStart = Context.IsPlayerFree && !Game1.eventUp;
        bool needsMusicTurn = false;
        double deltaMs = Game1.currentGameTime.ElapsedGameTime.TotalMilliseconds;
        UpdateScene(screen, deltaMs);
        mayStart = Context.IsPlayerFree && !Game1.eventUp;
        var afterDanceStarted = ReleaseAfterDances(screen, mayStart && Game1.player.CanMove && Game1.player.freezePause <= 0
            && !Game1.player.UsingTool && !Game1.paused && Game1.activeClickableMenu == null);
        foreach (Furniture plaque in present)
        {
            string key = SoundKey(location, plaque);
            if (screen.PlacementKeys.TryGetValue(plaque, out string? oldKey) && oldKey != key)
            {
                ReleaseSound(screen, oldKey);
                screen.Plaques.Remove(plaque);
            }
            screen.PlacementKeys[plaque] = key;
            double distance = DistanceToPlaque(plaque);
            var story = Story(plaque);
            if (story.CanAmbush(Game1.Date.TotalDays) && distance <= config.TriggerRadiusTiles && mayStart
                && screen.Scene == null && !screen.CancelledAmbushes.Contains(plaque))
            {
                needsMusicTurn = true;
                // Let the native music fade finish before the first turn/startle.
                if (PrepareMusicTurn(screen)) BeginScene(screen, plaque, ambush: true);
            }
            bool ambushing = screen.Scene is { Ambush: true } scene && ReferenceEquals(scene.Plaque, plaque);
            bool sceneAdvancing = ambushing && SceneMayAdvance(screen.Scene!);
            // BeginScene can replace a cancelled attempt's playback. Advance the
            // object that drawing will actually read, not the preceding local one.
            if (!screen.Plaques.TryGetValue(plaque, out Playback? playback))
                screen.Plaques[plaque] = playback = new Playback(animation, config);
            if (!story.Revealed && !ambushing) continue;
            bool audible = story.SoundOn || (ambushing && !screen.Scene!.Muted);
            bool musicReady = true;
            if (audible && (playback.OwnsAudio || playback.CanStart(distance, mayStart || ambushing)))
            {
                needsMusicTurn = true;
                musicReady = PrepareMusicTurn(screen);
            }
            if (playback.Update(distance, afterDanceStarted.Contains(plaque) ? 0 : deltaMs,
                advancing || sceneAdvancing || SwitchMayAdvance(screen, plaque),
                (mayStart || ambushing) && musicReady, soundEnabled: audible, audioReady: musicReady))
                StartSound(screen, key, ambushing ? definition.PrankCue : definition.SongCue);
            // A cue enabled late belongs to the remainder of this same finite
            // performance, not a fresh recording-length dance.
            if (!playback.OwnsAudio && screen.SoundKeys.Contains(key)) ReleaseSound(screen, key);
        }
        foreach (string key in screen.SoundKeys.ToArray())
        {
            if (!sounds.TryGetValue(key, out ICue? cue)) { screen.SoundKeys.Remove(key); continue; }
            if (cue.IsStopped) { ReleaseSound(screen, key); continue; }
            bool sceneOwnsCue = screen.Scene is { Ambush: true, Muted: false } active
                && key == SoundKey(active.Location, active.Plaque);
            bool switchOwnsCue = SwitchMayAdvance(screen, null) && screen.SwitchPlaque != null
                && screen.PlacementKeys.TryGetValue(screen.SwitchPlaque, out string? switchKey) && switchKey == key;
            bool audioAdvancing = advancing || (sceneOwnsCue && SceneMayAdvance(screen.Scene!)) || switchOwnsCue;
            if (!audioAdvancing && cue.IsPlaying)
            {
                cue.Pause();
                Monitor.Log(Helper.Translation.Get("runtime.cue.paused", new
                { key, menu = Game1.activeClickableMenu?.GetType().Name ?? Helper.Translation.Get("runtime.value.none").ToString(), paused = Game1.paused }), LogLevel.Debug);
            }
            else if (audioAdvancing && cue.IsPaused)
            {
                cue.Resume();
                Monitor.Log(Helper.Translation.Get("runtime.cue.resumed", new { key }), LogLevel.Debug);
            }
        }
        UpdateMusicTurn(screen, needsMusicTurn || screen.SoundKeys.Count > 0, deltaMs,
            !Game1.paused && (Game1.activeClickableMenu == null
                || (screen.Scene != null && SceneMayAdvance(screen.Scene)) || SwitchMayAdvance(screen, null)));
    }

    private bool PrepareMusicTurn(ScreenState screen)
    {
        if (screen.MusicHeld && Game1.getMusicTrackName(MusicContext.MusicPlayer) != QuietCue)
            screen.MusicHeld = false; // Another actual owner replaced our request.
        if (!screen.MusicHeld)
        {
            if (Game1.doesMusicContextHaveTrack(MusicContext.MusicPlayer)) return false;
            Game1.changeMusicTrack(QuietCue, track_interruptable: false, MusicContext.MusicPlayer);
            screen.MusicHeld = true;
        }
        screen.MusicReturnMs = 700;
        // Wait for native request processing, not a cue: the native player creates
        // no cue when both music-related volume sliders are zero.
        return Game1.requestedMusicTrack == QuietCue && !Game1.requestedMusicDirty;
    }

    private void UpdateMusicTurn(ScreenState screen, bool needed, double deltaMs, bool advancing)
    {
        if (!screen.MusicHeld) return;
        if (needed) screen.MusicReturnMs = 700;
        else if (advancing)
        {
            screen.MusicReturnMs -= deltaMs;
            if (screen.MusicReturnMs <= 0) ReleaseMusicTurn(screen);
        }
    }

    private void ReleaseMusicTurn(ScreenState screen)
    {
        if (screen.MusicHeld && Game1.getMusicTrackName(MusicContext.MusicPlayer) == QuietCue)
            Game1.stopMusicTrack(MusicContext.MusicPlayer);
        screen.MusicHeld = false;
        screen.MusicReturnMs = 0;
    }

    private static string SoundKey(GameLocation location, Furniture plaque) =>
        $"{location.NameOrUniqueName}:{plaque.TileLocation.X}:{plaque.TileLocation.Y}";

    private void StartSound(ScreenState screen, string key, string songId)
    {
        // Co-op does not broadcast a sound packet. Split-screen shares one local cue per plaque.
        if (sounds.TryGetValue(key, out ICue? existing) && !existing.IsStopped)
        {
            screen.SoundKeys.Add(key);
            return;
        }
        existing?.Dispose();
        try
        {
            ICue cue = Game1.soundBank.GetCue(songId);
            cue.Volume = config.Volume;
            cue.Play();
            sounds[key] = cue;
            screen.SoundKeys.Add(key);
            Monitor.Log(Helper.Translation.Get("runtime.cue.started", new
            { key, songId, playing = cue.IsPlaying, paused = cue.IsPaused, stopped = cue.IsStopped }), LogLevel.Debug);
        }
        catch (Exception error)
        {
            sounds.Remove(key);
            Monitor.Log(Helper.Translation.Get("runtime.cue.failed", new { detail = error.Message }), LogLevel.Warn);
        }
    }

    private void ReleaseSound(ScreenState screen, string key)
    {
        screen.SoundKeys.Remove(key);
        if (screens.GetActiveValues().Any(pair => pair.Value.SoundKeys.Contains(key))) return;
        if (sounds.Remove(key, out ICue? cue))
        {
            cue.Stop(AudioStopOptions.Immediate);
            cue.Dispose();
            Monitor.Log(Helper.Translation.Get("runtime.cue.stopped", new { key }), LogLevel.Debug);
        }
    }

    private void ResetScreen()
    {
        ScreenState screen = screens.Value;
        CancelScene(screen);
        foreach (string key in screen.SoundKeys.ToArray()) ReleaseSound(screen, key);
        screen.Plaques.Clear();
        screen.PlacementKeys.Clear();
        screen.CancelledAmbushes.Clear();
        screen.AfterDances.Clear();
        screen.SwitchMenu = null;
        screen.SwitchPlaque = null;
        ReleaseMusicTurn(screen);
        screen.Location = null;
    }

    private void ResetAll()
    {
        CancelAllScenes();
        // Music requests are per Game1 instance, not process-wide. Let the native
        // dispatcher select each instance before releasing that screen's request.
        if (GameRunner.instance != null)
            GameRunner.instance.ExecuteForInstances(_ => ResetScreen());
        else
            ResetScreen();
        foreach (ICue cue in sounds.Values) { cue.Stop(AudioStopOptions.Immediate); cue.Dispose(); }
        sounds.Clear();
        screens.ResetAllScreens();
    }

    private static bool DescriptionPrefix(Furniture __instance, ref string __result)
    {
        if (instance is not { } mod || !IsPlaque(__instance)) return true;
        __result = mod.definition!.Words.Description;
        return false;
    }

    private static bool DrawPrefix(Furniture __instance, SpriteBatch spriteBatch, float alpha)
    {
        PlaqueRuntime? mod = instance;
        if (mod?.animation == null || mod.texture == null || mod.assetsDirty || !mod.config.Enabled
            || !Furniture.isDrawingLocationFurniture || !IsPlaque(__instance)
            || __instance.isTemporarilyInvisible
            || !mod.screens.Value.Plaques.TryGetValue(__instance, out Playback? playback) || !playback.IsPlaying)
            return true;
        FrameData frame = mod.animation.Frames[playback.FrameIndex];
        Rectangle bounds = __instance.boundingBox.Value;
        Vector2 position = Game1.GlobalToLocal(Game1.viewport, new Vector2(bounds.X, bounds.Bottom - frame.Height * 4));
        // Same wall-painting origin, scale, flip, alpha and depth as the installed Furniture.draw.
        spriteBatch.Draw(mod.texture, position, new Rectangle(frame.X, frame.Y, frame.Width, frame.Height), Color.White * alpha,
            0, Vector2.Zero, 4f, __instance.flipped.Value ? SpriteEffects.FlipHorizontally : SpriteEffects.None,
            (bounds.Bottom - 48) / 10000f);
        return false;
    }

    private sealed class ScreenState
    {
        public GameLocation? Location;
        public readonly Dictionary<Furniture, Playback> Plaques = new();
        public readonly Dictionary<Furniture, string> PlacementKeys = new();
        public readonly HashSet<string> SoundKeys = new();
        public readonly HashSet<Furniture> CancelledAmbushes = new();
        public readonly Dictionary<Furniture, double> AfterDances = new();
        public PlaqueScene? Scene;
        public Furniture? PendingBroken;
        public IClickableMenu? SwitchMenu;
        public Furniture? SwitchPlaque;
        public bool MusicHeld;
        public double MusicReturnMs;
    }
}
