# FacturPro Web

Sistema Web de Facturación diseñado para gestionar el ciclo completo de emisión de facturas, administración de catálogos, registro de pagos y trazabilidad de operaciones.

## Estado actual del proyecto



Actualmente el repositorio cuenta con un **prototipo funcional en el frontend** construido con **HTML5, Tailwind CSS y JavaScript**, el cual incluye de forma simulada:

- Gestión de acceso y vistas por **roles**
- **Flujo de facturación en 3 pasos**
- Administración de **catálogos** (clientes, productos/servicios)
- Registro y seguimiento de **pagos**
- Módulo de **auditoría** de acciones

La **base de datos relacional en MySQL 8.0** (11 tablas, índices, datos iniciales y entorno en contenedores) ya se encuentra lista y verificada en `database/`. La capa de backend (API REST) se encuentra actualmente en desarrollo

## Estructura del repositorio

```text
.
├── frontend/               # Prototipo web actual (index.html, app.js, styles.css)
├── backend/                # Código fuente de la API y lógica de negocio (en preparación)
├── database/               # Scripts SQL de esquema, migraciones y datos iniciales
│   └── backups/            # Respaldos locales de la base de datos (archivos .sql ignorados por Git)
├── docs/                   # Documentación técnica, diagramas y especificaciones
├── .env.example            # Plantilla de variables de entorno para MySQL 8.0
├── .gitignore              # Exclusiones de control de versiones
├── docker-compose.yml      # Orquestación local del servicio MySQL 8.0
└── README.md               # Documentación principal del proyecto
```

## Base de datos local (Docker Compose / Podman Compose)

> **Nota:** Al iniciar el contenedor por primera vez, `docker-compose.yml` ejecuta automáticamente `database/01_schema.sql` y `database/02_seed.sql`. Para detalles de conexión, mapeo con el frontend y solución de errores frecuentes, consulta la guía técnica en [`database/README.md`](database/README.md).

### 1. Configurar variables de entorno

Copia la plantilla `.env.example` hacia `.env` en la raíz del proyecto y ajusta las credenciales según tu entorno local:

```bash
cp .env.example .env
```

Variables disponibles en `.env.example`:

- `MYSQL_ROOT_PASSWORD`: contraseña del usuario `root` de MySQL.
- `MYSQL_DATABASE`: nombre de la base de datos (por defecto `facturpro_db`).
- `MYSQL_USER`: usuario de aplicación.
- `MYSQL_PASSWORD`: contraseña del usuario de aplicación.
- `MYSQL_PORT`: puerto expuesto en el host (por defecto `3306`).

### 2. Levantar el servicio de base de datos

Con **Docker Compose**:

```bash
docker compose up -d
```

Con **Podman Compose**:

```bash
podman compose up -d
```

### 3. Verificar estado y detener el servicio

```bash
# Verificar el estado y healthcheck del contenedor
docker compose ps
# o con Podman:
podman compose ps

# Detener los contenedores conservando el volumen persistente (mysql_data)
docker compose down
# o con Podman:
podman compose down
```

> **Nota:** En `docker-compose.yml`, el montaje `./database:/docker-entrypoint-initdb.d:ro` permanece comentado de forma temporal y se activará cuando se agreguen los scripts `.sql` iniciales en `database/`.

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
