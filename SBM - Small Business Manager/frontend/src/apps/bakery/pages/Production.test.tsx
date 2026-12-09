import { fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import BakeryProduction from './Production'

const queryMocks = vi.hoisted(() => ({
    useProductionPlans: vi.fn(),
    useProducts: vi.fn(),
    useInventory: vi.fn(),
    useStaff: vi.fn(),
    useCreateProductionPlan: vi.fn(),
    useUpdateProductionPlan: vi.fn(),
    useBatchRecommendations: vi.fn()
}))

vi.mock('../../shared/FoodBusinessWorkspace', () => ({
    useFoodBusinessWorkspace: () => ({
        id: 'test-bakery',
        productionTitle: 'Production',
        productionDescription: 'Plan production',
        processDurationLabel: 'Process duration',
        processCompletionLabel: 'process completion'
    })
}))

vi.mock('../api/bakeryQueries', () => queryMocks)

describe('production calendar', () => {
    beforeEach(() => {
        vi.useFakeTimers()
        vi.setSystemTime(new Date(2026, 6, 15, 12))
        queryMocks.useProductionPlans.mockReturnValue({ data: [], isLoading: false })
        queryMocks.useProducts.mockReturnValue({ data: [] })
        queryMocks.useInventory.mockReturnValue({ data: [] })
        queryMocks.useStaff.mockReturnValue({ data: [] })
        queryMocks.useCreateProductionPlan.mockReturnValue({ mutateAsync: vi.fn(), isPending: false })
        queryMocks.useUpdateProductionPlan.mockReturnValue({ mutateAsync: vi.fn(), isPending: false })
        queryMocks.useBatchRecommendations.mockReturnValue({ data: [] })
    })

    afterEach(() => {
        vi.useRealTimers()
    })

    it('keeps the clicked calendar day in the production date field', () => {
        render(<BakeryProduction />)
        fireEvent.click(screen.getByText('20', { selector: '.production-cal-day-num' }))
        fireEvent.click(screen.getByRole('button', { name: '+ Agendar' }))

        expect(document.querySelector('input[type="date"]')).toHaveValue('2026-07-20')
    })

    it('sends the production start time in the API TimeOnly format', async () => {
        const createPlan = vi.fn().mockResolvedValue({ id: 'plan-1' })
        queryMocks.useProducts.mockReturnValue({
            data: [{ id: 'product-1', name: 'Bread', unit: 'un' }]
        })
        queryMocks.useCreateProductionPlan.mockReturnValue({ mutateAsync: createPlan, isPending: false })

        render(<BakeryProduction />)
        fireEvent.click(screen.getByRole('button', { name: '+ Agendar' }))
        fireEvent.change(screen.getAllByRole('combobox')[0], { target: { value: 'product-1' } })
        fireEvent.change(screen.getByPlaceholderText('Ex: 50'), { target: { value: '12' } })
        fireEvent.submit(screen.getByRole('button', { name: 'Agendar Produção' }).closest('form')!)

        expect(createPlan).toHaveBeenCalledWith(expect.objectContaining({
            plannedStartTime: '06:00:00',
            fermentationDurationMinutes: 120
        }))
    })
})
