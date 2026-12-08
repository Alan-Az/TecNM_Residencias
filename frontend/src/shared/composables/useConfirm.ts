import { ref } from 'vue'

const isVisible = ref(false)
const confirmTitle = ref('Confirmación')
const confirmMessage = ref('')
const confirmOkText = ref('Aceptar')
const confirmCancelText = ref('Cancelar')
let resolvePromise: ((confirmed: boolean) => void) | null = null

export interface ConfirmOptions {
  title?: string
  message?: string
  okText?: string
  cancelText?: string
  isDanger?: boolean
}

export function useConfirm() {
  function confirm({
    title = 'Confirmación',
    message = '¿Está seguro de realizar esta acción?',
    okText = 'Aceptar',
    cancelText = 'Cancelar',
  }: ConfirmOptions = {}) {
    if (resolvePromise) return Promise.resolve(false)
    confirmTitle.value = title
    confirmMessage.value = message
    confirmOkText.value = okText
    confirmCancelText.value = cancelText
    isVisible.value = true

    return new Promise<boolean>((resolve) => {
      resolvePromise = resolve
    })
  }

  function resolveConfirmation(confirmed: boolean) {
    const resolve = resolvePromise
    resolvePromise = null
    isVisible.value = false
    resolve?.(confirmed)
  }

  function handleOk() {
    resolveConfirmation(true)
  }

  function handleCancel() {
    resolveConfirmation(false)
  }

  return {
    isVisible,
    confirmTitle,
    confirmMessage,
    confirmOkText,
    confirmCancelText,
    confirm,
    handleOk,
    handleCancel,
  }
}
