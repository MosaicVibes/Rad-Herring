using System.Globalization;

namespace LocalSoup.SingingHerring;

// One farmer's first witnessed, registered herring catch. Native mail owns
// queued/read identity; this saved date supplies only the two-morning clock.
public sealed class HerringGift
{
    public const string HerringId = "(O)147";
    public const string LetterId = "LocalSoup.SingingHerring_Willy";
    public const string CatchDayKey = "MosaicVibes.MosaicBay/RadHerring/firstCatchDay";
    private readonly Func<string, string?> read;
    private readonly Action<string, string> write;
    private readonly string fishId;
    private readonly string catchDayKey;
    private readonly int delayDays;

    public HerringGift(IDictionary<string, string> data)
        : this(key => data.TryGetValue(key, out string? value) ? value : null,
            (key, value) => data[key] = value) { }

    public HerringGift(Func<string, string?> read, Action<string, string> write,
        string fishId = HerringId, string catchDayKey = CatchDayKey, int delayDays = 2)
    {
        if (string.IsNullOrWhiteSpace(fishId) || string.IsNullOrWhiteSpace(catchDayKey) || delayDays < 0)
            throw new ArgumentException("A gift needs an item ID, a saved-date key and a nonnegative morning delay.");
        this.read = read; this.write = write;
        this.fishId = fishId; this.catchDayKey = catchDayKey; this.delayDays = delayDays;
    }

    public string? RecordedCatchDay => read(catchDayKey);
    public int? FirstCatchDay => int.TryParse(RecordedCatchDay, NumberStyles.Integer,
        CultureInfo.InvariantCulture, out int day) && day >= 0 ? day : null;
    public long? DeliveryDay => FirstCatchDay is int day ? (long)day + delayDays : null;
    public bool IsDue(int day) => DeliveryDay is long due && day >= due;

    public bool ObserveCatch(string itemId, int before, int after, bool fromFishPond, int numberCaught, int day)
    {
        string bareFishId = fishId.StartsWith("(O)", StringComparison.Ordinal) ? fishId[3..] : fishId;
        if ((itemId != fishId && itemId != bareFishId) || fromFishPond || numberCaught <= 0
            || after <= before || day < 0 || RecordedCatchDay != null)
            return false;
        write(catchDayKey, day.ToString(CultureInfo.InvariantCulture));
        return true;
    }
}
