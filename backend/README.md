# Guía Técnica del Backend (`FacturPro.Api` y `FacturPro.Tests`)

API REST construida con **ASP.NET Core (.NET 8)**, **Entity Framework Core + Pomelo MySQL (`utf8mb4`)**, autenticación **JWT RBAC**, cifrado **BCrypt**, generación nativa de **XML CFDI 4.0 y PDF 1.4**, envío **SMTP tolerante a fallos**, contenedor Docker multi-stage y suite de pruebas **xUnit**.

---

## 1. Estructura del Backend (`backend/`)

| Ruta | Propósito |
|---|---|
| `FacturPro.sln` | Solución .NET que agrupa `FacturPro.Api` y `FacturPro.Tests`. |
| `FacturPro.Api/Program.cs` | Configuración global de cultura `es-MX`, normalización `CharSet=utf8mb4` en MySQL, registro de servicios DI, JWT, CORS, `InvalidModelStateResponseFactory` en español y Swagger (`Development`). |
| `FacturPro.Api/Dockerfile` | Imagen Docker multi-stage (`sdk:8.0` → `aspnet:8.0`) expuesta en puerto `8080` con `TZ=America/Mexico_City` y usuario sin privilegios (`app`), lista para Azure App Service. |
| `FacturPro.Api/appsettings.json` | Configuración base versionada en Git (**contiene únicamente placeholders; nunca guardar credenciales reales aquí**). |
| `FacturPro.Api/Utils/TiempoMx.cs` | `TiempoMx.Ahora()` (hora oficial `America/Mexico_City` con fallback Windows `Central Standard Time (Mexico)`) y `MonedaMx.Formatear()` (`$1,234.56 MXN` con cultura `es-MX`). |
| `FacturPro.Api/Services/CalculadoraFiscalService.cs` | Cálculo fiscal de partidas (subtotal, tope de descuento, IVA, retenciones, total, saldo inicial `PUE`/`PPD`) y validación/liquidación de abonos. |
| `FacturPro.Api/Services/PasswordService.cs` | Hash y verificación con `BCrypt.Net-Next` (`WorkFactor = 11`), migración transparente desde texto plano del seed y validación de contraseña segura. |
| `FacturPro.Api/Services/ComprobanteDocumentService.cs` | Construcción de XML estándar CFDI 4.0 (`XDocument` UTF-8) y generador vectorial en C# puro de PDF 1.4 (`/WinAnsiEncoding` para acentos/`ñ` y `WrapText` multilínea dinámico sin traslapes). |
| `FacturPro.Api/Services/EmailService.cs` | Envío SMTP configurable con adjuntos `.xml` y `.pdf` post-commit; si no hay SMTP configurado o falla la red, responde limpio sin arrojar HTTP 500. |
| `FacturPro.Api/Services/TimbradoService.cs` | Emisión de UUID fiscal RFC 4122 en mayúsculas para facturas y complementos de pago, y cancelación simulada. |
| `FacturPro.Api/Controllers/` | Controladores REST (`Auth`, `Health`, `Tablero`, `Facturas`, `Clientes`, `Productos`, `Series`, `Usuarios`, `Bitacora` y `BaseController`). |
| `FacturPro.Api/Data/AppDbContext.cs` | Contexto EF Core mapeado a las tablas de `facturpro_db`. |
| `FacturPro.Api/Models/` y `DTOs/` | Entidades relacionales (`[JsonIgnore]` en `Usuario.PasswordHash`) y contratos inmutables `record`. |
| `FacturPro.Tests/` | Proyecto de pruebas unitarias xUnit (9 pruebas cubriendo cálculos fiscales, abonos, UUID, BCrypt/migración, XML/PDF con acentos, moneda/hora CDMX y correo único/no interno en clientes). |

---

## 2. Configuración local con `dotnet user-secrets`

`appsettings.json` mantiene únicamente valores placeholder. Para desarrollo local se utiliza **User Secrets** (almacenado fuera del repositorio en `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json` o `%APPDATA%\Microsoft\UserSecrets\...`):

```bash
cd backend/FacturPro.Api

dotnet user-secrets set "ConnectionStrings:FacturPro" "Server=127.0.0.1;Port=3306;Database=facturpro_db;User=TU_USUARIO;Password=TU_PASSWORD;CharSet=utf8mb4"

dotnet user-secrets set "Jwt:Key" "una_clave_secreta_segura_de_al_menos_32_caracteres_2026"
```

### Configuración opcional de correo SMTP
Si deseas que el checkbox *"Enviar automáticamente XML y PDF certificados al correo"* realice la entrega real por SMTP (en lugar del aviso seguro de SMTP pendiente):

```bash
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:Port" "587"
dotnet user-secrets set "Smtp:User" "tu_cuenta@gmail.com"
dotnet user-secrets set "Smtp:Password" "tu_contraseña_de_aplicacion"
dotnet user-secrets set "Smtp:From" "tu_cuenta@gmail.com"
dotnet user-secrets set "Smtp:EnableSsl" "true"
```

En **Azure App Service**, estas mismas claves se definen en *Environment Variables* usando doble guion bajo (`ConnectionStrings__FacturPro`, `Jwt__Key`, `Smtp__Host`, etc.).

---

## 3. Ejecución de la API, Pruebas y Contenedor Docker

### Ejecutar pruebas unitarias (`xUnit`)
Desde la raíz del repositorio:

```bash
dotnet test backend/FacturPro.sln
```

