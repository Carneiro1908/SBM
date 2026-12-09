import type { InternalAxiosRequestConfig } from 'axios'
import { describe, expect, it } from 'vitest'
import { canQueueOffline } from './policy'

function request(method: string) {
    return { method } as InternalAxiosRequestConfig
}

describe('offline replay policy', () => {
    it('allows only supported route and method combinations', () => {
        expect(canQueueOffline('/api/bpr/test/products', request('post'))).toBe(true)
        expect(canQueueOffline('/api/bpr/test/customers/customer-1', request('put'))).toBe(true)
        expect(canQueueOffline('/api/bpr/test/orders/order-1/status', request('patch'))).toBe(true)

        expect(canQueueOffline('/api/bpr/test/customers', request('delete'))).toBe(false)
        expect(canQueueOffline('/api/bpr/test/orders/order-1/status', request('post'))).toBe(false)
    })

    it('never queues lookups or operations with external side effects', () => {
        expect(canQueueOffline('/api/bpr/test/appointments/slots', request('post'))).toBe(false)
        expect(canQueueOffline('/api/bpr/test/notifications/ntfy/test', request('post'))).toBe(false)
    })
})
