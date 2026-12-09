import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { restaurantApi } from '../../../core/api/client'

export type RestaurantTable = { id: string; name: string; x: number; y: number; seats: number; shape?: 'round' | 'square' | 'rectangle'; baseSeats?: number; joinedWith?: string[] }
export type RestaurantFloor = { backgroundImage?: string | null; tables: RestaurantTable[] }
export type RestaurantReservation = {
    id: string
    guestName: string
    startsAt: string
    partySize: number
    durationMinutes: number
    tableIds: string[]
    status: 'confirmed' | 'cancelled' | 'completed'
    notes?: string | null
}
export type RestaurantTableSpend = {
    id: string
    restaurantId: string
    tableId: string
    description: string
    amount: number
    productId?: string | null
    productName?: string | null
    quantity?: number | null
    unit?: string | null
    unitPrice?: number | null
    createdAt: string
}
export type RestaurantTableSpendInput = { tableId: string; productId: string; productName: string; quantity: number; unit: string; unitPrice: number }

export const restaurantKeys = {
    all: (restaurantId: string) => ['restaurant', restaurantId] as const,
    floor: (restaurantId: string) => [...restaurantKeys.all(restaurantId), 'floor'] as const,
    reservations: (restaurantId: string) => [...restaurantKeys.all(restaurantId), 'reservations'] as const,
    tableSpends: (restaurantId: string) => [...restaurantKeys.all(restaurantId), 'table-spends'] as const
}

export function useRestaurantTableSpends(restaurantId: string, enabled = true) {
    return useQuery({
        queryKey: restaurantKeys.tableSpends(restaurantId),
        queryFn: () => restaurantApi.get<RestaurantTableSpend[]>(`/api/restaurants/${restaurantId}/table-spends`).then(response => response.data),
        enabled: !!restaurantId && enabled
    })
}

export function useAddRestaurantTableSpend(restaurantId: string) {
    const queryClient = useQueryClient()
    return useMutation({
        mutationFn: (spend: RestaurantTableSpendInput) => restaurantApi.post<RestaurantTableSpend>(`/api/restaurants/${restaurantId}/table-spends`, spend).then(response => response.data),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: restaurantKeys.tableSpends(restaurantId) })
    })
}

export function useDeleteRestaurantTableSpend(restaurantId: string) {
    const queryClient = useQueryClient()
    return useMutation({
        mutationFn: (spendId: string) => restaurantApi.delete(`/api/restaurants/${restaurantId}/table-spends/${spendId}`),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: restaurantKeys.tableSpends(restaurantId) })
    })
}

export function useRestaurantFloor(restaurantId: string, enabled = true) {
    return useQuery({
        queryKey: restaurantKeys.floor(restaurantId),
        queryFn: () => restaurantApi.get<RestaurantFloor>(`/api/restaurants/${restaurantId}/floor`).then(response => response.data),
        enabled: !!restaurantId && enabled
    })
}

export function useRestaurantReservations(restaurantId: string, enabled = true) {
    return useQuery({
        queryKey: restaurantKeys.reservations(restaurantId),
        queryFn: () => restaurantApi.get<RestaurantReservation[]>(`/api/restaurants/${restaurantId}/reservations`).then(response => response.data),
        enabled: !!restaurantId && enabled
    })
}

export function useSaveRestaurantFloor(restaurantId: string) {
    const queryClient = useQueryClient()
    return useMutation({
        mutationFn: (floor: RestaurantFloor) => restaurantApi.put(`/api/restaurants/${restaurantId}/floor`, floor),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: restaurantKeys.floor(restaurantId) })
    })
}

export function useCreateRestaurantReservation(restaurantId: string) {
    const queryClient = useQueryClient()
    return useMutation({
        mutationFn: (reservation: Omit<RestaurantReservation, 'id' | 'status'>) => restaurantApi.post<RestaurantReservation>(`/api/restaurants/${restaurantId}/reservations`, reservation).then(response => response.data),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: restaurantKeys.reservations(restaurantId) })
    })
}

export function useUpdateRestaurantReservationStatus(restaurantId: string) {
    const queryClient = useQueryClient()
    return useMutation({
        mutationFn: ({ id, status }: { id: string; status: RestaurantReservation['status'] }) => restaurantApi.patch(`/api/restaurants/${restaurantId}/reservations/${id}/status`, { status }),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: restaurantKeys.reservations(restaurantId) })
    })
}
