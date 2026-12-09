// src/core/hooks/useAuth.ts
// Custom hook that wraps auth API calls with React Query mutations.

import { useMutation } from '@tanstack/react-query'
import { authApi } from '../api/client'
import { clearCachedResponsesForUser } from '../api/offlineStorage'
import { useAuthStore } from '../store/authStore'

interface LoginPayload { accountName: string; password: string }
interface RegisterPayload { email: string; password: string; fullName: string; phone?: string }

export function useLogin() {
    const setAuth = useAuthStore((s) => s.setAuth)

    return useMutation({
        mutationFn: async (payload: LoginPayload) => {
            const { data } = await authApi.post('/api/auth/login', payload)
            return data
        },
        onSuccess: (data) => {
            if (data.accessToken)
                setAuth(data.accessToken, data.user)
        }
    })
}

export function useBeginAuthenticatorSetup() {
    return useMutation({
        mutationFn: async (challengeToken: string) => {
            const { data } = await authApi.post('/api/auth/authenticator/setup', { challengeToken })
            return data as { secret: string; otpauthUri: string }
        }
    })
}

export function useVerifyAuthenticator() {
    const setAuth = useAuthStore((s) => s.setAuth)

    return useMutation({
        mutationFn: async (payload: { challengeToken: string; code: string }) => {
            const { data } = await authApi.post('/api/auth/authenticator/verify', payload)
            return data
        },
        onSuccess: (data) => {
            setAuth(data.accessToken, data.user)
        }
    })
}

export function useRegister() {
    const setAuth = useAuthStore((s) => s.setAuth)

    return useMutation({
        mutationFn: async (payload: RegisterPayload) => {
            const { data } = await authApi.post('/api/auth/register', payload)
            return data
        },
        onSuccess: (data) => {
            setAuth(data.accessToken, data.user)
        }
    })
}

export function useLogout() {
    const logout = useAuthStore((s) => s.logout)

    return useMutation({
        mutationFn: async () => {
            await authApi.post('/api/auth/logout')
        },
        onSettled: async () => {
            // Always clear the local state, even if the API call fails
            const userId = useAuthStore.getState().user?.id
            if (userId) {
                try {
                    await clearCachedResponsesForUser(userId)
                } catch (error) {
                    console.error('Falha ao limpar os dados offline ao terminar sessão.', error)
                }
            }
            logout()
        }
    })
}
