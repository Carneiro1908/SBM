// src/apps/bakery/pages/Dashboard.tsx

import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import {
    useOrders,
    useAppointments,
    useInventory,
    useProductionPlans,
    useFinancialSummary
} from '../api/bakeryQueries'

export default function BakeryDashboard() {
    const workspace = useFoodBusinessWorkspace()
    const isBakery = workspace.workspaceKind === 'bakery'
    const businessId = workspace.id
    const todayStr = new Date().toISOString().split('T')[0]

    const { data: orders, isLoading: loadingOrders } = useOrders(businessId)
    const { data: appointments, isLoading: loadingAppointments } = useAppointments(businessId, todayStr, undefined, isBakery)
    const { data: lowStockItems, isLoading: loadingInventory } = useInventory(businessId, true)
    const { data: productionPlans, isLoading: loadingProduction } = useProductionPlans(businessId, todayStr, isBakery)
    const { data: financialSummary, isLoading: loadingFinancial } = useFinancialSummary(businessId, todayStr, todayStr)

    const isLoadingAny = loadingOrders || loadingInventory || loadingFinancial || (isBakery && (loadingAppointments || loadingProduction))

    const todayOrdersCount = orders?.length ?? 0
    const pendingAppointmentsCount = appointments?.filter((a: any) => a.status === 'pending')?.length ?? 0
    const todayRevenue = financialSummary?.totalIncome ?? orders?.reduce((acc: number, o: any) => acc + (o.totalAmount || 0), 0) ?? 0
    const lowStockCount = lowStockItems?.length ?? 0
    const todayLabel = new Date().toLocaleDateString('pt-PT', { weekday: 'long', year: 'numeric', month: 'long', day: 'numeric' })
    const attentionCount = isBakery ? pendingAppointmentsCount + lowStockCount : lowStockCount

    return (
        <div className="page-container animate-fade-in dashboard-page">
            <header className="dashboard-hero">
                <div className="dashboard-hero-copy">
                    <span className="dashboard-eyebrow">{workspace.name} · Painel de controlo</span>
                    <h1>{isBakery ? 'Bom dia, Chef!' : `Bom dia! ${workspace.icon}`}</h1>
                    <p>{todayLabel} <span aria-hidden="true">·</span> Aqui está o resumo da operação de hoje.</p>
                </div>
                <div className={`dashboard-live-status ${isLoadingAny ? 'is-loading' : ''}`} role="status">
                    <span className="dashboard-status-dot" />
                    {isLoadingAny ? 'A atualizar indicadores' : 'Dados atualizados'}
                </div>
            </header>

            {/* KPI Cards */}
            <div className="dashboard-grid">
                <div className="stat-card dashboard-stat dashboard-stat-orders">
                    <span className="dashboard-stat-icon" aria-hidden="true">▤</span>
                    <div className="stat-card-label">{isBakery ? 'Pedidos Hoje' : 'Encomendas'}</div>
                    <div className="stat-card-value">{todayOrdersCount}</div>
                    <div className="stat-card-change">Registos disponíveis no sistema</div>
                </div>
                <div className={`stat-card dashboard-stat ${attentionCount > 0 ? 'dashboard-stat-attention' : 'dashboard-stat-ok'}`}>
                    <span className="dashboard-stat-icon" aria-hidden="true">{attentionCount > 0 ? '!' : '✓'}</span>
                    <div className="stat-card-label">{isBakery ? 'Agendamentos Pendentes' : workspace.workspaceKind === 'restaurant' ? 'Ingredientes com stock baixo' : 'Artigos com stock baixo'}</div>
                    <div className="stat-card-value">{isBakery ? pendingAppointmentsCount : lowStockCount}</div>
                    <div className={`stat-card-change ${(isBakery ? pendingAppointmentsCount : lowStockCount) > 0 ? 'text-warning' : 'up'}`}>
                        {(isBakery ? pendingAppointmentsCount : lowStockCount) > 0 ? 'Requer atenção' : 'Tudo em dia'}
                    </div>
                </div>
                <div className="stat-card dashboard-stat dashboard-stat-revenue">
                    <span className="dashboard-stat-icon" aria-hidden="true">€</span>
                    <div className="stat-card-label">Faturação (Hoje)</div>
                    <div className="stat-card-value">€ {todayRevenue.toFixed(2)}</div>
                    <div className="stat-card-change up">Entradas registadas hoje</div>
                </div>
                {isBakery && <div className={`stat-card dashboard-stat ${lowStockCount > 0 ? 'dashboard-stat-attention' : 'dashboard-stat-ok'}`}>
                    <span className="dashboard-stat-icon" aria-hidden="true">▦</span>
                    <div className="stat-card-label">Alertas de Stock Baixo ({workspace.inventoryItemPlural})</div>
                    <div className="stat-card-value" style={{ color: lowStockCount > 0 ? 'var(--color-error)' : 'var(--color-success)' }}>
                        {lowStockCount}
                    </div>
                    <div className={`stat-card-change ${lowStockCount > 0 ? 'text-warning' : 'up'}`}>
                        {lowStockCount > 0 ? 'Verifique os artigos' : 'Stock regular'}
                    </div>
                </div>}
            </div>

            <div className="content-grid">
                {/* Left Column: Production Plan */}
                <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-6)' }}>
                    {isBakery ? <div className="card dashboard-panel">
                        <div className="dashboard-panel-heading"><div><span className="dashboard-panel-kicker">OPERAÇÃO</span><h3 className="card-title">{workspace.productionTitle}</h3></div><span className="dashboard-panel-context">Hoje</span></div>
                        {productionPlans?.length === 0 ? (
                            <div className="empty-state" style={{ padding: 'var(--space-6)' }}>
                                <div className="empty-state-icon">👩‍🍳</div>
                                <h3>Sem plano de produção para hoje</h3>
                                <p className="text-sm text-muted">Nenhum item planeado para preparar hoje.</p>
                            </div>
                        ) : (
                            <div className="table-wrapper">
                                <table>
                                    <thead>
                                        <tr>
                                            <th>Produto</th>
                                            <th>Turno</th>
                                            <th>Planeado / Produzido</th>
                                            <th>Estado</th>
                                        </tr>
                                    </thead>
                                    <tbody>
                                        {productionPlans?.map((plan: any) => (
                                            <tr key={plan.id}>
                                                <td style={{ fontWeight: 500, color: 'var(--color-neutral-100)' }}>
                                                    {plan.product?.name || 'Produto'}
                                                </td>
                                                <td style={{ textTransform: 'capitalize' }}>{plan.shift}</td>
                                                <td>
                                                    {plan.plannedQty} {plan.product?.unit || 'un'}
                                                    {plan.producedQty !== null && plan.producedQty !== undefined && ` (${plan.producedQty} feitos)`}
                                                </td>
                                                <td>
                                                    <span className={`badge badge-${plan.status === 'done' ? 'completed' : plan.status === 'in_progress' ? 'in-progress' : 'pending'}`}>
                                                        {plan.status === 'done' ? 'Concluído' : plan.status === 'in_progress' ? 'Em Preparação' : 'Planeado'}
                                                    </span>
                                                </td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            </div>
                        )}
                    </div> : <div className="card dashboard-panel">
                        <h3 className="card-title mb-4">Resumo de vendas de hoje</h3>
                        <strong style={{ fontSize: 'var(--text-3xl)' }}>€ {todayRevenue.toFixed(2)}</strong>
                        <p className="text-sm text-muted mt-2">Total registado em vendas e movimentos financeiros.</p>
                    </div>}
                </div>

                {/* Business-specific attention list */}
                <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-6)' }}>
                    {isBakery && <div className="card dashboard-panel">
                        <div className="dashboard-panel-heading"><div><span className="dashboard-panel-kicker">AGENDA</span><h3 className="card-title">Próximos agendamentos</h3></div><span className="dashboard-panel-context">{appointments?.length ?? 0} hoje</span></div>
                        {appointments?.length === 0 ? (
                            <p className="text-sm text-muted">Sem agendamentos para o dia de hoje.</p>
                        ) : (
                            <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-3)' }}>
                                {appointments?.slice(0, 4).map((apt: any) => (
                                    <div key={apt.id} style={{ padding: 'var(--space-3)', border: '1px solid var(--surface-border)', borderRadius: 'var(--radius-md)', background: 'var(--surface-elevated)' }}>
                                        <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 'var(--space-1)' }}>
                                            <strong style={{ color: 'var(--color-neutral-100)' }}>{apt.service?.name || 'Serviço'}</strong>
                                            <span className="text-xs text-primary">
                                                {new Date(apt.scheduledAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                                            </span>
                                        </div>
                                        <div className="text-sm text-muted">
                                            {apt.customer?.fullName || 'Cliente'} • Status: <span style={{ textTransform: 'capitalize' }}>{apt.status}</span>
                                        </div>
                                    </div>
                                ))}
                            </div>
                        )}
                    </div>}

                    {lowStockItems && lowStockItems.length > 0 && (
                        <div className="card dashboard-panel dashboard-stock-panel">
                            <h3 className="card-title mb-3">{isBakery ? 'Alertas de stock' : 'Reposição necessária'}</h3>
                            <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-2)' }}>
                                {lowStockItems.map((item: any) => (
                                    <div key={item.id} style={{ display: 'flex', justifyContent: 'space-between', fontSize: 'var(--text-sm)' }}>
                                        <span>{item.name}</span>
                                        <strong style={{ color: 'var(--color-error)' }}>{item.quantity} {item.unit} (Min: {item.minQuantity})</strong>
                                    </div>
                                ))}
                            </div>
                        </div>
                    )}
                </div>
            </div>
        </div>
    )
}
