<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'

withDefaults(defineProps<{ showHeader?: boolean; showSidebar?: boolean; sidebarOpen?: boolean }>(), {
  showHeader: true,
  showSidebar: true,
  sidebarOpen: true,
})

const shell = ref<HTMLElement | null>(null)
const header = ref<HTMLElement | null>(null)
let observer: ResizeObserver | undefined
onMounted(() => {
  if (!header.value || !shell.value) return
  const update = () => shell.value?.style.setProperty('--header-height', `${header.value?.offsetHeight ?? 0}px`)
  update()
  observer = new ResizeObserver(update)
  observer.observe(header.value)
})
onUnmounted(() => observer?.disconnect())
</script>

<template>
  <div ref="shell" class="app-shell">
    <div v-if="showHeader" ref="header" class="shell-header"><slot name="header" /></div>
    <div class="layout" :class="{ 'layout--content-only': !showSidebar || !sidebarOpen }">
      <div v-if="showSidebar" v-show="sidebarOpen" id="app-sidebar" class="shell-sidebar"><slot name="sidebar" /></div>
      <main id="inicio" class="ui-main"><slot /></main>
    </div>
    <footer v-if="$slots.footer" class="ui-footer"><slot name="footer" /></footer>
  </div>
</template>

<style scoped>
.app-shell { min-height: 100dvh; display: flex; flex-direction: column; }
.shell-header { position: sticky; top: 0; z-index: 100; }
.shell-sidebar {
  position: sticky;
  top: var(--header-height, 0px);
  align-self: start;
  height: max(0px, calc(100dvh - var(--header-height, 0px)));
  overflow-y: auto;
  overscroll-behavior-y: contain;
}
.layout {
  --sidebar-width: 216px;
  width: 100%;
  max-width: none;
  margin: 0;
  flex: 1;
  grid-template-columns: var(--sidebar-width) minmax(0, 1fr);
}
.ui-main { width: 100%; }
@media (max-width: 1100px) {
  .layout { --sidebar-width: 180px; }
}
@media (max-width: 640px) {
  .shell-sidebar { position: static; height: auto; overflow-y: visible; }
}
.layout--content-only { grid-template-columns: minmax(0, 1fr); }
</style>
