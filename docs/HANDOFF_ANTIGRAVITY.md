# Documento de Traspaso Técnico — FacturPro Web (`HANDOFF_ANTIGRAVITY.md`)

> **Propósito para Antigravity / Ingeniero receptor:** Este documento contiene el contexto arquitectónico, funcional y operativo completo de **FacturPro Web** tal como quedó auditado y cerrado antes del paso a `main`. Léelo primero antes de proponer o editar cualquier archivo en otra computadora (p. ej. laptop en la escuela o entorno de despliegue en Azure) para respetar todas las invariantes de negocio, fiscales (CFDI 4.0), de seguridad y de portabilidad Linux/SELinux/Contenedores.

---

## 1. Arquitectura de 3 Capas y Mapa Completo del Repositorio

### Visión General
1. **Capa de Presentación (`frontend/`):** SPA responsiva sin bundler (*zero-build*) escrita en **HTML5 + Tailwind CSS (CDN) + CSS3 propio + Vanilla ES6 JavaScript**. Consume la API REST con JWT en `sessionStorage`, detecta automáticamente si corre en local (`localhost` / `127.0.0.1` → `http://localhost:5219/api`) o en producción (`PROD_API_URL`), aplica control de vistas RBAC y valida todos los formularios en tiempo real (`input` / `blur`).
2. **Capa de Lógica de Negocio y Servicios (`backend/`):** API REST en **ASP.NET Core (.NET 8)** con **Entity Framework Core 8 + Pomelo MySQL**, autenticación **JWT Bearer**, hashing **BCrypt (`BCrypt.Net-Next`)**, generación nativa de **XML CFDI 4.0** y **PDF 1.4 vectorial en C# puro**, envío opcional por **SMTP (`System.Net.Mail`)**, `Dockerfile` multi-stage en puerto `8080` y suite **xUnit** (`FacturPro.Tests`).
3. **Capa de Persistencia (`database/` + `docker-compose.yml`):** **MySQL 8.0** (`InnoDB`, `utf8mb4_unicode_ci`) orquestado en contenedor con `TZ: America/Mexico_City`, `--character-set-server=utf8mb4` y montajes `:ro,z` para compatibilidad con SELinux en Linux (Fedora/RHEL).

### Mapa Detallado de Carpetas y Archivos

