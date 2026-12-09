// src/apps/bakery/api/bakeryQueries.ts
// React Query hooks for all bakery API resources.
// Centralising queries here makes it easy to port to React Native:
// just swap the 'bprApi' import for your native HTTP client.

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { bprApi } from '../../../core/api/client'

// ---------------------------------------------------------------------------
// Query key factory (prevents typos and enables targeted invalidation)
// ---------------------------------------------------------------------------
export const bakeryKeys = {
    all: () => ['bakery'] as const,
    bakeries: () => [...bakeryKeys.all(), 'bakeries'] as const,
    bakery: (id: string) => [...bakeryKeys.bakeries(), id] as const,
    products: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'products'] as const,
    categories: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'categories'] as const,
    customers: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'customers'] as const,
    appointments: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'appointments'] as const,
    slots: (bakeryId: string, serviceId: string, date: string) =>
        [...bakeryKeys.bakery(bakeryId), 'slots', serviceId, date] as const,
    orders: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'orders'] as const,
    customOrders: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'custom-orders'] as const,
    suppliers: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'suppliers'] as const,
    purchaseOrders: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'purchase-orders'] as const,
    inventory: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'inventory'] as const,
    productionPlans: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'production-plans'] as const,
    staff: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'staff'] as const,
    productRecipe: (bakeryId: string, productId: string) => [...bakeryKeys.products(bakeryId), productId, 'recipe'] as const,
    financial: (bakeryId: string) => [...bakeryKeys.bakery(bakeryId), 'financial'] as const,
}

export function useCustomOrders(bakeryId: string, enabled = true) {
    return useQuery({ queryKey: bakeryKeys.customOrders(bakeryId), queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/custom-orders`).then(response => response.data), enabled: !!bakeryId && enabled })
}
export function useCreateCustomOrder(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: (payload: unknown) => bprApi.post(`/api/bpr/${bakeryId}/custom-orders`, payload).then(response => response.data), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.customOrders(bakeryId) }) })
}
export function useUpdateCustomOrderStatus(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: ({ id, status }: { id: string; status: string }) => bprApi.patch(`/api/bpr/${bakeryId}/custom-orders/${id}/status`, { status }).then(response => response.data), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.customOrders(bakeryId) }) })
}

export function useSuppliers(bakeryId: string) {
    return useQuery({ queryKey: bakeryKeys.suppliers(bakeryId), queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/suppliers`).then(response => response.data), enabled: !!bakeryId })
}
export function useCreateSupplier(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: (payload: unknown) => bprApi.post(`/api/bpr/${bakeryId}/suppliers`, payload).then(response => response.data), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.suppliers(bakeryId) }) })
}
export function usePurchaseOrders(bakeryId: string) {
    return useQuery({ queryKey: bakeryKeys.purchaseOrders(bakeryId), queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/purchase-orders`).then(response => response.data), enabled: !!bakeryId })
}
export function useCreatePurchaseOrder(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: (payload: unknown) => bprApi.post(`/api/bpr/${bakeryId}/purchase-orders`, payload).then(response => response.data), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.purchaseOrders(bakeryId) }) })
}
export function useUpdatePurchaseOrderStatus(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: ({ id, status }: { id: string; status: string }) => bprApi.patch(`/api/bpr/${bakeryId}/purchase-orders/${id}/status`, { status }).then(response => response.data), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.purchaseOrders(bakeryId) }) })
}
export function useReceivePurchaseOrder(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: ({ id, lineId, quantity }: { id: string; lineId: string; quantity: number }) => bprApi.post(`/api/bpr/${bakeryId}/purchase-orders/${id}/receive`, { lines: [{ lineId, quantity }] }).then(response => response.data), onSuccess: () => Promise.all([
        qc.invalidateQueries({ queryKey: bakeryKeys.purchaseOrders(bakeryId) }),
        qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) })
    ]) })
}

export function useStaff(bakeryId: string) {
    return useQuery({ queryKey: bakeryKeys.staff(bakeryId), queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/staff`).then(r => r.data), enabled: !!bakeryId })
}
export function useCreateStaff(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: (payload: unknown) => bprApi.post(`/api/bpr/${bakeryId}/staff`, payload).then(r => r.data), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.staff(bakeryId) }) })
}
export function useUpdateStaff(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: ({ id, ...payload }: { id: string } & Record<string, unknown>) => bprApi.put(`/api/bpr/${bakeryId}/staff/${id}`, payload).then(r => r.data), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.staff(bakeryId) }) })
}
export function useDeleteStaff(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: (id: string) => bprApi.delete(`/api/bpr/${bakeryId}/staff/${id}`), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.staff(bakeryId) }) })
}
export function useSetStaffNtfyTopic(bakeryId: string, staffId: string) {
    const qc = useQueryClient()
    return useMutation({ mutationFn: (topic: string) => bprApi.put(`/api/bpr/${bakeryId}/staff/${staffId}/ntfy-topic`, { topic }), onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.staff(bakeryId) }) })
}

