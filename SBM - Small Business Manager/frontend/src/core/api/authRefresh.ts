import { AxiosError, type AxiosInstance, type InternalAxiosRequestConfig } from 'axios'
import { clearCachedResponsesForUser } from './offlineStorage'
import { useAuthStore } from '../store/authStore'

type RetryConfig = InternalAxiosRequestConfig & { _retry?: boolean }

const AUTH_ROUTES = [
    '/api/auth/login',
    '/api/auth/refresh',
    '/api/auth/authenticator/setup',
    '/api/auth/authenticator/verify'
]

export function installAuthRefresh(authApi: AxiosInstance, ...resourceApis: AxiosInstance[]) {
    let refreshInFlight: Promise<string> | undefined

    const createUnauthorizedHandler = (requestApi: AxiosInstance) => async (error: unknown) => {
        const requestError = error as AxiosError
        const original = requestError.config as RetryConfig | undefined
        const isAuthRoute = AUTH_ROUTES.some((route) => original?.url?.includes(route))

        if (requestError.response?.status !== 401 || !original || original._retry || isAuthRoute) {
            return Promise.reject(error)
        }

        original._retry = true

        try {
            refreshInFlight ??= authApi
                .post<{ accessToken: string }>('/api/auth/refresh')
                .then(({ data }) => data.accessToken)
                .finally(() => { refreshInFlight = undefined })

            const accessToken = await refreshInFlight
            useAuthStore.getState().setAccessToken(accessToken)
            original.headers.Authorization = `Bearer ${accessToken}`
            return requestApi.request(original)
        } catch (refreshError) {
            if ((refreshError as AxiosError).response?.status === 401) {
                const userId = useAuthStore.getState().user?.id
                if (userId) {
                    void clearCachedResponsesForUser(userId).catch((storageError) => {
                        console.error('Falha ao limpar os dados offline após expirar a sessão.', storageError)
                    })
                }
                useAuthStore.getState().logout()
            }
            return Promise.reject(error)
        }
    }

    authApi.interceptors.response.use(undefined, createUnauthorizedHandler(authApi))
    resourceApis.forEach((resourceApi) => resourceApi.interceptors.response.use(undefined, createUnauthorizedHandler(resourceApi)))
}
