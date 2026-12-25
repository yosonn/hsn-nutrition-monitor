using System.Text.Json;

namespace HSN.Leftovers;

public sealed record LeftoverAmounts(
    decimal? Weight = null, decimal? Calories = null, decimal? Protein = null, decimal? Carbs = null,
    decimal? Fat = null, decimal? Sodium = null, decimal? Fiber = null)
{
    public LeftoverAmounts Scale(decimal ratio)
    {
        decimal? ScaleValue(decimal? amount, int places = 2) => amount is decimal value
            ? Math.Round(value * ratio, places, MidpointRounding.AwayFromZero)
            : null;
        return new(ScaleValue(Weight, 1), ScaleValue(Calories), ScaleValue(Protein), ScaleValue(Carbs),
            ScaleValue(Fat), ScaleValue(Sodium), ScaleValue(Fiber));
    }

    public LeftoverAmounts CapAt(LeftoverAmounts original)
    {
        static decimal? Cap(decimal? amount, decimal? limit) => amount is decimal value && limit is decimal max
            ? Math.Min(value, max) : amount;
        return new(Cap(Weight, original.Weight), Cap(Calories, original.Calories), Cap(Protein, original.Protein),
            Cap(Carbs, original.Carbs), Cap(Fat, original.Fat), Cap(Sodium, original.Sodium), Cap(Fiber, original.Fiber));
    }

    public LeftoverAmounts FillMissing(LeftoverAmounts estimate) => new(
        Weight ?? estimate.Weight, Calories ?? estimate.Calories, Protein ?? estimate.Protein,
        Carbs ?? estimate.Carbs, Fat ?? estimate.Fat, Sodium ?? estimate.Sodium, Fiber ?? estimate.Fiber);

    public static LeftoverAmounts FromComponents(IReadOnlyList<LeftoverComponentDto> components, decimal scale = 1m)
    {
        decimal? Sum(Func<LeftoverAmounts, decimal?> select, int digits = 2)
        {
            if (components.Count == 0) return null;
            decimal sum = 0m;
            foreach (var part in components)
            {
                var available = select(part.OriginalAmounts);
                if (available == 0m) continue;
                if (available is not decimal amount || part.RemainingPercent is not decimal percent) return null;
                sum += amount * percent / 100m;
            }
            return Math.Round(sum * scale, digits, MidpointRounding.AwayFromZero);
        }

        return new(Sum(x => x.Weight, 1), Sum(x => x.Calories), Sum(x => x.Protein), Sum(x => x.Carbs),
            Sum(x => x.Fat), Sum(x => x.Sodium), Sum(x => x.Fiber));
    }
}

public sealed record LeftoverComponentDto(string Name, decimal? RemainingPercent, LeftoverAmounts OriginalAmounts,
    decimal? EstimatedRemainingWeight = null);