```text
Programacion-web/
├── docker-compose.yml                                 # Servicio MySQL 8.0 (TZ=America/Mexico_City, utf8mb4, healthcheck, :ro,z)
├── .env.example                                       # Plantilla de variables MySQL (.env real está en .gitignore)
├── README.md                                          # Guía general de puesta en marcha
├── docs/
│   ├── diagrama_er.png                                # Diagrama Entidad-Relación de las 11 tablas
│   └── HANDOFF_ANTIGRAVITY.md                         # Este documento de contexto y traspaso técnico
├── database/
│   ├── 01_schema.sql                                  # DDL de las 11 tablas, FKs, CHECKs, UNIQUEs e índices (SET NAMES utf8mb4)
│   ├── 02_seed.sql                                    # Roles, 3 usuarios demo, emisor, clientes, productos, series, 2 facturas + partidas, 1 pago y bitácora
│   ├── backups/                                       # Carpeta para mysqldump locales (ignorada por Git)
│   └── README.md                                      # Documentación de BD y mapeo de entidades
├── frontend/
│   ├── index.html                                     # Estructura SPA (Login + 5 módulos + Cajón móvil #appSidebar + Modal de pagos)
│   ├── styles.css                                     # Validación (.input-invalid, .field-error), impresión (@media print) y tarjetas móviles (.responsive-table, #conceptsTable)
│   └── app.js                                         # Estado central, API_URL dinámico, motor de validación live, combobox de conceptos, descargas Blob XML/PDF y eventos
└── backend/
    ├── FacturPro.sln                                  # Solución .NET 8 (FacturPro.Api + FacturPro.Tests)
    ├── README.md                                      # Guía técnica de API, secretos, endpoints y troubleshooting
    ├── FacturPro.Api/
    │   ├── FacturPro.Api.csproj                       # .NET 8, UserSecretsId, BCrypt.Net-Next 4.0.3, JwtBearer 8.0.11, Pomelo 8.0.2, Swashbuckle 6.6.2
    │   ├── Dockerfile                                 # Multi-stage sdk:8.0 -> aspnet:8.0, puerto 8080, TZ=America/Mexico_City, USER app
    │   ├── Program.cs                                 # Cultura global es-MX, MySqlConnectionStringBuilder(utf8mb4), DI, JWT, CORS, InvalidModelStateResponseFactory
    │   ├── appsettings.json                           # SOLO PLACEHOLDERS (sin credenciales reales)
    │   ├── appsettings.Development.json               # Niveles de log en desarrollo
    │   ├── Properties/launchSettings.json             # Perfil http en http://localhost:5219 (swagger)
    │   ├── Data/
    │   │   └── AppDbContext.cs                        # DbContext con DbSets para Roles, Usuarios, Empresas, Clientes, Productos, Series, Facturas, DetallesFactura, Pagos y Bitacora
    │   ├── Utils/
    │   │   └── TiempoMx.cs                            # TiempoMx.Ahora() (America/Mexico_City + fallback Windows) y MonedaMx.Formatear() ($1,234.56 MXN)
    │   ├── Services/
    │   │   ├── CalculadoraFiscalService.cs            # Cálculo puro de conceptos, descuentos topados, IVA, retenciones, PUE/PPD y validación/liquidación de abonos
    │   │   ├── PasswordService.cs                     # Hash BCrypt (workFactor 11), VerificarYMigrar (migra texto plano del seed) y ValidarFortaleza
    │   │   ├── ComprobanteDocumentService.cs          # Generador XML CFDI 4.0 (XDocument UTF-8) y motor PDF 1.4 vectorial en C# puro (WinAnsiEncoding + WrapText)
    │   │   ├── EmailService.cs                        # Envío SMTP con adjuntos XML/PDF post-commit; tolerante a fallos y sin SMTP (nunca lanza 500)
    │   │   └── TimbradoService.cs                     # Generación de UUID v4 en mayúsculas para facturas/complementos y cancelación simulada
    │   ├── Controllers/
    │   │   ├── BaseController.cs                      # UsuarioActualId() desde claims JWT y RegistrarBitacora() con FechaEvento = TiempoMx.Ahora()
    │   │   ├── HealthController.cs                    # GET /api/health público (CanConnectAsync + hora CDMX)
    │   │   ├── AuthController.cs                      # POST /api/auth/login (BCrypt + migración transparente + JWT 8h + auditoría)
    │   │   ├── TableroController.cs                   # GET /api/tablero (KPIs acumulados globales vigentes + tabla filtrable por estado)
    │   │   ├── FacturasController.cs                  # Listar, Emitir (transacción + folio atómico + PPD/PUE + correo opcional), DescargarXml, DescargarPdf, RegistrarPago, Cancelar
    │   │   ├── ClientesController.cs                  # Listar y Crear clientes (RFC SAT, CP 5 dígitos, régimen 3 dígitos, correo único y no perteneciente a usuarios internos)
    │   │   ├── ProductosController.cs                 # Listar y Crear productos (Clave SAT 6-8 dígitos, ClaveUnidad 2-5 alfanum, IVA 0-100%)
    │   │   ├── SeriesController.cs                    # Listar series activas de ingreso ('I') con SiguienteFolio = FolioActual + 1
    │   │   ├── UsuariosController.cs                  # Listar, Crear (BCrypt + contraseña fuerte) y CambiarEstado (activar/suspender sin auto-suspensión)
    │   │   └── BitacoraController.cs                  # Listar últimos 200 eventos ordenados descendentemente por id_evento
    │   ├── Models/                                    # Entidades EF Core (Rol, Usuario, EmpresaEmisora, Cliente, Producto, Serie, Factura, DetalleFactura, Pago, BitacoraAuditoria)
    │   └── DTOs/                                      # Records de entrada/salida (LoginDtos, TableroDtos, FacturaDtos, CatalogoDtos, UsuarioDtos)
    └── FacturPro.Tests/
        ├── FacturPro.Tests.csproj                     # Proyecto xUnit (.NET 8) referenciando FacturPro.Api
        └── FacturProUnitTests.cs                      # 9 pruebas unitarias automatizadas
```

---

## 2. Esquema Relacional (11 Tablas) y Relación con Backend / Frontend

Todas las tablas residen en `facturpro_db` (`ENGINE=InnoDB`, `utf8mb4_unicode_ci`):

