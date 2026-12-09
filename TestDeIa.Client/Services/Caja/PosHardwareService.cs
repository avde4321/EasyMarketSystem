using Microsoft.JSInterop;
using TestDeIa.Shared.Requests.Hardware;

namespace TestDeIa.Client.Services.Caja;

public sealed class PosHardwareService(IJSRuntime jsRuntime)
{
    public ValueTask<bool> ConfigureAgentAsync() => jsRuntime.InvokeAsync<bool>("easyMarketHardware.configureAgent");

    /// <summary>Usa el agente local si está instalado; ante ausencia/error, recurre al diálogo web de impresión.</summary>
    public ValueTask<string> PrintTicketAsync(EscPosTicketRequest ticket, CancellationToken cancellationToken = default) =>
        jsRuntime.InvokeAsync<string>("easyMarketHardware.printTicket", cancellationToken, ticket);
}
