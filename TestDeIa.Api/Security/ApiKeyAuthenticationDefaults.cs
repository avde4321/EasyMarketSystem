namespace TestDeIa.Api.Security;

public static class ApiKeyAuthenticationDefaults
{
    public const string Scheme = "EasyMarketApiKey";
    public const string TenantClaim = "em_api_key";
    public const string CompanyClaim = "empresa_id";
    public const string KeyIdClaim = "api_key_id";
    public const string ScopeClaim = "scope";
}
