# Cajas, turnos y arqueo

## Conceptos

| Entidad | Qué es | Cómo se gestiona |
|---|---|---|
| `Caja` | Caja registradora del negocio ("Caja principal", "Caja 2"), con su `monto_apertura_sugerido` (ej. 100). | Online, solo Dueño/SuperAdmin. La app la baja con `GET /v1/cajas`. |
| `CajaSesion` | Un turno: se abre con un fondo (`monto_apertura`) y se cierra contando el efectivo (`monto_contado`). Solo un turno abierto por caja. | Offline-first: `POST /v1/sync/caja-sesiones`. |
| `MovimientoCaja` | Ingreso, Retiro o Gasto manual de efectivo dentro de un turno. | Offline-first: `POST /v1/sync/movimientos-caja`. |

Las ventas, cobros y pagos a proveedor llevan `caja_sesion_id` (o `caja_sesion_local_id`) para atarse al turno.
Los cobros ahora llevan `metodo_pago` (`Efectivo` | `Transferencia`). Si no viene, se asume `Efectivo`, y los cobros anteriores a este cambio quedaron como `Efectivo`.

## Fórmula del arqueo

```
Efectivo esperado = monto_apertura
                  + ventas cobradas en Efectivo (los reversos restan solos: total negativo)
                  + cobros de deuda en Efectivo
                  + ingresos
                  − pagos a proveedor en Efectivo
                  − retiros − gastos
Diferencia        = monto_contado − efectivo esperado   (+ sobrante, − faltante)
```

Las transferencias y las ventas fiadas se informan pero no cuentan para el efectivo del cajón.

## Endpoints

### Configuración (Dueño / SuperAdmin)
- `GET    /v1/cajas?updated_since=&cursor=&limit=`: lista las cajas. Cada una trae `sesion_abierta_id` si tiene un turno abierto.
- `POST   /v1/cajas`: crea una caja: `{ "nombre": "Caja principal", "monto_apertura_sugerido": 100, "activa": true }`
- `PUT    /v1/cajas/{id}`: edita la caja. Con `activa=false` ya no se pueden abrir turnos nuevos en ella.
- `DELETE /v1/cajas/{id}`: baja lógica. Responde 409 si la caja tiene un turno abierto.

### Turnos (todos los roles)
`POST /v1/sync/caja-sesiones`

```json
{ "items": [
  { "local_id": 1, "mutation_id": "uuid", "caja_id": "…", "monto_apertura": 100,
    "abierta_at": "2026-11-23T08:00:00-05:00" }
]}
```

Para **cerrar** el turno se manda el mismo `local_id` con `cerrada_at`, `monto_contado` y `nota_cierre` (opcional). Si el turno se abrió y se cerró sin conexión, se puede mandar todo en un solo push.

Valores de `status` en la respuesta:
- `created`: el turno se abrió.
- `closed`: el turno se cerró.
- `unchanged`: reintento de algo que ya estaba aplicado.
- `duplicate`: el `mutation_id` ya se había procesado.
- `rejected` + `error`: se violó una regla de negocio, por ejemplo la caja ya tiene un turno abierto en otro dispositivo o la caja está inactiva. No tira el lote. Si fue porque ya había un turno abierto, `remote_id` trae el id de ese turno.

Pulls: `GET /v1/caja-sesiones?updated_since=`, `GET /v1/movimientos-caja?created_since=`.

### Movimientos
`POST /v1/sync/movimientos-caja`

```json
{ "items": [
  { "local_id": 7, "caja_sesion_local_id": 1, "tipo": "Retiro", "monto": 50,
    "concepto": "Depósito al banco", "fecha": "…" }
]}
```

`tipo` puede ser `Ingreso`, `Retiro` o `Gasto`. `monto` siempre va en positivo.

### Arqueo
`GET /v1/caja-sesiones/{id}/arqueo`: se calcula en vivo y sirve para turnos abiertos o cerrados. Trae el desglose de ventas, cobros y pagos por método de pago, ingresos, retiros, gastos, `efectivo_esperado`, `monto_contado` y `diferencia`.

**Arqueo ciego:** el Vendedor cuenta y cierra sin saber cuánto "debería" haber.

| | Dueño / Gerente / SuperAdmin | Vendedor |
|---|---|---|
| `GET /caja-sesiones/{id}/arqueo` | 200 con todo | **403** |
| `GET /caja-sesiones` | con `monto_esperado` y `diferencia` | esos dos campos no vienen (null). Sí ve su `monto_apertura` y su `monto_contado` |
| Abrir/cerrar turno, movimientos | sí | sí |

En la app, la pantalla de cierre del Vendedor solo debe pedir el monto contado. No debe calcular ni mostrar el esperado localmente, aunque tenga las ventas del turno.

### Reversos
`POST /v1/ventas/{id}/reverso` acepta `caja_sesion_id` (el turno abierto del que sale la devolución). Si no se manda, se usa el turno de la venta original mientras siga abierto. Si ese turno ya se cerró, el reverso queda sin turno.

## Orden de sync recomendado en la app

1. `caja-sesiones` (aperturas)
2. `ventas`, `cobros`, `pagos-proveedor`, `movimientos-caja` (con `caja_sesion_local_id` o `caja_sesion_id`)
3. `caja-sesiones` (cierres)

Si una transacción referencia un `caja_sesion_local_id` que todavía no subió, el push responde 400 con un mensaje claro.
Si una transacción llega después de que el turno se cerró (por ejemplo, el turno se cerró offline), el servidor recalcula `monto_esperado` y `diferencia` del turno y actualiza `updated_at`, así el próximo pull baja los valores correctos.
