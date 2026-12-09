export type { PendingWrite, PendingWriteStatus } from './offline/outboxStorage'
export {
    addPendingWrite,
    getPendingWrites,
    removePendingWrite,
    updatePendingWrite
} from './offline/outboxStorage'
export {
    cacheApiResponse,
    clearCachedResponsesForUser,
    getCachedApiResponse
} from './offline/responseCache'

export function notifyOfflineStateChanged() {
    window.dispatchEvent(new Event('sbm-offline-state-changed'))
}
