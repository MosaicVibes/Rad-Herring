using System.Globalization;

namespace LocalSoup.SingingHerring;

// The supplied dictionary is the native furniture's saved/networked modData.
// Missing keys are the deliberately quiet, never-tried factory state.
public sealed class PlaqueStory
{
    // Keep the saved story keys independent of the new public furniture ID.
    // An already-hung rehearsal plaque must retain its actual history.
    private const string Prefix = "LocalSoup.SingingHerring/";
    private readonly Func<string, string?> read;
    private readonly Action<string, string> write;
    private readonly Action<string> remove;
    public PlaqueStory(IDictionary<string, string> data)
        : this(key => data.TryGetValue(key, out string? value) ? value : null,
            (key, value) => data[key] = value, key => data.Remove(key)) { }
    public PlaqueStory(Func<string, string?> read, Action<string, string> write, Action<string> remove)
    { this.read = read; this.write = write; this.remove = remove; }
    public bool Revealed => Get("revealed") == "true";
    public bool SoundOn => Get("sound") == "true";
    public bool Tried => Get("tried") == "true";
    private string? Get(string key) => read(Prefix + key);
    private void Set(string key, string value) => write(Prefix + key, value);

    public bool SetSwitch(bool enabled, int day)
    {
        bool firstBrokenAttempt = enabled && !Tried && !Revealed;
        if (!Revealed && SoundOn != enabled)
        {
            remove(Prefix + "readyDay");
            Set("enabledDay", day.ToString(CultureInfo.InvariantCulture));
        }
        Set("sound", enabled ? "true" : "false");
        if (enabled) Set("tried", "true");
        return firstBrokenAttempt;
    }

    public void HungOvernight(int day)
    {
        if (Tried && SoundOn && !Revealed && Get("readyDay") == null)
            Set("readyDay", (day + 1).ToString(CultureInfo.InvariantCulture));
    }

    public bool CanAmbush(int day) => Tried && SoundOn && !Revealed
        && int.TryParse(Get("readyDay"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ready)
        && day >= ready;

    public void FinishAmbush()
    {
        Set("revealed", "true");
        Set("sound", "false");
        remove(Prefix + "readyDay");
    }
}

// The scene's all-distinct rule: every earlier distinct choice misses and the
// final remaining choice mutes. The default three places retain all six orders.
public sealed class PlaqueFumble
{
    private readonly string[] places;
    private readonly HashSet<string> checkedPlaces = new(StringComparer.Ordinal);
    public PlaqueFumble() : this(new[] { "side", "bottom", "tail" }) { }
    public PlaqueFumble(IEnumerable<string> places)
    {
        this.places = places.ToArray();
        if (this.places.Length == 0 || this.places.Any(string.IsNullOrWhiteSpace)
            || this.places.Distinct(StringComparer.Ordinal).Count() != this.places.Length)
            throw new InvalidDataException("scene.invalid.checks");
    }
    public int Attempts => checkedPlaces.Count;
    public bool Muted { get; private set; }
    public IEnumerable<string> Remaining => places.Where(place => !checkedPlaces.Contains(place));
    public bool TryCheck(string place, out bool muted)
    {
        muted = Muted;
        if (Muted || !places.Contains(place, StringComparer.Ordinal) || !checkedPlaces.Add(place)) return false;
        muted = Muted = checkedPlaces.Count == places.Length;
        return true;
    }
}
