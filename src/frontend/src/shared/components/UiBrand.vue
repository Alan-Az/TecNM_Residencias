<script setup lang="ts">
import { RouterLink } from 'vue-router'
import tecnmLogo from '../assets/tecnm-isologo.svg'
import type { BrandOptions } from './navigation'

withDefaults(defineProps<BrandOptions>(), {
  title: 'TecNM',
  subtitle: 'Campus Monclova',
  showTitle: true,
  showLogo: true,
  logo: tecnmLogo,
})
</script>

<template>
  <RouterLink v-if="showTitle || showLogo" class="brand" to="/" :aria-label="title">
    <img v-if="showLogo" class="brand-logo" :src="logo" alt="Tecnológico Nacional de México" height="52">
    <span v-if="showTitle">{{ title }}<small v-if="subtitle">{{ subtitle }}</small></span>
  </RouterLink>
</template>

<style scoped>
.brand, .brand:hover { min-width: 0; color: inherit; }
.brand span { overflow-wrap: anywhere; }
.brand-logo { flex-shrink: 0; height: 52px; width: auto; object-fit: contain; background: transparent; padding: 0; }
</style>
