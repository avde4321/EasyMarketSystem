# Integraciones externas v1

## Autenticación y límites

Enviar la llave completa en `X-Api-Key`. La llave queda vinculada a una empresa y no acepta un `X-Empresa-Id` distinto. El sistema guarda solamente SHA-256 de la llave aleatoria (256 bits); el valor completo se devuelve una sola vez durante su creación. Cada llave recibe scopes explícitos y puede tener expiración o revocarse. El límite predeterminado es 120 solicitudes por minuto y se particiona por llave (`Security:RateLimiting:ExternalApiPermitLimit`).

Scopes disponibles:

- `catalog:read`: catálogo paginado y existencias de una bodega.
- `orders:write`: recepción de pedido externo como proforma pendiente. Los precios se toman del catálogo del servidor; los IDs de cliente, producto y bodega deben pertenecer a la empresa de la llave.

## API externa

- `GET /api/v1/catalog/products?warehouseId={guid}&term={texto}&skip=0&take=50`
- `POST /api/v1/orders`

Ejemplo del cuerpo de pedido:

```json
{
  "clienteId": "guid-del-cliente-de-la-empresa",
  "bodegaId": "guid-de-la-bodega-de-la-empresa",
  "referenciaExterna": "ORD-12345",
  "items": [{ "productoId": "guid-del-producto", "cantidad": 2 }]
}
```

La escritura valida empresa, cliente, bodega, catálogo, cantidades y existencia para productos inventariables. Devuelve una proforma `Pendiente`; no emite factura ni descuenta stock.

## Webhooks

Eventos soportados: `stock.changed` y `invoice.authorized`. Las entregas se escriben en `WebhookDeliveries` en la misma unidad de persistencia que el cambio de inventario/autorización. Un worker despacha el JSON persistido, evita duplicar `(empresa, suscripción, evento)`, firma el cuerpo exacto y reintenta con espera exponencial hasta ocho intentos. Las URL deben ser HTTPS públicas; las redirecciones se rechazan y se bloquean destinos loopback, privados o reservados antes de conectar.

Cabeceras incluidas:

- `X-EasyMarket-Signature: sha256={hexadecimal HMAC-SHA256}`
- `X-EasyMarket-Event`
- `X-EasyMarket-Delivery`

Calcular la firma sobre los bytes exactos recibidos, con el secreto mostrado una sola vez al crear la suscripción. El secreto queda cifrado con ASP.NET Core Data Protection bajo el propósito estable `EasyMarket.Webhook.Secrets.v1`; las claves de Data Protection deben conservarse entre reinicios/despliegues.

Los endpoints de administración están bajo `/api/integraciones` y requieren autenticación interactiva, permiso de configuración y la empresa activa. El historial es paginado; se puede programar reintento manual de entregas fallidas.
