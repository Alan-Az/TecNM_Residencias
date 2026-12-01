# Autenticación en el backend de Residencias

LoginControl autentica a las personas y Residencias valida la identidad recibida mediante el protocolo de módulo descrito en [login-control-integration.spec.md](login-control-integration.spec.md). Residencias conserva sus perfiles, roles, permisos y requisitos de acceso; no acepta ni almacena contraseñas personales.

El callback `GET /api/v1/auth/central/callback` verifica la correlación del navegador y canjea el código con LoginControl. `POST /api/v1/auth/central/complete` entrega el resultado de un solo uso. Los endpoints de aplicación requieren autorización salvo excepciones explícitas. `POST /api/v1/auth/logout` confirma el cierre local del cliente; actualmente no revoca de inmediato el token emitido ni la sesión central.

El esquema nuevo de `users` no contiene `password_hash`. La eliminación de esa columna en bases existentes requiere la migración manual y el respaldo descritos en la especificación de integración. Las credenciales técnicas de PostgreSQL y de la comunicación entre servicios son independientes de las contraseñas personales.
