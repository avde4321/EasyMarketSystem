using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using TestDeIa.Application.Modules.Catalogos.Ports.Out;
using TestDeIa.Application.Modules.Empresa.Ports.In;
using TestDeIa.Application.Modules.Empresa.Ports.Out;
using TestDeIa.Application.Modules.Security.Ports.Out;
using TestDeIa.Domain.Modules.Empresa.Entities;
using TestDeIa.Shared.Requests.Empresa;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Empresa;
using TestDeIa.Shared.Sri;

namespace TestDeIa.Application.Modules.Empresa.UseCases;

public sealed class EmpresaUseCase : IEmpresaUseCase
{
    private readonly IEmpresaRepository empresaRepository;
    private readonly ICertificadoDigitalEmpresaRepository certificadoRepository;
    private readonly ICatalogoRepository catalogoRepository;
    private readonly ICurrentUserAccessor currentUserAccessor;

    public EmpresaUseCase(
        IEmpresaRepository empresaRepository,
        ICertificadoDigitalEmpresaRepository certificadoRepository,
        ICatalogoRepository catalogoRepository,
        ICurrentUserAccessor currentUserAccessor)
    {
        this.empresaRepository = empresaRepository;
        this.certificadoRepository = certificadoRepository;
        this.catalogoRepository = catalogoRepository;
        this.currentUserAccessor = currentUserAccessor;
    }

