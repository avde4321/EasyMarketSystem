namespace TestDeIa.Shared.Responses.Financiero;

public sealed class PreliquidacionTributariaResponse
{
    public int Mes { get; set; }
    public int Anio { get; set; }
    public PreliquidacionFormulario104Response Formulario104 { get; set; } = new();
    public PreliquidacionFormulario103Response Formulario103 { get; set; } = new();
    public PreliquidacionRetencionesRecibidasResponse RetencionesRecibidas { get; set; } = new();
    public string Advertencia { get; set; } = "Borrador informativo. Revisar con la contadora y validar contra los casilleros vigentes del SRI antes de declarar.";
}

public sealed class PreliquidacionRetencionesRecibidasResponse
{
    public decimal Renta { get; set; }
    public decimal Iva { get; set; }
}

public sealed class PreliquidacionFormulario104Response
{
    public PreliquidacionIvaRubrosResponse Ventas { get; set; } = new();
    public PreliquidacionIvaRubrosResponse NotasCredito { get; set; } = new();
    public PreliquidacionIvaRubrosResponse Compras { get; set; } = new();
    public decimal RetencionesIvaRecibidas { get; set; }
    public decimal DebitoIvaEstimado { get; set; }
    public decimal CreditoIvaComprasEstimado { get; set; }
    public decimal CreditoPorRetencionesRecibidas { get; set; }
    public decimal NetoEstimado { get; set; }
}

public sealed class PreliquidacionIvaRubrosResponse
{
    public decimal Base0 { get; set; }
    public decimal Base5 { get; set; }
    public decimal Base8 { get; set; }
    public decimal Base15 { get; set; }
    public decimal Iva5 { get; set; }
    public decimal Iva8 { get; set; }
    public decimal Iva15 { get; set; }
    public IReadOnlyCollection<PreliquidacionIvaTarifaResponse> TarifasAdicionales { get; set; } = Array.Empty<PreliquidacionIvaTarifaResponse>();
    public decimal TotalIva => Iva5 + Iva8 + Iva15 + TarifasAdicionales.Sum(current => current.Iva);
}

public sealed class PreliquidacionIvaTarifaResponse
{
    public decimal Tarifa { get; set; }
    public decimal Base { get; set; }
    public decimal Iva { get; set; }
}

public sealed class PreliquidacionFormulario103Response
{
    public IReadOnlyCollection<PreliquidacionRetencionRentaResponse> Casilleros { get; set; } = Array.Empty<PreliquidacionRetencionRentaResponse>();
    public decimal TotalBaseRetenida { get; set; }
    public decimal TotalImpuestoRetenido { get; set; }
}

public sealed class PreliquidacionRetencionRentaResponse
{
    public string CodigoRetencion { get; set; } = string.Empty;
    public decimal BaseImponible { get; set; }
    public decimal ValorRetenido { get; set; }
}
