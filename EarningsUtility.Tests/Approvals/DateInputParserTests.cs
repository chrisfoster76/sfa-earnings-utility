using EarningsUtility.UI.Approvals;

namespace EarningsUtility.Tests.Approvals;

public class DateInputParserTests
{
    [Fact]
    public void TryParse_reads_a_yyyy_MM_dd_date()
    {
        var parsed = DateInputParser.TryParse("2026-10-01", out var date);

        Assert.True(parsed);
        Assert.Equal(new DateTime(2026, 10, 1), date);
    }

    [Fact]
    public void TryParse_ignores_surrounding_whitespace()
    {
        var parsed = DateInputParser.TryParse("  2008-03-15 ", out var date);

        Assert.True(parsed);
        Assert.Equal(new DateTime(2008, 3, 15), date);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("01/10/2026")]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-30")]
    [InlineData("not a date")]
    public void TryParse_rejects_anything_that_is_not_a_valid_yyyy_MM_dd_date(string? input)
    {
        var parsed = DateInputParser.TryParse(input, out _);

        Assert.False(parsed);
    }
}