| # | Tabla SQL | PK / Restricciones clave | Modelo EF Core | DTO(s) asociados | Uso en Frontend (`state`) |
|---|---|---|---|---|---|
| 1 | `roles` | `id_rol` PK, `nombre` UNIQUE (`Administrador`, `Facturista`, `Consulta`) | `Rol` | Incluido como `string Rol` en `UsuarioSesion` y `UsuarioDto` | `state.currentUser.role`, permisos `VIEW_PERMISSIONS` y `[data-roles]` |
| 2 | `usuarios` | `id_usuario` PK, `id_rol` FK, `email` UNIQUE | `Usuario` (`PasswordHash` lleva `[JsonIgnore]`) | `LoginRequest`, `LoginResponse`, `UsuarioRequest`, `UsuarioDto` | `state.users` (tabla Usuarios y Bitácora) |
| 3 | `empresa_emisora` | `id_empresa` PK, `rfc` UNIQUE (`FPR260101AB0`) | `EmpresaEmisora` | Usado internamente por `ComprobanteDocumentService` | Nodo `cfdi:Emisor` del XML y tarjeta Emisor del PDF |
| 4 | `clientes` | `id_cliente` PK, `rfc` UNIQUE, `email` UNIQUE | `Cliente` | `ClienteRequest`, `ClienteDto` | `state.clients` (`#invClient` en Paso 1 y catálogo de clientes) |
| 5 | `impuestos` | `id_impuesto` PK, `tipo` ENUM(`TRASLADO`,`RETENCION`), `tasa >= 0` | Catálogo maestro en BD (referenciado por `productos_servicios.id_impuesto`) | Tasas aplicadas en `ConceptoRequest` / `ProductoDto` | Tasas de IVA y Retención en conceptos |
| 6 | `productos_servicios` | `id_producto` PK, `codigo_interno` UNIQUE NULL, `precio_unitario >= 0`, `tasa_iva >= 0` | `Producto` | `ProductoRequest`, `ProductoDto` | `state.products` (combobox `.concept-select` en Paso 2 y catálogo) |
| 7 | `series_folios` | `id_serie` PK, `uq_empresa_serie(id_empresa, serie)` | `Serie` | `SerieDto(Id, Serie, Descripcion, SiguienteFolio)` | `state.series` (`#invSerie` en Paso 1) |
| 8 | `facturas` | `id_factura` PK, `folio_completo` UNIQUE, `uuid_fiscal` UNIQUE, `uq_serie_folio(id_serie, folio)` | `Factura` | `EmitirFacturaRequest`, `EmitirFacturaResponse`, `FacturaListaDto`, `FacturaReporte` | `state.invoices` (Comprobantes) y `state.report` (Tablero) |
| 9 | `detalle_factura` | `id_detalle` PK, `id_factura` FK (`ON DELETE CASCADE`), `id_producto` FK | `DetalleFactura` | `ConceptoRequest` | `state.concepts` (Paso 2) y desglose en XML/PDF |
| 10 | `pagos` | `id_pago` PK, `id_factura` FK, `id_usuario` FK, `uuid_complemento` UNIQUE, `monto > 0` | `Pago` | `PagoRequest` | Modal `#paymentModal` (abonos parciales o liquidación) |
| 11 | `bitacora_auditoria` | `id_evento` PK (`BIGINT`), `id_usuario` FK, índice `idx_bitacora_fecha` | `BitacoraAuditoria` | `BitacoraDto` | `state.audit` (tabla Bitácora de auditoría) |

---

## 3. Catálogo Completo de Endpoints (15 Rutas / 18 Operaciones HTTP), RBAC y Cuentas Demo

### Matriz de Endpoints

