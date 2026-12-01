# Despliegue local y verificación

La configuración de Compose publica PostgreSQL, backend, frontend y proxy solo en `127.0.0.1`; la dirección `localhost` es accesible únicamente desde el propio equipo. El acceso recomendado en modo contenerizado es `http://localhost:8080`. Para resolver `residencias.tecnm-monclova.local` en el mismo equipo se puede configurar el archivo de hosts, pero LoginControl exige HTTPS para registrar una URL con ese nombre; HTTP solo se permite para URLs loopback como `localhost`. El proxy actual usa HTTP y está limitado al equipo local; no se ha configurado TLS para el proxy de Residencias.

El backend debe poder conectar con LoginControl y con la base seleccionada. Para PostgreSQL nativo, configurar `DB_HOST=host.docker.internal` y `DB_PORT` con el puerto real en `.env`; para el PostgreSQL de Compose, `DB_HOST=postgres` y `DB_PORT=5432`. Estos modos son alternativos: iniciar dos bases independientes no sincroniza sus datos. `control.sh` permite seleccionar la modalidad. Registrar en LoginControl la URL de callback que corresponda al origen usado por el navegador; cambiar de `localhost:5085` a `localhost:8080` requiere actualizar esa URL.

Antes de desplegar, configurar credenciales técnicas y una clave JWT propia en `.env`; no imprimir ni enviar su contenido. No cambiar la contraseña de PostgreSQL en `.env` sin coordinarla con el rol ya existente. Consultar [integración central](../specs/01-authentication/login-control-integration.spec.md).

## Comprobaciones reproducibles

1. Sin levantar servicios: `python3 scripts/test-compose-network.py` comprueba el resultado de `docker compose config` con valores ficticios. Comprueba la configuración, no la conectividad en ejecución.
2. Después del despliegue: `docker compose ps` y `docker stats --no-stream` muestran estado y uso de CPU/memoria. Las mediciones son instantáneas, no una prueba de carga ni de SLA. Contrastar los límites definidos en `docker-compose.yml` con `docker inspect`.
3. `curl -I http://localhost:8080/` comprueba que el proxy responda por HTTP; no demuestra que la API, las sesiones ni la base funcionen. Probar un trámite completo desde LoginControl y registrar los resultados por separado.
4. Para notificaciones, iniciar sesión con dos usuarios de prueba autorizados, crear una notificación desde el rol permitido y verificar su recepción en el destinatario y su ausencia en otros usuarios no autorizados. Repetir con desconexión/reconexión y registrar fecha y resultado.

Los logs de acceso Nginx se deshabilitan en `/hubs/` porque SignalR puede transmitir el token en la cadena de consulta. Esto no garantiza que otros componentes no lo registren; revisar el resto del sistema de logging. El acceso externo al equipo requeriría una configuración y evaluación de seguridad propias, incluyendo TLS y reglas de firewall.
