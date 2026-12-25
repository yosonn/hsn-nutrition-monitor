using System.Globalization;

namespace API_HSN_DDM.Services;

public static class LeftoverInputPolicy
{
    public static bool TryParseOptional(string? raw, out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            || parsed < 0)
            return false;
        value = parsed;
        return true;
    }
}
