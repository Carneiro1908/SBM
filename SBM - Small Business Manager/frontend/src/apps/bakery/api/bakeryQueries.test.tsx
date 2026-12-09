import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, renderHook } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useUpdateProductionPlan } from './bakeryQueries'

const apiMock = vi.hoisted(() => ({
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    patch: vi.fn(),
    delete: vi.fn()
}))

vi.mock('../../../core/api/client', () => ({ bprApi: apiMock }))

describe('production plan mutations', () => {
    beforeEach(() => {
        vi.clearAllMocks()
        apiMock.put.mockResolvedValue({ data: { id: 'plan-1' } })
    })

    it('uses the API PUT route to update and confirm a production plan', async () => {
        const queryClient = new QueryClient({
            defaultOptions: { queries: { retry: false }, mutations: { retry: false } }
        })
        const wrapper = ({ children }: { children: React.ReactNode }) => (
            <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
        )
        const { result } = renderHook(() => useUpdateProductionPlan('bakery-1', ''), { wrapper })
        const payload = { id: 'plan-1', status: 'done', producedQty: 8 }

        await act(async () => {
            await result.current.mutateAsync(payload)
        })

        expect(apiMock.put).toHaveBeenCalledWith(
            '/api/bpr/bakery-1/production-plans/plan-1',
            payload
        )
        expect(apiMock.patch).not.toHaveBeenCalled()
        queryClient.clear()
    })
})