# Guía Técnica del Backend (`FacturPro.Api`)

API REST construida con **ASP.NET Core (.NET 8)**, **Entity Framework Core + Pomelo MySQL**, autenticación **JWT por roles** y documentación interactiva con **Swagger**.

---

## 1. Estructura del proyecto (`backend/FacturPro.Api/`)

| Ruta | Propósito |
|---|---|
| `Program.cs` | Punto de entrada: registra `AppDbContext` (MySQL), `TimbradoService`, autenticación JWT, CORS, controladores y Swagger (solo en `Development`). |
| `FacturPro.Api.csproj` | Definición del proyecto (.NET 8), paquetes NuGet (`Pomelo.EntityFrameworkCore.MySql`, `JwtBearer`, `Swashbuckle`, `BCrypt.Net-Next`) y `<UserSecretsId>`. |
| `appsettings.json` | Configuración base versionada en Git (**solo placeholders; nunca colocar credenciales reales aquí**). |
| `appsettings.Development.json` | Sobrescrituras de logging para desarrollo (también versionado en Git; no guardar secretos aquí). |
| `Properties/launchSettings.json` | Perfiles locales de ejecución (`http` en `http://localhost:5219` y `https` en `https://localhost:7244;http://localhost:5219`) con `launchUrl: "swagger"` y `ASPNETCORE_ENVIRONMENT=Development`. |
| `Controllers/` | Endpoints REST agrupados por recurso (`Auth`, `Bitacora`, `Clientes`, `Facturas`, `Productos`, `Series`, `Tablero`, `Usuarios`) y `BaseController` para registrar en bitácora. |
| `Data/AppDbContext.cs` | Contexto de Entity Framework Core mapeado a las tablas de `facturpro_db`. |
| `DTOs/` | Contratos de entrada y salida JSON (`LoginDtos`, `FacturaDtos`, `CatalogoDtos`, `TableroDtos`, `UsuarioDtos`). |
| `Models/` | Entidades mapeadas a la base de datos MySQL. |
| `Services/TimbradoService.cs` | Servicio de timbrado/cancelación **simulado** (genera UUIDs de prueba; punto único a reemplazar al integrar un PAC real). |

---

## 2. Requisitos previos

- **SDK de .NET 8** — verificar con:
  ```bash
  dotnet --version
  ```
  *(Debe mostrar una versión `8.x`.)*
- **Base de datos MySQL 8.0 activa** (`facturpro_db` en estado `(healthy)`). Si aún no está levantada, sigue [`../database/README.md`](../database/README.md) o la guía principal en [`../README.md`](../README.md).

---

## 3. Configuración local con `dotnet user-secrets`

La cadena de conexión a MySQL y la clave JWT **no se suben a Git**. En desarrollo local se administran con **User Secrets** de .NET.

### ¿Cómo funciona `dotnet user-secrets`?
- El proyecto define un identificador `<UserSecretsId>` en `FacturPro.Api.csproj`.
- Cuando ejecutas `dotnet user-secrets set ...`, .NET guarda los valores **fuera del repositorio**, en tu perfil de usuario:
  - **Linux / macOS:** `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`
  - **Windows:** `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`
- Al correr en entorno `Development`, ASP.NET Core carga automáticamente ese archivo con **mayor prioridad** que `appsettings.json`, sobrescribiendo los placeholders sin tocar archivos versionados por Git.
- **Importante:** ese archivo local se guarda en **texto plano** en tu equipo (no está cifrado). Está diseñado únicamente para desarrollo local; en producción se usan variables de entorno o un gestor de secretos.

### Configurar los secretos (una sola vez por máquina o al cambiar `.env`)

Desde la carpeta `backend/FacturPro.Api`, usa exactamente el **mismo puerto, usuario y contraseña** que pusiste en tu archivo `.env` de la raíz:

```bash
cd backend/FacturPro.Api

dotnet user-secrets set "ConnectionStrings:FacturPro" "Server=127.0.0.1;Port=3306;Database=facturpro_db;User=TU_USUARIO;Password=TU_PASSWORD"

dotnet user-secrets set "Jwt:Key" "una_clave_secreta_de_al_menos_32_caracteres_123"
```

Verifica que quedaron guardados:

```bash
dotnet user-secrets list
```

> **Nota:** No edites `appsettings.json` con tus credenciales locales. Si ya lo modificaste por error, restaura el original con:
> ```bash
> git checkout -- backend/FacturPro.Api/appsettings.json
> ```

---

## 4. Ejecutar y detener la API

Desde `backend/FacturPro.Api`:

```bash
dotnet run --launch-profile http
```

- La API escuchará en **`http://localhost:5219`**.
- **Documentación Swagger:** abre **`http://localhost:5219/swagger`** en el navegador.
- **¿Por qué `http://localhost:5219/` devuelve HTTP 404?** Es normal: `Program.cs` no mapea ninguna ruta en `/` ni sirve archivos estáticos; la API expone únicamente `/swagger` (en `Development`) y las rutas bajo `/api/...`.
- **Reinicio obligatorio tras cambios de configuración:** `Program.cs` lee la cadena de conexión una sola vez al arrancar. Si modificas `user-secrets` o `appsettings.json`, detén la API (`Ctrl + C`) y vuelve a ejecutar `dotnet run --launch-profile http`.
- **Para detener la API:** presiona `Ctrl + C` en la terminal donde está corriendo.

---

## 5. Endpoints disponibles y pruebas

### Mapa de rutas

