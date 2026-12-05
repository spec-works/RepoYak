namespace RepoYak.Api.Tests;

public sealed class HistoryQueryPolicyTests
{
    [Theory]
    [InlineData("2026-11-01T05:29:00Z", "2026-10-31")]
    [InlineData("2026-11-01T05:30:00Z", "2026-11-01")]
    [InlineData("2026-11-01T06:10:00Z", "2026-11-01")]
    [InlineData("2026-11-01T06:30:00Z", "2026-11-01")]
    public void AmbiguousCutoffDoesNotMoveBackToYesterdayDuringTheRepeatedHour(string instant, string expected)
    {
        var policy = new HistoryQueryPolicy("America/New_York", "01:30");
        Assert.Equal(expected, policy.SessionDay(DateTimeOffset.Parse(instant)).Day);
    }

    [Theory]
    [InlineData("2026-03-08", "00:00", "calendar", 23)]
    [InlineData("2026-11-01", "00:00", "calendar", 25)]
    [InlineData("2026-03-07", "04:00", "workday", 23)]
    [InlineData("2026-11-01", "01:30", "workday", 25)]
    [InlineData("2026-03-08", "02:30", "workday", 23.5)]
    public void CivilBoundariesRespectDstGapsAndFolds(string date, string cutoff, string mode, double hours)
    {
        var interval = new HistoryQueryPolicy("America/New_York", cutoff).Resolve(date, date, mode);
        Assert.Equal(hours, (interval.EndUtc - interval.StartUtc).TotalHours);
        Assert.Equal(TimeSpan.Zero, interval.StartUtc.Offset);
        Assert.Equal(TimeSpan.Zero, interval.EndUtc.Offset);
    }

    [Fact]
    public void WorkdayBeforeCutoffDefaultsToPreviousLocalDateWithoutChangingCalendarSemantics()
    {
        var policy = new HistoryQueryPolicy("America/New_York", "04:00");
        var now = DateTimeOffset.Parse("2026-11-29T07:00:00Z");
        var workday = policy.Resolve(now: now, dateMode: "workday");
        var calendar = policy.Resolve(now: now);
        Assert.Equal(DateTimeOffset.Parse("2026-11-29T09:00:00Z"), workday.EndUtc);
        Assert.Equal(DateTimeOffset.Parse("2026-11-30T05:00:00Z"), calendar.EndUtc);
        Assert.Equal("workday", workday.DateMode);
    }

    [Theory]
    [InlineData("yesterday", "2026-11-29", "calendar")]
    [InlineData("2026-11-30", "2026-11-29", "calendar")]
    [InlineData("2025-01-01", "2026-11-29", "calendar")]
    [InlineData("2026-11-29", null, "calendar")]
    [InlineData("2026-11-29", "2026-11-29", "unknown")]
    public void InvalidAndUnboundedRangesAreRejected(string from, string? to, string mode)
    {
        Assert.Throws<ArgumentException>(() => new HistoryQueryPolicy("UTC").Resolve(from, to, mode));
    }

    [Fact]
    public void PolicyAcceptsWindowsAndIanaNamesAndRejectsInvalidCutoffs()
    {
        var date = "2026-11-29";
        Assert.Equal(new HistoryQueryPolicy("America/New_York").Resolve(date, date).StartUtc,
            new HistoryQueryPolicy("Eastern Standard Time").Resolve(date, date).StartUtc);
        Assert.Throws<ArgumentException>(() => new HistoryQueryPolicy("UTC", "25:00"));
        Assert.Throws<TimeZoneNotFoundException>(() => new HistoryQueryPolicy("not-a-timezone"));
    }
}
