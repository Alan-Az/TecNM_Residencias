<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { UiHeader, UiShell, UiSidebar, UiToggle } from '@/shared/components'
import { useTheme } from '@/shared/composables/useTheme'
import NotificationBell from '@/components/layout/NotificationBell.vue'
import ConfirmModal from '@/components/common/ConfirmModal.vue'
import AuditModal from '@/components/common/AuditModal.vue'
import GlobalSearchModal from '@/components/search/GlobalSearchModal.vue'
import { buildSidebarNavigation, mainLayoutConfig } from './mainLayout.config'

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()
const { dark } = useTheme()

const isPublicRoute = computed(() => route.meta.isPublic === true)
const showSidebar = computed(() => mainLayoutConfig.showSidebar && authStore.isAuthenticated && !isPublicRoute.value)
const sidebarOpen = ref(true)
const sidebarNavigation = computed(() => buildSidebarNavigation(authStore))

onMounted(() => {
  if (authStore.isAuthenticated) {
    authStore.fetchUserProfile()
  }
})

function handleLogout() {
  authStore.logout()
  router.push('/auth/login')
}
</script>

<template>
  <UiShell :show-header="mainLayoutConfig.showHeader" :show-sidebar="showSidebar" :sidebar-open="sidebarOpen">
    <template #header>
      <UiHeader v-bind="mainLayoutConfig.header" :items="[]">
        <button
          v-if="showSidebar"
          type="button"
          class="sidebar-toggle"
          aria-controls="app-sidebar"
          :aria-expanded="sidebarOpen"
          :aria-label="sidebarOpen ? 'Ocultar menú lateral' : 'Mostrar menú lateral'"
          @click="sidebarOpen = !sidebarOpen"
        >
          <span aria-hidden="true">☰</span>
          <span>Menú</span>
        </button>
        <UiToggle v-model="dark" type="switch" label="Modo oscuro" class="theme" />
        <template v-if="isPublicRoute || !authStore.isAuthenticated">
          <span class="tecnm-campus">Campus Monclova</span>
        </template>
        <template v-else>
          <div class="user-menu">
            <NotificationBell />
            <div class="user-profile">
              <span id="userAvatar" class="user-avatar" aria-hidden="true">{{ authStore.userAvatarInitials }}</span>
              <span class="user-profile-info">
                <span id="userDisplayName" class="user-profile-name">{{ authStore.userDisplayName }}</span>
                <span id="userRoleDisplay" class="user-profile-role">{{ authStore.roleLabel }}</span>
              </span>
            </div>
            <button
              type="button"
              id="logoutBtn"
              class="user-logout-btn"
              aria-label="Cerrar Sesión"
              title="Cerrar Sesión"
              @click="handleLogout"
            >
              <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="2" stroke="currentColor" aria-hidden="true">
                <path stroke-linecap="round" stroke-linejoin="round" d="M15.75 9V5.25A2.25 2.25 0 0 0 13.5 3h-6a2.25 2.25 0 0 0-2.25 2.25v13.5A2.25 2.25 0 0 0 7.5 21h6a2.25 2.25 0 0 0 2.25-2.25V15m3 0 3-3m0 0-3-3m3 3H9" />
              </svg>
            </button>
          </div>
        </template>
      </UiHeader>
    </template>

    <template #sidebar>
      <UiSidebar
        v-bind="mainLayoutConfig.sidebar"
        :items="sidebarNavigation"
        note="Identidad institucional. Excelencia técnica. Solidez académica."
      />
    </template>

    <div :class="isPublicRoute ? 'tecnm-public-container' : 'tecnm-container'">
      <router-view :key="$route.fullPath" />
    </div>

    <template #footer>
      <span>Tecnológico Nacional de México</span>
      <span>Campus Monclova · Sistema de Residencias Profesionales</span>
    </template>
  </UiShell>

  <ConfirmModal />
  <AuditModal />
  <GlobalSearchModal v-if="authStore.isAuthenticated && !isPublicRoute" />
</template>
