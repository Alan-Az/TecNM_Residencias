<script setup lang="ts">
import UiBadge from './UiBadge.vue'

interface Props {
  code?: string
  badge?: string
  tone?: 'info' | 'warning' | 'danger'
  title: string
  description: string
  items?: string[]
  hint?: string
  primaryLabel?: string
  primaryTo?: string
  secondaryLabel?: string
  secondaryHref?: string
}

withDefaults(defineProps<Props>(), {
  code: '',
  badge: '',
  tone: 'info',
  items: () => [],
  hint: '',
  primaryLabel: '',
  primaryTo: '',
  secondaryLabel: '',
  secondaryHref: '',
})
</script>

<template>
  <main class="tecnm-error-shell" role="alert" aria-live="polite">
    <section
      class="tecnm-error-card"
      :class="{
        'tecnm-error-card--warning': tone === 'warning',
        'tecnm-error-card--danger': tone === 'danger',
      }"
    >
      <header v-if="badge || code" class="tecnm-error-header">
        <UiBadge v-if="badge" :tone="tone">{{ badge }}</UiBadge>
        <span v-if="code" class="tecnm-error-code">{{ code }}</span>
      </header>

      <h1 class="tecnm-error-title">{{ title }}</h1>
      <p class="tecnm-error-description">{{ description }}</p>

      <ul v-if="items.length > 0" class="tecnm-error-list" aria-label="Detalle de requisitos o condiciones">
        <li v-for="item in items" :key="item" class="tecnm-error-list-item">
          <span class="tecnm-error-list-dot" aria-hidden="true"></span>
          <span>{{ item }}</span>
        </li>
      </ul>

      <p v-if="hint" class="tecnm-error-hint">{{ hint }}</p>

      <div v-if="primaryTo || secondaryHref || $slots.actions" class="tecnm-error-actions">
        <RouterLink v-if="primaryTo && primaryLabel" :to="primaryTo" class="tecnm-btn tecnm-btn-primary">
          {{ primaryLabel }}
        </RouterLink>
        <a v-if="secondaryHref && secondaryLabel" :href="secondaryHref" class="tecnm-btn tecnm-btn-outline">
          {{ secondaryLabel }}
        </a>
        <slot name="actions" />
      </div>
    </section>
  </main>
</template>
