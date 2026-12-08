# 🏛️ RTecNM V2 — Frontend SPA (Vue 3 + Vite)

Cliente web institucional desarrollado como Single Page Application (SPA) moderna, desacoplada y de alto rendimiento para el **Sistema de Gestión de Residencias Profesionales del TecNM Campus Monclova**.

---

## 🛠️ Stack Tecnológico

- **Framework**: [Vue 3](https://vuejs.org/) (`v3.5+`) con Composition API y sintaxis SFC `<script setup>`.
- **Build Tool & Bundler**: [Vite](https://vite.dev/) (`v8+`) para arranque instantáneo y Hot Module Replacement (HMR).
- **Gestor de Estado**: [Pinia](https://pinia.vuejs.org/) (`v4+`) para el manejo centralizado de autenticación JWT y permisos RBAC.
- **Enrutamiento**: [Vue Router](https://router.vuejs.org/) (`v4+`) con Navigation Guards basados en roles y permisos.
- **Cliente HTTP**: [Axios](https://axios-http.com/) con interceptores para inyección de token JWT, manejo de errores y proxy a `/api`.
- **Estilos**: Vanilla CSS con Tokens y Design System oficial TecNM (Azul Institucional `#1B396A`, Oro `#C5A059`).

---

## 📂 Estructura de Directorios

```text
src/frontend/
├── public/                        # Recursos estáticos
├── scripts/check-layout.mjs        # Comprueba las opciones del layout
└── src/
    ├── main.ts                    # Punto de entrada de Vue
    ├── app/
    │   ├── layouts/               # Layout persistente y configuración de navegación
    │   └── router/index.ts         # Agrega rutas y aplica controles de acceso
    ├── modules/<feature>/
    │   ├── index.ts               # API pública del módulo
    │   ├── routes.ts              # Rutas con carga diferida
    │   └── views/                 # Vistas del módulo
    ├── shared/
    │   ├── api/                   # Cliente Axios e interceptores
    │   ├── components/            # Componentes del sistema de diseño
    │   └── styles/                # Tokens semánticos de ambos temas
    ├── components/                # Componentes institucionales existentes
    ├── composables/               # Confirmación, auditoría y búsqueda global
    └── stores/auth.ts             # Sesión y autorización
```

---

## 🚀 Inicio en Desarrollo

Node.js 20.19+ o 22.12+ es necesario para Vite. Para verificar el inicio de sesión con LoginControl, usa el stack HTTPS descrito en el [README raíz](../README.md).

### 1. Instalar Dependencias

```bash
# Recomendado
pnpm install

# O con npm:
npm install
```

### 2. Ejecutar Servidor de Desarrollo

```bash
# Recomendado
pnpm dev

# O con npm:
npm run dev
```

El servidor Vite iniciará en **`http://localhost:5085`** y configurará automáticamente el proxy reverso para todas las peticiones `/api/*` hacia el Backend en `http://localhost:5185`.

---

## 📦 Scripts Disponibles

| Script | Comando | Descripción |
|---|---|---|
| **Desarrollo** | `pnpm dev` / `npm run dev` | Inicia servidor Vite con recarga en vivo (HMR) en el puerto `5085` |
| **Compilación** | `pnpm build` / `npm run build` | Compila y optimiza la SPA para producción en la carpeta `dist/` |
| **Vista Previa** | `pnpm preview` / `npm run preview` | Levanta un servidor local para probar los archivos de producción generados |

---

## ⌨️ Atajos de Teclado

- **`Ctrl + K`** (o **`Cmd + K`** en macOS): Abre instantáneamente el modal de **Búsqueda Global Multitabla** desde cualquier vista para localizar rápidamente alumnos, asesores, proyectos y empresas.

