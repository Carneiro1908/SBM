import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import GuidePage from './GuidePage'

describe('GuidePage', () => {
    it('shows the complete business guide with working module links', () => {
        render(
            <MemoryRouter initialEntries={['/bakery/guide']}>
                <GuidePage />
            </MemoryRouter>
        )

        expect(screen.getByRole('heading', { name: /guia de utilização · padaria/i })).toBeInTheDocument()
        expect(screen.getByRole('heading', { name: /produtos/i })).toBeInTheDocument()
        expect(screen.getByRole('link', { name: 'Encomendas' })).toHaveAttribute('href', '/bakery/orders')
    })

    it('includes account blocking guidance in the platform administration guide', () => {
        render(
            <MemoryRouter initialEntries={['/admin/guide']}>
                <GuidePage adminMode />
            </MemoryRouter>
        )

        expect(screen.getByRole('heading', { name: /administração da plataforma/i })).toBeInTheDocument()
        expect(screen.getByText('Bloquear acesso')).toBeInTheDocument()
        expect(screen.queryByRole('link', { name: 'Encomendas' })).not.toBeInTheDocument()
    })
})