| # | Método y Ruta | Controlador / Acción | Roles Autorizados | Reglas Clave de Negocio |
|---|---|---|---|---|
| 1 | `GET /api/health` | `HealthController.Verificar` | **Público** | Verifica `_db.Database.CanConnectAsync()` y retorna `200 OK` (o `503`) con `horaCdmx`. |
| 2 | `POST /api/auth/login` | `AuthController.Login` | **Público** | Verifica con `PasswordService.VerificarYMigrar`; si la cuenta está en texto plano, guarda hash BCrypt en ese mismo login. Emite JWT válido por 8 h. |
| 3 | `GET /api/tablero?estado=...` | `TableroController.Obtener` | `Administrador`, `Facturista`, `Consulta` | Calcula KPIs **acumulados globales** sobre todas las facturas con `Estado != "CANCELADA"` y devuelve la lista filtrada. |
| 4 | `GET /api/facturas` | `FacturasController.Listar` | `Administrador`, `Facturista`, `Consulta` | Lista todos los comprobantes ordenados por `FechaEmision` descendente. |
| 5 | `POST /api/facturas` | `FacturasController.Emitir` | `Administrador`, `Facturista` | Valida productos activos, reglas SAT (`PPD → 99`, `PUE ≠ 99`), calcula totales en servidor, incrementa `FolioActual` con `ExecuteUpdateAsync` dentro de transacción, timbra UUID y ejecuta `EmailService` después del `CommitAsync`. |
| 6 | `GET /api/facturas/{id}/xml` | `FacturasController.DescargarXml` | `Administrador`, `Facturista`, `Consulta` | Genera al vuelo `{FolioCompleto}.xml` CFDI 4.0 en UTF-8 con datos reales de BD. |
| 7 | `GET /api/facturas/{id}/pdf` | `FacturasController.DescargarPdf` | `Administrador`, `Facturista`, `Consulta` | Genera al vuelo `{FolioCompleto}.pdf` (PDF 1.4 vectorial en C# puro con acentos WinAnsi y `WrapText`). |
| 8 | `POST /api/facturas/{id}/pagos` | `FacturasController.RegistrarPago` | `Administrador`, `Facturista` | Valida `0 < monto <= saldo_pendiente` y que no esté `CANCELADA`/`PAGADA`; descuenta saldo y pasa a `PAGADA` si llega a `0.00`. |
| 9 | `POST /api/facturas/{id}/cancelar` | `FacturasController.Cancelar` | `Administrador`, `Facturista` | Rechaza si ya está `CANCELADA` o si existen registros en `pagos` (regla SAT: no cancelar con complementos activos). |
| 10 | `GET /api/clientes` | `ClientesController.Listar` | `Administrador`, `Facturista` | Lista clientes activos ordenados alfabéticamente. |
| 11 | `POST /api/clientes` | `ClientesController.Crear` | `Administrador`, `Facturista` | Valida RFC SAT (12-13), régimen (3 dígitos), CP (5 dígitos), RFC único (`409`) y correo único que **no coincida** con `usuarios.email`. |
| 12 | `GET /api/productos` | `ProductosController.Listar` | `Administrador`, `Facturista` | Lista productos activos ordenados por descripción. |
| 13 | `POST /api/productos` | `ProductosController.Crear` | `Administrador`, `Facturista` | Valida Clave SAT (`6–8` dígitos), ClaveUnidad (`2–5` alfanum), descripción (`3–200` chars), precio `>= 0` e IVA `0–100%`. |
| 14 | `GET /api/series` | `SeriesController.Listar` | `Administrador`, `Facturista` | Devuelve series activas con `TipoComprobante == "I"` y `SiguienteFolio = FolioActual + 1`. |
| 15 | `GET /api/usuarios` · `POST /api/usuarios` · `POST /api/usuarios/{id}/estado` · `GET /api/bitacora` | `UsuariosController` y `BitacoraController` | **Solo `Administrador`** | Alta con contraseña fuerte + BCrypt, suspensión/activación (prohíbe auto-suspender la sesión actual) y últimos 200 eventos de auditoría. |

### Cuentas Demo (`02_seed.sql` + Chips de Acceso Rápido en Login)
- **Administrador:** `admin@facturpro.mx` / `Admin123*`
- **Facturista:** `facturista@facturpro.mx` / `Fact123*`
- **Consulta:** `consulta@facturpro.mx` / `Cons123*`

---

## 4. Decisiones Técnicas e Invariantes que NO se deben romper

1. **NO reemplazar el motor PDF en C# puro por `QuestPDF` / `SkiaSharp` / `iText`:**
   - `ComprobanteDocumentService.GenerarPdf` genera binarios `%PDF-1.4` estándar en C# puro sin dependencias nativas externas. Esto evita fallos `DllNotFoundException: libSkiaSharp` o ausencia de `libfontconfig1` en contenedores Linux / Azure App Service y problemas de licenciamiento.
   - Si editas el diseño del PDF, conserva `/Encoding /WinAnsiEncoding` y `PdfDocumentBuilder.EncodeWinAnsi` (octales `\xxx` para `áéíóúÁÉÍÓÚñÑüÜ¡¿`) y `WrapText` para que nombres o descripciones largas jamás invadan las columnas numéricas.
2. **NO usar `DateTime.Now` ni `DateTime.UtcNow` para fechas de negocio/auditoría:**
   - Usa siempre `TiempoMx.Ahora()` (`America/Mexico_City` con fallback a `Central Standard Time (Mexico)` y `DateTimeKind.Unspecified`) al asignar `FechaEmision`, `CreadoEn`, `FechaPago` y `FechaEvento`. *(Única excepción legítima: `DateTime.UtcNow.AddHours(8)` para el claim estándar `exp` del token JWT en `AuthController`).*
3. **NO usar `:C2` ni `ToString("C")` directo sin cultura:**
   - En máquinas Linux con locale `es_ES` o contenedores sin ICU regional, `:C2` imprime euros (`€`) o `¤`. Usa siempre `MonedaMx.Formatear(monto)` (`$1,234.56 MXN`) o `MonedaMx.FormatearCorto(monto)`.
4. **KPIs del Tablero acumulados (sin filtro por mes calendario):**
   - `TableroController` calcula `Ventas totales`, `Cobranza`, `Pendiente` y `Timbrados` sobre **todas las facturas vigentes** (`Estado != "CANCELADA"`), evitando que al cambiar de mes (p. ej. 1 de diciembre) los indicadores caigan a `$0.00` frente a las facturas semilla o del mes previo.
5. **`EmailService` siempre fuera/después de la transacción y sin lanzar 500:**
   - En `FacturasController.Emitir`, el envío por correo ocurre **después** de `await transaccion.CommitAsync()`. Si `Smtp:Host` está vacío o el servidor SMTP falla, devuelve `200 OK` con `CorreoEnviado = false` y un mensaje informativo para el toast del frontend.
6. **Reglas del Paso 1 y Paso 2 en Facturación:**
   - En el Paso 1, `PPD` fuerza `FormaPago = "99"` y `PUE` prohíbe `"99"`, validado tanto en `frontend/app.js` como en `FacturasController.Emitir`.
   - En el Paso 2 (`#conceptsTable`), los productos se eligen mediante `<select class="concept-select">` poblado desde `state.products` (sin input de texto libre arbitrario), y la vista móvil apila el mismo DOM único usando CSS Grid en `@media (max-width: 767px)` dentro de `frontend/styles.css` (nunca duplicar inputs ni IDs).
7. **Conservación de `:ro,z` en `docker-compose.yml` y placeholders en `appsettings.json`:**
   - No elimines el sufijo `:ro,z` de los volúmenes `.sql` en `docker-compose.yml` (indispensable en distros Linux con SELinux activo como Fedora).
   - `backend/FacturPro.Api/appsettings.json` **jamás** debe contener contraseñas reales; solo placeholders.

---

## 5. Comandos Exactos para Levantar y Probar desde Cero en otra Laptop Linux

Ejecuta estos comandos en orden tras clonar el repositorio en otra máquina:

### 1. Crear `.env` y levantar MySQL 8.0 (Podman o Docker)
```bash
cd Programacion-web
cp .env.example .env
```

Asegúrate de definir en `.env` (sin espacios finales):
```env
MYSQL_ROOT_PASSWORD=root123
MYSQL_DATABASE=facturpro_db
MYSQL_USER=facturpro
MYSQL_PASSWORD=facturpro123
MYSQL_PORT=3306
```

Levanta el contenedor limpio:
```bash
# Con Podman:
podman compose down -v && podman compose up -d
podman compose ps

# O con Docker:
docker compose down -v && docker compose up -d
docker compose ps
```
*(Espera ~25 s hasta que `facturpro_db` muestre `(healthy)`).*

### 2. Configurar `dotnet user-secrets` en el Backend
```bash
cd backend/FacturPro.Api

dotnet user-secrets set "ConnectionStrings:FacturPro" "Server=127.0.0.1;Port=3306;Database=facturpro_db;User=facturpro;Password=facturpro123;CharSet=utf8mb4"
dotnet user-secrets set "Jwt:Key" "clave_jwt_local_segura_de_minimo_32_caracteres_2026"
dotnet user-secrets list
```

### 3. Compilar y ejecutar las 9 pruebas unitarias (`xUnit`)
```bash
cd ../..
dotnet test backend/FacturPro.sln
```
*(Debe reportar: `Failed: 0, Passed: 9, Skipped: 0`).*

### 4. Iniciar la API Backend (evitando el límite `inotify` de Linux)
```bash
cd backend/FacturPro.Api
DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false dotnet run --launch-profile http
```

En otra terminal puedes verificar de inmediato el healthcheck y hora CDMX:
```bash
curl http://localhost:5219/api/health
```

### 5. Iniciar el servidor estático del Frontend
En una nueva terminal desde la raíz del repositorio:
```bash
cd frontend
python3 -m http.server 5500
```

Abre **`http://127.0.0.1:5500`** en el navegador. Para preparar el despliegue en Azure App Service, basta con actualizar la constante `PROD_API_URL` en la línea 4 de `frontend/app.js` con el dominio `https://<tu-app>.azurewebsites.net/api` y configurar las variables `ConnectionStrings__FacturPro` y `Jwt__Key` en Azure.
