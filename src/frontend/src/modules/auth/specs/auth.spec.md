# Authentication (Frontend)

## Alcance

Inicio de sesión, integración con Login Control y manejo de sesión.

## Especificación de referencia

- Especificación central: [docs/specs/01-authentication/frontend.spec.md](../../../../../docs/specs/01-authentication/frontend.spec.md)
- Sistema de diseño UI: [08-ui-design-system.md](../../../../../docs/specs/08-ui-design-system.md)

## Criterios de aceptación

- Vistas en `<script setup lang="ts">`, llamadas HTTP encapsuladas en `api/` y exportación pública por `index.ts` y `routes.ts`.
- Prevención de doble petición (`disabled` / `loading` y guardas de reentrancia) en todas las mutaciones.
- Textos en español de México (`es-MX`), fechas `DD/NombreMes/YYYY` y tokens de identidad TecNM 2024.
- Verificación limpia con `vue-tsc --noEmit`, `vite build`, `node scripts/check-layout.mjs` y pruebas Vitest aplicables.
- El cierre voluntario borra la sesión local y lleva al portal de LoginControl. Las respuestas 401 de peticiones pendientes tras cerrar sesión no muestran la pantalla de sesión expirada; esa pantalla se reserva para una sesión que vence mientras sigue activa.
