// src/core/businessTypes.ts
// Registry of all supported business types.
// Add entries here when a new business type is implemented.

export interface BusinessTypeConfig {
    slug: string
    name: string
    description: string
    icon: string
    color: string
    available: boolean
}

export const BPR_BUSINESS_TYPE_SLUGS = ['bakery', 'pastry', 'restaurant', 'pequeno-restaurante'] as const
export const GROCERY_BUSINESS_TYPE_SLUGS = ['mercearia', 'frutaria'] as const

export function isBprBusinessType(slug: string) {
    return (BPR_BUSINESS_TYPE_SLUGS as readonly string[]).includes(slug)
}

export function isGroceryBusinessType(slug: string) {
    return (GROCERY_BUSINESS_TYPE_SLUGS as readonly string[]).includes(slug)
}

export function bprWorkspaceTypeForBusinessSlug(slug: string) {
    if (slug === 'restaurant' || slug === 'pequeno-restaurante') return 'restaurant'
    return slug === 'pastry' ? 'pastry' : 'bakery'
}

export const BUSINESS_TYPES: BusinessTypeConfig[] = [
    {
        slug: 'bakery',
        name: 'Padarias, Pastelarias e Restaurantes',
        description: 'Produtos, encomendas, stock, clientes e vendas para padarias, pastelarias e restaurantes',
        icon: '🍽️',
        color: '#f59e0b',
        available: true
    },
    {
        slug: 'mercearia',
        name: 'Mercearias e Frutarias',
        description: 'Produtos frescos e embalados, compras, stock, validade, perdas e vendas',
        icon: '🛒',
        color: '#3b82f6',
        available: true
    },
    {
        slug: 'salao-beleza',
        name: 'Salões de beleza',
        description: 'Gestão de salões de beleza',
        icon: '💅',
        color: '#ec4899',
        available: false
    }
]
