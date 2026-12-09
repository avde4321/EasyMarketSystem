using System.Net;
using System.Net.Http.Json;
using TestDeIa.Shared.Requests.XmlSri;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Compras;
using TestDeIa.Shared.Responses.Financiero;
using TestDeIa.Shared.Responses.XmlSri;

namespace TestDeIa.Client.Services.Financiero;

public sealed class SriRecibidosApiClient(HttpClient httpClient)
{
    public async Task<SriRecibidoImportResponse> ImportarAsync(IReadOnlyCollection<SriReceivedFilePayload> files)
    {
        using var content = new MultipartFormDataContent();
        foreach (var file in files)
            content.Add(new ByteArrayContent(file.Content), "archivos", file.FileName);
        using var response = await httpClient.PostAsync("api/sri-recibidos/importar", content);
        await EnsureSuccessAsync(response, "No se pudo importar el lote SRI.");
        return await response.Content.ReadFromJsonAsync<SriRecibidoImportResponse>() ?? new SriRecibidoImportResponse();
    }

    public async Task<PagedResultResponse<SriComprobanteRecibidoResponse>> ConsultarAsync(int skip, int take, byte? estado)
    {
        var status = estado.HasValue ? $"&estado={estado.Value}" : string.Empty;
        return await httpClient.GetFromJsonAsync<PagedResultResponse<SriComprobanteRecibidoResponse>>(
            $"api/sri-recibidos?skip={skip}&take={take}{status}") ?? new PagedResultResponse<SriComprobanteRecibidoResponse> { Skip = skip, Take = take };
    }

    public async Task<XmlSriParserResultDto?> ObtenerParseadoAsync(Guid id)
    {
        using var response = await httpClient.GetAsync($"api/sri-recibidos/{id}/parseado");
        await EnsureSuccessAsync(response, "No se pudo leer el XML de la factura.");
        return await response.Content.ReadFromJsonAsync<XmlSriParserResultDto>();
    }

    public async Task<(bool Success, string? Error, SriComprobanteRecibidoResponse? Data)> RegistrarCompraAsync(Guid id, ConvertirXmlACompraRequest request)
    {
        using var response = await httpClient.PostAsJsonAsync($"api/sri-recibidos/{id}/registrar-compra", request);
        if (!response.IsSuccessStatusCode)
            return (false, await ReadErrorAsync(response, "No se pudo registrar la compra."), null);
        return (true, null, await response.Content.ReadFromJsonAsync<SriComprobanteRecibidoResponse>());
    }

    public async Task<(bool Success, string? Error, SriComprobanteRecibidoResponse? Data)> CrearBorradorRetencionAsync(Guid id)
    {
        using var response = await httpClient.PostAsync($"api/sri-recibidos/{id}/crear-borrador-retencion", content: null);
        if (!response.IsSuccessStatusCode)
            return (false, await ReadErrorAsync(response, "No se pudo crear el borrador de retención."), null);
        return (true, null, await response.Content.ReadFromJsonAsync<SriComprobanteRecibidoResponse>());
    }

    public async Task<PreliquidacionTributariaResponse> PreliquidarAsync(int mes, int anio)
    {
        using var response = await httpClient.GetAsync($"api/sri-recibidos/preliquidacion?mes={mes}&anio={anio}");
        await EnsureSuccessAsync(response, "No se pudo calcular la pre-liquidación tributaria.");
        return await response.Content.ReadFromJsonAsync<PreliquidacionTributariaResponse>() ?? new PreliquidacionTributariaResponse();
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string fallback)
    {
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ReadErrorAsync(response, fallback));
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, string fallback)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
            return "El comprobante solicitado no existe en la empresa activa.";
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ApiError>();
            return error?.Message ?? fallback;
        }
        catch (System.Text.Json.JsonException)
        {
            return fallback;
        }
    }

    private sealed class ApiError
    {
        public string? Message { get; set; }
    }
}

public sealed record SriReceivedFilePayload(string FileName, byte[] Content);
