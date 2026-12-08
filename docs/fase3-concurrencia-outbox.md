# Fase 3: concurrencia y cola durable

## Estado actual y compatibilidad

La aplicación ya persiste el trabajo antes de emitir señales en memoria; por eso no se introduce una tabla genérica nueva ni una migración que pueda mover/eliminar filas pendientes:

| Flujo | Registro durable existente | Recuperación/reintentos |
| --- | --- | --- |
| Facturas POS/SRI | `Facturas` guarda estado, XML/clave, `ProcessingNode`, `ProcessingStartedAt`, `RetryCount` y `NextRetryAt` | El worker reclama atómicamente por estado/lease; cada 5 s barre pendientes. Tras reinicio se vuelven a seleccionar desde SQL. |
| Liquidaciones de compra | `Compras` conserva estado SRI, XML/clave, nodo, lease, intentos y próxima ejecución | El mismo patrón de reclamación condicional y barrido durable. |
| Otros comprobantes SRI | `ColaProcesamientoSRI` guarda tenant, comprobante/tipo, estado, intentos, lease, error y próxima ejecución | `SriOutboxProcessorWorker` recorre en lotes y vuelve a reclamar estados recuperables; los intentos conservan el comprobante original. |

Los `Channel<Guid>` de facturas y compras son aceleradores de notificación, no la fuente de verdad. Se acotaron a 1024 señales para limitar memoria; si una señal se descarta por saturación o se pierde en un reinicio, el barrido SQL retoma el registro durable. Se corrigió además el worker de compras para cancelar la lectura temporal al vencer el sondeo: así no quedan lectores pendientes que consuman una señal después de que el worker ya eligió el barrido.

La reclamación es un `UPDATE` condicional y solo un worker obtiene la fila. La clave de acceso estable impide cambiar la identidad del comprobante al reintentar. La reclamación vencida permite recuperar trabajos huérfanos. Antes de una futura tabla Outbox común, deberá hacerse una migración aditiva con backfill transaccional desde estos estados; no se debe borrar ni cambiar de estado el origen hasta verificar conteos y checkpoints por empresa.

## Concurrencia y alcance de bloqueos

- Cuotas SaaS: reserva atómica por empresa y factura; la confirmación al autorizar es idempotente.
- Secuenciales SRI/POS: `sp_getapplock` por empresa, ambiente, tipo de documento y serie, dentro de la transacción. No bloquea todas las empresas ni todas las series.
- Inventario/Kardex: fila de existencia con `RowVersion`, transacción local y hasta tres reintentos ante conflicto de concurrencia; se añadió log estructurado con `EmpresaId`, operación, número de intento, espera al abrir transacción y duración.
- Conversión de proforma: serializable más bloqueo por `(EmpresaId, ProformaId)` en SQL Server; el vínculo final es un `UPDATE` condicional y la factura, cuota y secuencial quedan en la misma transacción. Las pruebas cubren reintento serial, estados y rollback.
- POS emite dentro de una transacción serializable; la reserva de cuota y numeración evita duplicidad aunque dos terminales emitan simultáneamente.

## Pruebas de concurrencia y medición

`SaasQuotaSqlConcurrencyTests` añade mediciones de espera al abrir transacción y duración de la reserva para 20 terminales y 12 reservas de secuencial; verifica un único cupo, secuenciales distintos y contador final correcto. También incluye 10 ingresos de inventario en paralelo y comprueba que el stock y las diez líneas de Kardex coincidan. Los tests SRI existentes comprueban que 12 callbacks confirman una sola cuota/evento. Los tests de proformas miden duración, verifican que un segundo intento no cree otra factura, que dos conversiones SQL Server paralelas dejan una factura y que la falla durante la conversión revierta factura y estado.

Los tests que ejercitan bloqueos SQL Server usan `EASYMARKET_TEST_SQL` contra una base migrada y se omiten cuando esa variable no existe. Las mediciones solo se imprimen en el resultado de pruebas; los logs de workers incluyen esperas/duración sin datos secretos. No se agregaron índices ni cambios de esquema en esta fase.
