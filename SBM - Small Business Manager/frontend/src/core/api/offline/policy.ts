import type { InternalAxiosRequestConfig } from 'axios'

const neverReplay = /\/predictive(?:\/|$)|\/appointments\/slots(?:\/|$)|\/financial\/import-pos(?:\/|$)/i
const replayableRoutes: Record<string, RegExp[]> = {
    POST: [
        /^\/api\/(?:bpr|groceries)\/[^/]+\/(?:products(?:\/categories)?|customers|appointments|orders|inventory|inventory\/[^/]+\/movements|production-plans|financial\/transactions|waste)\/?$/i
    ],
    PUT: [
        /^\/api\/(?:bpr|groceries)\/[^/]+\/(?:products\/[^/]+|products\/categories\/[^/]+|customers\/[^/]+|inventory\/[^/]+|production-plans\/[^/]+)\/?$/i,
        /^\/api\/(?:products|grocery-products)\/[^/]+\/recipe\/?$/i
    ],
    PATCH: [
        /^\/api\/(?:bpr|groceries)\/[^/]+\/(?:appointments\/[^/]+\/status|orders\/[^/]+\/status)\/?$/i
    ],
    DELETE: [
        /^\/api\/(?:bpr|groceries)\/[^/]+\/(?:products\/[^/]+|customers\/[^/]+|appointments\/[^/]+)\/?$/i
    ]
}

export function getRequestPath(apiUrl: string) {
    return new URL(apiUrl, window.location.origin).pathname
}

export function canQueueOffline(apiUrl: string, config: InternalAxiosRequestConfig) {
    const method = config.method?.toUpperCase()
    if (!method) return false

    const path = getRequestPath(apiUrl)
    if (neverReplay.test(path)) return false
    return replayableRoutes[method]?.some((route) => route.test(path)) ?? false
}

export function getQueuedPayload(apiUrl: string, config: InternalAxiosRequestConfig) {
    const path = getRequestPath(apiUrl)
    if (config.method?.toUpperCase() !== 'POST' || !/\/appointments\/?$/i.test(path)) {
        return config.data
    }

    const wasSerialized = typeof config.data === 'string'
    let data: unknown
    try {
        data = wasSerialized ? JSON.parse(config.data) : config.data
    } catch {
        return config.data
    }
    if (!data || typeof data !== 'object' || Array.isArray(data)) return config.data

    const safePayload = { ...data, sendReminderNotification: false }
    return wasSerialized ? JSON.stringify(safePayload) : safePayload
}
