# Guía Técnica de Base de Datos e Integración (`database/`)

Esta guía documenta la configuración, codificación, zona horaria, reglas de integridad y operación de la base de datos **`facturpro_db`** en **MySQL 8.0**.

---

## 1. Inicio rápido

1. En la **raíz del proyecto**, crea tu archivo `.env` local a partir de la plantilla:

```bash
cp .env.example .env
```

2. Levanta el contenedor de MySQL 8.0 (`docker-compose.yml` configura automáticamente `TZ=America/Mexico_City`, `--character-set-server=utf8mb4`, `--collation-server=utf8mb4_unicode_ci` y montajes `:ro,z` compatibles con SELinux):

```bash
docker compose up -d
# En Linux con Podman:
podman compose up -d
```

3. Espera ~25 segundos y confirma que `facturpro_db` marque **`(healthy)`**:

```bash
docker compose ps
# o con Podman:
podman compose ps
```

Al inicializar un volumen limpio, MySQL ejecuta en orden:
- [`01_schema.sql`](01_schema.sql): inicia con `SET NAMES utf8mb4;` y crea las **11 tablas** relacionales (`InnoDB`, `utf8mb4_unicode_ci`), restricciones `CHECK`, `UNIQUE` (`usuarios.email`, `clientes.rfc`, `clientes.email`, `facturas.folio_completo`, `facturas.uuid_fiscal`, etc.) e índices.
- [`02_seed.sql`](02_seed.sql): inicia con `SET NAMES utf8mb4;` e inserta roles, usuarios de demostración, empresa emisora (`FacturPro Enterprise S.A. de C.V.`), impuestos SAT, clientes fiscales, catálogo de productos, series de folios, facturas iniciales (`INV-1040` en `PPD` e `INV-1041` en `PUE`), sus partidas reales en `detalle_factura`, un abono inicial en `pagos` y registros base en `bitacora_auditoria`.

---

## 2. Parámetros de conexión local

| Parámetro | Valor |
|---|---|
| Motor | MySQL 8.0 (`InnoDB`, `utf8mb4_unicode_ci`) |
| Zona horaria del contenedor | `America/Mexico_City` (homologada con `TiempoMx` en el Backend) |
| Host | `127.0.0.1` *(recomendado sobre `localhost` para evitar resolución IPv6)* |
| Puerto | `3306` *(o el definido en `MYSQL_PORT` dentro de `.env`)* |
| Base de datos | `facturpro_db` |
| Cadena EF Core recomendada | `Server=127.0.0.1;Port=3306;Database=facturpro_db;User=...;Password=...;CharSet=utf8mb4` |

---

## 3. Reglas de integridad e integración con Backend

- **Codificación `utf8mb4` de extremo a extremo:** tanto `01_schema.sql` como `02_seed.sql` declaran `SET NAMES utf8mb4;`, el motor arranca con `--character-set-server=utf8mb4` y `Program.cs` fuerza `CharacterSet = "utf8mb4"` mediante `MySqlConnectionStringBuilder` para preservar acentos y `ñ`/`Ñ` en razones sociales, conceptos, XML y PDF.
- **Sincronía horaria CDMX:** todas las inserciones desde la API asignan explícitamente `TiempoMx.Ahora()` (`America/Mexico_City`) en `fecha_emision`, `creado_en`, `fecha_pago` y `fecha_evento`, coincidiendo al 100% tanto en Docker local como en Azure Linux.
- **Unicidad de clientes y separación de cuentas internas:** `clientes` exige `rfc UNIQUE` y `email UNIQUE`. Adicionalmente, `ClientesController` impide registrar en clientes cualquier correo que pertenezca a `usuarios.email`.
- **Seguridad BCrypt:** las cuentas iniciales de `02_seed.sql` se migran automáticamente a hashes **BCrypt** en `usuarios.password_hash` en cuanto inician sesión por primera vez en `AuthController`, y toda cuenta nueva creada en `UsuariosController` se guarda directamente hasheada con BCrypt.
- **Baja lógica:** utilizar `activo = 0` / `activa = 0` en lugar de `DELETE` físicos para preservar la integridad referencial histórica de los CFDI emitidos.
- **Transacciones atómicas:**
  - **Emisión de factura:** incremento atómico de `series_folios.folio_actual` + inserción en `facturas` y `detalle_factura` + registro en `bitacora_auditoria`.
  - **Registro de abono:** validación `0 < monto <= saldo_pendiente` + inserción en `pagos` + actualización de `saldo_pendiente`/`estado` (`PAGADA` al llegar a `0.00`) + bitácora.

### Mapeo entre Frontend (`app.js`), Modelos EF Core y Tablas MySQL

| Estado en `app.js` | Modelo C# (`FacturPro.Api/Models`) | Tabla(s) en MySQL | Campos clave |
|---|---|---|---|
| `users` | `Usuario` + `Rol` | `usuarios`, `roles` | `nombre_completo`, `email`, `password_hash` (`[JsonIgnore]`), `activo` |
| *(Emisor XML/PDF)* | `EmpresaEmisora` | `empresa_emisora` | `rfc`, `razon_social`, `regimen_fiscal`, `codigo_postal`, `domicilio_fiscal` |
| `clients` | `Cliente` | `clientes` | `rfc`, `razon_social`, `regimen_fiscal`, `codigo_postal`, `email`, `creado_en` |
| `products` | `Producto` | `productos_servicios`, `impuestos` | `clave_sat`, `clave_unidad`, `descripcion`, `precio_unitario`, `tasa_iva` |
| `series` | `Serie` | `series_folios` | `serie`, `tipo_comprobante`, `folio_actual`, `activa` |
| `invoices` / `report` | `Factura` | `facturas` | `folio_completo`, `uuid_fiscal`, `metodo_pago`, `forma_pago`, `total`, `saldo_pendiente`, `estado` |
| `concepts` | `DetalleFactura` | `detalle_factura` | `id_producto`, `descripcion`, `cantidad`, `precio_unitario`, `descuento`, `monto_iva`, `monto_retencion`, `importe` |
| *(Modal de pago)* | `Pago` | `pagos` | `id_factura`, `fecha_pago`, `monto`, `forma_pago`, `num_parcialidad`, `uuid_complemento` |
| `audit` | `BitacoraAuditoria` | `bitacora_auditoria` | `fecha_evento`, `actor_resumen`, `accion`, `entidad`, `id_registro`, `detalle` |

---

## 4. Recreación de volumen y respaldos

MySQL únicamente ejecuta `/docker-entrypoint-initdb.d/*.sql` cuando el volumen `mysql_data` está vacío. Si modificas `01_schema.sql`, `02_seed.sql` o las credenciales de `.env`, recrea el contenedor con:

```bash
docker compose down -v && docker compose up -d
# o con Podman:
podman compose down -v && podman compose up -d
```

Para generar un respaldo manual en `database/backups/` (ignorado por Git):

```bash
docker exec facturpro_db sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump --default-character-set=utf8mb4 -u root facturpro_db' > database/backups/respaldo_facturpro.sql
```
