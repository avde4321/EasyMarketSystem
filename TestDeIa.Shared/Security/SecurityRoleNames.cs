namespace TestDeIa.Shared.Security;

public static class SecurityRoleNames
{
    public const string Administrador = "Administrador";
    public const string SuperAdministrador = "SuperAdministrador";
    public const string AdministradorEmpresa = "AdministradorEmpresa";
    public const string AdministradorSistema = "AdministradorSistema";
    public const string AdministradoresEmpresa = Administrador + "," + AdministradorSistema + "," + AdministradorEmpresa + "," + SuperAdministrador;
    public const string Gerente = "Gerente";
    public const string Cajero = "Cajero";
    public const string AsesorComercial = "AsesorComercial";
    public const string Bodeguero = "Bodeguero";
    public const string Supervisor = "Supervisor";
    public const string Contador = "Contador";

    public static readonly IReadOnlyCollection<string> All =
    [
        Administrador,
        AdministradorEmpresa,
        AdministradorSistema,
        Gerente,
        Cajero,
        AsesorComercial,
        Bodeguero,
        Supervisor,
        Contador
    ];
}
