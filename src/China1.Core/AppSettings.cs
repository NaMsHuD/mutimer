namespace China1.Core;

public sealed record NotificationSettings(bool Enabled = true, int LeadMinutes = 10, double Opacity = .92, int DurationSeconds = 8, string Monitor = "game", string Animation = "slide");

public sealed record OverlaySettings(bool Enabled = false, double Opacity = .88, bool ClickThrough = true, string Monitor = "game", double X = 24, double Y = 120);

public sealed record China1Settings(
    string Accent = "#8B7CFF",
    int NearbyLimit = 5,
    string EnemySort = "distance",
    bool EnemyExpanded = true,
    bool NotificationSettingsExpanded = false,
    bool PlayerNames = true,
    NotificationSettings? Notifications = null,
    OverlaySettings? EnemyOverlay = null,
    OverlaySettings? XpOverlay = null,
    OverlaySettings? DpsOverlay = null,
    PickupSettings? Pickup = null)
{
    public NotificationSettings EffectiveNotifications => Notifications ?? new();
    public OverlaySettings EffectiveEnemyOverlay => EnemyOverlay ?? new();
    public OverlaySettings EffectiveXpOverlay => XpOverlay ?? new(X: 24, Y: 120);
    public OverlaySettings EffectiveDpsOverlay => DpsOverlay ?? new(X: 24, Y: 280);
    public PickupSettings EffectivePickup => Pickup ?? new(false, new HashSet<string>(ValuableLoot.KnownFilters));

    public China1Settings Validate()
    {
        int limit = NearbyLimit is 5 or 10 or 15 or 20 or -1 ? NearbyLimit : 5;
        string sort = EnemySort is "distance" or "dps" ? EnemySort : "distance";
        string accent = System.Text.RegularExpressions.Regex.IsMatch(Accent, "^#[0-9a-fA-F]{6}$") ? Accent.ToUpperInvariant() : "#8B7CFF";
        var notifications = EffectiveNotifications with
        {
            LeadMinutes = Math.Clamp(EffectiveNotifications.LeadMinutes, 0, 180),
            Opacity = Math.Clamp(EffectiveNotifications.Opacity, .35, 1),
            DurationSeconds = Math.Clamp(EffectiveNotifications.DurationSeconds, 2, 60)
        };
        var overlay = EffectiveEnemyOverlay with { Opacity = Math.Clamp(EffectiveEnemyOverlay.Opacity, .25, 1) };
        var xpOverlay = EffectiveXpOverlay with { Opacity = Math.Clamp(EffectiveXpOverlay.Opacity, .25, 1) };
        var dpsOverlay = EffectiveDpsOverlay with { Opacity = Math.Clamp(EffectiveDpsOverlay.Opacity, .25, 1) };
        var pickup = EffectivePickup with
        {
            IntervalMilliseconds = Math.Clamp(EffectivePickup.IntervalMilliseconds, 250, 5000),
            RetryMilliseconds = Math.Clamp(EffectivePickup.RetryMilliseconds, 1000, 15000),
            RadiusTiles = Math.Clamp(EffectivePickup.RadiusTiles, .5, 3),
            Filters = new HashSet<string>(EffectivePickup.Filters.Where(ValuableLoot.KnownFilters.Contains))
        };
        return this with { Accent = accent, NearbyLimit = limit, EnemySort = sort, Notifications = notifications, EnemyOverlay = overlay, XpOverlay = xpOverlay, DpsOverlay = dpsOverlay, Pickup = pickup };
    }
}
