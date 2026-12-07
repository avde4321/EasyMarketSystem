using TestDeIa.Domain.Modules.Proformas.Enums;

namespace TestDeIa.Domain.Modules.Proformas.Services;

/// <summary>
/// Reglas puras del agregado Proforma. No depende de persistencia, transporte ni infraestructura.
/// </summary>
public static class ProformaRules
{
    public static EstadoProforma ParseCreateState(int value)
    {
        if (!Enum.IsDefined(typeof(EstadoProforma), value) ||
            (EstadoProforma)value is not (EstadoProforma.Borrador or EstadoProforma.Pendiente))
        {
            throw new InvalidOperationException("Una proforma nueva solo puede crearse como Borrador o Pendiente. Facturada se asigna exclusivamente al convertirla a factura.");
        }

        return (EstadoProforma)value;
    }

    public static EstadoProforma ResolveUpdateState(EstadoProforma current, int requested)
    {
        if (!Enum.IsDefined(typeof(EstadoProforma), requested))
        {
            throw new InvalidOperationException("El estado solicitado no es válido.");
        }

        var target = (EstadoProforma)requested;
        var allowed = current == target || (current == EstadoProforma.Borrador && target == EstadoProforma.Pendiente);
        if (!allowed)
        {
            throw new InvalidOperationException("Transición de estado no permitida. Use Convertir para facturar o Anular para cancelar la proforma.");
        }

        return target;
    }

    public static void EnsureEditableStateTransition(EstadoProforma current, int requested)
    {
        if (current is EstadoProforma.Facturada or EstadoProforma.Anulada)
        {
            throw new InvalidOperationException("Una proforma facturada o anulada no se puede editar.");
        }

        _ = ResolveUpdateState(current, requested);
    }

    public static ProformaLineAmounts CalculateLine(
        Guid productoId,
        decimal cantidad,
        decimal precioUnitario,
        decimal descuento,
        decimal tarifaIva)
    {
        if (productoId == Guid.Empty || cantidad <= 0 || precioUnitario < 0 || descuento < 0 ||
            descuento > cantidad * precioUnitario || tarifaIva is < 0 or > 100)
        {
            throw new InvalidOperationException("La proforma contiene detalles inválidos.");
        }

        var subtotal = Round((cantidad * precioUnitario) - descuento);
        return new ProformaLineAmounts(
            Round(cantidad),
            Round(precioUnitario),
            Round(descuento),
            Round(tarifaIva),
            Round(subtotal * tarifaIva / 100m),
            subtotal);
    }

    public static ProformaTotals CalculateTotals(IEnumerable<ProformaLineAmounts> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var materialized = lines as IReadOnlyCollection<ProformaLineAmounts> ?? lines.ToArray();
        var subtotal = Round(materialized.Sum(line => line.Subtotal));
        var iva = Round(materialized.Sum(line => line.ValorIva));
        return new ProformaTotals(
            subtotal,
            iva,
            Round(materialized.Sum(line => line.Descuento)),
            Round(subtotal + iva));
    }

    private static decimal Round(decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
}

public sealed record ProformaLineAmounts(
    decimal Cantidad,
    decimal PrecioUnitario,
    decimal Descuento,
    decimal TarifaIva,
    decimal ValorIva,
    decimal Subtotal);

public sealed record ProformaTotals(
    decimal SubtotalSinImpuestos,
    decimal SubtotalIva,
    decimal DescuentoTotal,
    decimal Total);
