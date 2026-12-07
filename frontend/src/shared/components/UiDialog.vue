<script setup lang="ts">
import { nextTick, onMounted, onUnmounted, ref, useAttrs, useId, watch } from 'vue'

defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  title: string
  dismissible?: boolean
  dismissOnBackdrop?: boolean
}>(), { dismissible: true })
const emit = defineEmits<{ dismiss: [] }>()

const model = defineModel<boolean>({ default: false })
const attrs = useAttrs()
const dialog = ref<HTMLDialogElement | null>(null)
const titleId = useId()
let previouslyFocused: HTMLElement | null = null

async function openDialog(): Promise<void> {
  await nextTick()
  if (!model.value || !dialog.value || dialog.value.open) return

  previouslyFocused = document.activeElement instanceof HTMLElement ? document.activeElement : null
  dialog.value.showModal()
}

function restoreFocus(): void {
  const target = previouslyFocused
  previouslyFocused = null
  target?.focus()
}

function closeDialog(): void {
  if (!dialog.value?.open) {
    restoreFocus()
    return
  }

  dialog.value.close()
}

function syncModelFromDialog(): void {
  if (dialog.value?.open) return
  model.value = false
  restoreFocus()
}

function dismiss(): void {
  if (!props.dismissible || !model.value) return
  model.value = false
  emit('dismiss')
}

function handleClick(event: MouseEvent): void {
  if (props.dismissOnBackdrop && event.target === event.currentTarget) dismiss()
}

function syncDialog(): void {
  if (model.value) {
    void openDialog()
  } else {
    closeDialog()
  }
}

watch(model, syncDialog)
onMounted(syncDialog)
onUnmounted(restoreFocus)
</script>

<template>
  <dialog
    ref="dialog"
    v-bind="attrs"
    :aria-labelledby="titleId"
    @cancel.prevent="dismiss"
    @click="handleClick"
    @close="syncModelFromDialog"
  >
    <template v-if="model">
      <div class="dialog-heading">
        <h2 :id="titleId"><slot name="title">{{ title }}</slot></h2>
        <slot name="close" :dismiss="dismiss" />
      </div>
      <slot />
      <div v-if="$slots.actions" class="row"><slot name="actions" /></div>
    </template>
  </dialog>
</template>

<style scoped>
.dialog-heading {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}
</style>
