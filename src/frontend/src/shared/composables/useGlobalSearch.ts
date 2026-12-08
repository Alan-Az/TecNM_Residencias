import { ref } from 'vue'

export interface GlobalSearchOpenOptions {
  initialSource?: string
  onSelect?: ((item: unknown) => void) | null
}

declare global {
  interface Window {
    openGlobalSearch?: (options?: GlobalSearchOpenOptions) => void
  }
}

const isOpen = ref(false)
const initialSource = ref('')
const onSelectCallback = ref<((item: unknown) => void) | null>(null)

export function useGlobalSearch() {
  function open(options: GlobalSearchOpenOptions = {}) {
    initialSource.value = options.initialSource || ''
    onSelectCallback.value = typeof options.onSelect === 'function' ? options.onSelect : null
    isOpen.value = true
  }

  function close() {
    isOpen.value = false
    onSelectCallback.value = null
  }

  if (typeof window !== 'undefined') {
    window.openGlobalSearch = open
  }

  return {
    isOpen,
    initialSource,
    onSelectCallback,
    open,
    close,
  }
}
