# Certificación progresiva de EasyMarket Systems

Fecha de revisión: 2026-12-09. Este informe separa verificaciones reproducibles en el entorno local de validaciones que requieren servicios/certificados externos. No constituye certificación de producción.

## Sprint 1 — Base de datos, migración offline y pruebas SQL

**Estado: completado en la base de integración local.**

- Se actualizó `localhost/EasyMarket_Integration_Test` con `dotnet ef database update`; no se configuró ni modificó una base de producción.
- La migración `20261209120406_AddOfflineOperationIdempotency` está aplicada. Se comprobó la columna nullable `Facturas.OfflineOperacionId` y el índice único filtrado `(EmpresaId, OfflineOperacionId)`.
- El grupo SQL de SaaS, cuotas/concurrencia, registro de empresas y proformas pasó: 53 aprobadas, 0 fallidas, 0 omitidas.
- La ejecución completa con la base SQL pasó 254 pruebas; se omitió únicamente el diagnóstico que requiere un comprobante y certificado `.p12` seleccionados explícitamente.
- La guía de aislamiento, comandos y resultados está en `docs/qa/sqlserver-concurrency-tests.md`.

## Sprint 2 — Recorridos de POS, SRI, compras y modo offline

**Estado: parcialmente verificado; sin recorrido externo completo.**

- El sincronizador offline valida que el `EmpresaId` de la venta coincida con el tenant autenticado, vuelve a validar catálogo/precios/totales/stock, conserva descuentos y remite la operación al caso de uso normal de emisión. La clave de operación persistida evita duplicados ante reintentos concurrentes.
- Las pruebas `OfflineSyncIdempotencyTests` cubren repetición, cruce de tenant, empresa vacía, conservación del descuento y despacho al caso de emisión. La suite completa pasó.
- El procesamiento SRI tiene pruebas unitarias/de simulación para firma, estados, recuperación y otros documentos. No se ejecutó el recorrido real POS → SRI → XML/RIDE → correo/WhatsApp porque eso necesita certificado y acceso de pruebas SRI, además de proveedores configurados.
- No se encontró en esta ejecución un recorrido automatizado integral que pruebe compra importada/manual hasta stock, Kardex, CxP, pago y retención SRI como una sola operación. Requiere cobertura adicional antes de certificar ese flujo.
- El cliente offline permite trabajar con la aplicación ya cargada y conserva pendientes en IndexedDB; no existe service worker/PWA verificado para abrir o recargar la aplicación completa sin conexión.

## Sprint 3 — SRI, SMTP, WhatsApp y cobertura complementaria

**Estado: pruebas automatizadas locales parciales; integraciones externas pendientes.**

- La suite completa incluye pruebas de seguridad/configuración WhatsApp con datos sintéticos y respuestas HTTP simuladas, y pruebas de firma/estado SRI sin invocar el servicio oficial.
- El diagnóstico con certificado real `.p12` quedó omitido porque no se configuró `EASYMARKET_SRI_DIAGNOSTIC_FACTURA_ID` ni se seleccionó un certificado para la prueba.
- No se envió correo SMTP real ni se comprobó Gmail; no se usaron credenciales SMTP. La suite de tests no tiene una prueba de protocolo SMTP que simule un servidor local completo.
- No se invocó Meta ni se verificaron plantillas aprobadas/enlaces públicos en un destino de prueba. Se requiere token temporal de prueba y configuración de una app/número sandbox de Meta.
- La suite contiene pruebas de exportación contable TXT/CSV y aislamiento multiempresa; faltan pruebas integrales específicas para caja/cierre, retenciones, tesorería/conciliación, activos fijos y variantes de compra XML.

## Sprint 4 — Rendimiento, datos representativos y cierre

**Estado: parcialmente verificado; certificación de rendimiento pendiente.**

- Una prueba comparativa local con SQLite en memoria y fixture sintético (180 productos, 540 relaciones de stock) midió 274,89 ms para cargar el grafo completo y 56,46 ms para la consulta paginada/proyectada. Los elementos materializados bajaron de 180 productos y 540 relaciones a 12 DTOs y 0 relaciones cargadas.
- La medición anterior es evidencia de menor materialización, no prueba de rendimiento bajo volumen real ni medición del motor SQL Server.
- No se obtuvieron planes reales de ejecución ni cardinalidades representativas para facturación, reportes, inventario/Kardex y dashboards. No se agregaron índices por intuición.
- El chequeo final local de compilación pasó con 0 errores y 0 advertencias; la suite contra SQL pasó con 254 aprobadas, 0 fallidas y 1 omitida.

## Siguiente paso para certificación

1. Preparar una base SQL de QA con volumen sintético representativo y datos seudonimizados; capturar planes reales y métricas antes/después.
2. Ejecutar diagnósticos SRI con certificado de pruebas y una factura de prueba; guardar evidencia de recepción/autorización y XML/RIDE.
3. Añadir una prueba SMTP controlada con servidor local simulado y hacer una entrega con cuenta de pruebas fuera de la suite automática.
4. Probar WhatsApp con sandbox/test number, plantillas habilitadas y URL pública HTTPS.
5. Completar pruebas de extremo a extremo de compras/retenciones y módulos contables/tesorería indicados en Sprint 3.
6. Repetir build y suite en CI con evidencias, revisar resultados y solo entonces declarar listo para certificación. La aprobación formal de producción debe quedar separada de este informe.
