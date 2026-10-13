using System.Text.RegularExpressions;

namespace China1.Core;

public sealed record PickupSettings(bool Enabled, IReadOnlySet<string> Filters, int IntervalMilliseconds = 800, int RetryMilliseconds = 2500, double RadiusTiles = 3);

public sealed record PickupCandidate(GroundItem Item, double? DistanceTiles, string Filter, string Reason, bool Eligible);

public sealed record PickupPlan(string Status, GroundItem? Target, IReadOnlyList<PickupCandidate> Candidates);

public sealed record PickupResult(DateTimeOffset At, string Status, int? Slot, string? Item, bool InputAccepted, bool RequestObserved, bool CollectionConfirmed);

public static class ValuableLoot
{
    private static string Normalize(string value) => Regex.Replace(value.ToLowerInvariant().Replace("'", "").Replace("’", ""), @"\s+", " ").Trim();
    private static readonly string[] Jewels = ["Chaos", "Bless", "Soul", "Life", "Creation", "Harmony", "Guardian", "Goldsmith", "Ancient Harmony", "Luck"];

    public static IReadOnlySet<string> KnownFilters { get; } = new HashSet<string>(
        Jewels.Select(name => "jewel-" + name.ToLowerInvariant().Replace(' ', '-')).Concat(
        ["gemstone", "satan", "devil-eye-5", "devil-eye-6", "devil-key-5", "devil-key-6", "archangel-scroll-5", "archangel-scroll-6", "blood-bone-6", "blood-bone-7", "splinter-armor", "blessing-guardian", "claw-beast"]));

    public static string? Match(string? name, int level)
    {
        if (name is null || level is < 0 or > 15) return null;
        string normalized = Normalize(name);
        foreach (string jewel in Jewels)
            if (normalized == "jewel of " + jewel.ToLowerInvariant()) return "jewel-" + jewel.ToLowerInvariant().Replace(' ', '-');
        if (normalized == "gemstone") return "gemstone";
        if (normalized is "satan" or "imp") return "satan";
        if (normalized is "devils eye" or "devil eye" && level is 5 or 6) return "devil-eye-" + level;
        if (normalized is "devils key" or "devil key" && level is 5 or 6) return "devil-key-" + level;
        if (normalized is "scroll of archangel" or "scroll of the archangel" && level is 5 or 6) return "archangel-scroll-" + level;
        if (normalized is "blood bone" or "bloodbone" && level is 6 or 7) return "blood-bone-" + level;
        return normalized switch
        {
            "splinter of armor" or "splinter armor" or "spliner armor" => "splinter-armor",
            "bless of guardian" or "blessing of guardian" => "blessing-guardian",
            "claw of beast" => "claw-beast",
            _ => null
        };
    }
}

public sealed class PickupController
{
    private sealed record Identity(int Slot, int Type, int Level, Position Position);
    private GroundItem? stableTarget;
    private int stableSamples;
    private GroundItem? pending;
    private DateTimeOffset pendingUntil;
    private readonly Dictionary<Identity, int> retries = [];
    private readonly Queue<PickupResult> history = [];

    public IReadOnlyList<PickupResult> History => history.ToArray();

    public PickupPlan Plan(PickupSettings settings, Position? hero, IReadOnlyList<GroundItem> drops, bool gameForeground, bool stationary, bool userInputActive, bool clientBusy)
    {
        var candidates = drops.OrderBy(item => item.Slot).Select(item =>
        {
            double? distance = hero?.DistanceTo(item.Position) / 100;
            string? filter = ValuableLoot.Match(item.Name, item.Level);
            string reason = !item.Visible ? "not-visible" : distance is null ? "hero-unreadable" : !double.IsFinite(distance.Value) ? "invalid-distance" :
                distance >= 3 ? "outside-native-range" : distance >= Math.Clamp(settings.RadiusTiles, .5, 3) ? "outside-radius" :
                item.Name is null ? "name-unavailable" : filter is null || !settings.Filters.Contains(filter) ? "filter-rejected" : "eligible";
            return new PickupCandidate(item, distance, filter ?? "unmatched", reason, reason == "eligible");
        }).ToArray();

        var first = candidates.FirstOrDefault(candidate => candidate.Item.Visible && candidate.DistanceTiles is >= 0 and < 3);
        string status = !settings.Enabled ? "off" : !gameForeground ? "background" : hero is null ? "hero-unreadable" : !stationary ? "moving" :
            userInputActive ? "user-input" : clientBusy ? "waiting-server" : first is null ? "no-drop" : !first.Eligible ? "blocked-first-item" : "ready";

        if (first?.Item is null || stableTarget is null || IdentityOf(first.Item) != IdentityOf(stableTarget))
        {
            stableTarget = first?.Item;
            stableSamples = stableTarget is null ? 0 : 1;
        }
        else stableSamples++;

        if (status == "ready" && stableSamples < 2) status = "target-settling";
        if (status == "ready" && pending is not null) status = "awaiting-result";
        if (status == "ready" && first is not null && retries.GetValueOrDefault(IdentityOf(first.Item)) >= 3) status = "retry-exhausted";
        return new(status, first?.Item, candidates);
    }

    public void RecordAttempt(GroundItem item, bool inputAccepted, bool requestObserved, DateTimeOffset now, PickupSettings settings)
    {
        retries[IdentityOf(item)] = retries.GetValueOrDefault(IdentityOf(item)) + 1;
        if (requestObserved)
        {
            pending = item;
            pendingUntil = now.AddMilliseconds(Math.Max(3000, settings.RetryMilliseconds));
        }
        Add(new(now, requestObserved ? "request-observed" : inputAccepted ? "input-unconfirmed" : "input-rejected", item.Slot, item.Name, inputAccepted, requestObserved, false));
    }

    public void Observe(IReadOnlyList<GroundItem> drops, DateTimeOffset now)
    {
        if (pending is not null)
        {
            if (!drops.Any(item => IdentityOf(item) == IdentityOf(pending)))
            {
                Add(new(now, "drop-disappeared", pending.Slot, pending.Name, true, true, false));
                pending = null;
            }
            else if (now >= pendingUntil)
            {
                Add(new(now, "timeout-item-still-present", pending.Slot, pending.Name, true, true, false));
                pending = null;
            }
        }
        foreach (var identity in retries.Keys.Where(identity => !drops.Any(item => IdentityOf(item) == identity)).ToArray()) retries.Remove(identity);
    }

    private static Identity IdentityOf(GroundItem item) => new(item.Slot, item.Type, item.Level, item.Position);

    private void Add(PickupResult result)
    {
        history.Enqueue(result);
        while (history.Count > 100) history.Dequeue();
    }
}
