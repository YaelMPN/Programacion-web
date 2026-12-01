# FacturPro Web

Sistema Web de Facturación Electrónica **CFDI 4.0** diseñado para gestionar el ciclo completo de emisión de comprobantes fiscales, administración de catálogos SAT, registro de complementos de pago, descarga de XML/PDF y auditoría de operaciones.

## Estado actual del proyecto

Las tres capas del sistema y su suite de pruebas automatizadas se encuentran integradas y listas para operación local y despliegue en la nube (Azure App Service):

- **Base de datos relacional (`database/`):** MySQL 8.0 en contenedor con soporte completo UTF-8 (`SET NAMES utf8mb4` y `--character-set-server=utf8mb4`), zona horaria `TZ=America/Mexico_City`, montajes `:ro,z` compatibles con SELinux, 11 tablas relacionales, partidas semilla en `detalle_factura` y healthcheck integrado.
- **Backend API REST (`backend/FacturPro.Api/` y `backend/FacturPro.Tests/`):** ASP.NET Core (.NET 8) + Entity Framework Core (Pomelo MySQL `utf8mb4`) con autenticación JWT por roles (`Administrador`, `Facturista`, `Consulta`), cifrado de contraseñas con **BCrypt** (`BCrypt.Net-Next`, con migración transparente automática de cuentas semilla al iniciar sesión), endpoint público `GET /api/health`, centralización horaria `TiempoMx` (`America/Mexico_City`) y monetaria `MonedaMx` (`es-MX`, `$1,234.56 MXN`), generación y descarga real de **XML CFDI 4.0** y **PDF 1.4 vectorial** (`ComprobanteDocumentService`), envío de correo SMTP tolerante a fallos (`EmailService`), `Dockerfile` multi-stage (puerto `8080`) y suite de pruebas unitarias **xUnit** (`dotnet test`).
- **Frontend SPA (`frontend/`):** Aplicación web responsiva en HTML5, Tailwind CSS y Vanilla JavaScript con `API_URL` dinámico (entorno local vs. `PROD_API_URL` para Azure), validaciones inline en tiempo real (`input` / `blur`), selector de productos del catálogo en el Paso 2 de facturación, regla fiscal SAT `PPD → 99` / `PUE ≠ 99`, menú hamburguesa deslizable en móvil (`< 1024 px`), tablas adaptativas tipo tarjeta en pantallas pequeñas (`< 768 px`) y descarga autenticada de XML y PDF.

## Estructura del repositorio

```text
.
├── frontend/                       # SPA responsiva (index.html, app.js, styles.css)
├── backend/
│   ├── FacturPro.Api/              # API REST en ASP.NET Core (.NET 8) + Dockerfile
│   ├── FacturPro.Tests/            # Suite de pruebas unitarias con xUnit (.NET 8)
│   ├── FacturPro.sln               # Solución .NET (API + Tests)
│   └── README.md                   # Guía técnica detallada de endpoints, secretos y pruebas
├── database/
│   ├── 01_schema.sql               # Esquema relacional MySQL 8.0 (11 tablas e índices, utf8mb4)
│   ├── 02_seed.sql                 # Datos semilla iniciales, partidas y cuentas demo
│   ├── backups/                    # Respaldos locales .sql (ignorados por Git)
│   └── README.md                   # Guía técnica de MySQL, mapeo y solución de errores
├── docs/
│   ├── diagrama_er.png             # Diagrama Entidad-Relación
│   └── HANDOFF_ANTIGRAVITY.md      # Documento técnico exhaustivo de traspaso y arquitectura
├── .env.example                    # Plantilla de variables de entorno para MySQL 8.0
├── .gitignore                      # Exclusiones de control de versiones
├── docker-compose.yml              # Orquestación local MySQL 8.0 (utf8mb4 + America/Mexico_City)
└── README.md                       # Documentación principal del proyecto
```

---

## Requisitos

- **Docker Desktop** (o **Podman** en Linux / **Colima** en macOS)
- **SDK de .NET 8** — verificar con `dotnet --version` (debe mostrar `8.x`)
- **Python 3** (para servir los archivos estáticos del frontend, o Live Server de VS Code)
- **Git**

---

## Cómo levantar el proyecto completo (en orden)

> Para detalles avanzados de configuración, variables SMTP y diagnóstico de errores, consulta [`database/README.md`](database/README.md), [`backend/README.md`](backend/README.md) y [`docs/HANDOFF_ANTIGRAVITY.md`](docs/HANDOFF_ANTIGRAVITY.md).

### Paso 1. Crear y configurar `.env` (en la raíz del proyecto)

```bash
# Linux / macOS
cp .env.example .env

# Windows (CMD)
copy .env.example .env
```

