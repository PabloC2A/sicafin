using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Tests.Domain;

public sealed class ExpresionCronTests
{
    [Theory]
    [InlineData("0 23 * * *", "2026-11-14T23:00:31", true)]
    [InlineData("0 23 * * *", "2026-11-14T22:00:00", false)]
    [InlineData("*/15 8-17 * * 1-5", "2026-11-16T09:30:00", true)]
    [InlineData("*/15 8-17 * * 1-5", "2026-11-14T09:30:00", false)]
    [InlineData("0,30 10 * * *", "2026-11-14T10:30:00", true)]
    [InlineData("0 10 * * 7", "2026-11-15T10:00:00", true)]
    [InlineData("0 10 14 * 1", "2026-11-14T10:00:00", true)]
    [InlineData("0 10 14 * 1", "2026-11-16T10:00:00", true)]
    [InlineData("0 10 14 * 1", "2026-11-17T10:00:00", false)]
    [InlineData("10 */5 * * * *", "2026-11-14T10:05:10", true)]
    [InlineData("10 */5 * * * *", "2026-11-14T10:05:11", false)]
    [InlineData("0 12 29 2 *", "2028-02-29T12:00:00", true)]
    [InlineData("0 10 */2 * 1", "2026-11-16T10:00:00", true)]
    [InlineData("0 10 */2 * 1", "2026-11-15T10:00:00", true)]
    [InlineData("0 10 */2 * 1", "2026-11-14T10:00:00", false)]
    [InlineData("*/60 * * * *", "2026-11-14T10:00:00", true)]
    [InlineData("*/60 * * * *", "2026-11-14T10:01:00", false)]
    [InlineData("59 23 31 12 0", "2027-12-31T23:59:00", true)]
    public void EvaluaCalendarioReal(string cron, string date, bool expected)
        => Assert.Equal(expected, new ExpresionCron(cron).Coincide(DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture)));
    [Theory]
    [InlineData("")][InlineData("0 23 * *")][InlineData("* * * * * * *")][InlineData("60 23 * * *")][InlineData("0 24 * * *")]
    [InlineData("0 0 0 * *")][InlineData("0 0 32 * *")][InlineData("0 0 * 0 *")][InlineData("0 0 * 13 *")][InlineData("0 0 * * 8")]
    [InlineData("*/0 * * * *")][InlineData("*/61 * * * *")][InlineData("0 4-2 * * *")][InlineData("0, * * * *")][InlineData("x * * * *")]
    public void RechazaCronQueNoPuedeEjecutarse(string cron)
        => Assert.Throws<FormatException>(() => new ExpresionCron(cron));
}
