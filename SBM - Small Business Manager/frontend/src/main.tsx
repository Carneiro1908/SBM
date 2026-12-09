// src/main.tsx
// Application entry point: mounts the React app and sets up global providers.

import React from 'react'
import ReactDOM from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import App from './App'
import './index.css'
import { useAuthStore } from './core/store/authStore'

if ('serviceWorker' in navigator && import.meta.env.PROD) {
    window.addEventListener('load', () => {
        void navigator.serviceWorker.register('/service-worker.js').catch((error: unknown) => {
            console.error('Não foi possível ativar o suporte offline.', error)
        })
    })
}

// React Query client: deduplicated requests, automatic re-fetching on focus
const queryClient = new QueryClient({
    defaultOptions: {
        queries: {
            staleTime: 1000 * 60 * 2,   // 2 minutes before re-fetching
            retry: 1,
            refetchOnWindowFocus: false,
            networkMode: 'always'
        },
        mutations: { networkMode: 'always' }
    }
})

let activeUserId = useAuthStore.getState().user?.id ?? null
useAuthStore.subscribe((state) => {
    const nextUserId = state.user?.id ?? null
    if (nextUserId !== activeUserId) {
        queryClient.clear()
        activeUserId = nextUserId
    }
})

ReactDOM.createRoot(document.getElementById('root')!).render(
    <React.StrictMode>
        <QueryClientProvider client={queryClient}>
            <App />
        </QueryClientProvider>
    </React.StrictMode>
)
