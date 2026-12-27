namespace TestDeIa.Shared.Validation;

public sealed record TemporalRangeLimits(int Days, int Hours);

public static class TemporalRangePolicy
{
    public static string? ValidateDays(DateTime? start, DateTime? end, int maxDays)
    {
        if (maxDays < 1) throw new ArgumentOutOfRangeException(nameof(maxDays));
        if (start is null && end is null) return null;
        if (start is null || end is null) return "Indica ambas fechas del rango.";
        if (end.Value.Date == DateTime.MaxValue.Date) return "La fecha final está fuera del rango permitido.";
        if (end.Value < start.Value) return "La fecha final no puede ser anterior a la inicial.";
        if ((end.Value.Date - start.Value.Date).Days >= maxDays) return $"El rango admite hasta {maxDays} días inclusive.";
        return null;
    }

    public static string? ValidateHours(DateTimeOffset? start, DateTimeOffset? end, int maxHours)
    {
        if (maxHours < 1) throw new ArgumentOutOfRangeException(nameof(maxHours));
        if (start is null && end is null) return null;
        if (start is null || end is null) return "Indica el inicio y fin del rango.";
        if (end < start) return "El fin no puede ser anterior al inicio.";
        if ((end.Value - start.Value).TotalHours > maxHours) return $"El rango admite hasta {maxHours} horas.";
        return null;
    }
}
