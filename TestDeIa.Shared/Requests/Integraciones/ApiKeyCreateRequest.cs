namespace TestDeIa.Shared.Requests.Integraciones;
public sealed class ApiKeyCreateRequest { public string Nombre { get; set; } = string.Empty; public string[] Scopes { get; set; } = []; public DateTimeOffset? ExpiraAt { get; set; } }
