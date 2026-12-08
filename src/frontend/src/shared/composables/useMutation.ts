import { readonly, ref } from 'vue'

export function useMutation() {
  const pending = ref(false)

  function guardMutation<Args extends unknown[], Result>(operation: (...args: Args) => Promise<Result>) {
    return async (...args: Args): Promise<Result | undefined> => {
      if (pending.value) return
      pending.value = true
      try {
        return await operation(...args)
      } finally {
        pending.value = false
      }
    }
  }

  return { guardMutation, mutationPending: readonly(pending) }
}