// ---------------------------------------------------------------------------
// Bakeries
// ---------------------------------------------------------------------------
export function useBakeries(enabled = true) {
    return useQuery({
        queryKey: bakeryKeys.bakeries(),
        queryFn: () => bprApi.get('/api/bpr').then((r) => r.data),
        enabled
    })
}

// ---------------------------------------------------------------------------
// Products
// ---------------------------------------------------------------------------
export function useProducts(bakeryId: string, enabled = true) {
    return useQuery({
        queryKey: bakeryKeys.products(bakeryId),
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/products`).then((r) => r.data),
        enabled: !!bakeryId && enabled
    })
}

export function useCreateProduct(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (product: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/products`, product).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.products(bakeryId) })
    })
}

export function useUpdateProduct(bakeryId: string, productId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (product: any) => {
            const id = product?.id ?? productId
            return bprApi.put(`/api/bpr/${bakeryId}/products/${id}`, product).then((r) => r.data)
        },
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.products(bakeryId) })
    })
}

export function useDeleteProduct(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (productId: string) =>
            bprApi.delete(`/api/bpr/${bakeryId}/products/${productId}`),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.products(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Customers
// ---------------------------------------------------------------------------
export function useCustomers(bakeryId: string, search?: string) {
    return useQuery({
        queryKey: [...bakeryKeys.customers(bakeryId), search],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/customers`, { params: { search } }).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useCreateCustomer(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (customer: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/customers`, customer).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.customers(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Appointments
// ---------------------------------------------------------------------------
export function useAppointments(bakeryId: string, from?: string, to?: string, enabled = true) {
    return useQuery({
        queryKey: [...bakeryKeys.appointments(bakeryId), from, to],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/appointments`, { params: { from, to } }).then((r) => r.data),
        enabled: !!bakeryId && enabled
    })
}

export function useAvailableSlots(bakeryId: string, serviceId: string, date: string) {
    return useQuery({
        queryKey: bakeryKeys.slots(bakeryId, serviceId, date),
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/appointments/slots`, {
            params: { serviceId, date }
        }).then((r) => r.data),
        enabled: !!bakeryId && !!serviceId && !!date
    })
}

export function useCreateAppointment(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (appointment: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/appointments`, appointment).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.appointments(bakeryId) })
    })
}

export function useUpdateAppointmentStatus(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, status, reason }: { id: string; status: string; reason?: string }) =>
            bprApi.patch(`/api/bpr/${bakeryId}/appointments/${id}/status`, { status, reason }).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.appointments(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Orders
// ---------------------------------------------------------------------------
export function useOrders(bakeryId: string, status?: string) {
    return useQuery({
        queryKey: [...bakeryKeys.orders(bakeryId), status],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/orders`, { params: { status } }).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useCreateOrder(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/orders`, payload).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.orders(bakeryId) })
    })
}

export function useUpdateOrderStatus(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, status }: { id: string; status: string }) =>
            bprApi.patch(`/api/bpr/${bakeryId}/orders/${id}/status`, { status }).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.orders(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Inventory
// ---------------------------------------------------------------------------
export function useInventory(bakeryId: string, lowStockOnly = false) {
    return useQuery({
        queryKey: [...bakeryKeys.inventory(bakeryId), lowStockOnly],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/inventory`, { params: { lowStockOnly } }).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useRecordMovement(bakeryId: string, itemId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (movement: any) => {
            const id = movement?._itemId ?? itemId
            return bprApi.post(`/api/bpr/${bakeryId}/inventory/${id}/movements`, movement).then((r) => r.data)
        },
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Production Plans
// ---------------------------------------------------------------------------
export function useProductionPlans(bakeryId: string, date?: string, enabled = true) {
    return useQuery({
        queryKey: [...bakeryKeys.productionPlans(bakeryId), date],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/production-plans`, { params: { date } }).then((r) => r.data),
        enabled: !!bakeryId && enabled
    })
}

// ---------------------------------------------------------------------------
// Financial
// ---------------------------------------------------------------------------
export function useFinancialSummary(bakeryId: string, from: string, to: string) {
    return useQuery({
        queryKey: [...bakeryKeys.financial(bakeryId), 'summary', from, to],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/financial/summary`, { params: { from, to } }).then((r) => r.data),
        enabled: !!bakeryId && !!from && !!to
    })
}

export function useFinancialTransactions(bakeryId: string, from?: string, to?: string) {
    return useQuery({
        queryKey: [...bakeryKeys.financial(bakeryId), 'transactions', from, to],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/financial/transactions`, { params: { from, to } }).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useCreateFinancialTransaction(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/financial/transactions`, payload).then((r) => r.data),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: bakeryKeys.financial(bakeryId) })
        }
    })
}

export function useUpdateFinancialTransaction(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, ...payload }: { id: string; type: string; amount: number; description: string | null; category: string | null; transactionDate: string; paymentMethod: string | null; reference: string | null }) =>
            bprApi.put(`/api/bpr/${bakeryId}/financial/transactions/${id}`, payload).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.financial(bakeryId) })
    })
}

