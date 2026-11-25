# FacturPro Web

Sistema Web de Facturación diseñado para gestionar el ciclo completo de emisión de facturas, administración de catálogos, registro de pagos y trazabilidad de operaciones.

## Estado actual del proyecto

El proyecto ya cuenta con las tres capas funcionando e integradas en local:

- **Base de datos relacional (`database/`):** MySQL 8.0 en contenedores (11 tablas, índices, datos semilla iniciales y healthcheck).
- **Backend API REST (`backend/FacturPro.Api/`):** ASP.NET Core (.NET 8) conectado a MySQL mediante Entity Framework Core (Pomelo), con autenticación JWT por roles, transacciones para emisión/pagos, bitácora de auditoría, CORS habilitado y Swagger UI. *(Timbrado simulado en `TimbradoService` y contraseñas temporales en texto plano pendientes de migrar a BCrypt.)*
- **Frontend (`frontend/`):** Aplicación web en HTML5, Tailwind CSS y JavaScript conectada a la API (`http://localhost:5219/api`) con vistas por rol, flujo de facturación en 3 pasos, catálogos, registro de pagos y bitácora de auditoría.

## Estructura del repositorio

```text
.
├── frontend/                   # Aplicación web (index.html, app.js, styles.css)
├── backend/
│   ├── FacturPro.Api/          # API REST en ASP.NET Core (.NET 8)
│   └── README.md               # Guía detallada de configuración, endpoints y troubleshooting del backend
├── database/
│   ├── 01_schema.sql           # Esquema relacional (11 tablas e índices)
│   ├── 02_seed.sql             # Datos iniciales y usuarios de prueba
│   ├── backups/                # Respaldos locales .sql (ignorados por Git)
│   └── README.md               # Guía detallada de MySQL, mapeo y solución de errores de BD
├── docs/                       # Documentación técnica y diagrama ER
├── .env.example                # Plantilla de variables de entorno para MySQL 8.0
├── .gitignore                  # Exclusiones de control de versiones
├── docker-compose.yml          # Orquestación local del servicio MySQL 8.0
└── README.md                   # Documentación principal del proyecto
```

---

## Requisitos

- **Docker Desktop** (o **Podman** en Linux / **Colima** en macOS)
- **SDK de .NET 8** — verificar con `dotnet --version` (debe ser `8.x`)
- **Python 3** (para servir los archivos estáticos del frontend, o la extensión Live Server de VS Code)
- **Git**

---

## Cómo levantar el proyecto completo (en orden)

> Para detalles avanzados y errores frecuentes de cada capa, consulta [`database/README.md`](database/README.md) y [`backend/README.md`](backend/README.md).

### Paso 1. Ubicarse en la rama con el backend actualizado

*(Mientras el backend siga en la rama `feature` antes de integrarse a `develop`/`main`:)*

```bash
git fetch origin
git checkout feature
git pull
```

### Paso 2. Crear y configurar `.env` (en la raíz del proyecto)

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
- Si ya tienes otro MySQL usando el puerto `3306`, cambia a `MYSQL_PORT=3307`.

### Paso 3. Levantar la Base de Datos (desde la raíz del proyecto)

- **Primera vez** (o si cambiaste `.env` / los scripts `.sql` y necesitas reinicializar el volumen):
  ```bash
  # Con Docker
  docker compose down -v && docker compose up -d

  # Con Podman
  podman compose down -v && podman compose up -d
  ```
- **Arranque normal diario** (conservando tus datos existentes):
  ```bash
  # Con Docker
  docker compose up -d

  # Con Podman
  podman compose up -d
  ```

Espera ~25–30 segundos y verifica que `facturpro_db` muestre estado **`(healthy)`**:

```bash
docker compose ps
# o:
podman compose ps
```

### Paso 4. Configurar los secretos del Backend (solo la primera vez o si cambias `.env`)

Las credenciales del backend **no van en `appsettings.json`**; se guardan localmente fuera de Git con `dotnet user-secrets`. Usa el **mismo puerto, usuario y contraseña** de tu `.env`:

```bash
cd backend/FacturPro.Api

dotnet user-secrets set "ConnectionStrings:FacturPro" "Server=127.0.0.1;Port=3306;Database=facturpro_db;User=facturpro;Password=facturpro123"

dotnet user-secrets set "Jwt:Key" "una_clave_cualquiera_de_al_menos_32_caracteres_123"

# Verificar que quedaron guardados
dotnet user-secrets list
```

### Paso 5. Levantar el Backend (en `backend/FacturPro.Api`)

```bash
cd backend/FacturPro.Api
dotnet run --launch-profile http
```

- Verifica que responde abriendo **`http://localhost:5219/swagger`**. *(Es normal que `http://localhost:5219/` devuelva `404` porque no hay ruta raíz.)*
- **Nota para Linux (`inotify`):** si `dotnet run` compila y se cierra con `The configured user limit (128) on the number of inotify instances has been reached`, arráncalo con `DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false dotnet run --launch-profile http` o sube el límite de forma permanente (ver [`backend/README.md`](backend/README.md#6-solución-a-problemas-comunes)).

### Paso 6. Levantar el Frontend (en otra terminal, desde `frontend/`)

```bash
cd frontend
python3 -m http.server 5500
# En Windows suele ser: python -m http.server 5500
```

Abre **`http://127.0.0.1:5500`** en el navegador *(también funciona con la extensión Live Server de VS Code)*.

---

## Usuarios de prueba

| Rol | Correo | Contraseña |
|---|---|---|
| Administrador | `admin@facturpro.mx` | `Admin123*` |
| Facturista | `facturista@facturpro.mx` | `Fact123*` |
| Consulta | `consulta@facturpro.mx` | `Cons123*` |

---

## Cómo apagar todo correctamente (antes de cerrar el IDE)

Sigue este orden para cerrar los servicios limpiamente y evitar puertos bloqueados o procesos huérfanos:

1. **Detener el Frontend:** en la terminal de `python3 -m http.server 5500`, presiona **`Ctrl + C`**.
2. **Detener el Backend:** en la terminal de `dotnet run --launch-profile http`, presiona **`Ctrl + C`**.
3. **Detener la Base de Datos** (desde la **raíz del proyecto**):
   ```bash
   # Con Docker (sin -v para conservar los datos)
   docker compose down

   # Con Podman (sin -v para conservar los datos)
   podman compose down
   ```
   > **Ojo:** no agregues `-v` en el apagado normal porque `-v` borra el volumen `mysql_data` y reinicia la base de datos desde cero.
4. **Verificación opcional:** ejecuta `docker ps` o `podman ps` para confirmar que `facturpro_db` ya no está activo. Después ya puedes cerrar tu IDE normalmente.

---

## Flujo de ramas Git

El repositorio sigue una estrategia de ramificación basada en:

- `main`: rama de producción con código estable y listo para despliegue.
- `develop`: rama de integración donde convergen las funcionalidades completadas antes de pasar a `main`.
- `feature/*`: ramas de trabajo creadas a partir de `develop` para desarrollar nuevas funcionalidades o tareas específicas (por ejemplo, `feature/api-facturas`, `feature/esquema-bd`).

Flujo recomendado para cada nueva tarea:

```bash
git checkout develop
git pull origin develop
git checkout -b feature/nombre-descriptivo
```

Al finalizar y probar los cambios, se abre un Pull Request hacia `develop`.
