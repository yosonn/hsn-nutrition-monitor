using System.Globalization;

namespace WEB_HSN.Services.Hsn;

public sealed record HealthTrendPoint(DateTime RecordedAt, decimal? Value);
public sealed record HealthChartPoint(DateTime RecordedAt, decimal Value, decimal X, decimal Y);

public static class HealthTrendPolicy
{
    public static IReadOnlyList<HealthTrendPoint> LatestObservedPerDay(IEnumerable<HealthTrendPoint> points) =>
        points.Where(point => point.Value.HasValue)
            .GroupBy(point => point.RecordedAt.Date)
            .Select(group => group.OrderByDescending(point => point.RecordedAt).First())
            .OrderBy(point => point.RecordedAt)
            .ToArray();

    public static string ToSvgPolyline(
        IReadOnlyList<HealthTrendPoint> points,
        decimal width = 600,
        decimal height = 180,
        decimal padding = 16)
        => string.Join(" ", ToChartPoints(points, width, height, padding).Select(point =>
            $"{point.X.ToString("0.##", CultureInfo.InvariantCulture)},{point.Y.ToString("0.##", CultureInfo.InvariantCulture)}"));

    public static IReadOnlyList<HealthChartPoint> ToChartPoints(
        IReadOnlyList<HealthTrendPoint> points,
        decimal width = 600,
        decimal height = 180,
        decimal padding = 16)
    {
        var observed = points.Where(point => point.Value.HasValue).ToArray();
        if (observed.Length == 0) return [];
        var values = observed.Select(point => point.Value.GetValueOrDefault()).ToArray();
        var min = values.Min();
        var max = values.Max();
        var range = max - min;
        var usableWidth = width - padding * 2;
        var usableHeight = height - padding * 2;
        var minDate = observed.Min(point => point.RecordedAt.Date);
        var maxDate = observed.Max(point => point.RecordedAt.Date);
        var totalDays = (decimal)(maxDate - minDate).TotalDays;
        return observed.Select(point =>
        {
            var elapsedDays = (decimal)(point.RecordedAt.Date - minDate).TotalDays;
            var x = totalDays == 0 ? width / 2 : padding + usableWidth * elapsedDays / totalDays;
            var value = point.Value.GetValueOrDefault();
            var y = range == 0 ? height / 2 : padding + usableHeight * (max - value) / range;
            return new HealthChartPoint(point.RecordedAt, value, x, y);
        }).ToArray();
    }
}
