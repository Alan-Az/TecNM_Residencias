import { ref, watch } from 'vue'

const systemDark = window.matchMedia('(prefers-color-scheme: dark)')
const dark = ref(document.documentElement.dataset.theme === 'dark')
let followingSystem = false

function savedTheme() {
  try { return localStorage.getItem('theme') } catch { return null }
}

watch(dark, (value) => {
  const theme = value ? 'dark' : 'light'
  document.documentElement.dataset.theme = theme
  document.querySelector('meta[name="color-scheme"]')?.setAttribute('content', theme)
  if (!followingSystem) {
    try { localStorage.setItem('theme', theme) } catch { /* Browser storage unavailable. */ }
  }
}, { flush: 'sync' })

systemDark.addEventListener('change', (event) => {
  if (savedTheme()) return
  followingSystem = true
  dark.value = event.matches
  followingSystem = false
})

window.addEventListener('storage', (event) => {
  if (event.key !== 'theme') return
  followingSystem = true
  dark.value = event.newValue === 'dark' || (event.newValue !== 'light' && systemDark.matches)
  followingSystem = false
})

export function useTheme() {
  return { dark }
}