export function useDeleteFinancialTransaction(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (id: string) => bprApi.delete(`/api/bpr/${bakeryId}/financial/transactions/${id}`),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.financial(bakeryId) })
    })
}

export function useImportPosSales(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: {
            importId: string
            lines: Array<{
                productId: string
                quantity: number
                amount: number
                transactionDate: string
                paymentMethod: string | null
            }>
        }) => bprApi.post(`/api/bpr/${bakeryId}/financial/import-pos`, payload).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.financial(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Product Categories
// ---------------------------------------------------------------------------
export function useProductCategories(bakeryId: string) {
    return useQuery({
        queryKey: bakeryKeys.categories(bakeryId),
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/products/categories`).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useProductRecipe(bakeryId: string, productId: string) {
    return useQuery({
        queryKey: bakeryKeys.productRecipe(bakeryId, productId),
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/products/${productId}/recipe`).then(r => r.data),
        enabled: !!bakeryId && !!productId,
    })
}

export function useSaveProductRecipe(bakeryId: string, productId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (items: Array<{ inventoryItemId: string; quantityPerUnit: number }>) =>
            bprApi.put(`/api/bpr/${bakeryId}/products/${productId}/recipe`, items).then(r => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.productRecipe(bakeryId, productId) }),
    })
}

export function useCreateCategory(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/products/categories`, payload).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.categories(bakeryId) })
    })
}

export function useUpdateCategory(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, ...payload }: { id: string; name: string }) =>
            bprApi.put(`/api/bpr/${bakeryId}/products/categories/${id}`, payload).then((r) => r.data),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: bakeryKeys.categories(bakeryId) })
            qc.invalidateQueries({ queryKey: bakeryKeys.products(bakeryId) })
        }
    })
}

export function useDeleteCategory(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (id: string) => bprApi.delete(`/api/bpr/${bakeryId}/products/categories/${id}`),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: bakeryKeys.categories(bakeryId) })
            qc.invalidateQueries({ queryKey: bakeryKeys.products(bakeryId) })
        }
    })
}

// ---------------------------------------------------------------------------
// Inventory – create / update item
// ---------------------------------------------------------------------------
export function useCreateInventoryItem(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/inventory`, payload).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) })
    })
}

