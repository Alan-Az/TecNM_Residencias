# Activities & Schedule (Frontend)

## Alcance

Vistas y flujo de cronograma de actividades y seguimiento de avances.

## Especificación de referencia

- Especificación central: [docs/specs/05-activities-schedule/frontend.spec.md](../../../../../docs/specs/05-activities-schedule/frontend.spec.md)
- Sistema de diseño UI: [08-ui-design-system.md](../../../../../docs/specs/08-ui-design-system.md)

## Criterios de aceptación

- Vistas en `<script setup lang="ts">`, llamadas HTTP encapsuladas en `api/` y exportación pública por `index.ts` y `routes.ts`.
- Prevención de doble petición (`disabled` / `loading` y guardas de reentrancia) en todas las mutaciones.
- Textos en español de México (`es-MX`), fechas `DD/NombreMes/YYYY` y tokens de identidad TecNM 2024.
- Verificación limpia con `vue-tsc --noEmit`, `vite build`, `node scripts/check-layout.mjs` y pruebas Vitest aplicables.