### Levantar la API en desarrollo
Desde `backend/FacturPro.Api`:

```bash
dotnet run --launch-profile http
# En Linux si aparece límite de inotify:
DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false dotnet run --launch-profile http
```

- API base: **`http://localhost:5219/api`**
- Healthcheck público: **`http://localhost:5219/api/health`**
- Swagger UI (`Development`): **`http://localhost:5219/swagger`**

### Construir imagen Docker para producción (puerto `8080`)
Desde `backend/FacturPro.Api`:

```bash
docker build -t facturpro-api:latest .
```

---

## 4. Mapa completo de Endpoints REST (15 rutas)

| # | Controlador | Ruta | Método(s) | Roles permitidos | Descripción |
|---|---|---|---|---|---|
| 1 | `HealthController` | `/api/health` | `GET` | Público (`AllowAnonymous`) | Verifica `CanConnectAsync()` en MySQL y devuelve hora oficial CDMX (`200` / `503`). |
| 2 | `AuthController` | `/api/auth/login` | `POST` | Público | Autentica con BCrypt (migra texto plano del seed automáticamente) y emite JWT (8 h). |
| 3 | `TableroController` | `/api/tablero` | `GET` | `Administrador`, `Facturista`, `Consulta` | KPIs acumulados globales de comprobantes vigentes y listado filtrable (`?estado=...`). |
| 4 | `FacturasController` | `/api/facturas` | `GET` | `Administrador`, `Facturista`, `Consulta` | Lista comprobantes ordenados por fecha de emisión descendente. |
| 5 | `FacturasController` | `/api/facturas` | `POST` | `Administrador`, `Facturista` | Valida reglas SAT (`PPD→99`, `PUE≠99`), calcula impuestos, asigna folio en transacción, timbra y envía correo opcional. |
| 6 | `FacturasController` | `/api/facturas/{id}/xml` | `GET` | `Administrador`, `Facturista`, `Consulta` | Genera y descarga el archivo `.xml` estándar CFDI 4.0 en UTF-8. |
| 7 | `FacturasController` | `/api/facturas/{id}/pdf` | `GET` | `Administrador`, `Facturista`, `Consulta` | Genera y descarga la representación impresa `.pdf` vectorial con desglose completo. |
| 8 | `FacturasController` | `/api/facturas/{id}/pagos` | `POST` | `Administrador`, `Facturista` | Registra abono parcial o liquidación total en transacción y timbra complemento. |
| 9 | `FacturasController` | `/api/facturas/{id}/cancelar` | `POST` | `Administrador`, `Facturista` | Cancela comprobante sin abonos previos con motivo SAT `02`. |
| 10 | `ClientesController` | `/api/clientes` | `GET` | `Administrador`, `Facturista` | Lista clientes fiscales activos ordenados por razón social. |
| 11 | `ClientesController` | `/api/clientes` | `POST` | `Administrador`, `Facturista` | Registra cliente validando RFC único, CP 5 dígitos, régimen 3 dígitos y correo único/no interno. |
| 12 | `ProductosController` | `/api/productos` | `GET` | `Administrador`, `Facturista` | Lista productos y servicios activos del catálogo. |
| 13 | `ProductosController` | `/api/productos` | `POST` | `Administrador`, `Facturista` | Da de alta producto validando clave SAT numérica, clave unidad e IVA `0–100%`. |
| 14 | `SeriesController` | `/api/series` | `GET` | `Administrador`, `Facturista` | Lista series activas de tipo Ingreso (`I`) con su siguiente folio calculado. |
| 15 | `UsuariosController` / `BitacoraController` | `/api/usuarios`, `/api/usuarios/{id}/estado`, `/api/bitacora` | `GET`, `POST` | `Administrador` | Alta de usuarios con contraseña segura + BCrypt, activación/suspensión y últimos 200 eventos de auditoría. |

---

## 5. Seguridad de contraseñas y usuarios demo

| Rol | Correo | Contraseña inicial |
|---|---|---|
| Administrador | `admin@facturpro.mx` | `Admin123*` |
| Facturista | `facturista@facturpro.mx` | `Fact123*` |
| Consulta | `consulta@facturpro.mx` | `Cons123*` |

- `UsuariosController` almacena siempre contraseñas nuevas utilizando `BCrypt.Net.BCrypt.HashPassword(..., workFactor: 11)` y exige mínimo 8 caracteres con mayúscula, minúscula, número y símbolo.
- `AuthController` detecta si una cuenta proveniente de `02_seed.sql` aún tiene texto plano y la actualiza de forma transparente a hash BCrypt durante su primer login exitoso.
- `Usuario.PasswordHash` cuenta con `[JsonIgnore]` y ningún DTO expone el hash.

---

## 6. Solución a problemas comunes

- **`Access denied for user 'USUARIO'` (HTTP 500 o `/api/health` en `503`):** faltó configurar `dotnet user-secrets` (Sección 2) o reiniciar `dotnet run` tras configurarlos.
- **`The configured user limit (128) on the number of inotify instances has been reached` (Linux):** inicia con `DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false dotnet run --launch-profile http` o incrementa `fs.inotify.max_user_instances=512` en `/etc/sysctl.d/99-inotify.conf`.
- **Acentos corruptos o faltan partidas en facturas semilla de un volumen antiguo:** recrea el volumen de MySQL desde la raíz con `docker compose down -v && docker compose up -d` (o `podman compose down -v && podman compose up -d`).
