import { fireEvent, render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, useLocation } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { useAuthStore } from '../store/authStore'
import Layout from './Layout'

vi.mock('../hooks/useAuth', () => ({
    useLogout: () => ({
        mutateAsync: vi.fn(),
        isPending: false
    })
}))

function CurrentPath() {
    const location = useLocation()
    return <output aria-label="Current path">{location.pathname}</output>
}

function renderLayout() {
    const queryClient = new QueryClient({
        defaultOptions: { queries: { retry: false } }
    })

    return render(
        <QueryClientProvider client={queryClient}>
            <MemoryRouter
                initialEntries={['/orders']}
                future={{ v7_relativeSplatPath: true, v7_startTransition: true }}
            >
                <Layout
                    appName="Bakery"
                    appIcon="🥐"
                    menuItems={[{ id: 'orders', label: 'Orders', icon: '📦', to: '/orders' }]}
                >
                    <CurrentPath />
                </Layout>
            </MemoryRouter>
        </QueryClientProvider>
    )
}

describe('mobile navigation menu', () => {
    afterEach(() => {
        useAuthStore.getState().logout()
    })

    it('opens and closes with the toggle and backdrop accessibly', () => {
        useAuthStore.getState().setAuth('token', {
            id: 'mobile-layout-test',
            email: 'mobile@example.test',
            fullName: 'Mobile Test',
            avatarUrl: null,
            isPlatformAdmin: false,
            businessAccesses: []
        })

        renderLayout()

        const toggle = screen.getByRole('button', { name: 'Abrir menu' })
        expect(toggle).toHaveAttribute('aria-expanded', 'false')

        fireEvent.click(toggle)
        expect(screen.getByRole('button', { name: 'Fechar menu' }))
            .toHaveAttribute('aria-expanded', 'true')
        expect(document.querySelector('.sidebar')).toHaveClass('open')

        fireEvent.click(screen.getByRole('button', { name: 'Fechar menu de navegação' }))
        expect(screen.getByRole('button', { name: 'Abrir menu' }))
            .toHaveAttribute('aria-expanded', 'false')
    })

    it('closes after selecting a navigation destination', () => {
        useAuthStore.getState().setAuth('token', {
            id: 'mobile-layout-test',
            email: 'mobile@example.test',
            fullName: 'Mobile Test',
            avatarUrl: null,
            isPlatformAdmin: false,
            businessAccesses: []
        })

        renderLayout()
        fireEvent.click(screen.getByRole('button', { name: 'Abrir menu' }))
        fireEvent.click(screen.getByRole('link', { name: /Orders/ }))

        expect(screen.getByLabelText('Current path')).toHaveTextContent('/orders')
        expect(screen.getByRole('button', { name: 'Abrir menu' }))
            .toHaveAttribute('aria-expanded', 'false')
    })
})
