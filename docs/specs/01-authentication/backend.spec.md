# Autenticación en el backend de Residencias

LoginControl autentica a las personas y Residencias valida la identidad recibida mediante el protocolo de módulo descrito en [login-control-integration.spec.md](login-control-integration.spec.md). Residencias conserva sus perfiles, roles, permisos y requisitos de acceso; no acepta ni almacena contraseñas personales.

El callback `GET /api/v1/auth/central/callback` verifica la correlación del navegador y canjea el código con LoginControl. `POST /api/v1/auth/central/complete` entrega el resultado de un solo uso. Los endpoints de aplicación requieren autorización salvo excepciones explícitas. `POST /api/v1/auth/logout` confirma el cierre local del cliente; actualmente no revoca de inmediato el token emitido ni la sesión central.

El esquema nuevo de `users` no contiene `password_hash`. La eliminación de esa columna en bases existentes requiere la migración manual y el respaldo descritos en la especificación de integración. Las credenciales técnicas de PostgreSQL y de la comunicación entre servicios son independientes de las contraseñas personales.

## Completion and career-head assignments

The public callback and completion endpoints require HTTPS. A trusted reverse proxy supplies the original request scheme. Both the state and completion cookies are Secure, HttpOnly, SameSite=Lax, and expire after two minutes.

The callback stores its result on the primary PostgreSQL database and gives the browser a random 256-bit completion cookie. The row contains the SHA-256 lookup hash, an expiry, and an AES-GCM encrypted result. The cookie supplies the ephemeral encryption key. Replicas can redeem the same cookie, but only the request whose physical deletion commits can return the result. Expiry, replay, and invalid ciphertext produce the same expired-access response. Issuance removes up to 64 expired rows.

Apply `docs/database/migrations/20261210_auth_completion.sql` and `20261210_auth_roles.sql` before enabling this backend. The role migration requires the PostgreSQL `btree_gist` extension. It preserves the role ID when normalizing a sole legacy catalog alias. If there are competing career-head definitions, or an active career-head assignment shares an email or central UUID with another assignment or an administrator override, the migration rolls back. An administrator must reconcile the conflicting records before retrying.

New sessions emit one career-head role, `jefecarrera`. The existing `careerhead` alias remains readable. Career heads retain the advisor profile, advisor permissions, and the existing career and assigned-student scope. Assigning a separate advisor role to a career head is unnecessary. User creation and updates commit role, profile, and career changes together.

Use the user management update endpoint to promote or demote a career head. The role-only assignment endpoint cannot change career-head status because it has no career or profile fields. Rejected changes preserve the existing assignment.