    public async Task<EmpresaResponse?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var empresa = await empresaRepository.GetCurrentAsync(cancellationToken);
        return empresa is null ? null : MapResponse(empresa);
    }

    public async Task<IReadOnlyCollection<EmpresaOptionResponse>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        var empresas = await empresaRepository.GetMineAsync(cancellationToken);
        return empresas.Select(MapOption).ToArray();
    }

    public async Task<PagedResultResponse<EmpresaResponse>> GetPagedAsync(string? term, int skip, int take, CancellationToken cancellationToken = default)
    {
        var page = await empresaRepository.GetPagedAsync(term, skip, take, cancellationToken);
        return new PagedResultResponse<EmpresaResponse>
        {
            Items = page.Items.Select(MapResponse).ToArray(),
            TotalCount = page.TotalCount,
            Skip = page.Skip,
            Take = page.Take
        };
    }

    public async Task<EmpresaResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var empresa = await empresaRepository.GetByIdAsync(id, cancellationToken);
        return empresa is null ? null : MapResponse(empresa);
    }

    public async Task<EmpresaResponse> SaveAsync(Guid? id, EmpresaRequest request, CancellationToken cancellationToken = default)
    {
        var current = id.HasValue
            ? await empresaRepository.GetByIdAsync(id.Value, cancellationToken)
            : null;

        await ValidateRequestAsync(request, current, cancellationToken);
        if (current?.CertificadoContenido is { Length: > 0 } existing && current.Ruc != request.Ruc.Trim() &&
            request.CertificadoContenido is not { Length: > 0 })
        {
            using var certificate = LoadCertificate(existing, current.CertificadoClave);
            CertificateValidation.EnsureValid(certificate, request.Ruc.Trim(), DateTimeOffset.UtcNow);
        }

        var ambienteSri = SriCatalogCodes.NormalizeAmbienteCode(request.AmbienteSri)
            ?? throw new InvalidOperationException("El ambiente SRI no existe en el catalogo parametrizado.");
        var tipoEmision = SriCatalogCodes.NormalizeTipoEmisionCode(request.TipoEmision)
            ?? throw new InvalidOperationException("El tipo de emision no existe en el catalogo parametrizado.");
        var empresaId = current?.Id ?? Guid.NewGuid();
        var puntosEmision = BuildPuntosEmision(request, empresaId, current is not null);
        var puntoDefault = puntosEmision.First(currentPunto => currentPunto.IsDefault);

        var empresa = new EmpresaEmisora(
            empresaId,
            current?.OwnerUserId ?? currentUserAccessor.GetRequiredUserId(),
            request.RazonSocial.Trim(),
            NormalizeOptional(request.NombreComercial),
            request.Ruc.Trim(),
            request.DireccionMatriz.Trim(),
            NormalizeOptional(request.RegionCodigo),
            NormalizeOptional(request.ProvinciaCodigo),
            NormalizeOptional(request.CiudadCodigo),
            NormalizeOptional(request.SectorCodigo),
            puntoDefault.DireccionEstablecimiento,
            puntoDefault.Establecimiento,
            puntoDefault.PuntoEmision,
            ambienteSri,
            request.ModoDesarrollo,
            tipoEmision,
            request.ObligadoContabilidad,
            NormalizeOptional(request.ContribuyenteEspecial),
            NormalizeOptional(request.RegimenRimpe),
            NormalizeOptional(request.AgenteRetencionResolucion),
            ResolveCertificadoNombreArchivo(request, current),
            ResolveCertificadoContenido(request, current),
            ResolveCertificadoClave(request, current),
            puntosEmision,
            request.IsActive,
            current?.CreatedAt ?? DateTimeOffset.UtcNow,
            current is null ? null : DateTimeOffset.UtcNow)
        {
            PlanInicialId = current is null ? request.PlanInicialId : null,
            LogoContenido = request.EliminarLogo ? null : request.LogoContenido ?? current?.LogoContenido,
            LogoMimeType = request.EliminarLogo ? null : request.LogoContenido is { Length: > 0 }
                ? request.LogoMimeType
                : current?.LogoMimeType
        };

        var saved = await empresaRepository.SaveAsync(empresa, cancellationToken);

        return MapResponse(saved);
    }

    private static EmpresaResponse MapResponse(EmpresaEmisora empresa)
    {
        return new EmpresaResponse
        {
            Id = empresa.Id,
            OwnerUserId = empresa.OwnerUserId,
            RazonSocial = empresa.RazonSocial,
            NombreComercial = empresa.NombreComercial,
            Ruc = empresa.Ruc,
            DireccionMatriz = empresa.DireccionMatriz,
            RegionCodigo = empresa.RegionCodigo,
            ProvinciaCodigo = empresa.ProvinciaCodigo,
            CiudadCodigo = empresa.CiudadCodigo,
            SectorCodigo = empresa.SectorCodigo,
            DireccionEstablecimiento = empresa.DireccionEstablecimiento,
            Establecimiento = empresa.Establecimiento,
            PuntoEmision = empresa.PuntoEmision,
            AmbienteSri = empresa.AmbienteSri,
            ModoDesarrollo = empresa.ModoDesarrollo,
            TipoEmision = empresa.TipoEmision,
            ObligadoContabilidad = empresa.ObligadoContabilidad,
            ContribuyenteEspecial = empresa.ContribuyenteEspecial,
            RegimenRimpe = empresa.RegimenRimpe,
            AgenteRetencionResolucion = empresa.AgenteRetencionResolucion,
            CertificadoNombreArchivo = empresa.CertificadoNombreArchivo,
            TieneCertificadoConfigurado = empresa.CertificadoContenido is { Length: > 0 },
            TieneLogoConfigurado = empresa.LogoContenido is { Length: > 0 },
            IsActive = empresa.IsActive,
            CreatedAt = empresa.CreatedAt,
            UpdatedAt = empresa.UpdatedAt,
            PuntosEmision = empresa.PuntosEmision
                .OrderByDescending(punto => punto.IsDefault)
                .ThenBy(punto => punto.Establecimiento)
                .ThenBy(punto => punto.PuntoEmision)
                .Select(punto => new EmpresaPuntoEmisionResponse
                {
                    Id = punto.Id,
                    BodegaId = punto.BodegaId ?? Guid.Empty,
                    BodegaNombre = punto.BodegaNombre,
                    DireccionEstablecimiento = punto.DireccionEstablecimiento,
                    Establecimiento = punto.Establecimiento,
                    PuntoEmision = punto.PuntoEmision,
                    IsDefault = punto.IsDefault
                })
                .ToArray()
        };
    }

    private static EmpresaOptionResponse MapOption(EmpresaEmisora empresa)
    {
        return new EmpresaOptionResponse
        {
            Id = empresa.Id,
            RazonSocial = empresa.RazonSocial,
            NombreComercial = empresa.NombreComercial,
            Ruc = empresa.Ruc,
            AmbienteSri = SriCatalogCodes.NormalizeAmbienteCode(empresa.AmbienteSri) ?? empresa.AmbienteSri,
            IsActive = empresa.IsActive
        };
    }

    private async Task ValidateRequestAsync(EmpresaRequest request, EmpresaEmisora? current, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RazonSocial))
        {
            throw new InvalidOperationException("La razon social es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(request.Ruc) || request.Ruc.Trim().Length != 13 || !request.Ruc.Trim().All(char.IsDigit))
        {
            throw new InvalidOperationException("El RUC debe tener 13 digitos numericos.");
        }

        if (string.IsNullOrWhiteSpace(request.DireccionMatriz))
        {
            throw new InvalidOperationException("La direccion matriz es obligatoria.");
        }

        if (request.PuntosEmision.Count == 0)
        {
            throw new InvalidOperationException("Debes registrar al menos un punto de emision.");
        }

        if (request.PuntosEmision.Count(currentPunto => currentPunto.IsDefault) != 1)
        {
            throw new InvalidOperationException("Debes definir un unico punto de emision predeterminado.");
        }

        var combinaciones = new HashSet<string>(StringComparer.Ordinal);
        foreach (var punto in request.PuntosEmision)
        {
            if (string.IsNullOrWhiteSpace(punto.Establecimiento) || punto.Establecimiento.Trim().Length != 3 || !punto.Establecimiento.Trim().All(char.IsDigit))
            {
                throw new InvalidOperationException("Cada establecimiento debe tener 3 digitos.");
            }

            if (string.IsNullOrWhiteSpace(punto.PuntoEmision) || punto.PuntoEmision.Trim().Length != 3 || !punto.PuntoEmision.Trim().All(char.IsDigit))
            {
                throw new InvalidOperationException("Cada punto de emision debe tener 3 digitos.");
            }

            var clave = $"{punto.Establecimiento.Trim()}-{punto.PuntoEmision.Trim()}";
            if (!combinaciones.Add(clave))
            {
                throw new InvalidOperationException($"La combinacion {clave} esta repetida en los puntos de emision.");
            }
        }

        var ambienteSri = SriCatalogCodes.NormalizeAmbienteCode(request.AmbienteSri);
        if (ambienteSri is null ||
            !await catalogoRepository.ExistsActiveItemAsync("AMBIENTE_SRI", ambienteSri, cancellationToken))
        {
            throw new InvalidOperationException("El ambiente SRI no existe en el catalogo parametrizado.");
        }

        if (request.ModoDesarrollo &&
            SriCatalogCodes.IsProductionEnvironment(ambienteSri))
        {
            throw new InvalidOperationException("No se puede dejar el modo desarrollo activo con ambiente SRI en Produccion.");
        }

        var tipoEmision = SriCatalogCodes.NormalizeTipoEmisionCode(request.TipoEmision);
        if (tipoEmision is null ||
            !await catalogoRepository.ExistsActiveItemAsync("TIPO_EMISION", tipoEmision, cancellationToken))
        {
            throw new InvalidOperationException("El tipo de emision no existe en el catalogo parametrizado.");
        }

        if (!string.IsNullOrWhiteSpace(request.ContribuyenteEspecial) &&
            !request.ContribuyenteEspecial.Trim().All(char.IsDigit))
        {
            throw new InvalidOperationException("El numero de contribuyente especial debe contener solo digitos.");
        }

        if (request.CertificadoContenido is { Length: > 0 })
        {
            if (string.IsNullOrWhiteSpace(request.CertificadoNombreArchivo) ||
                (!request.CertificadoNombreArchivo.EndsWith(".p12", StringComparison.OrdinalIgnoreCase) &&
                 !request.CertificadoNombreArchivo.EndsWith(".pfx", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("El certificado debe ser un archivo .p12 o .pfx.");
            }

            if (request.CertificadoContenido.Length > 5 * 1024 * 1024)
            {
                throw new InvalidOperationException("El certificado .p12/.pfx no puede superar 5 MB.");
            }
        }

        if (request.EliminarLogo && request.LogoContenido is { Length: > 0 })
        {
            throw new InvalidOperationException("Selecciona un logo para guardar o elimina el logo actual, pero no ambas opciones a la vez.");
        }

        if (request.LogoContenido is { Length: > 0 } logo)
        {
            if (logo.Length > 2 * 1024 * 1024)
            {
                throw new InvalidOperationException("El logo no puede superar 2 MB.");
            }

            if (!IsSupportedLogo(logo, request.LogoMimeType))
            {
                throw new InvalidOperationException("El logo debe ser una imagen PNG, JPG o WebP válida.");
            }
        }

        if (request.CertificadoContenido is { Length: > 0 } &&
            string.IsNullOrWhiteSpace(request.CertificadoClave))
        {
            throw new InvalidOperationException("La clave del certificado .p12/.pfx es obligatoria cuando se carga un certificado.");
        }

        if (request.CertificadoContenido is { Length: > 0 })
        {
            using var certificate = LoadCertificate(request.CertificadoContenido, request.CertificadoClave);
            CertificateValidation.EnsureValid(certificate, request.Ruc.Trim(), DateTimeOffset.UtcNow);
        }

        var hasCertificateConfigured = request.CertificadoContenido is { Length: > 0 } ||
            current?.CertificadoContenido is { Length: > 0 };

        var hasCertificatePassword = !string.IsNullOrWhiteSpace(request.CertificadoClave) ||
            !string.IsNullOrWhiteSpace(current?.CertificadoClave);

        if (SriCatalogCodes.IsProductionEnvironment(ambienteSri) &&
            (!hasCertificateConfigured || !hasCertificatePassword))
        {
            throw new InvalidOperationException("Para trabajar en Produccion debes tener certificado digital y clave configurados.");
        }
    }

    private static bool IsSupportedLogo(byte[] content, string? mimeType)
    {
        return mimeType?.Trim().ToLowerInvariant() switch
        {
            "image/png" => content.Length >= 8 && content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF,
            "image/webp" => content.Length >= 12 && content.AsSpan(0, 4).SequenceEqual("RIFF"u8) && content.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static IReadOnlyCollection<EmpresaPuntoEmision> BuildPuntosEmision(EmpresaRequest request, Guid empresaId, bool preserveExistingIds)
    {
        return request.PuntosEmision
            .Select((punto, index) => new EmpresaPuntoEmision(
                preserveExistingIds && punto.Id.HasValue ? punto.Id.Value : Guid.NewGuid(),
                empresaId,
                punto.Establecimiento.Trim(),
                punto.PuntoEmision.Trim(),
                NormalizeOptional(punto.DireccionEstablecimiento),
                punto.IsDefault || (index == 0 && request.PuntosEmision.Count(current => current.IsDefault) == 0),
                punto.BodegaId,
                null))
            .ToArray();
    }

    private static string? ResolveCertificadoNombreArchivo(EmpresaRequest request, EmpresaEmisora? current)
    {
        if (request.CertificadoContenido is { Length: > 0 })
        {
            return NormalizeOptional(request.CertificadoNombreArchivo);
        }

        return current?.CertificadoNombreArchivo;
    }

    private static byte[]? ResolveCertificadoContenido(EmpresaRequest request, EmpresaEmisora? current)
    {
        if (request.CertificadoContenido is { Length: > 0 })
        {
            return request.CertificadoContenido;
        }

        return current?.CertificadoContenido;
    }

    private static string? ResolveCertificadoClave(EmpresaRequest request, EmpresaEmisora? current)
    {
        return !string.IsNullOrWhiteSpace(request.CertificadoClave)
            ? request.CertificadoClave.Trim()
            : current?.CertificadoClave;
    }

    private async Task SaveCertificateHistoryAsync(EmpresaRequest request, EmpresaEmisora empresa, CancellationToken cancellationToken)
    {
        if (request.CertificadoContenido is not { Length: > 0 } ||
            string.IsNullOrWhiteSpace(request.CertificadoNombreArchivo) ||
            string.IsNullOrWhiteSpace(request.CertificadoClave))
        {
            return;
        }

        var certificate = LoadCertificate(request.CertificadoContenido, request.CertificadoClave);
        var now = DateTimeOffset.UtcNow;
        var model = new CertificadoDigitalEmpresa(
            Guid.NewGuid(),
            empresa.Id,
            empresa.RazonSocial,
            empresa.Ruc,
            $"Certificado {certificate.NotAfter:yyyy}",
            request.CertificadoNombreArchivo.Trim(),
            request.CertificadoContenido,
            request.CertificadoClave.Trim(),
            certificate.Subject,
            certificate.Issuer,
            certificate.SerialNumber,
            certificate.Thumbprint,
            new DateTimeOffset(certificate.NotBefore.ToUniversalTime()),
            new DateTimeOffset(certificate.NotAfter.ToUniversalTime()),
            true,
            true,
            now,
            currentUserAccessor.GetUserId(),
            null,
            null);

        await certificadoRepository.SaveAsync(model, activarComoPrincipal: true, cancellationToken);
    }

    private static X509Certificate2 LoadCertificate(byte[] contenido, string? clave)
    {
        try
        {
            return X509CertificateLoader.LoadPkcs12(
                contenido,
                clave,
                X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
        }
        catch (Exception exception) when (exception is CryptographicException or ArgumentException)
        {
            throw new InvalidOperationException("No se pudo leer el certificado. Verifica que el archivo y la clave sean correctos.", exception);
        }
    }
}
