# Fase 2: consultas paginadas y medición local

## Cambios

- Clientes: `GetAllAsync` se retiró del contrato operativo. La consulta usa paginación (máximo 50), orden determinista por nombre, identificación e ID, `AsNoTracking`, filtro explícito por `EmpresaId` y proyección a escalares. Los roles adicionales se consultan solo para los IDs de la página actual.
- Inventario: se retiró la lectura completa del catálogo. El listado tiene paginación (máximo 100), orden estable, proyección compacta y calcula existencias solo para la bodega elegida. El resumen se calcula en base de datos sobre el mismo alcance de búsqueda/empresa/bodega.
- Usuarios: al enriquecer una página de usuarios, Personas se carga por los `PersonaId` de esa página en vez de leer el catálogo completo.
- Los endpoints consultados mantienen cancelación y los filtros globales existentes; las consultas operativas también aplican el `EmpresaId` actual de manera explícita.

## Pruebas de aislamiento y resultados

`TestDeIa.Tests/Inventario/InventarioConsultaQueryTests.cs` usa SQLite en memoria con dos empresas. Comprueba que los clientes y productos de la otra empresa no aparecen, que la existencia corresponde a la bodega solicitada y que el resumen refleja esa misma bodega. También prueba orden y límites de la página.

Medición sintética local, no equivalente a una prueba de carga de producción:

| Consulta | Filas fuente | Filas materializadas |
| --- | ---: | ---: |
| Lectura completa de productos y relaciones de bodega | 180 productos / 540 relaciones | 180 productos + 540 relaciones |
| Página optimizada (12 productos, bodega seleccionada) | mismo fixture | 12 proyecciones escalares + 0 relaciones completas |

En una ejecución local se observó 259,51 ms para la lectura de grafo completo y 75,32 ms para la proyección paginada. Estos tiempos son orientativos y dependen del equipo y caché; el criterio estable de comparación son los recuentos materializados. La prueba automatizada vuelve a medirlos al ejecutarse.

## Verificación

- `dotnet build TestDeIa.sln --no-restore -p:OutputPath=bin/CodexVerify/`: 0 errores, 0 advertencias.
- `dotnet test TestDeIa.Tests/TestDeIa.Tests.csproj --no-build --no-restore -p:OutputPath=bin/CodexVerify/`: 195 aprobadas, 28 omitidas por configuración/entorno, 0 fallidas.

No se añadieron índices en esta fase.
