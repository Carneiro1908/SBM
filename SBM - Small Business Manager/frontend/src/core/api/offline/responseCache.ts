import { getDatabase, requestResult, RESPONSE_STORE } from './database'

interface CachedApiResponse {
    key: string
    data: unknown
    cachedAt: number
}

export async function cacheApiResponse(userId: string, url: string, data: unknown) {
    const entry: CachedApiResponse = { key: `${userId}:${url}`, data, cachedAt: Date.now() }
    await requestResult(RESPONSE_STORE, 'readwrite', (store) => store.put(entry))
}

export async function getCachedApiResponse(userId: string, url: string) {
    const entry = await requestResult<CachedApiResponse | undefined>(
        RESPONSE_STORE,
        'readonly',
        (store) => store.get(`${userId}:${url}`)
    )
    return entry?.data
}

export async function clearCachedResponsesForUser(userId: string) {
    const database = await getDatabase()
    await new Promise<void>((resolve, reject) => {
        const transaction = database.transaction(RESPONSE_STORE, 'readwrite')
        const store = transaction.objectStore(RESPONSE_STORE)
        const range = IDBKeyRange.bound(`${userId}:`, `${userId}:\uffff`)
        const request = store.delete(range)
        request.onerror = () => reject(request.error ?? new Error('Não foi possível limpar os dados offline.'))
        transaction.oncomplete = () => resolve()
        transaction.onabort = () => reject(transaction.error ?? new Error('A limpeza da cache offline foi cancelada.'))
        transaction.onerror = () => reject(transaction.error ?? new Error('Não foi possível limpar os dados offline.'))
    })
}
