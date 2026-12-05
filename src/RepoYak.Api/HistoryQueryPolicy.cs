using System.Globalization;

namespace RepoYak.Api;

public sealed record HistoryInterval(DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    string TimeZone, string DateMode, string WorkdayCutoff)
{
    internal void Validate()
    {
        if (EndUtc <= StartUtc || EndUtc - StartUtc > TimeSpan.FromDays(367))
            throw new ArgumentException("History intervals must be positive and bounded to 366 local days.");
    }
}

public sealed class HistoryQueryPolicy
{
    public string TimeZoneId => _zone.Id;
    public string WorkdayCutoff => _cutoff.ToString("HH:mm", CultureInfo.InvariantCulture);
    private readonly TimeZoneInfo _zone;
    private readonly TimeOnly _cutoff;

    public HistoryQueryPolicy(string timeZoneId, string workdayCutoff = "00:00")
    {
        _zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        if (!TimeOnly.TryParseExact(workdayCutoff, "HH:mm", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out _cutoff))
            throw new ArgumentException("History workday cutoff must be HH:mm.", nameof(workdayCutoff));
    }

    public HistoryInterval Resolve(string? fromDate = null, string? toDate = null, string dateMode = "calendar",
        DateTimeOffset? now = null)
    {
        if (dateMode is not ("calendar" or "workday"))
            throw new ArgumentException("dateMode must be calendar or workday.");
        var cutoff = dateMode == "workday" ? _cutoff : TimeOnly.MinValue;
        var instant = now ?? DateTimeOffset.UtcNow;
        var localNow = TimeZoneInfo.ConvertTime(instant, _zone);
        var today = dateMode == "workday" ? Workday(instant) : DateOnly.FromDateTime(localNow.DateTime);
        if ((fromDate is null) != (toDate is null))
            throw new ArgumentException("Provide both fromDate and toDate, or neither.");
        var from = fromDate is null ? today.AddDays(-29) : ParseDate(fromDate);
        var to = toDate is null ? today : ParseDate(toDate);
        if (to < from || to.DayNumber - from.DayNumber >= 366 || from == DateOnly.MinValue || to == DateOnly.MaxValue)
            throw new ArgumentException("Date ranges must be ordered and contain at most 366 days.");
        return new(Boundary(from, cutoff), Boundary(to.AddDays(1), cutoff), _zone.Id, dateMode, WorkdayCutoff);
    }

    public DateOnly Workday(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, _zone);
        var day = DateOnly.FromDateTime(local.DateTime);
        return instant.ToUniversalTime() < Boundary(day, _cutoff) ? day.AddDays(-1) : day;
    }

    public DailySessionDay SessionDay(DateTimeOffset instant)
    {
        var day = Workday(instant).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new(day, Resolve(day, day, "workday"));
    }

    private static DateOnly ParseDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw new ArgumentException("Dates must be absolute yyyy-MM-dd values.");

    private DateTimeOffset Boundary(DateOnly date, TimeOnly cutoff)
    {
        var local = date.ToDateTime(cutoff, DateTimeKind.Unspecified);
        // Move to the first valid civil minute in a gap; use the earlier instant in a fold.
        var attempts = 0;
        while (_zone.IsInvalidTime(local))
        {
            if (++attempts > 1440) throw new ArgumentException("Timezone boundary cannot be resolved.");
            local = local.AddMinutes(1);
        }
        var offset = _zone.IsAmbiguousTime(local) ? _zone.GetAmbiguousTimeOffsets(local).Max()
            : _zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
