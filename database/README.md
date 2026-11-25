# Guía Técnica de Base de Datos e Integración (Backend / DevOps)

Esta guía contiene las instrucciones rápidas, datos de conexión, reglas de integración y solución de problemas para trabajar con la base de datos **`facturpro_db`** (MySQL 8.0).

---

## 1. Inicio rápido (2 minutos)

1. Asegúrate de estar en la rama `develop` y tener lo último (`git pull origin develop`).
2. En la **raíz del proyecto**, crea tu archivo `.env` local copiando la plantilla:

```bash
cp .env.example .env
```

*(En Windows PowerShell: `Copy-Item .env.example .env`)*

3. Levanta el contenedor de MySQL 8.0:

```bash
docker compose up -d
# En Linux con Podman:
podman compose up -d
```

4. Espera ~25 segundos a que inicialice y verifica que el contenedor `facturpro_db` aparezca en estado **`(healthy)`**:

```bash
docker ps
# o con Podman:
podman ps
```

Al iniciar por primera vez, MySQL ejecuta automáticamente `01_schema.sql` (crea las 11 tablas e índices) y `02_seed.sql` (carga roles, usuarios demo, clientes, productos, series, facturas y bitácora).

---

## 2. Datos de conexión local

| Parámetro | Valor |
|---|---|
| Motor | MySQL 8.0 (`InnoDB`, `utf8mb4_unicode_ci`) |
| Host | `127.0.0.1` *(recomendado sobre `localhost` para evitar rechazos IPv6)* |
| Puerto | `3306` *(o el definido en `MYSQL_PORT` dentro de `.env`)* |
| Base de datos | `facturpro_db` |
| Usuario / Password | Los definidos en tu archivo local `.env` (`MYSQL_USER` / `MYSQL_PASSWORD`) |

---

## 3. Reglas importantes para el equipo de Backend

* **No subir `.env` a Git:** está ignorado en `.gitignore`. Cada integrante utiliza su propio `.env` local (evita dejar espacios al final de los valores, por ejemplo `MYSQL_USER=usuario`). Para configurar las credenciales en la API .NET sin subirlas a Git, consulta [`../backend/README.md`](../backend/README.md).
* **No modificar tablas a mano:** si se necesita agregar o cambiar una columna, se actualiza `01_schema.sql` y se coordina con BD/DevOps para mantener sincronizado el diccionario de datos.
* **Si modificas los scripts `.sql` o cambias `MYSQL_USER` / `MYSQL_PASSWORD` en `.env`:** MySQL solo ejecuta los scripts de inicialización y crea el usuario del `.env` cuando el volumen está vacío. Si ya habías levantado el contenedor antes, recrea el volumen desde cero:

```bash
docker compose down -v && docker compose up -d
# o con Podman:
podman compose down -v && podman compose up -d
```

* **Seguridad de contraseñas:** los usuarios iniciales de `02_seed.sql` (`admin@facturpro.mx`, `facturista@facturpro.mx`, `consulta@facturpro.mx`) tienen contraseñas temporales en texto plano para pruebas iniciales. El Backend debe validar/cifrar con **bcrypt** y **nunca devolver `password_hash`** en respuestas JSON.
* **Baja lógica:** usar `activo = 0` en `usuarios`, `clientes`, `productos_servicios`, `impuestos` y `series_folios` en lugar de `DELETE` físicos para no romper el historial de facturas emitidas.
* **Transacciones obligatorias:**
  * **Al emitir factura:** incrementar `series_folios.folio_actual`, insertar en `facturas` y `detalle_factura`, y registrar el movimiento en `bitacora_auditoria` dentro de una misma transacción.
  * **Al registrar un abono:** validar `0 < monto <= saldo_pendiente`, insertar en `pagos`, restar `saldo_pendiente` y cambiar `estado` a `PAGADA` cuando el saldo llegue a `0.00`.

### Mapeo rápido con el Frontend (`frontend/app.js`)

| Entidad en `app.js` | Tabla(s) en MySQL | Equivalencias clave |
|---|---|---|
| `users` | `usuarios` + `roles` | `name` → `nombre_completo`, `role` → `roles.nombre`, `active` → `activo` |
| `clients` | `clientes` | `name` → `razon_social`, `regimen` → `regimen_fiscal`, `cp` → `codigo_postal` |
| `products` | `productos_servicios` | `sat` → `clave_sat`, `unit` → `clave_unidad`, `desc` → `descripcion`, `price` → `precio_unitario`, `iva` → `tasa_iva` |
| `concepts` | `detalle_factura` | `qty` → `cantidad`, `price` → `precio_unitario`, `ivaRate` → `tasa_iva`, `retRate` → `tasa_retencion` |
| `invoices` | `facturas` + `clientes` | `id` visible → `folio_completo`, `uuid` → `uuid_fiscal`, `balance` → `saldo_pendiente`, `status` → `estado` |
| `audit` | `bitacora_auditoria` | `ts` → `fecha_evento`, `actor` → `actor_resumen`, `action` → `accion`, `detail` → `detalle` |

---

## 4. Solución a problemas comunes

* **`Env file .../.env does not exist`:** faltó ejecutar `cp .env.example .env` en la raíz del proyecto.
* **`Conexión rehusada` en DataGrip o Backend:**
  1. Revisa con `docker ps` / `podman ps` que el contenedor ya marque `(healthy)` y no `(starting)`.
  2. Cambia el host de `localhost` a **`127.0.0.1`**.
* **`Public Key Retrieval is not allowed` (DataGrip / JDBC / Java):** en las propiedades avanzadas de conexión activa `allowPublicKeyRetrieval=true`.
* **`port is already allocated` (puerto 3306 ocupado):** detén cualquier servicio local de MySQL/MariaDB o cambia `MYSQL_PORT=3307` en tu `.env`.
* **Error de permisos en Linux/Fedora (SELinux):** en `docker-compose.yml` los montajes `.sql` ya incluyen `:ro,z` para compatibilidad con SELinux.
* **`Access denied for user '...'` desde el Backend:** si cambiaste `MYSQL_USER` o `MYSQL_PASSWORD` en `.env` después de haber creado el volumen, MySQL sigue conservando el usuario anterior. Verifica que `.env` y `dotnet user-secrets` coincidan y recrea el volumen con `docker compose down -v && docker compose up -d` (o `podman compose down -v && podman compose up -d`).
* **No aparecen las 11 tablas:** el volumen ya existía antes de cargar los scripts `.sql`; reinicia limpio con `docker compose down -v && docker compose up -d`.

---

## 5. Detener el contenedor y respaldos locales

Para detener el servicio **conservando tus datos**:

```bash
docker compose down
# o con Podman:
podman compose down
```

*(Evita agregar `-v` al detenerlo normalmente, ya que `-v` borra el volumen `mysql_data`).*

Para generar un respaldo manual en `database/backups/` (carpeta ignorada por Git):

```bash
docker exec facturpro_db sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -u root facturpro_db' > database/backups/respaldo_facturpro.sql
```