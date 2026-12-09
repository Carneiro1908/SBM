import type { AxiosError, AxiosInstance, InternalAxiosRequestConfig } from 'axios'
import { useAuthStore } from '../../store/authStore'
import {
    getPendingWrites,
    notifyOfflineStateChanged,
    removePendingWrite,
    updatePendingWrite
} from '../offlineStorage'
import type { PendingWrite } from './outboxStorage'

let api: AxiosInstance | undefined
let syncInFlight: Promise<void> | undefined

export function installOfflineSync(resourceApi: AxiosInstance) {
    api = resourceApi
    const resume = () => {
        if (navigator.onLine) void synchronize().catch(logSyncFailure)
    }

    window.addEventListener('online', () => {
        window.dispatchEvent(new Event('sbm-offline-connected'))
        resume()
    })
    window.addEventListener('focus', resume)
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'visible') resume()
    })
    window.setInterval(resume, 30_000)

    void synchronize().catch(logSyncFailure)
    useAuthStore.subscribe((state, previousState) => {
        if (state.user?.id && state.user.id !== previousState.user?.id) resume()
    })
}

function logSyncFailure(error: unknown) {
    console.error('Falha ao sincronizar as alterações offline.', error)
}

function synchronize(): Promise<void> {
    if (syncInFlight) return syncInFlight
    if (!api || !navigator.onLine || !useAuthStore.getState().user?.id) return Promise.resolve()

    syncInFlight = processQueue(api).finally(() => { syncInFlight = undefined })
    return syncInFlight
}

async function processQueue(resourceApi: AxiosInstance) {
    const userId = useAuthStore.getState().user?.id
    if (!userId) return

    const writes = await getPendingWrites(userId)
    for (const write of writes) {
        if (write.status !== 'pending') continue
        if (!navigator.onLine || useAuthStore.getState().user?.id !== userId) break

        const canContinue = await sendPendingWrite(resourceApi, write)
        if (!canContinue) break
    }
}

async function sendPendingWrite(resourceApi: AxiosInstance, write: PendingWrite): Promise<boolean> {
    try {
        await updatePendingWrite(write.id, { lastAttemptAt: Date.now(), lastError: undefined })
        await resourceApi.request({
            url: write.url,
            method: write.method,
            data: write.data,
            params: write.params,
            _offlineReplay: true
        } as InternalAxiosRequestConfig & { _offlineReplay: true })
        await removePendingWrite(write.id)
        notifyOfflineStateChanged()
        return true
    } catch (error) {
        const requestError = error as AxiosError
        const status = requestError.response?.status
        if (!status || status === 408 || status === 429 || status >= 500) {
            const message = status
                ? `Erro temporário do servidor (HTTP ${status}). A alteração continua na fila.`
                : `Sem resposta da API${requestError.code ? ` (${requestError.code})` : ''}: ${requestError.message}. A alteração continua na fila.`
            await updatePendingWrite(write.id, { lastAttemptAt: Date.now(), lastError: message })
            notifyOfflineStateChanged()
            return false
        }

        const isConflict = status === 409
        await updatePendingWrite(write.id, {
            status: isConflict ? 'conflict' : 'failed',
            error: isConflict
                ? 'O servidor recusou esta alteração por conflito. Reveja os dados antes de a repetir.'
                : `O servidor recusou esta alteração (HTTP ${status}).`
        })
        notifyOfflineStateChanged()
        return true
    }
}

/** Retry one selected row without replaying earlier failed writes. */
export function retryPendingWrite(id: string): Promise<void> {
    if (!api) return Promise.reject(new Error('A sincronização offline ainda não foi inicializada.'))
    if (syncInFlight) return syncInFlight.then(() => retryPendingWrite(id))

    const resourceApi = api
    syncInFlight = retryOne(resourceApi, id).finally(() => { syncInFlight = undefined })
    return syncInFlight
}

async function retryOne(resourceApi: AxiosInstance, id: string) {
    const userId = useAuthStore.getState().user?.id
    if (!userId) throw new Error('Inicie sessão para sincronizar as alterações guardadas.')
    const write = (await getPendingWrites(userId)).find((entry) => entry.id === id)
    if (!write) return
    if (!navigator.onLine) throw new Error('O dispositivo está sem ligação à internet.')

    await updatePendingWrite(id, { status: 'pending', error: undefined, lastError: undefined })
    notifyOfflineStateChanged()
    await sendPendingWrite(resourceApi, write)
}

export async function discardPendingWrite(id: string) {
    await removePendingWrite(id)
    notifyOfflineStateChanged()
}