| Controlador | Ruta | Método | Roles permitidos |
|---|---|---|---|
| `AuthController` | `/api/auth/login` | `POST` | Público (sin token) |
| `TableroController` | `/api/tablero` *(opcional `?estado=...`)* | `GET` | `Administrador`, `Facturista`, `Consulta` |
| `FacturasController` | `/api/facturas` | `GET` | `Administrador`, `Facturista`, `Consulta` |
| `FacturasController` | `/api/facturas` | `POST` | `Administrador`, `Facturista` |
| `FacturasController` | `/api/facturas/{id}/pagos` | `POST` | `Administrador`, `Facturista` |
| `FacturasController` | `/api/facturas/{id}/cancelar` | `POST` | `Administrador`, `Facturista` |
| `ClientesController` | `/api/clientes` | `GET`, `POST` | `Administrador`, `Facturista` |
| `ProductosController` | `/api/productos` | `GET`, `POST` | `Administrador`, `Facturista` |
| `SeriesController` | `/api/series` | `GET` | `Administrador`, `Facturista` |
| `UsuariosController` | `/api/usuarios` | `GET`, `POST` | `Administrador` |
| `UsuariosController` | `/api/usuarios/{id}/estado` | `POST` | `Administrador` |
| `BitacoraController` | `/api/bitacora` | `GET` | `Administrador` |

> **Nota sobre Swagger y JWT:** `Program.cs` registra `AddSwaggerGen()` sin esquema de seguridad `Bearer`, por lo que Swagger UI sirve para inspeccionar contratos y probar `POST /api/auth/login`, pero no muestra el botón *Authorize* para pegar el token en rutas protegidas. Para probar rutas protegidas usa el **Frontend** (`http://127.0.0.1:5500`), **Postman/Insomnia** o **`curl`**.

### Usuarios de prueba (cargados desde `database/02_seed.sql`)

| Rol | Correo | Contraseña |
|---|---|---|
| Administrador | `admin@facturpro.mx` | `Admin123*` |
| Facturista | `facturista@facturpro.mx` | `Fact123*` |
| Consulta | `consulta@facturpro.mx` | `Cons123*` |

> **Nota de seguridad (pendiente):** `AuthController` y `UsuariosController` comparan y guardan contraseñas en texto plano temporalmente para coincidir con el seed inicial. El paquete `BCrypt.Net-Next` ya está instalado para migrar a hashes bcrypt reales.

### Prueba rápida con `curl`

```bash
# 1. Iniciar sesión y obtener el JWT
curl -X POST http://localhost:5219/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@facturpro.mx","password":"Admin123*"}'

# 2. Consultar un endpoint protegido usando el token recibido
curl http://localhost:5219/api/tablero \
  -H "Authorization: Bearer PEGA_AQUI_TU_TOKEN"
```

---

## 6. Solución a problemas comunes

* **`http://localhost:5219/` devuelve HTTP 404:**
  No hay ruta definida en `/`. Abre `http://localhost:5219/swagger` para la API o `http://127.0.0.1:5500` para el Frontend.

* **`Access denied for user 'CAMBIAR'` (HTTP 500 en `/api/auth/login`):**
  1. Faltó configurar `dotnet user-secrets` (Sección 3), **o**
  2. Ya los configuraste pero **no reiniciaste la API** (`Ctrl + C` y volver a correr `dotnet run --launch-profile http`).

* **`Access denied for user '<tu_usuario>'` (y el frontend dice `"Error al iniciar sesión."`):**
  El usuario/contraseña de `user-secrets` no coincide con el que tiene creado MySQL, o cambiaste `.env` sin borrar el volumen viejo de Docker/Podman. Verifica que `.env` y `user-secrets` coincidan y recrea el contenedor desde la raíz del proyecto:
  ```bash
  docker compose down -v && docker compose up -d
  # o con Podman:
  podman compose down -v && podman compose up -d
  ```

* **`System.IO.IOException: The configured user limit (128) on the number of inotify instances has been reached` (en Linux, `dotnet run` compila y se cierra solo):**
  Linux limita por defecto a `128` los observadores de archivos (`inotify`) por usuario; entre VS Code, C# DevKit y contenedores se agotan y el file watcher de ASP.NET Core falla al iniciar.
  - **Solución rápida (sin `sudo`, solo para esa ejecución):**
    ```bash
    DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false dotnet run --launch-profile http
    ```
  - **Solución permanente (recomendada en Linux):**
    ```bash
    echo "fs.inotify.max_user_instances=512" | sudo tee /etc/sysctl.d/99-inotify.conf
    sudo sysctl --system
    ```

* **`Unable to connect to any of the specified MySQL hosts`:**
  El contenedor `facturpro_db` no está arriba (`docker compose ps` / `podman compose ps`) o el `Port=` de `user-secrets` no coincide con `MYSQL_PORT` en `.env`.

* **`Table 'facturpro_db.xxx' doesn't exist`:**
  Volumen viejo sin los scripts SQL aplicados. Recrea la BD con `down -v` y `up -d`.

* **`port is already allocated` / `address already in use`:**
  - Si es el puerto `5219`: ya tienes otra instancia de `FacturPro.Api` corriendo en otra terminal; ciérrala antes de iniciar una nueva.
  - Si es el puerto `3306`: otro MySQL/MariaDB local lo ocupa; cambia `MYSQL_PORT=3307` en `.env` y `Port=3307` en `user-secrets`.

* **`dotnet: command not found` o error de framework/versión:**
  Instala el **SDK de .NET 8** y verifica con `dotnet --version`.
