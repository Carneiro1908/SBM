import { getDatabase, OUTBOX_STORE, OUTBOX_USER_ORDER_INDEX, requestResult } from './database'

export type PendingWriteStatus = 'pending' | 'conflict' | 'failed'

export interface PendingWrite {
    id: string
    userId: string
    url: string
    method: string
    data?: unknown
    params?: unknown
    createdAt: number
    status: PendingWriteStatus
    error?: string
    /** Last retryable transport/server error; the write remains queued. */
    lastError?: string
    lastAttemptAt?: number
}

export async function addPendingWrite(write: Omit<PendingWrite, 'id' | 'createdAt' | 'status'>) {
    const database = await getDatabase()
    return new Promise<PendingWrite>((resolve, reject) => {
        const transaction = database.transaction(OUTBOX_STORE, 'readwrite')
        const store = transaction.objectStore(OUTBOX_STORE)
        let entry: PendingWrite

        const userRange = IDBKeyRange.bound([write.userId, 0], [write.userId, Number.MAX_SAFE_INTEGER])
        const existingRequest = store.index(OUTBOX_USER_ORDER_INDEX).openCursor(userRange, 'prev')
        existingRequest.onsuccess = () => {
            const lastTimestamp = (existingRequest.result?.value as PendingWrite | undefined)?.createdAt ?? 0
            entry = {
                ...write,
                id: crypto.randomUUID(),
                createdAt: Math.max(Date.now(), lastTimestamp + 1),
                status: 'pending'
            }
            store.add(entry)
        }
        existingRequest.onerror = () => reject(existingRequest.error ?? new Error('Não foi possível ordenar a fila offline.'))
        transaction.oncomplete = () => resolve(entry)
        transaction.onabort = () => reject(transaction.error ?? new Error('A gravação offline foi cancelada.'))
        transaction.onerror = () => reject(transaction.error ?? new Error('Não foi possível guardar a alteração offline.'))
    })
}

export async function getPendingWrites(userId: string) {
    const range = IDBKeyRange.bound([userId, 0], [userId, Number.MAX_SAFE_INTEGER])
    return requestResult<PendingWrite[]>(OUTBOX_STORE, 'readonly', (store) =>
        store.index(OUTBOX_USER_ORDER_INDEX).getAll(range)
    )
}

export async function removePendingWrite(id: string) {
    await requestResult(OUTBOX_STORE, 'readwrite', (store) => store.delete(id))
}

export async function updatePendingWrite(
    id: string,
    changes: Partial<Pick<PendingWrite, 'status' | 'error' | 'lastError' | 'lastAttemptAt'>>
) {
    const database = await getDatabase()
    await new Promise<void>((resolve, reject) => {
        const transaction = database.transaction(OUTBOX_STORE, 'readwrite')
        const store = transaction.objectStore(OUTBOX_STORE)
        const getRequest = store.get(id)
        getRequest.onsuccess = () => {
            if (!getRequest.result) {
                transaction.abort()
                reject(new Error(`A alteração offline ${id} já não existe.`))
                return
            }
            store.put({ ...getRequest.result, ...changes })
        }
        getRequest.onerror = () => reject(getRequest.error ?? new Error('Não foi possível ler a alteração offline.'))
        transaction.oncomplete = () => resolve()
        transaction.onabort = () => reject(transaction.error ?? new Error('A atualização da fila offline foi cancelada.'))
        transaction.onerror = () => reject(transaction.error ?? new Error('Não foi possível atualizar a alteração offline.'))
    })
}
