namespace TestDeIa.Shared.Requests.Integraciones;
public sealed class WebhookSubscriptionRequest { public string Nombre { get; set; } = string.Empty; public string UrlDestino { get; set; } = string.Empty; public string? Secreto { get; set; } public string[] Eventos { get; set; } = []; public bool IsActive { get; set; } = true; }
