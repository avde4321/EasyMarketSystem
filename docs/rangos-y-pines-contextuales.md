# Rangos y PIN contextuales

## Operación

Un usuario con permiso `SeguridadAprobarAcciones` abre `/seguridad/pines-contextuales`, elige propósito, destinatario de la empresa activa y duración (1–60 minutos). El navegador genera el código y lo muestra al emisor hasta ocultarlo; se debe compartir por un canal seguro. La API no devuelve el código ni permite recuperarlo. La base guarda un hash de ASP.NET Identity. El destinatario selecciona la autorización y escribe el PIN en el flujo correspondiente. Se verifica empresa, destinatario, supervisor activo, propósito, expiración y estado; el uso se guarda con la operación y el estado es un token de concurrencia EF. El emisor puede revocarlo antes de usarlo.

Los PIN permanentes anteriores no autorizan operaciones nuevas. Emite una autorización contextual antes de aprobar un ajuste/conteo, cambio de precio, anulación de proforma o descuento alto. No se eliminan automáticamente los hashes históricos. No registrar cuerpos de peticiones de seguridad ni PIN en proxies o telemetría.

## Rangos

La API valida pares de fechas/horas antes de consultar. Las fechas de calendario son inclusivas; los instantes se comparan por duración transcurrida. Se rechazan pares incompletos e invertidos. Por defecto se admiten 366 días o 8784 horas. Configuración por acción, por ejemplo:

```json
{
  "TemporalRanges": {
    "Limits": {
      "Inventario.GetKardex": { "Days": 90 },
      "ForensicAudit.GetAudit": { "Days": 30, "Hours": 720 }
    }
  }
}
```

Las pantallas de ventas, compras, libros, comisiones, auditoría forense, monitor SRI, conciliación, solicitudes SaaS y Kardex muestran el límite. Kardex consulta por defecto los últimos 30 días, con límites de día de Ecuador continental (UTC−05). Los límites configurados deben permitir los rangos iniciales o ajustarse junto con estos. Las fechas de vigencia comercial y fechas individuales no se tratan como rangos de consulta.

## Despliegue y verificación

Aplicar `20261227191734_AddContextualSecurityPins` con las demás migraciones pendientes antes de habilitar la versión nueva. No se aplicó a una base externa en este trabajo. El limitador de intentos de PIN es por usuario y por instancia de API; en despliegues de varias instancias se necesita un límite compartido en el gateway. Verificar concurrencia y rollback con SQL Server de pruebas antes de producción.
