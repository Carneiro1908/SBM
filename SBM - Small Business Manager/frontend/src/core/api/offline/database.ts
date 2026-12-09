const DATABASE_NAME = 'sbm-offline'
const DATABASE_VERSION = 2
export const RESPONSE_STORE = 'api-responses'
export const OUTBOX_STORE = 'outbox'
export const OUTBOX_USER_ORDER_INDEX = 'user-created-at'

let databasePromise: Promise<IDBDatabase> | undefined

export function getDatabase() {
    if (!('indexedDB' in window)) {
        return Promise.reject(new Error('Este navegador não suporta armazenamento offline.'))
    }

    databasePromise ??= new Promise((resolve, reject) => {
        const request = indexedDB.open(DATABASE_NAME, DATABASE_VERSION)
        request.onupgradeneeded = () => {
            const database = request.result
            if (!database.objectStoreNames.contains(RESPONSE_STORE)) {
                database.createObjectStore(RESPONSE_STORE, { keyPath: 'key' })
            }
            const outbox = database.objectStoreNames.contains(OUTBOX_STORE)
                ? request.transaction!.objectStore(OUTBOX_STORE)
                : database.createObjectStore(OUTBOX_STORE, { keyPath: 'id' })
            if (!outbox.indexNames.contains(OUTBOX_USER_ORDER_INDEX)) {
                outbox.createIndex(OUTBOX_USER_ORDER_INDEX, ['userId', 'createdAt'])
            }
        }
        request.onsuccess = () => resolve(request.result)
        request.onerror = () => reject(request.error ?? new Error('Não foi possível abrir a base de dados offline.'))
        request.onblocked = () => reject(new Error('A base de dados offline está bloqueada por outra janela.'))
    })

    return databasePromise
}

export async function requestResult<T>(
    storeName: string,
    mode: IDBTransactionMode,
    action: (store: IDBObjectStore) => IDBRequest<T>
) {
    const database = await getDatabase()

    return new Promise<T>((resolve, reject) => {
        const transaction = database.transaction(storeName, mode)
        let result: T
        try {
            const request = action(transaction.objectStore(storeName))
            request.onsuccess = () => { result = request.result }
            request.onerror = () => reject(request.error ?? new Error('A operação de armazenamento offline falhou.'))
        } catch (error) {
            reject(error)
            transaction.abort()
            return
        }
        transaction.oncomplete = () => resolve(result)
        transaction.onabort = () => reject(transaction.error ?? new Error('A operação de armazenamento offline foi cancelada.'))
        transaction.onerror = () => reject(transaction.error ?? new Error('A operação de armazenamento offline falhou.'))
    })
}
