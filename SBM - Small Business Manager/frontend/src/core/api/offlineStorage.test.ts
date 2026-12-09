import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import {
    addPendingWrite,
    cacheApiResponse,
    clearCachedResponsesForUser,
    getCachedApiResponse,
    getPendingWrites,
    removePendingWrite,
    updatePendingWrite
} from './offlineStorage'

describe('offline storage', () => {
    let userId: string
    const cachedUrl = '/api/bpr/test-bakery/customers'
    const otherUserId = 'offline-storage-other-user'

    beforeEach(() => {
        userId = `offline-storage-${crypto.randomUUID()}`
    })

    afterEach(async () => {
        await clearCachedResponsesForUser(userId)
        await clearCachedResponsesForUser(otherUserId)
        for (const write of [
            ...await getPendingWrites(userId),
            ...await getPendingWrites(otherUserId)
        ]) {
            await removePendingWrite(write.id)
        }
    })

    it('caches responses per user and only clears the selected user’s cache', async () => {
        const firstUserData = [{ id: 'customer-a' }]
        const otherUserData = [{ id: 'customer-b' }]

        await cacheApiResponse(userId, cachedUrl, firstUserData)
        await cacheApiResponse(otherUserId, cachedUrl, otherUserData)

        expect(await getCachedApiResponse(userId, cachedUrl)).toEqual(firstUserData)
        expect(await getCachedApiResponse(otherUserId, cachedUrl)).toEqual(otherUserData)

        await clearCachedResponsesForUser(userId)

        expect(await getCachedApiResponse(userId, cachedUrl)).toBeUndefined()
        expect(await getCachedApiResponse(otherUserId, cachedUrl)).toEqual(otherUserData)
    })

    it('stores queued writes, filters them by user, updates status, and removes them', async () => {
        const firstWrite = await addPendingWrite({
            userId,
            url: '/api/bpr/test-bakery/customers',
            method: 'POST',
            data: { fullName: 'A Customer' }
        })
        const nextWrite = await addPendingWrite({
            userId,
            url: '/api/bpr/test-bakery/customers',
            method: 'POST',
            data: { fullName: 'Next Customer' }
        })
        await addPendingWrite({
            userId: otherUserId,
            url: '/api/bpr/test-bakery/customers',
            method: 'POST',
            data: { fullName: 'Another Customer' }
        })

        expect(firstWrite).toMatchObject({ userId, status: 'pending' })
        expect(firstWrite.id).toBeTruthy()
        expect(firstWrite.createdAt).toEqual(expect.any(Number))
        expect(nextWrite.createdAt).toBeGreaterThan(firstWrite.createdAt)
        expect(await getPendingWrites(userId)).toEqual([firstWrite, nextWrite])
        expect(await getPendingWrites(otherUserId)).toHaveLength(1)

        await updatePendingWrite(firstWrite.id, { status: 'conflict', error: 'conflict' })
        expect(await getPendingWrites(userId)).toEqual([
            { ...firstWrite, status: 'conflict', error: 'conflict' },
            nextWrite
        ])

        await removePendingWrite(firstWrite.id)
        expect(await getPendingWrites(userId)).toEqual([nextWrite])
    })
})