Edita `.env` con tus credenciales locales (sin dejar espacios al final de cada línea):

```env
MYSQL_ROOT_PASSWORD=root123
MYSQL_DATABASE=facturpro_db
MYSQL_USER=facturpro
MYSQL_PASSWORD=facturpro123
MYSQL_PORT=3306
```

- `MYSQL_DATABASE` debe mantenerse como `facturpro_db`.
- Si el puerto `3306` ya está ocupado en tu equipo, cámbialo por ejemplo a `MYSQL_PORT=3307`.

### Paso 2. Levantar la Base de Datos (desde la raíz del proyecto)

- **Primera vez** (o si cambiaste `.env` / los scripts `.sql` y necesitas reinicializar el volumen):
  ```bash
  # Con Docker
  docker compose down -v && docker compose up -d

  # Con Podman
  podman compose down -v && podman compose up -d
  ```
- **Arranque diario normal** (conservando tus datos existentes):
  ```bash
  docker compose up -d
  # o:
  podman compose up -d
  ```

Espera ~25 segundos y verifica que `facturpro_db` muestre estado **`(healthy)`**:

```bash
docker compose ps
# o:
podman compose ps
```

### Paso 3. Configurar secretos del Backend (`dotnet user-secrets`)

Las credenciales reales **nunca se guardan en `appsettings.json`** (que contiene únicamente placeholders). Configúralas localmente con los mismos datos de tu `.env`:

```bash
cd backend/FacturPro.Api

dotnet user-secrets set "ConnectionStrings:FacturPro" "Server=127.0.0.1;Port=3306;Database=facturpro_db;User=facturpro;Password=facturpro123;CharSet=utf8mb4"

dotnet user-secrets set "Jwt:Key" "una_clave_secreta_segura_de_al_menos_32_caracteres_2026"

# (Opcional) Configurar SMTP si deseas entrega real por correo electrónico:
# dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
# dotnet user-secrets set "Smtp:Port" "587"
# dotnet user-secrets set "Smtp:User" "tu_correo@dominio.com"
# dotnet user-secrets set "Smtp:Password" "tu_app_password"
# dotnet user-secrets set "Smtp:From" "tu_correo@dominio.com"

dotnet user-secrets list
```

### Paso 4. Ejecutar pruebas unitarias y levantar el Backend

Desde la raíz del proyecto puedes verificar las pruebas unitarias con:

```bash
dotnet test backend/FacturPro.sln
```

Luego levanta la API desde `backend/FacturPro.Api`:

```bash
cd backend/FacturPro.Api
dotnet run --launch-profile http
```

- **Nota para Linux (`inotify`):** si el sistema alcanza el límite de observadores de archivos (`inotify`), ejecútalo con:
  ```bash
  DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false dotnet run --launch-profile http
  ```
- Verifica el estado de salud y conexión a BD en **`http://localhost:5219/api/health`** y la documentación interactiva en **`http://localhost:5219/swagger`**.

### Paso 5. Levantar el Frontend (en otra terminal, desde `frontend/`)

```bash
cd frontend
python3 -m http.server 5500
# En Windows suele ser: python -m http.server 5500
```

Abre **`http://127.0.0.1:5500`** o **`http://localhost:5500`** en el navegador.

---

## Cuentas de demostración

Al iniciar sesión por primera vez con cualquiera de las cuentas semilla, `AuthController` migra automáticamente su contraseña en base de datos a un hash seguro **BCrypt**:

| Rol | Correo | Contraseña | Alcance |
|---|---|---|---|
| **Administrador** | `admin@facturpro.mx` | `Admin123*` | Acceso completo: tablero, facturación, pagos, catálogos, usuarios y bitácora |
| **Facturista** | `facturista@facturpro.mx` | `Fact123*` | Operación fiscal: tablero, emisión CFDI, XML/PDF, abonos, cancelación y catálogos |
| **Consulta** | `consulta@facturpro.mx` | `Cons123*` | Solo lectura: tablero, exportación CSV/impresión y descarga de XML/PDF |

---

## Cómo apagar los servicios correctamente

1. **Frontend:** presiona **`Ctrl + C`** en la terminal de `python3 -m http.server 5500`.
2. **Backend:** presiona **`Ctrl + C`** en la terminal de `dotnet run`.
3. **Base de datos** (desde la raíz del proyecto, **sin `-v`** para conservar tus datos):
   ```bash
   docker compose down
   # o:
   podman compose down
   ```

---

## Flujo de ramas Git

- `main`: rama principal estable lista para despliegue en producción (Azure App Service).
- `develop`: rama de integración previa a `main`.
- `feature/*`: ramas de trabajo para nuevas funcionalidades o mejoras puntuales.
