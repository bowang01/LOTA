using LOTAWeb;

namespace LOTA.Test;

public sealed class VisitorMidnightResetTests
{
    [Theory]
    [InlineData("2026-12-19T10:59:00Z", "2026-12-19T11:00:00Z")]
    [InlineData("2026-06-19T11:59:00Z", "2026-06-19T12:00:00Z")]
    [InlineData("2026-09-26T12:00:00Z", "2026-09-27T11:00:00Z")]
    public void NextMidnightUsesNewZealandTimeIncludingDaylightSaving(string now, string expected)
        => Assert.Equal(DateTimeOffset.Parse(expected).UtcDateTime, VisitorMidnightReset.NextMidnightUtc(DateTimeOffset.Parse(now)));
}
