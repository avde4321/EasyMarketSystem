BEGIN TRANSACTION;
DROP INDEX [IX_FacturaDetalles_FacturaId] ON [FacturaDetalles];

DROP INDEX [IX_FacturaDetalles_ProductoId_FacturaId] ON [FacturaDetalles];

DROP INDEX [IX_EmpresaSupervisorPins_EmpresaId_UsuarioSupervisorId] ON [EmpresaSupervisorPins];

DROP INDEX [IX_Compras_EmpresaId_EstadoCompra_FechaEmision] ON [Compras];

CREATE INDEX [IX_OrdenesCompraBorradorDetalle_EmpresaId_OrdenCompraBorradorId] ON [OrdenesCompraBorradorDetalle] ([EmpresaId], [OrdenCompraBorradorId]);

CREATE INDEX [IX_KardexMovimientos_EmpresaId_TipoMovimiento_FechaMovimiento] ON [KardexMovimientos] ([EmpresaId], [TipoMovimiento], [FechaMovimiento]) INCLUDE ([CostoTotal], [CantidadSalida], [ProductoId], [BodegaId], [Concepto]);

CREATE INDEX [IX_Facturas_EmpresaId_Estado_FechaEmision] ON [Facturas] ([EmpresaId], [Estado], [FechaEmision]) INCLUDE ([Total], [UsuarioId]);

CREATE INDEX [IX_FacturaDetalles_FacturaId] ON [FacturaDetalles] ([FacturaId]) INCLUDE ([ProductoId], [Cantidad], [Total], [CostoHistoricoTotal], [CodigoProducto], [NombreProducto]);

CREATE INDEX [IX_FacturaDetalles_ProductoId_FacturaId] ON [FacturaDetalles] ([ProductoId], [FacturaId]) INCLUDE ([Cantidad], [Total], [CostoHistoricoTotal]);

CREATE INDEX [IX_ConteosInventarioDetalle_EmpresaId_ConteoInventarioId] ON [ConteosInventarioDetalle] ([EmpresaId], [ConteoInventarioId]);

CREATE INDEX [IX_Compras_EmpresaId_EstadoCompra_FechaEmision] ON [Compras] ([EmpresaId], [EstadoCompra], [FechaEmision]) INCLUDE ([ImporteTotal]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261228034357_OptimizeDashboardIndexes', N'10.0.16');

COMMIT;
GO

