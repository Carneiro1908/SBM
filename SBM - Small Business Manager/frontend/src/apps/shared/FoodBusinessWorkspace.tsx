import { createContext, useContext, type ReactNode } from 'react'
import { Navigate, Outlet, useParams } from 'react-router-dom'
import Layout from '../../core/components/Layout'
import { getClientExtension } from '../../core/clientExtensions'
import { useAuthStore } from '../../core/store/authStore'
import { isGroceryBusinessType } from '../../core/businessTypes'

export interface FoodBusinessConfig {
    id: string
    slug: 'bakery' | 'pastry' | 'restaurant' | 'mercearia' | 'frutaria'
    name: string
    icon: string
    productsTitle: string
    productIcon: string
    productExamples: string
    inventoryItemName: string
    inventoryItemPlural: string
    productionTitle: string
    productionDescription: string
    processDurationLabel: string
    processCompletionLabel: string
    orderDescription: string
    appointmentDescription: string
    customerDescription: string
    inventoryDescription: string
    workspaceKind: 'bakery' | 'restaurant' | 'grocery' | 'fruit'
}

export const FOOD_BUSINESSES: Record<FoodBusinessConfig['slug'], FoodBusinessConfig> = {
    bakery: {
        id: '00000000-0000-0000-0000-000000000001',
        slug: 'bakery',
        name: 'Padaria',
        icon: '🥐',
        productsTitle: 'Catálogo de Produtos',
        productIcon: '🥖',
        inventoryItemName: 'Insumo',
        inventoryItemPlural: 'Insumos',
        productExamples: 'pães, bolos e produtos de padaria',
        productionTitle: 'Escala de Produção & Fornos',
        productionDescription: 'Planeamento de massas, preparação e fornadas por produto e turno.',
        processDurationLabel: 'Duração da fermentação',
        processCompletionLabel: 'fim da fermentação',
        orderDescription: 'Acompanhe os pedidos e as encomendas de produtos de padaria.',
        appointmentDescription: 'Organize marcações, encomendas personalizadas e reuniões com clientes.',
        customerDescription: 'Registe clientes da padaria, preferências e histórico de compras.',
        inventoryDescription: 'Controle de stock, notificações ntfy, validade de produtos e redução de desperdício.',
        workspaceKind: 'bakery'
    },
    pastry: {
        id: '00000000-0000-0000-0000-000000000005', slug: 'pastry', name: 'Pastelaria', icon: '🎂',
        productsTitle: 'Catálogo de Pastelaria', productIcon: '🎂', productExamples: 'bolos, sobremesas e produtos de pastelaria',
        inventoryItemName: 'Ingrediente', inventoryItemPlural: 'Ingredientes', productionTitle: 'Produção & Preparação',
        productionDescription: 'Planeie a preparação e a produção diária de bolos, sobremesas e outros produtos.',
        processDurationLabel: 'Tempo de preparação', processCompletionLabel: 'preparação',
        orderDescription: 'Acompanhe as encomendas de bolos, sobremesas e outros produtos de pastelaria.',
        appointmentDescription: 'Organize provas, encomendas personalizadas e reuniões com clientes.',
        customerDescription: 'Acompanhe clientes, preferências alimentares e histórico de compras.',
        inventoryDescription: 'Controle ingredientes, stock mínimo, validade e redução de desperdício.',
        workspaceKind: 'bakery'
    },
    restaurant: {
        id: '00000000-0000-0000-0000-000000000004', slug: 'restaurant', name: 'Restaurante', icon: '🍽️',
        productsTitle: 'Menu & Produtos', productIcon: '🍽️', productExamples: 'pratos, bebidas, menus e sobremesas',
        inventoryItemName: 'Ingrediente', inventoryItemPlural: 'Ingredientes', productionTitle: 'Preparação & Reposição',
        productionDescription: 'Acompanhe os produtos disponíveis e os ingredientes que precisam de reposição.',
        processDurationLabel: 'Tempo de preparação', processCompletionLabel: 'preparação',
        orderDescription: 'Registe e acompanhe as encomendas do restaurante.',
        appointmentDescription: 'Organize os contactos dos clientes.',
        customerDescription: 'Acompanhe clientes, preferências alimentares e histórico de compras.',
        inventoryDescription: 'Controle ingredientes, níveis mínimos de stock, validade e perdas.',
        workspaceKind: 'restaurant'
    },
    mercearia: {
        id: '00000000-0000-0000-0000-000000000002', slug: 'mercearia', name: 'Mercearia', icon: '🛒',
        productsTitle: 'Produtos da Mercearia', productIcon: '🛍️', productExamples: 'mercearia, bebidas e produtos embalados',
        inventoryItemName: 'Artigo', inventoryItemPlural: 'Artigos', productionTitle: 'Reposição & Compras',
        productionDescription: 'Consulte os níveis de stock e prepare a reposição dos artigos com maior saída.',
        processDurationLabel: 'Prazo de reposição', processCompletionLabel: 'reposição',
        orderDescription: 'Registe vendas, encomendas e pedidos de clientes da mercearia.',
        appointmentDescription: 'Organize contactos e pedidos de clientes.',
        customerDescription: 'Acompanhe clientes, contactos e histórico de compras.',
        inventoryDescription: 'Acompanhe quantidades, validade, stock mínimo, reposição e perdas dos artigos.', workspaceKind: 'grocery'
    },
    frutaria: {
        id: '00000000-0000-0000-0000-000000000003', slug: 'frutaria', name: 'Mercearias e Frutarias', icon: '🛒',
        productsTitle: 'Produtos Frescos & Embalados', productIcon: '🛍️', productExamples: 'frutas, legumes, produtos frescos e embalados',
        inventoryItemName: 'Produto', inventoryItemPlural: 'Produtos frescos', productionTitle: 'Reposição & Preparação',
        productionDescription: 'Acompanhe a reposição diária dos produtos frescos e os itens que precisam de atenção.',
        processDurationLabel: 'Prazo de reposição', processCompletionLabel: 'preparação',
        orderDescription: 'Registe vendas, cabazes e encomendas de produtos frescos.',
        appointmentDescription: 'Organize contactos e pedidos de clientes.',
        customerDescription: 'Acompanhe clientes, preferências e histórico de compras.',
        inventoryDescription: 'Acompanhe stock, validade, reposição e perdas de produtos frescos e embalados.', workspaceKind: 'fruit'
    }
}

