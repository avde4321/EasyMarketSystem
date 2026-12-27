using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TestDeIa.Shared.Validation;
using TestDeIa.Shared.Requests.Saas;

namespace TestDeIa.Api.Security;

// Validates query pairs before any controller defaults or database queries can swap or expand them.
public sealed class TemporalRangeFilter(IConfiguration configuration) : IActionFilter
{
    public static TemporalRangeLimits Limits(IConfiguration configuration, string action)
    {
        var days = Math.Clamp(configuration.GetValue<int?>($"TemporalRanges:Limits:{action}:Days") ?? 366, 1, 3660);
        var hours = Math.Clamp(configuration.GetValue<int?>($"TemporalRanges:Limits:{action}:Hours") ?? days * 24, 1, 87840);
        return new(days, hours);
    }
    private static readonly (string Start, string End)[] Pairs =
        [("desde", "hasta"), ("fechaInicio", "fechaFin"), ("fechaDesde", "fechaHasta"), ("from", "to")];
    private static readonly HashSet<string> BoundedDefaults =
    ["ForensicAudit.GetAudit", "Tesoreria.GetMovimientosPendientes", "Tesoreria.GetExtractosPendientes",
     "Facturacion.GetMonitor", "Retenciones.GetPaged", "ReporteriaVentas.GetVentas",
     "ReporteriaGerencial.GetTopProductos", "ReporteriaGerencial.GetVentasPorBodegaMetodoPago",
     "ReporteriaGerencial.GetRentabilidad", "ReporteriaGerencial.GetKardexValorizado", "ReporteriaGerencial.GetCierresCaja"];

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var action = context.RouteData.Values["controller"] + "." + context.RouteData.Values["action"];
        var (days, hours) = Limits(configuration, action);
        if (context.ActionArguments.Values.OfType<SaasPagosAdminQuery>().FirstOrDefault() is { } payments)
        {
            var error = TemporalRangePolicy.ValidateDays(payments.FechaDesde?.ToDateTime(TimeOnly.MinValue), payments.FechaHasta?.ToDateTime(TimeOnly.MinValue), days);
            if (error is not null) { context.Result = new BadRequestObjectResult(new { message = error }); return; }
        }
        foreach (var (start, end) in Pairs)
        {
            if (!context.ActionArguments.ContainsKey(start) || !context.ActionArguments.ContainsKey(end)) continue;
            var a = context.ActionArguments[start]; var b = context.ActionArguments[end];
            if (a is null && b is null && BoundedDefaults.Contains(action))
            {
                var parameter = context.ActionDescriptor.Parameters.First(p => p.Name == start).ParameterType;
                var now = DateTimeOffset.UtcNow;
                if (Nullable.GetUnderlyingType(parameter) == typeof(DateTimeOffset))
                {
                    a = now.AddHours(-Math.Min(hours, 720)); b = now;
                }
                else
                {
                    b = DateTime.UtcNow.Date; a = ((DateTime)b).AddDays(-Math.Min(days, 30) + 1);
                }
                context.ActionArguments[start] = a; context.ActionArguments[end] = b;
            }
            var error = a is DateOnly || b is DateOnly
                ? TemporalRangePolicy.ValidateDays(a is DateOnly da ? da.ToDateTime(TimeOnly.MinValue) : null, b is DateOnly db ? db.ToDateTime(TimeOnly.MinValue) : null, days)
                : a is DateTimeOffset || b is DateTimeOffset
                ? TemporalRangePolicy.ValidateHours(a as DateTimeOffset?, b as DateTimeOffset?, hours)
                : a is DateTime || b is DateTime ? TemporalRangePolicy.ValidateDays(a as DateTime?, b as DateTime?, days) : null;
            if (error is not null) { context.Result = new BadRequestObjectResult(new { message = error }); return; }
        }
    }
    public void OnActionExecuted(ActionExecutedContext context) { }
}
