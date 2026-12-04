namespace LocalSoup.SingingHerring;

public sealed class AnimationData
{
    public FrameData[] Frames { get; set; } = Array.Empty<FrameData>();
    public int StartFrame { get; set; }
    public int SingFrom { get; set; }
    public int SingThrough { get; set; }
    public int EndFrame { get; set; }
    public double SongDurationMs { get; set; }
    public double PrankSongDurationMs { get; set; }

    public void Validate(int textureWidth, int textureHeight)
    {
        if (!(0 <= StartFrame && StartFrame <= SingFrom && SingFrom <= SingThrough
              && SingThrough <= EndFrame && EndFrame < Frames.Length))
            throw new InvalidDataException("runtime.invalid.animation.ranges");
        if (!double.IsFinite(SongDurationMs) || SongDurationMs <= 0)
            throw new InvalidDataException("runtime.invalid.animation.song");
        if (!double.IsFinite(PrankSongDurationMs) || PrankSongDurationMs <= 0)
            throw new InvalidDataException("runtime.invalid.animation.prank");
        foreach (FrameData f in Frames)
            if (f.Duration <= 0 || f.Width <= 0 || f.Height <= 0 || f.X < 0 || f.Y < 0
                || (long)f.X + f.Width > textureWidth || (long)f.Y + f.Height > textureHeight)
                throw new InvalidDataException("runtime.invalid.animation.frame");
    }
}

public sealed class FrameData
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int Duration { get; set; }
}

public sealed class ModConfig
{
    public bool Enabled { get; set; } = true;
    public double TriggerRadiusTiles { get; set; } = 4;
    public double RearmRadiusTiles { get; set; } = 4;
    public double CooldownSeconds { get; set; } = 0;
    public float Volume { get; set; } = 0.65f;

    public void Validate()
    {
        if (!double.IsFinite(TriggerRadiusTiles) || TriggerRadiusTiles < 0
            || !double.IsFinite(RearmRadiusTiles) || RearmRadiusTiles < TriggerRadiusTiles
            || !double.IsFinite(CooldownSeconds) || CooldownSeconds < 0
            || !float.IsFinite(Volume) || Volume < 0 || Volume > 1)
            throw new InvalidDataException("runtime.invalid.playback");
    }
}

// Only local animation time lives here. Item identity, placement and saving stay native.
public sealed class Playback
{
    private readonly AnimationData animation;
    private readonly ModConfig config;
    private double songDurationMs;
    private bool holdForScene;
    private bool armed = true;
    private bool songRequested;
    private double elapsed;
    private double cooldown;
    private bool allowCueThisRun;
    private bool resumeSoundRequested;
    public bool IsPlaying { get; private set; }
    public bool OwnsAudio => IsPlaying && allowCueThisRun;
    public int FrameIndex { get; private set; }

    public Playback(AnimationData animation, ModConfig config, double? songDurationMs = null, bool holdForScene = false)
    {
        this.animation = animation;
        this.config = config;
        this.songDurationMs = songDurationMs ?? animation.SongDurationMs;
        this.holdForScene = holdForScene;
    }

    public void Mute()
    {
        allowCueThisRun = false;
        resumeSoundRequested = false;
    }

    // Changing sound never changes this performance's clock, pose or rearm.
    // A deliberate ON speaks at the next advancing, audio-ready update, even
    // during the opening/return; an ordinary new performance still waits for
    // its first singing frame.
    public void EnableSound()
    {
        if (!IsPlaying || allowCueThisRun) return;
        allowCueThisRun = true;
        songRequested = false;
        resumeSoundRequested = true;
    }

    private bool RequestSound(bool soundEnabled, bool audioReady)
    {
        if (songRequested || !allowCueThisRun || !soundEnabled || !audioReady) return false;
        songRequested = true;
        resumeSoundRequested = false;
        return true;
    }

    // Only the final dialogue's dismissal releases this hold. Keep the current
    // loop phase, then give the now-free farmer a finite silent after-dance.
    public void ReleaseSceneHold(double danceMs)
    {
        if (!double.IsFinite(danceMs) || danceMs < 0)
            throw new ArgumentOutOfRangeException(nameof(danceMs));
        if (!holdForScene) return;
        double turnMs = 0;
        for (int i = animation.StartFrame; i < animation.SingFrom; i++) turnMs += animation.Frames[i].Duration;
        songDurationMs = Math.Max(0, elapsed - turnMs) + danceMs;
        holdForScene = false;
    }

    public bool CanStart(double distanceTiles, bool mayStart) =>
        !IsPlaying && mayStart && armed && distanceTiles <= config.TriggerRadiusTiles && cooldown == 0;

    // A new performance requests its cue at the first singing frame. A sound
    // re-enable requests it immediately without replacing that performance.
    public bool Update(double distanceTiles, double deltaMs, bool advancing, bool mayStart, bool soundEnabled = true, bool audioReady = true)
    {
        if (!advancing)
            return false;
        if (!double.IsFinite(deltaMs) || deltaMs < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaMs));
        cooldown = Math.Max(0, cooldown - deltaMs);
        if (distanceTiles > config.RearmRadiusTiles)
            armed = true;
        bool started = false;
        if (!IsPlaying && mayStart && armed && distanceTiles <= config.TriggerRadiusTiles && cooldown == 0)
        {
            allowCueThisRun = armed && soundEnabled && cooldown == 0;
            IsPlaying = true;
            armed = false;
            elapsed = 0;
            songRequested = false;
            resumeSoundRequested = false;
            started = true;
        }
        if (!IsPlaying)
            return false;
        if (!started)
            elapsed += deltaMs;
        double remaining = elapsed;
        for (int i = animation.StartFrame; i < animation.SingFrom; i++)
        {
            if (remaining < animation.Frames[i].Duration)
            {
                FrameIndex = i;
                return resumeSoundRequested && RequestSound(soundEnabled, audioReady);
            }
            remaining -= animation.Frames[i].Duration;
        }
        // A question can outlast the recording. Its scene owns the final mute;
        // ordinary proximity performances still complete after one short trill.
        if (holdForScene || remaining < songDurationMs)
        {
            double cycle = 0;
            for (int i = animation.SingFrom; i <= animation.SingThrough; i++) cycle += animation.Frames[i].Duration;
            double poseTime = remaining % cycle;
            for (int i = animation.SingFrom; i <= animation.SingThrough; i++)
            {
                if (poseTime < animation.Frames[i].Duration) { FrameIndex = i; break; }
                poseTime -= animation.Frames[i].Duration;
            }
            return RequestSound(soundEnabled, audioReady);
        }
        remaining -= songDurationMs;
        for (int i = animation.SingThrough + 1; i <= animation.EndFrame; i++)
        {
            if (remaining < animation.Frames[i].Duration)
            {
                FrameIndex = i;
                return resumeSoundRequested && RequestSound(soundEnabled, audioReady);
            }
            remaining -= animation.Frames[i].Duration;
        }
        IsPlaying = false;
        FrameIndex = 0;
        // A crossing during this performance is not a queued encore. If the farmer
        // is still outside when it finishes, a later entrance can start the next one.
        armed = distanceTiles > config.RearmRadiusTiles;
        cooldown = config.CooldownSeconds * 1000;
        return false;
    }
}
