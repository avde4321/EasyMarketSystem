-- Solo metadatos. Ejecutar en SSMS con la base de EasyMarket seleccionada.
-- No modifica datos ni consulta filas de negocio. La visibilidad depende de permisos.
SELECT DB_NAME() AS BaseActual, @@SERVERNAME AS Servidor;

-- Tablas y columnas
SELECT s.name AS Esquema, t.name AS Tabla, c.column_id AS Orden, c.name AS Columna,
       ty.name AS Tipo, c.max_length AS LongitudBytes, c.precision AS Precision,
       c.scale AS Escala, c.is_nullable AS AdmiteNull, c.is_identity AS Identidad
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.columns AS c ON c.object_id = t.object_id
JOIN sys.types AS ty ON ty.user_type_id = c.user_type_id
WHERE t.is_ms_shipped = 0
ORDER BY s.name, t.name, c.column_id;

-- Relaciones físicas y comportamiento de borrado
SELECT fk.name AS FK, s.name AS EsquemaOrigen, t.name AS TablaOrigen, c.name AS ColumnaOrigen,
       rs.name AS EsquemaDestino, rt.name AS TablaDestino, rc.name AS ColumnaDestino,
       fkc.constraint_column_id AS Orden, fk.delete_referential_action_desc AS AlBorrar,
       fk.is_disabled AS Deshabilitada, fk.is_not_trusted AS NoConfiable
FROM sys.foreign_keys AS fk
JOIN sys.foreign_key_columns AS fkc ON fkc.constraint_object_id = fk.object_id
JOIN sys.tables AS t ON t.object_id = fk.parent_object_id
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.columns AS c ON c.object_id = t.object_id AND c.column_id = fkc.parent_column_id
JOIN sys.tables AS rt ON rt.object_id = fk.referenced_object_id
JOIN sys.schemas AS rs ON rs.schema_id = rt.schema_id
JOIN sys.columns AS rc ON rc.object_id = rt.object_id AND rc.column_id = fkc.referenced_column_id
ORDER BY s.name, t.name, fk.name, fkc.constraint_column_id;

-- Claves e índices (una fila por columna indexada)
SELECT s.name AS Esquema, t.name AS Tabla, i.name AS Indice, i.is_primary_key AS PK,
       i.is_unique AS Unico, c.name AS Columna, ic.key_ordinal AS OrdenClave,
       ic.is_included_column AS Incluida
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.indexes AS i ON i.object_id = t.object_id AND i.index_id > 0
JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns AS c ON c.object_id = t.object_id AND c.column_id = ic.column_id
WHERE t.is_ms_shipped = 0
ORDER BY s.name, t.name, i.name, ic.key_ordinal, ic.index_column_id;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
    SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
