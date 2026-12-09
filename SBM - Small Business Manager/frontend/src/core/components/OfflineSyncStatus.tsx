import { useCallback, useEffect, useRef, useState } from 'react'
import { useAuthStore } from '../store/authStore'
import { discardPendingWrite, retryPendingWrite } from '../api/offline/sync'
import { getPendingWrites, PendingWrite } from '../api/offlineStorage'

export default function OfflineSyncStatus() {
    const userId = useAuthStore((state) => state.user?.id)
    const [isOnline, setIsOnline] = useState(navigator.onLine)
    const [writes, setWrites] = useState<PendingWrite[]>([])
    const [storageError, setStorageError] = useState('')
    const [isOpen, setIsOpen] = useState(false)
    const [syncingWriteId, setSyncingWriteId] = useState<string | null>(null)
    const isMounted = useRef(false)
    const refreshRequest = useRef(0)

    const refreshWrites = useCallback(async () => {
        const requestId = ++refreshRequest.current
        if (!userId) {
            if (!isMounted.current) return
            setWrites([])
            setStorageError('')
            return
        }

        try {
            const pendingWrites = await getPendingWrites(userId)
            if (!isMounted.current || requestId !== refreshRequest.current) return
            setWrites(pendingWrites)
            setStorageError('')
        } catch (error) {
            if (!isMounted.current || requestId !== refreshRequest.current) return
            console.error('Falha ao consultar as alterações offline pendentes.', error)
            setStorageError('Não foi possível consultar as alterações guardadas neste dispositivo.')
        }
    }, [userId])

    useEffect(() => {
        isMounted.current = true
        const handleOnline = () => setIsOnline(true)
        const handleOffline = () => setIsOnline(false)
        const handleOfflineDetected = () => setIsOnline(false)

        window.addEventListener('online', handleOnline)
        window.addEventListener('offline', handleOffline)
        window.addEventListener('sbm-offline-detected', handleOfflineDetected)
        window.addEventListener('sbm-offline-connected', handleOnline)
        window.addEventListener('sbm-offline-state-changed', refreshWrites)
        void refreshWrites()

        return () => {
            isMounted.current = false
            refreshRequest.current += 1
            window.removeEventListener('online', handleOnline)
            window.removeEventListener('offline', handleOffline)
            window.removeEventListener('sbm-offline-detected', handleOfflineDetected)
            window.removeEventListener('sbm-offline-connected', handleOnline)
            window.removeEventListener('sbm-offline-state-changed', refreshWrites)
        }
    }, [refreshWrites])

    const pendingCount = writes.filter((write) => write.status === 'pending').length
    const issueCount = writes.length - pendingCount
    const statusLabel = !isOnline
        ? 'Sem ligação'
        : issueCount > 0
            ? `${issueCount} por rever`
            : pendingCount > 0
                ? `${pendingCount} por sincronizar`
                : 'Ligado'

    const handleDiscard = async (write: PendingWrite) => {
        if (!window.confirm('Eliminar esta alteração guardada neste dispositivo?')) return
        try {
            await discardPendingWrite(write.id)
        } catch (error) {
            console.error('Falha ao eliminar a alteração offline.', error)
            setStorageError('Não foi possível eliminar esta alteração.')
        }
    }

    const handleRetry = async (write: PendingWrite) => {
        setSyncingWriteId(write.id)
        try {
            await retryPendingWrite(write.id)
        } catch (error) {
            console.error('Falha ao voltar a tentar a alteração offline.', error)
            setStorageError(error instanceof Error ? error.message : 'Não foi possível voltar a tentar esta alteração.')
        } finally {
            setSyncingWriteId(null)
        }
    }

    return (
        <div className="offline-status">
            <button
                type="button"
                className={`offline-status-button${!isOnline || issueCount > 0 ? ' attention' : ''}`}
                aria-expanded={isOpen}
                aria-controls="offline-status-panel"
                onClick={() => setIsOpen((open) => !open)}
            >
                <span className={`offline-status-dot${isOnline ? ' online' : ''}`} aria-hidden="true" />
                <span>{statusLabel}</span>
            </button>
            {isOpen && (
                <section className="offline-status-panel" id="offline-status-panel" aria-label="Estado offline">
                    <div className="offline-status-panel-header">
                        <strong>{isOnline ? 'Ligação disponível' : 'A trabalhar offline'}</strong>
                        <button type="button" className="offline-panel-close" aria-label="Fechar" onClick={() => setIsOpen(false)}>×</button>
                    </div>
                    <p className="text-sm text-muted">
                        {pendingCount > 0
                            ? isOnline
                                ? 'Há alterações por enviar. A ligação ao dispositivo está disponível, mas o servidor pode estar temporariamente indisponível.'
                                : 'As alterações guardadas serão enviadas quando a ligação voltar. Podem não aparecer nas listas até serem sincronizadas.'
                            : 'Os dados consultados anteriormente ficam disponíveis neste dispositivo.'}
                    </p>
                    {storageError && <p className="offline-storage-error" role="alert">{storageError}</p>}
                    {writes.length > 0 && (
                        <ul className="offline-write-list">
                            {writes.map((write) => (
                                <li key={write.id} className="offline-write-item">
                                    <div>
                                        <strong>{write.method}</strong>
                                        <span className="offline-write-path">{write.url}</span>
                                        <span className="text-muted">{new Date(write.createdAt).toLocaleString()}</span>
                                        <span className={`offline-write-state ${write.status}`}>
                                            {write.status === 'pending'
                                                ? 'Por sincronizar'
                                                : write.status === 'conflict'
                                                    ? 'Conflito: reveja antes de repetir'
                                                    : 'Erro: sincronização recusada'}
                                        </span>
                                        {write.error && <span className="offline-write-error">{write.error}</span>}
                                        {write.lastError && <span className="offline-write-error">{write.lastError}</span>}
                                    </div>
                                    {write.status === 'pending' ? (
                                        <div className="offline-write-actions">
                                            <button type="button" className="btn btn-secondary btn-sm" disabled={!isOnline || syncingWriteId !== null} onClick={() => void handleRetry(write)}>
                                                {syncingWriteId === write.id ? 'A sincronizar…' : 'Sincronizar agora'}
                                            </button>
                                            <button type="button" className="btn btn-danger btn-sm" onClick={() => void handleDiscard(write)}>
                                                Eliminar
                                            </button>
                                        </div>
                                    ) : (
                                        <div className="offline-write-actions">
                                            <button type="button" className="btn btn-secondary btn-sm" disabled={!isOnline || syncingWriteId !== null} onClick={() => void handleRetry(write)}>
                                                {syncingWriteId === write.id ? 'A sincronizar…' : 'Tentar novamente'}
                                            </button>
                                            <button type="button" className="btn btn-danger btn-sm" onClick={() => void handleDiscard(write)}>
                                                Eliminar
                                            </button>
                                        </div>
                                    )}
                                </li>
                            ))}
                        </ul>
                    )}
                </section>
            )}
        </div>
    )
}
