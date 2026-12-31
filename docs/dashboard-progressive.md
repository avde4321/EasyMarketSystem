# Dashboard gerencial: carga progresiva

## Mapa y decisión

La ruta Blazor usa `DashboardGerencial`. El semáforo existente
(`AlertaSemaforo` → API de alertas) es independiente. Antes la página solicitaba
`resumen` e `insights` simultáneamente; insights incluía rankings, productividad,
comparativo, historial Kardex y predicción ML.NET antes de mostrar el conjunto.
En modo SQL, ambas rutas usan `DashboardGerencialV1` con distintas opciones;
sin SQL se usa la referencia EF. No hay mediciones live de latencia por bloque
en esta entrega; los 5 ms no se han verificado.

Es viable separar por grupos, no abrir una conexión por tarjeta. Orden actual:

1. Resumen mensual y semáforo independientes, con skeleton local.
2. Tras el resumen, comercial: top productos/servicios, productividad y comparativo
   comparten una llamada y un resultado. Los errores permiten reintentar sin
   descartar el resumen.
3. Predicción/Kardex y estrategias se cargan automáticamente tras el bloque
   comercial. Un aviso superior indica que se generan los cálculos; solo se
   ofrece reintento si falla la consulta.
   .NET ejecuta ML.NET; las estrategias reutilizan el ranking comercial en caché.

La API valida empresa activa y rechaza contexto de propietario de plataforma.
El repositorio valida antes de consultar o leer caché. En SQL, la caché de datos
usa empresa, período, tipo de bloque y zona, con TTL configurable (máximo 60 s);
no guarda errores. Con SQL desactivado se usa EF secuencial como referencia.
Cada ejecución crea su propio scope/DbContext y pasa por el gobernador existente
(límites globales y por empresa, cola y cancelación). El cambio de empresa recarga
la aplicación; la página cancela peticiones al desecharse.

## Comparación

| Ruta SQL habilitada, caché fría | Antes | Después |
|---|---|---|
| HTTP iniciales de dashboard | resumen + insights + semáforo | resumen + comercial + semáforo |
| Ejecuciones SP de dashboard iniciales | 2 | 2 |
| Kardex y ML.NET al abrir | incluidos en insights | diferidos hasta terminar comercial |
| Predicción automática | incluida en insights | 1 SP adicional; comercial puede repetirse si expiró su caché |
| Lecturas / CPU / latencia reales | no medido en VPS | no medido en VPS |

Son conteos estructurales, no mediciones de tráfico. El semáforo tiene su propio
servicio y no está incluido en el conteo SP. La ruta EF ejecuta varias consultas
por grupo. No se ha demostrado todavía una mejora cuantitativa ni equivalencia
con datos reales.

## Medir y desplegar

Aplicar la migración `20261228060000_DashboardWidgetsV1` antes de habilitar la
ruta SQL. El instalador opcional `DashboardSql:ApplyMigrationOnStartup` verifica
ambos SP y solo permite migraciones del dashboard; requiere permisos DDL.
No activar SQL antes de instalar los procedimientos. Mantener los endpoints
anteriores permite compatibilidad con clientes antiguos.

En SSMS editar EmpresaId, ventana y zona de
[`dashboard-progressive-benchmark.sql`](dashboard-progressive-benchmark.sql).
Activar plan real, registrar IO/TIME, repetir alternando orden y revisar
scans/spills. Medir aparte tiempos HTTP y primer pintado en Network del navegador,
con caché fría/caliente y la misma empresa. El gobernador expone histogramas
`dashboard.query.wait` y `dashboard.query.duration`; comparar también cola,
rechazos y CPU bajo carga. El script no mide HTTP ni ML.NET.