public sealed record LeftoverBreakdown(IReadOnlyList<LeftoverComponentDto> Components, decimal WeightScale = 1m,
    LeftoverAmounts? Overrides = null, string? Note = null)
{
    public const int MaxJsonLength = 16_384;
    public const decimal MaxWeightScale = 100_000m;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public decimal? ComponentWeight(LeftoverComponentDto part) => part.RemainingPercent == 0m
        ? 0m : part.OriginalAmounts.Weight * part.RemainingPercent * WeightScale / 100m;

    public bool TryMatchMeasuredWeight(decimal measured, out LeftoverBreakdown result)
    {
        result = this;
        if (measured < 0m) return false;
        if (measured == 0m)
        {
            result = this with
            {
                WeightScale = 1m,
                Components = Components.Select(part => part with { RemainingPercent = 0m }).ToArray()
            };
            return true;
        }

        // An actual total does not determine the portions of ingredients whose before/after weights are unknown.
        if (Components.Any(part => part.RemainingPercent is null || part.OriginalAmounts.Weight is null))
            return true;

        var adjusted = Components.ToArray();
        var remaining = Enumerable.Range(0, adjusted.Length)
            .Where(index => adjusted[index].RemainingPercent is > 0m && adjusted[index].OriginalAmounts.Weight is > 0m)
            .ToList();
        var capacity = remaining.Sum(index => adjusted[index].OriginalAmounts.Weight!.Value);
        if (capacity == 0m || measured - capacity > .05m) return false;
        var unassigned = Math.Min(measured, capacity);

        // Scale the observed portions together, fixing any full component at its original weight.
        while (remaining.Count > 0)
        {
            var total = remaining.Sum(index => adjusted[index].OriginalAmounts.Weight!.Value
                * adjusted[index].RemainingPercent!.Value / 100m);
            var scale = unassigned / total;
            var full = remaining.Where(index => adjusted[index].RemainingPercent!.Value * scale >= 100m).ToArray();
            if (full.Length == 0)
            {
                foreach (var index in remaining)
                    adjusted[index] = adjusted[index] with { RemainingPercent = adjusted[index].RemainingPercent!.Value * scale };
                break;
            }
            foreach (var index in full)
            {
                adjusted[index] = adjusted[index] with { RemainingPercent = 100m };
                unassigned -= adjusted[index].OriginalAmounts.Weight!.Value;
                remaining.Remove(index);
            }
        }
        result = this with { Components = adjusted, WeightScale = 1m };
        return true;
    }

    public LeftoverAmounts Estimate(LeftoverAmounts original)
    {
        var commonPercent = Components.FirstOrDefault()?.RemainingPercent;
        if (commonPercent == 0m && Components.All(part => part.RemainingPercent == 0m))
            return original.Scale(0m) with { Weight = 0m };
        var estimate = commonPercent.HasValue && Components.All(part => part.RemainingPercent == commonPercent)
            ? original.Scale(commonPercent.Value * WeightScale / 100m)
            : LeftoverAmounts.FromComponents(Components, WeightScale);
        return estimate.CapAt(original) with { Weight = estimate.Weight };
    }

    public LeftoverAmounts Totals(LeftoverAmounts original) => (Overrides ?? new()).FillMissing(
        Overrides?.Weight == 0m ? original.Scale(0m) with { Weight = 0m } : Estimate(original));

    public LeftoverBreakdown WithCalculatedWeights() => this with
    {
        Components = Components.Select(part => part with { EstimatedRemainingWeight = ComponentWeight(part) }).ToArray()
    };

    public bool HasSameBasis(LeftoverBreakdown other) =>
        Components.Select(part => (part.Name, part.OriginalAmounts)).SequenceEqual(
            other.Components.Select(part => (part.Name, part.OriginalAmounts)));

    public bool HasSameDetails(LeftoverBreakdown other) =>
        WeightScale == other.WeightScale && Note == other.Note
        && (Overrides ?? new()) == (other.Overrides ?? new())
        && Components.SequenceEqual(other.Components);

    public bool BasisMatches(LeftoverAmounts original)
    {
        bool Matches(decimal? total, Func<LeftoverAmounts, decimal?> get)
        {
            var amounts = Components.Select(part => get(part.OriginalAmounts)).ToArray();
            return amounts.All(amount => amount is null)
                || total.HasValue && amounts.All(amount => amount.HasValue)
                    && Math.Abs(amounts.Sum()!.Value - total.Value) <= .001m;
        }

        return Matches(original.Weight, x => x.Weight) && Matches(original.Calories, x => x.Calories)
            && Matches(original.Protein, x => x.Protein) && Matches(original.Carbs, x => x.Carbs)
            && Matches(original.Fat, x => x.Fat) && Matches(original.Sodium, x => x.Sodium)
            && Matches(original.Fiber, x => x.Fiber);
    }

    public string ToJson() => JsonSerializer.Serialize(WithCalculatedWeights(), Json);

    public static LeftoverBreakdown? Read(string? json)
    {
        if (json is not { Length: > 0 and <= MaxJsonLength }) return null;
        try
        {
            var value = JsonSerializer.Deserialize<LeftoverBreakdown>(json, Json);
            if (value is not { Components.Count: > 0 and <= 16, WeightScale: > 0 and <= MaxWeightScale }
                || value.Note?.Length > 256 || !ValidAmounts(value.Overrides)
                || value.Components.Any(row => row is null || string.IsNullOrWhiteSpace(row.Name)
                    || row.Name.Length > 32 || row.Name.Any(char.IsControl) || row.RemainingPercent is < 0m or > 100m
                    || row.OriginalAmounts is null || !ValidAmounts(row.OriginalAmounts))
                || value.Components.DistinctBy(row => row.Name).Count() != value.Components.Count)
                return null;
            return value.WithCalculatedWeights();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool ValidAmounts(LeftoverAmounts? amounts)
    {
        static bool Valid(decimal? value) => value is null or >= 0m and <= 999_999.99m;
        return amounts is null || (amounts.Weight is null or >= 0m and <= 99_999.9m)
            && Valid(amounts.Calories) && Valid(amounts.Protein) && Valid(amounts.Carbs)
            && Valid(amounts.Fat) && Valid(amounts.Sodium) && Valid(amounts.Fiber);
    }
}

public sealed record LeftoverPreviewDto(string Status, int? RemainingPercent = null,
    LeftoverAmounts? Amounts = null, string? Ticket = null, IReadOnlyList<LeftoverComponentDto>? Components = null,
    string? Note = null);
