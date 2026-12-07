using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TestDeIa.Application.Modules.Security.Ports.In;
using TestDeIa.Shared.Requests.Security;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class SecurityController : ControllerBase
{
    private readonly ILoginUseCase loginUseCase;
    private readonly ISecurityManagementUseCase securityManagementUseCase;
    private readonly ILogger<SecurityController> logger;

    public SecurityController(
        ILoginUseCase loginUseCase,
        ISecurityManagementUseCase securityManagementUseCase,
        ILogger<SecurityController> logger)
    {
        this.loginUseCase = loginUseCase;
        this.securityManagementUseCase = securityManagementUseCase;
        this.logger = logger;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SecurityRateLimitPolicyNames.Login)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var response = await loginUseCase.LoginAsync(
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        if (!response.Succeeded)
        {
            logger.LogWarning(
                "Login fallido. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}, UserName: {UserName}, Ip: {IpAddress}, Error: {Mensaje}",
                response.ActiveEmpresaId,
                null,
                request.UserName,
                ipAddress,
                response.ErrorMessage);
            return Unauthorized(response);
        }

        logger.LogInformation(
            "Login exitoso. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}, UserName: {UserName}, Ip: {IpAddress}",
            response.ActiveEmpresaId,
            null,
            response.UserName,
            ipAddress);

        return Ok(response);
    }

    [HttpGet("users")]
    [HttpGet("usuarios")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> GetUsers([FromQuery] string? term, [FromQuery] int skip = 0, [FromQuery] int take = 10, CancellationToken cancellationToken = default)
    {
        (skip, take) = QueryDefaults.NormalizePaging(skip, take);
        return Ok(await securityManagementUseCase.GetUsersPagedAsync(term, skip, take, cancellationToken));
    }

    [HttpGet("roles")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> GetRoles(CancellationToken cancellationToken)
    {
        return Ok(await securityManagementUseCase.GetRolesAsync(cancellationToken));
    }

    [HttpGet("roles/administracion")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> GetRolesAdministracion(CancellationToken cancellationToken)
    {
        return Ok(await securityManagementUseCase.GetManagedRolesAsync(cancellationToken));
    }

    [HttpGet("roles/permisos")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> GetRolePermissionCatalog(CancellationToken cancellationToken)
    {
        return Ok(await securityManagementUseCase.GetRolePermissionCatalogAsync(cancellationToken));
    }

    [HttpPost("roles")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> CreateRole([FromBody] SecurityRoleRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await securityManagementUseCase.CreateRoleAsync(request, cancellationToken)); }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPut("roles/{id:guid}")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] SecurityRoleRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var role = await securityManagementUseCase.UpdateRoleAsync(id, request, cancellationToken);
            return role is null ? NotFound() : Ok(role);
        }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPut("roles/{id:guid}/estado")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> SetRoleActive(Guid id, [FromBody] SecurityRoleEstadoRequest request, CancellationToken cancellationToken)
    {
        return await securityManagementUseCase.SetRoleActiveAsync(id, request.IsActive, cancellationToken)
            ? NoContent()
            : NotFound();
    }

    [HttpGet("auditoria")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> GetAuditoria([FromQuery] string? term, [FromQuery] int skip = 0, [FromQuery] int take = 10, CancellationToken cancellationToken = default)
    {
        (skip, take) = QueryDefaults.NormalizePaging(skip, take);
        return Ok(await securityManagementUseCase.GetAuditLogsPagedAsync(term, skip, take, cancellationToken));
    }

    [HttpPost("users")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> CreateUser([FromBody] SecurityUserRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await securityManagementUseCase.CreateUserAsync(request, cancellationToken);
            return Ok(user);
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPut("users/{id:guid}")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> UpdateUser(Guid id, [FromBody] SecurityUserRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await securityManagementUseCase.UpdateUserAsync(id, request, cancellationToken);
            return user is null ? NotFound() : Ok(user);
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("users/{id:guid}/reset-password")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await securityManagementUseCase.ResetPasswordAsync(
                id,
                request,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                cancellationToken);

            return user is null ? NotFound() : Ok(user);
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPut("usuarios/{id:guid}/perfil")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> UpdatePerfil(Guid id, [FromBody] UpdateUserPerfilRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await securityManagementUseCase.UpdatePerfilAsync(
                id,
                request,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                cancellationToken);

            return user is null ? NotFound() : Ok(user);
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("usuarios/{id:guid}/estado")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> UpdateEstado(Guid id, [FromBody] UpdateUserEstadoRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var user = await securityManagementUseCase.UpdateEstadoAsync(
                id,
                request,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                cancellationToken);

            return user is null ? NotFound() : Ok(user);
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("users/{id:guid}/unlock")]
    [Authorize(Roles = SecurityRoleNames.AdministradoresEmpresa)]
    [Authorize(Policy = SecurityPolicyNames.UsuariosAdministrar)]
    public async Task<IActionResult> UnlockUser(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var user = await securityManagementUseCase.UnlockUserAsync(
                id,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                cancellationToken);

            return user is null ? NotFound() : Ok(user);
        }
        catch (InvalidOperationException exception) when (exception is not TestDeIa.Application.Common.SaaSQuotaExceededException)
        {
            return Conflict(new { message = exception.Message });
        }
    }
}


