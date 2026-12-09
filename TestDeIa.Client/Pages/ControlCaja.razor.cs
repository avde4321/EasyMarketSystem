using Microsoft.AspNetCore.Components;
using TestDeIa.Client.Services;
using TestDeIa.Client.Services.Caja;
using TestDeIa.Shared.Requests.Caja;
using TestDeIa.Shared.Responses.Caja;

namespace TestDeIa.Client.Pages;

public partial class ControlCaja
{
    [Inject]
    private CajaApiClient CajaApiClient { get; set; } = default!;

    [Inject]
    private PopupNotificationService PopupNotificationService { get; set; } = default!;

    private CajaSesionResponse? cajaActiva;
    private CajaSesionResponse? ultimoCierre;
    private decimal montoApertura;
    private decimal montoFisicoEfectivoReal;
    private decimal montoFisicoTarjetaReal;
    private decimal montoFisicoTransferenciaReal;
    private decimal montoFisicoOtrosReal;
    private readonly List<DenominationCount> cashDenominations = [
        new(0.01m), new(0.05m), new(0.10m), new(0.25m), new(0.50m), new(1m), new(5m), new(10m), new(20m), new(50m), new(100m)];
    private bool isLoading = true;
    private bool isSaving;
    private string? errorMessage;
    private string? statusMessage;

    private decimal TotalEfectivoContado => cashDenominations.Sum(item => item.Denominacion * item.Cantidad);

    protected override async Task OnInitializedAsync()
    {
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            cajaActiva = await CajaApiClient.GetActivaAsync();
            if (cajaActiva is not null)
            {
                montoFisicoEfectivoReal = cajaActiva.MontoFisicoEfectivoReal;
                montoFisicoTarjetaReal = cajaActiva.MontoFisicoTarjetaReal;
                montoFisicoTransferenciaReal = cajaActiva.MontoFisicoTransferenciaReal;
                montoFisicoOtrosReal = cajaActiva.MontoDeclaradoOtros ?? 0m;
            }
        }
        catch (HttpRequestException)
        {
            errorMessage = "No se pudo consultar el estado de la caja.";
            await PopupNotificationService.ShowErrorAsync(errorMessage);
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task AbrirCajaAsync()
    {
        errorMessage = null;
        statusMessage = null;
        isSaving = true;

        try
        {
            var result = await CajaApiClient.AbrirAsync(new AbrirCajaRequest
            {
                MontoApertura = montoApertura
            });

            if (!result.Succeeded)
            {
                errorMessage = result.ErrorMessage ?? "No se pudo abrir la caja.";
                await PopupNotificationService.ShowErrorAsync(errorMessage);
                return;
            }

            cajaActiva = result.Data;
            ultimoCierre = null;
            statusMessage = "La caja quedo abierta y el POS ya puede operar.";
            await PopupNotificationService.ShowSuccessAsync(statusMessage);
            montoFisicoEfectivoReal = 0;
            montoFisicoTarjetaReal = 0;
            montoFisicoTransferenciaReal = 0;
        }
        catch (HttpRequestException)
        {
            errorMessage = "No se pudo abrir la caja.";
            await PopupNotificationService.ShowErrorAsync(errorMessage);
        }
        finally
        {
            isSaving = false;
        }
    }

    private async Task CerrarCajaAsync()
    {
        errorMessage = null;
        statusMessage = null;
        isSaving = true;

        try
        {
            var result = await CajaApiClient.CerrarAsync(new CerrarCajaRequest
            {
                MontoFisicoEfectivoReal = montoFisicoEfectivoReal,
                MontoFisicoTarjetaReal = montoFisicoTarjetaReal,
                MontoFisicoTransferenciaReal = montoFisicoTransferenciaReal,
                MontoFisicoOtrosReal = montoFisicoOtrosReal,
                Conteos = cashDenominations.Where(item => item.Cantidad > 0).Select(item => new CajaConteoDeclaradoRequest
                {
                    CodigoMedioPago = "01", Denominacion = item.Denominacion, Cantidad = item.Cantidad,
                    MontoDeclarado = item.Denominacion * item.Cantidad
                }).Concat(new[]
                {
                    new CajaConteoDeclaradoRequest { CodigoMedioPago = "19", Denominacion = 0m, Cantidad = 1, MontoDeclarado = montoFisicoTarjetaReal },
                    new CajaConteoDeclaradoRequest { CodigoMedioPago = "20", Denominacion = 0m, Cantidad = 1, MontoDeclarado = montoFisicoTransferenciaReal },
                    new CajaConteoDeclaradoRequest { CodigoMedioPago = "99", Denominacion = 0m, Cantidad = 1, MontoDeclarado = montoFisicoOtrosReal }
                }).ToArray()
            });

            if (!result.Succeeded)
            {
                errorMessage = result.ErrorMessage ?? "No se pudo cerrar la caja.";
                await PopupNotificationService.ShowErrorAsync(errorMessage);
                return;
            }

            ultimoCierre = result.Data;
            var diferencia = result.Data?.DiferenciaMonto ?? 0m;
            cajaActiva = null;
            montoApertura = 0;
            montoFisicoEfectivoReal = 0;
            montoFisicoTarjetaReal = 0;
            montoFisicoTransferenciaReal = 0;
            montoFisicoOtrosReal = 0;
            foreach (var item in cashDenominations) item.Cantidad = 0;
            statusMessage = $"Cierre confirmado. Diferencia: ${diferencia:0.00}. " + (result.Data?.AsientoContableId is null
                ? "La caja se cerro correctamente."
                : "El asiento contable fue generado.");
            await PopupNotificationService.ShowSuccessAsync(statusMessage);
        }
        catch (HttpRequestException)
        {
            errorMessage = "No se pudo cerrar la caja.";
            await PopupNotificationService.ShowErrorAsync(errorMessage);
        }
        finally
        {
            isSaving = false;
        }
    }

    private static string GetDifferenceClass(decimal difference)
    {
        if (difference == 0)
        {
            return "neutral";
        }

        return difference > 0 ? "positive" : "negative";
    }

    private static string GetPaymentMethodName(string code) => code switch
    {
        "01" => "Efectivo",
        "16" or "18" or "19" => "Tarjetas",
        "20" => "Transferencia / otros",
        _ => $"Otros ({code})"
    };

    private sealed class DenominationCount(decimal denomination)
    {
        public decimal Denominacion { get; } = denomination;
        public int Cantidad { get; set; }
    }
}