const WorkspaceContext = createContext<FoodBusinessConfig | null>(null)

export function useFoodBusinessWorkspace() {
    const workspace = useContext(WorkspaceContext)
    if (!workspace) throw new Error('Food business pages must be rendered inside a workspace.')
    return workspace
}

export function useOptionalFoodBusinessWorkspace() {
    return useContext(WorkspaceContext)
}

export function BakeryOperationsRoute({ children }: { children: ReactNode }) {
    const workspace = useFoodBusinessWorkspace()
    return workspace.workspaceKind === 'bakery'
        ? children
        : <Navigate to={`/bpr/${workspace.slug}/${workspace.id}`} replace />
}

export function FoodBusinessWorkspace({
    type,
    businessId,
    adminMode = false
}: {
    type: FoodBusinessConfig['slug']
    businessId?: string
    adminMode?: boolean
}) {
    const hasBusinessAccess = useAuthStore((state) =>
        adminMode || state.user?.businessAccesses.some((access) =>
            access.businessTypeSlug === type ||
            (type === 'mercearia' && isGroceryBusinessType(access.businessTypeSlug)) ||
            (type === 'bakery' && access.businessTypeSlug === 'pastry') ||
            (type === 'restaurant' && access.businessTypeSlug === 'pequeno-restaurante')
        ) && (!businessId || state.user?.businessAccesses.some((access) =>
            access.businessEntityId === businessId && (
                access.businessTypeSlug === type ||
                (type === 'mercearia' && isGroceryBusinessType(access.businessTypeSlug)) ||
                (type === 'bakery' && access.businessTypeSlug === 'pastry') ||
                (type === 'restaurant' && access.businessTypeSlug === 'pequeno-restaurante')
            )
        )) === true
    )
    const accessBusinessId = useAuthStore((state) =>
        state.user?.businessAccesses.find((access) =>
            (access.businessTypeSlug === type ||
                (type === 'mercearia' && isGroceryBusinessType(access.businessTypeSlug)) ||
                (type === 'bakery' && access.businessTypeSlug === 'pastry') ||
                (type === 'restaurant' && access.businessTypeSlug === 'pequeno-restaurante')) && access.businessEntityId &&
            (!businessId || access.businessEntityId === businessId)
        )?.businessEntityId
    )

    // A hidden navigation link is not an authorization boundary: deep links must
    // be rejected before mounting pages that can read cached or remote data.
    if (!hasBusinessAccess) return <Navigate to="/" replace />

    const workspace = {
        ...FOOD_BUSINESSES[type],
        id: businessId ?? accessBusinessId ?? FOOD_BUSINESSES[type].id
    }
    const isBprWorkspace = workspace.workspaceKind === 'bakery' || workspace.workspaceKind === 'restaurant'
    const basePath = adminMode
        ? `/admin/businesses/${type}/${workspace.id}`
        : isBprWorkspace
            ? `/bpr/${type}/${workspace.id}`
            : '/mercearia'
    const ClientExtension = getClientExtension(workspace.id)
    const menuItems = [
        { id: 'dashboard', label: 'Painel', icon: '📊', to: basePath },
        { id: 'orders', label: 'Encomendas', icon: '🛍️', to: `${basePath}/orders` },
        ...(isBprWorkspace ? [{ id: 'floor', label: 'Disposição de mesas · Reservas', icon: '🍽️', to: `${basePath}/floor` }] : []),
        ...(workspace.slug === 'pastry' ? [{ id: 'custom-orders', label: 'Encomendas personalizadas', icon: '🎂', to: `${basePath}/custom-orders` }] : []),
        ...(workspace.workspaceKind === 'bakery' ? [
            { id: 'appointments', label: 'Agenda & Provas', icon: '📅', to: `${basePath}/appointments` },
            { id: 'services', label: 'Serviços', icon: '🧾', to: `${basePath}/services` },
        ] : []),
        { id: 'staff', label: 'Funcionários', icon: '👷', to: `${basePath}/staff` },
        { id: 'products', label: workspace.workspaceKind === 'restaurant' ? 'Menu & Produtos' : 'Produtos', icon: workspace.workspaceKind === 'restaurant' ? '🍽️' : '🎂', to: `${basePath}/products` },
        ...(workspace.workspaceKind === 'bakery' ? [{ id: 'production', label: 'Produção', icon: '👩‍🍳', to: `${basePath}/production` }] : []),
        { id: 'inventory', label: workspace.workspaceKind === 'restaurant' ? `Stock & ${workspace.inventoryItemPlural}` : workspace.workspaceKind === 'bakery' ? `Stock & ${workspace.inventoryItemPlural}` : 'Stock, validade & perdas', icon: '📦', to: `${basePath}/inventory` },
        { id: 'purchasing', label: 'Compras & Fornecedores', icon: '🚚', to: `${basePath}/purchasing` },
        { id: 'financial', label: 'Vendas & Lucros', icon: '📈', to: `${basePath}/financial` },
        { id: 'data-export', label: 'Exportar dados', icon: '📄', to: `${basePath}/data-export` },
        { id: 'ai-setup', label: 'Configurar com IA', icon: '✨', to: `${basePath}/ai-setup` },
        { id: 'settings', label: 'Configurações', icon: '⚙️', to: `${basePath}/settings` },
        { id: 'customers', label: 'Clientes', icon: '👥', to: `${basePath}/customers` },
        { id: 'guide', label: 'Guia de utilização', icon: '📖', to: `${basePath}/guide` }
    ]

    return (
        <WorkspaceContext.Provider value={workspace}>
            <Layout appName={adminMode ? `Admin · ${workspace.name}` : isBprWorkspace ? 'Padarias, Pastelarias e Restaurantes' : workspace.name} appIcon={workspace.icon} menuItems={menuItems} adminMode={adminMode}>
                {ClientExtension && <ClientExtension workspace={workspace} />}
                <Outlet />
            </Layout>
        </WorkspaceContext.Provider>
    )
}

export function AdminBusinessWorkspace() {
    const { businessId, businessType } = useParams()
    if (!businessId)
        return <p>Business identifier is missing.</p>

    const type = businessType === 'restaurant' || businessType === 'pequeno-restaurante' ? 'restaurant' : businessType === 'pastry' ? 'pastry' : 'bakery'
    return <FoodBusinessWorkspace type={type} businessId={businessId} adminMode />
}

export function GroceryWorkspace() {
    return <FoodBusinessWorkspace type="mercearia" />
}