export function useDeleteInventoryItem(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (itemId: string) => bprApi.delete(`/api/bpr/${bakeryId}/inventory/${itemId}`),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) })
    })
}

export function useUpdateInventoryItem(bakeryId: string, itemId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: any) => {
            const id = payload?.id ?? itemId
            return bprApi.put(`/api/bpr/${bakeryId}/inventory/${id}`, payload).then((r) => r.data)
        },
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Services (appointment service types)
// ---------------------------------------------------------------------------
export const bakeryServicesKey = (bakeryId: string) => ['bakery', bakeryId, 'services'] as const

export function useServices(bakeryId: string) {
    return useQuery({
        queryKey: bakeryServicesKey(bakeryId),
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/services`).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useCreateService(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (service: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/services`, service).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryServicesKey(bakeryId) })
    })
}

export function useUpdateService(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: ({ id, ...service }: { id: string; [key: string]: unknown }) =>
            bprApi.put(`/api/bpr/${bakeryId}/services/${id}`, service).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryServicesKey(bakeryId) })
    })
}

export function useDeactivateService(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (id: string) => bprApi.delete(`/api/bpr/${bakeryId}/services/${id}`),
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryServicesKey(bakeryId) })
    })
}

// ---------------------------------------------------------------------------
// Production Plans – create / update
// ---------------------------------------------------------------------------
export function useCreateProductionPlan(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/production-plans`, payload).then((r) => r.data),
        onSuccess: () => Promise.all([
            qc.invalidateQueries({ queryKey: bakeryKeys.productionPlans(bakeryId) }),
            qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) }),
        ])
    })
}

export function useUpdateProductionPlan(bakeryId: string, planId: string) {
    const qc = useQueryClient()
    return useMutation({
        // planId can be provided either via the hook param (for backwards compat)
        // or overridden via payload.id so that stale closures are never an issue.
        mutationFn: (payload: any) => {
            const id = payload?.id ?? planId
            return bprApi.put(`/api/bpr/${bakeryId}/production-plans/${id}`, payload).then((r) => r.data)
        },
        onSuccess: () => Promise.all([
            qc.invalidateQueries({ queryKey: bakeryKeys.productionPlans(bakeryId) }),
            qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) })
        ])
    })
}

// ---------------------------------------------------------------------------
// Customers – update
// ---------------------------------------------------------------------------
export function useUpdateCustomer(bakeryId: string, customerId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: any) => {
            const id = payload?.id ?? customerId
            return bprApi.put(`/api/bpr/${bakeryId}/customers/${id}`, payload).then((r) => r.data)
        },
        onSuccess: () => qc.invalidateQueries({ queryKey: bakeryKeys.customers(bakeryId) })
    })
}


// ---------------------------------------------------------------------------
// Smart Waste & Short Shelf-Life
// ---------------------------------------------------------------------------
export function useWasteReport(bakeryId: string, from?: string, to?: string) {
    return useQuery({
        queryKey: ['bakery', bakeryId, 'waste', from, to],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/waste/report`, { params: { from, to } }).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useRecordWaste(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: unknown) =>
            bprApi.post(`/api/bpr/${bakeryId}/waste`, payload).then((r) => r.data),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'waste'] })
            qc.invalidateQueries({ queryKey: bakeryKeys.inventory(bakeryId) })
        }
    })
}


