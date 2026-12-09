using TestDeIa.Api.Messaging;
using TestDeIa.Api.Reporting;
using TestDeIa.Api.Security;

namespace TestDeIa.Api.Configuration;

public static class ApiServiceRegistration
{
    public static IServiceCollection AddApiComposition(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthorization(AuthorizationPolicyRegistration.Register);
        services.AddHttpContextAccessor();
        services.AddHttpClient("WebhookDispatcher", client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, PooledConnectionLifetime = TimeSpan.FromMinutes(2), ConnectCallback = WebhookNetworkGuard.ConnectAsync });
        services.AddScoped<FacturaDocumentQueryService>();
        services.AddSingleton<FacturaRideRdlcRenderer>();
        services.AddSingleton<NotaCreditoRideRdlcRenderer>();
        services.AddScoped<SmtpFacturaEmailSender>();
        services.AddScoped<TestDeIa.Application.Modules.Cobranza.Ports.In.ICobranzaAvisoSender, CobranzaAvisoSender>();
        services.AddHostedService<FacturacionEmailNotifier>();

        return services;
    }
}
