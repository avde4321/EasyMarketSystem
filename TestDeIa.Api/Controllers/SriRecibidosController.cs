using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TestDeIa.Application.Modules.Financiero.Models;
using TestDeIa.Application.Modules.Financiero.Ports.In;
using TestDeIa.Shared.Requests.XmlSri;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize]
[TestDeIa.Api.Security.RequirePlanModule(TestDeIa.Domain.Modules.Saas.Enums.SaasModule.Sri)]
[Route("api/sri-recibidos")]
public sealed class SriRecibidosController(ISriRecibidosUseCase service) : ControllerBase
{
    private const long MaxExpandedBytes = 30_000_000;
    private const int MaxFiles = 100;

    [HttpPost("importar")]
    [Authorize(Policy = SecurityPolicyNames.ComprasRegistrar)]
    [EnableRateLimiting(SecurityRateLimitPolicyNames.IntegracionMasiva)]
    [RequestSizeLimit(MaxExpandedBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxExpandedBytes)]
    public async Task<IActionResult> Importar([FromForm] IReadOnlyCollection<IFormFile> archivos, CancellationToken cancellationToken)
    {
        if (archivos.Count is 0 or > MaxFiles)
            return BadRequest(new { message = "Selecciona entre 1 y 100 archivos TXT, XML o ZIP." });

        var parsed = new List<SriRecibidoArchivo>();
        long expandedBytes = 0;
        long uploadedBytes = 0;
        foreach (var file in archivos)
        {
            if (file.Length == 0)
                continue;
            if (file.Length > MaxExpandedBytes || (uploadedBytes += file.Length) > MaxExpandedBytes)
                return BadRequest(new { message = "El tamaño total de los archivos supera el límite de 30 MB." });

            var extension = Path.GetExtension(file.FileName);
            if (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                await using var input = file.OpenReadStream();
                using var archive = new ZipArchive(input, ZipArchiveMode.Read);
                if (archive.Entries.Count > MaxFiles)
                    return BadRequest(new { message = "El ZIP contiene más de 100 entradas; reduce el lote e inténtalo otra vez." });
                var supported = archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name) &&
                    (Path.GetExtension(entry.Name).Equals(".xml", StringComparison.OrdinalIgnoreCase) ||
                     Path.GetExtension(entry.Name).Equals(".txt", StringComparison.OrdinalIgnoreCase))).ToArray();
                if (parsed.Count + supported.Length > MaxFiles)
                    return BadRequest(new { message = "El ZIP contiene demasiados archivos; el máximo del lote es 100." });

                foreach (var entry in supported)
                {
                    if (entry.Length < 0 || expandedBytes + entry.Length > MaxExpandedBytes)
                        return BadRequest(new { message = "El contenido descomprimido supera el límite de 30 MB." });
                    await using var entryStream = entry.Open();
                    byte[] content;
                    try { content = await ReadBoundedAsync(entryStream, MaxExpandedBytes - expandedBytes, cancellationToken); }
                    catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
                    expandedBytes += content.Length;
                    parsed.Add(new SriRecibidoArchivo(Path.GetFileName(entry.Name), Decode(content)));
                }
            }
            else if (extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase))
            {
                await using var input = file.OpenReadStream();
                byte[] content;
                try { content = await ReadBoundedAsync(input, MaxExpandedBytes - expandedBytes, cancellationToken); }
                catch (InvalidOperationException exception) { return BadRequest(new { message = exception.Message }); }
                expandedBytes += content.Length;
                parsed.Add(new SriRecibidoArchivo(Path.GetFileName(file.FileName), Decode(content)));
            }
            else
            {
                return BadRequest(new { message = $"Formato no admitido: {Path.GetFileName(file.FileName)}. Usa TXT, XML o ZIP." });
            }
        }

        try
        {
            return Ok(await service.ImportarAsync(parsed, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet]
    [Authorize(Policy = SecurityPolicyNames.ComprasRegistrar)]
    public async Task<IActionResult> Consultar([FromQuery] int skip = 0, [FromQuery] int take = 20, [FromQuery] byte? estado = null, CancellationToken cancellationToken = default) =>
        Ok(await service.ConsultarAsync(skip, take, estado, cancellationToken));

    [HttpPost("{id:guid}/registrar-compra")]
    [Authorize(Policy = SecurityPolicyNames.ComprasRegistrar)]
    public async Task<IActionResult> RegistrarCompra(Guid id, [FromBody] ConvertirXmlACompraRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.RegistrarCompraAsync(id, request, cancellationToken));
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("{id:guid}/parseado")]
    [Authorize(Policy = SecurityPolicyNames.ComprasRegistrar)]
    public async Task<IActionResult> ObtenerFacturaParseada(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.ObtenerFacturaParseadaAsync(id, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("{id:guid}/crear-borrador-retencion")]
    [Authorize(Policy = SecurityPolicyNames.ComprasRegistrar)]
    public async Task<IActionResult> CrearBorradorRetencion(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.CrearBorradorRetencionAsync(id, cancellationToken));
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("preliquidacion")]
    [Authorize(Policy = SecurityPolicyNames.FinancieroIva)]
    public async Task<IActionResult> Preliquidar([FromQuery] int mes, [FromQuery] int anio, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.PreliquidarAsync(mes, anio, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream input, long remainingBytes, CancellationToken cancellationToken)
    {
        await using var output = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (output.Length + read > remainingBytes)
                throw new InvalidOperationException("El contenido del lote supera el límite de 30 MB.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
        return output.ToArray();
    }

    private static string Decode(byte[] content)
    {
        using var input = new MemoryStream(content, writable: false);
        using var reader = new StreamReader(input, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
