import { AxiosError, AxiosHeaders, type InternalAxiosRequestConfig } from 'axios'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import {
    getCachedApiResponse,
    getPendingWrites,
    removePendingWrite
} from './offlineStorage'
import { useAuthStore } from '../store/authStore'
import { retryPendingWrite } from './offline/sync'

let bprApi: typeof import('./client').bprApi

const setOnline = (online: boolean) => {
    Object.defineProperty(navigator, 'onLine', {
        configurable: true,
        value: online
    })
}

const failedNetworkAdapter = (config: InternalAxiosRequestConfig) =>
    Promise.reject(new AxiosError('Network unavailable', AxiosError.ERR_NETWORK, config))

const failedResponseAdapter = (status: number) => (config: InternalAxiosRequestConfig) =>
    Promise.reject(new AxiosError(
        `Request failed with status ${status}`,
        AxiosError.ERR_BAD_REQUEST,
        config,
        undefined,
        {
            data: { message: 'Rejected' },
            status,
            statusText: status === 409 ? 'Conflict' : 'Unprocessable Entity',
            headers: new AxiosHeaders(),
            config
        }
    ))

const decodeData = (data: unknown) => typeof data === 'string' ? JSON.parse(data) : data

describe('offline API client', () => {
    const userId = `client-offline-${crypto.randomUUID()}`
    const customerUrl = `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`

    beforeAll(async () => {
        vi.spyOn(window, 'setInterval').mockReturnValue(
            0 as unknown as ReturnType<typeof window.setInterval>
        )
        ;({ bprApi } = await import('./client'))
    })

    beforeEach(() => {
        setOnline(false)
        useAuthStore.getState().setAuth('test-token', {
            id: userId,
            email: 'offline-test@example.invalid',
            fullName: 'Offline Test User',
            avatarUrl: null,
            isPlatformAdmin: false,
            businessAccesses: []
        })
    })

    afterAll(() => {
        useAuthStore.getState().logout()
    })

    it('serves a cached GET response only to its owning user after a network failure', async () => {
        const cachedData = [{ id: 'cached-customer' }]
        const onlineAdapter = vi.fn(async (config: InternalAxiosRequestConfig) => ({
            data: cachedData,
            status: 200,
            statusText: 'OK',
            headers: new AxiosHeaders(),
            config
        }))
        bprApi.defaults.adapter = onlineAdapter
        await bprApi.get(customerUrl)

        bprApi.defaults.adapter = failedNetworkAdapter
        const response = await bprApi.get(customerUrl)
        expect(response.data).toEqual(cachedData)
        expect(response.headers['x-sbm-offline-cache']).toBe('true')

        useAuthStore.getState().setAuth('other-token', {
            id: `${userId}-other`,
            email: 'other@example.invalid',
            fullName: 'Other User',
            avatarUrl: null,
            isPlatformAdmin: false,
            businessAccesses: []
        })
        await expect(bprApi.get(customerUrl)).rejects.toMatchObject({
            code: AxiosError.ERR_NETWORK
        })
        expect(await getCachedApiResponse(`${userId}-other`, bprApi.getUri({ url: customerUrl }))).toBeUndefined()
    })

    it('does not queue appointment slot lookups or other non-replayable writes', async () => {
        bprApi.defaults.adapter = failedNetworkAdapter
        await expect(bprApi.post('/api/bpr/test-bakery/appointments/slots', {}))
            .rejects.toMatchObject({ code: AxiosError.ERR_NETWORK })
        expect(await getPendingWrites(userId)).toEqual([])
    })

    it.each([
        [409, 'conflict'],
        [422, 'failed']
    ] as const)('keeps a rejected replay for review (HTTP %i)', async (status, expectedStatus) => {
        bprApi.defaults.adapter = failedNetworkAdapter
        await bprApi.post(
            `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`,
            { fullName: 'Pending customer' }
        )
        const queued = await getPendingWrites(userId)
        expect(queued).toHaveLength(1)

        bprApi.defaults.adapter = failedResponseAdapter(status)
        setOnline(true)
        window.dispatchEvent(new Event('online'))

        await vi.waitFor(async () => {
            expect(await getPendingWrites(userId)).toMatchObject([
                { id: queued[0].id, status: expectedStatus }
            ])
        })
    })

    it('continues synchronizing later writes after an earlier write is rejected', async () => {
        bprApi.defaults.adapter = failedNetworkAdapter
        await bprApi.post(
            `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`,
            { fullName: 'Rejected customer' }
        )
        await bprApi.post(
            `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`,
            { fullName: 'Later customer' }
        )
        const queued = await getPendingWrites(userId)
        expect(queued).toHaveLength(2)

        const replayAdapter = vi.fn(async (config: InternalAxiosRequestConfig) => {
            if (decodeData(config.data)?.fullName === 'Rejected customer') {
                return Promise.reject(new AxiosError(
                    'Request failed with status 422',
                    AxiosError.ERR_BAD_REQUEST,
                    config,
                    undefined,
                    {
                        data: { message: 'Rejected' },
                        status: 422,
                        statusText: 'Unprocessable Entity',
                        headers: new AxiosHeaders(),
                        config
                    }
                ))
            }
            return {
                data: { id: 'later-customer' },
                status: 201,
                statusText: 'Created',
                headers: new AxiosHeaders(),
                config
            }
        })
        bprApi.defaults.adapter = replayAdapter
        setOnline(true)
        window.dispatchEvent(new Event('online'))

        await vi.waitFor(async () => {
            expect(replayAdapter).toHaveBeenCalledTimes(2)
            expect(await getPendingWrites(userId)).toEqual(expect.arrayContaining([
                expect.objectContaining({ id: queued[0].id, status: 'failed' })
            ]))
        })
    })

    it('keeps writes pending and stops the queue during a temporary server failure', async () => {
        bprApi.defaults.adapter = failedNetworkAdapter
        await bprApi.post(
            `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`,
            { fullName: 'Temporary failure' }
        )
        await bprApi.post(
            `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`,
            { fullName: 'Must wait' }
        )

        const queued = await getPendingWrites(userId)
        const replayAdapter = vi.fn(failedResponseAdapter(503))
        bprApi.defaults.adapter = replayAdapter
        setOnline(true)
        window.dispatchEvent(new Event('online'))

        await vi.waitFor(async () => {
            expect(replayAdapter).toHaveBeenCalledTimes(1)
            expect(await getPendingWrites(userId)).toMatchObject([
                { id: queued[0].id, status: 'pending', lastError: expect.stringContaining('HTTP 503') },
                { id: queued[1].id, status: 'pending' }
            ])
        })
    })

    it('manually retries a selected write without replaying a failed earlier customer', async () => {
        bprApi.defaults.adapter = failedNetworkAdapter
        await bprApi.post(
            `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`,
            { fullName: 'Earlier customer' }
        )
        await bprApi.post(
            `/api/bpr/test-bakery/customers?offline-test=${crypto.randomUUID()}`,
            { fullName: 'Selected customer' }
        )
        const queued = await getPendingWrites(userId)

        const replayAdapter = vi.fn(async (config: InternalAxiosRequestConfig) => ({
            data: { id: 'selected-customer' },
            status: 201,
            statusText: 'Created',
            headers: new AxiosHeaders(),
            config
        }))
        bprApi.defaults.adapter = replayAdapter
        setOnline(true)

        await retryPendingWrite(queued[1].id)

        expect(replayAdapter).toHaveBeenCalledTimes(1)
        expect(decodeData(replayAdapter.mock.calls[0][0].data)).toMatchObject({ fullName: 'Selected customer' })
        expect(await getPendingWrites(userId)).toMatchObject([
            { id: queued[0].id, status: 'pending' }
        ])
    })

    afterEach(async () => {
        bprApi.defaults.adapter = undefined
        for (const write of await getPendingWrites(userId)) {
            await removePendingWrite(write.id)
        }
    })
})
