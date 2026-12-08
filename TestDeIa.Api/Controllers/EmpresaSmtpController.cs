using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Authentication;
using System.Net.Sockets;
using MailKit.Net.Smtp;
using TestDeIa.Api.Messaging;
using TestDeIa.Application.Modules.Empresa.Ports.In;
using TestDeIa.Shared.Requests.Empresa;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize(Policy = SecurityPolicyNames.EmpresaConfigurar)]
[Route("api/empresa/smtp")]
public sealed class EmpresaSmtpController(
    IEmpresaSmtpConfiguracionService configuracionService,
    SmtpFacturaEmailSender emailSender,
    ILogger<EmpresaSmtpController> logger,
    TestDeIa.Application.Common.ITenantContextAccessor tenant) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener(CancellationToken cancellationToken) =>
        Ok(await configuracionService.ObtenerAsync(cancellationToken));

    [HttpPut]
    public async Task<IActionResult> Guardar(
        [FromBody] EmpresaSmtpConfiguracionRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await configuracionService.GuardarAsync(request, cancellationToken));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpPost("probar")]
    public async Task<IActionResult> Probar(
        [FromBody] EmpresaSmtpPruebaRequest request,
        CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaId;
        try
        {
            if (empresaId is null || empresaId == Guid.Empty)
                return BadRequest(new { message = "Seleccione una empresa antes de probar el correo." });

            await emailSender.SendTestAsync(empresaId.Value, request.Destinatario, cancellationToken);
            return Ok(new { message = "Correo de prueba enviado correctamente." });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception,
                "Falló la prueba SMTP. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}", empresaId, tenant.UserId);
            return Problem(statusCode: StatusCodes.Status502BadGateway,
                title: "No se pudo enviar el correo de prueba",
                detail: BuildSafeSmtpDiagnostic(exception));
        }
    }

    private static string BuildSafeSmtpDiagnostic(Exception exception)
    {
        var chain = EnumerateExceptions(exception).ToArray();
        var stageFailure = chain.OfType<SmtpOperationException>().FirstOrDefault();
        if (stageFailure is not null)
            return $"Etapa SMTP {stageFailure.Stage}: {DescribeFailure(stageFailure.InnerException ?? stageFailure)}";

        if (chain.Any(current => current is AuthenticationException))
            return Describe(chain.First(current => current is AuthenticationException));

        var commandException = chain.OfType<SmtpCommandException>().FirstOrDefault();
        if (commandException is not null)
            return Describe(commandException);

        var protocolException = chain.OfType<SmtpProtocolException>().FirstOrDefault();
        if (protocolException is not null)
            return Describe(protocolException);

        var socketException = chain.OfType<SocketException>().FirstOrDefault();
        if (socketException is not null)
            return $"Error de conexión de red SMTP ({socketException.SocketErrorCode}): {Limit(socketException.Message)}";

        var smtpException = chain.OfType<MailKit.CommandException>().FirstOrDefault();
        if (smtpException is not null)
            return Describe(smtpException);

        var mailKitProtocolException = chain.OfType<MailKit.ProtocolException>().FirstOrDefault();
        if (mailKitProtocolException is not null)
            return Describe(mailKitProtocolException);

        var ioException = chain.OfType<IOException>().FirstOrDefault();
        if (ioException is not null)
            return $"La conexión SMTP se interrumpió: {Limit(ioException.Message)}";

        return "No fue posible completar la conexión SMTP. Revisa el log del API; las credenciales no se devuelven ni se registran.";
    }

    private static string Describe(Exception exception) =>
        $"{exception.GetType().Name}: {Limit(exception.Message)}";

    private static string DescribeFailure(Exception exception)
    {
        var chain = EnumerateExceptions(exception).ToArray();
        var command = chain.OfType<SmtpCommandException>().FirstOrDefault();
        if (command is not null)
            return $"{command.GetType().Name} ({command.StatusCode}): {Limit(command.Message)}";

        var socket = chain.OfType<SocketException>().FirstOrDefault();
        if (socket is not null)
            return $"SocketException ({socket.SocketErrorCode}): {Limit(socket.Message)}";

        return string.Join(" → ", chain.Take(3).Select(current => Describe(current)));
    }

    private static string Limit(string value) => value.Length <= 700 ? value : value[..700];

    private static IEnumerable<Exception> EnumerateExceptions(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            yield return current;
    }
}