// ---------------------------------------------------------------------------
// Predictive Analytics & Batch Recommendation
// ---------------------------------------------------------------------------
export function useBatchRecommendations(bakeryId: string, date?: string, weather?: string) {
    return useQuery({
        queryKey: ['bakery', bakeryId, 'predictive', date, weather],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/predictive/recommendations`, {
            params: { date, weather }
        }).then((r) => r.data),
        enabled: !!bakeryId
    })
}

// ---------------------------------------------------------------------------
// ntfy Notifications & Expiration Alerts
// ---------------------------------------------------------------------------
export function useTriggerExpirationNotifications(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: () =>
            bprApi.post(`/api/bpr/${bakeryId}/notifications/ntfy/alerts/check`).then((r) => r.data),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'notification-logs'] })
        }
    })
}

export function useNotificationLogs(bakeryId: string) {
    return useQuery({
        queryKey: ['bakery', bakeryId, 'notification-logs'],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/notifications/ntfy/logs`).then((r) => r.data),
        enabled: !!bakeryId
    })
}

// ---------------------------------------------------------------------------
// Bakery Settings
// ---------------------------------------------------------------------------
export function useBakerySettings(bakeryId: string) {
    return useQuery({
        queryKey: ['bakery', bakeryId, 'settings'],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/settings`).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useUpdateBakerySettings(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (settings: unknown) =>
            bprApi.put(`/api/bpr/${bakeryId}/settings`, settings).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'settings'] })
    })
}

export function useBakeryTimezone(bakeryId: string) {
    return useQuery({
        queryKey: ['bakery', bakeryId, 'timezone'],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/timezone`).then((r) => r.data),
        enabled: !!bakeryId
    })
}

export function useAiSetupUsage(bakeryId: string) {
    return useQuery({
        queryKey: ['bakery', bakeryId, 'ai-setup-usage'],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/ai-setup/usage`).then((r) => r.data),
        enabled: !!bakeryId,
        staleTime: 0,
    })
}

export function useCashCloseHistory(bakeryId: string) {
    return useQuery({
        queryKey: ['bakery', bakeryId, 'cash-closes'],
        queryFn: () => bprApi.get(`/api/bpr/${bakeryId}/financial/cash-closes`).then((r) => r.data),
        enabled: !!bakeryId,
    })
}

export function useImportCashClose(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (payload: { importId: string; transactionDate: string; lines: Array<{ paymentMethod: string; amount: number }> }) =>
            bprApi.post(`/api/bpr/${bakeryId}/financial/cash-closes`, payload).then((r) => r.data),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: bakeryKeys.financial(bakeryId) })
            qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'cash-closes'] })
        },
    })
}

export function useReverseCashClose(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (id: string) => bprApi.post(`/api/bpr/${bakeryId}/financial/cash-closes/${id}/reverse`).then((r) => r.data),
        onSuccess: () => {
            qc.invalidateQueries({ queryKey: bakeryKeys.financial(bakeryId) })
            qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'cash-closes'] })
        },
    })
}

export function useDeleteCashClose(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (id: string) => bprApi.delete(`/api/bpr/${bakeryId}/financial/cash-closes/${id}`),
        onSuccess: async () => {
            await Promise.all([
                qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'cash-closes'] }),
                qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'financial'] }),
            ])
        },
    })
}

export function useAnalyzeAiSetup(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (file: File) => {
            const body = new FormData()
            body.append('file', file)
            return bprApi.post(`/api/bpr/${bakeryId}/ai-setup/analyze`, body, {
                headers: { 'Content-Type': 'multipart/form-data' },
                timeout: 120000,
            }).then((r) => r.data)
        },
        onSettled: () => qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'ai-setup-usage'] }),
    })
}

export function useUpdateBakeryTimezone(bakeryId: string) {
    const qc = useQueryClient()
    return useMutation({
        mutationFn: (timezone: string) =>
            bprApi.put(`/api/bpr/${bakeryId}/timezone`, { timezone }).then((r) => r.data),
        onSuccess: () => qc.invalidateQueries({ queryKey: ['bakery', bakeryId, 'timezone'] })
    })
}
