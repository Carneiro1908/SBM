import axios, { AxiosHeaders, type AxiosInstance, type AxiosResponse } from 'axios'
import type { InternalAxiosRequestConfig } from 'axios'
import { useAuthStore } from '../../store/authStore'
import {
    addPendingWrite,
    cacheApiResponse,
    getCachedApiResponse,
    notifyOfflineStateChanged
} from '../offlineStorage'
import { canQueueOffline, getQueuedPayload } from './policy'
import { installOfflineSync } from './sync'

type OfflineRequestConfig = InternalAxiosRequestConfig & { _offlineReplay?: boolean }

export function installOfflineSupport(resourceApi: AxiosInstance) {
    resourceApi.interceptors.response.use(
        async (response) => cacheSuccessfulGet(resourceApi, response),
        async (error: unknown) => recoverOfflineRequest(resourceApi, error)
    )
    installOfflineSync(resourceApi)
}

async function cacheSuccessfulGet(resourceApi: AxiosInstance, response: AxiosResponse) {
    window.dispatchEvent(new Event('sbm-offline-connected'))
    if (response.config.method?.toUpperCase() !== 'GET') return response

    const userId = useAuthStore.getState().user?.id
    if (!userId) return response

    try {
        await cacheApiResponse(userId, resourceApi.getUri(response.config), response.data)
    } catch (storageError) {
        console.error('Falha ao guardar a resposta da API para uso offline.', storageError)
    }
    return response
}

async function recoverOfflineRequest(resourceApi: AxiosInstance, error: unknown) {
    const requestError = axios.isAxiosError(error) ? error : undefined
    const config = requestError?.config as OfflineRequestConfig | undefined
    const userId = useAuthStore.getState().user?.id
    if (!requestError || requestError.response || !config || !userId) return Promise.reject(error)

    if (config.method?.toUpperCase() === 'GET') {
        try {
            const cachedData = await getCachedApiResponse(userId, resourceApi.getUri(config))
            if (cachedData !== undefined) {
                window.dispatchEvent(new Event('sbm-offline-detected'))
                return {
                    data: cachedData,
                    status: 200,
                    statusText: 'Offline cache',
                    headers: AxiosHeaders.from({ 'x-sbm-offline-cache': 'true' }),
                    config,
                    request: requestError.request
                } satisfies AxiosResponse
            }
        } catch (storageError) {
            console.error('Falha ao ler a cache offline da API.', storageError)
        }
        return Promise.reject(error)
    }

    if (config._offlineReplay || !canQueueOffline(resourceApi.getUri(config), config)) {
        return Promise.reject(error)
    }

    const queued = await addPendingWrite({
        userId,
        url: config.url ?? '',
        method: config.method?.toUpperCase() ?? 'POST',
        data: getQueuedPayload(resourceApi.getUri(config), config),
        params: config.params
    })
    window.dispatchEvent(new Event('sbm-offline-detected'))
    notifyOfflineStateChanged()
    return {
        data: { offlineQueued: true, queueId: queued.id },
        status: 202,
        statusText: 'Queued for synchronization',
        headers: AxiosHeaders.from({ 'x-sbm-offline-queued': 'true' }),
        config,
        request: requestError.request
    } satisfies AxiosResponse
}
