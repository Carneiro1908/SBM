// src/core/store/authStore.ts
// Zustand store for authentication state.
// Persisted to sessionStorage so the user stays logged in on page refresh
// (within the same browser session). For native app adaptation,
// replace sessionStorage with AsyncStorage.

import { create } from 'zustand'
import { persist, createJSONStorage } from 'zustand/middleware'

export interface BusinessAccess {
    businessTypeSlug: string
    businessTypeName: string
    role: string
    businessEntityId: string | null
}

export interface AuthUser {
    id: string
    email: string
    fullName: string
    avatarUrl: string | null
    isPlatformAdmin: boolean
    businessAccesses: BusinessAccess[]
}

interface AuthState {
    accessToken: string | null
    user: AuthUser | null
    isAuthenticated: boolean

    // Actions
    setAuth: (token: string, user: AuthUser) => void
    setAccessToken: (token: string) => void
    logout: () => void
}

export const useAuthStore = create<AuthState>()(
    persist(
        (set) => ({
            accessToken: null,
            user: null,
            isAuthenticated: false,

            setAuth: (token, user) => set({ accessToken: token, user, isAuthenticated: true }),
            setAccessToken: (token) => set({ accessToken: token }),
            logout: () => set({ accessToken: null, user: null, isAuthenticated: false })
        }),
        {
            name: 'sbm-auth',
            storage: createJSONStorage(() => sessionStorage),
            // Only persist the user object, not the access token
            // (it will be refreshed from the httpOnly cookie on next app load)
            partialize: (state) => ({ user: state.user, isAuthenticated: state.isAuthenticated })
        }
    )
)
