import { describe, expect, it, vi } from 'vitest'
import { useMutation } from '@/shared/composables/useMutation'

describe('mutation reentrancy', () => {
  it('blocks a second mutation while pending and allows a retry after success or failure', async () => {
    const { guardMutation, mutationPending } = useMutation()
    const operation = vi.fn()
    let finish
    operation.mockImplementationOnce(() => new Promise((resolve) => { finish = resolve }))
    const submit = guardMutation(operation)

    const request = submit('registro')
    expect(mutationPending.value).toBe(true)
    await expect(submit('registro')).resolves.toBeUndefined()
    expect(operation).toHaveBeenCalledExactlyOnceWith('registro')
    finish(42)
    await expect(request).resolves.toBe(42)
    expect(mutationPending.value).toBe(false)

    operation.mockRejectedValueOnce(new Error('falló'))
    await expect(submit()).rejects.toThrow('falló')
    expect(mutationPending.value).toBe(false)
    operation.mockResolvedValueOnce(43)
    await expect(submit()).resolves.toBe(43)
  })
})
