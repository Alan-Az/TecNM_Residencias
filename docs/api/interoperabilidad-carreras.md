# Consulta interoperable del catálogo de carreras

El contrato [OpenAPI 3.0.3](careers.openapi.json) describe únicamente `GET /api/v1/careers/all`, implementado en `RTecNM_V2_Backend/Careers/CareersController.cs`. El resultado es una lista JSON de carreras, ordenada por nombre; por defecto solo incluye activas. El parámetro opcional `includeInactive=true` incluye también las inactivas. El DTO está en `CareerDtos.cs`, el mapeo en `CareerService.cs` y el filtro y orden en `CareerRepository.cs`.

La operación exige un JWT emitido por Residencias después del flujo central; no acepta directamente cualquier token de LoginControl. El acceso usa `Authorization: Bearer <token>` y requiere una sesión autorizada. Con el esquema actual el controlador no limita esta lectura por rol y, por tanto, cualquier usuario autenticado puede pedir `includeInactive=true`. No se ha definido un protocolo de credenciales de servicio a servicio para otro módulo: no compartir tokens de usuarios ni claves entre aplicaciones como solución provisional. La autenticación central de extremo a extremo y la interoperabilidad real entre módulos requieren prueba en el entorno integrado.

Ejemplo de uso desde un cliente que ya dispone de una sesión autorizada, reemplazando la dirección por la del proxy local configurado:

```http
GET /api/v1/careers/all?includeInactive=false HTTP/1.1
Host: residencias.tecnm-monclova.local
Authorization: Bearer <token_de_residencias>
Accept: application/json
```

Una respuesta satisfactoria tiene forma similar a esta (datos ilustrativos):

```json
[
  {
    "id": 1,
    "code": "ISC",
    "name": "Ingeniería en Sistemas Computacionales",
    "acronym": "ISC",
    "departmentId": null,
    "isActive": true,
    "createdAt": "2026-01-01T00:00:00Z",
    "updatedAt": "2026-01-01T00:00:00Z"
  }
]
```

Si no hay registros se devuelve `[]`; una sesión no válida recibe `401`, y un valor booleano inválido puede dar `400` por validación automática. Errores de infraestructura no forman parte de una respuesta de éxito. Usar HTTPS y no guardar ni imprimir el token en ejemplos, bitácoras o repositorios. El dominio mostrado es una configuración local propuesta, no prueba que ya exista DNS o TLS institucional.

Este documento es un contrato estático acotado, no el documento dinámico `/api/v1/openapi.json` ni una descripción de toda la API. El documento dinámico actual enumera rutas de forma básica y requiere revisión de precisión antes de usarlo como contrato de interoperabilidad completo. El contrato estático debe contrastarse con el DTO y el comportamiento desplegado al cambiar la API. Prueba pendiente: en una instalación aislada y con autorización, verificar casos `200`, `400`, `401`, filtro de inactivas y sesión revocada; no se ha ejecutado una llamada real entre módulos.
