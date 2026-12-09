// src/apps/bakery/pages/Production.tsx

import { useState, useMemo, useCallback } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import { getApiErrorMessage } from '../../../core/api/errors'
import {
    useProductionPlans,
    useProducts,
    useInventory,
    useCreateProductionPlan,
    useUpdateProductionPlan,
    useBatchRecommendations,
    useStaff
} from '../api/bakeryQueries'

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------
const MONTH_NAMES = [
    'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
    'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'
]
const DAY_NAMES = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']

function toDateStr(date: Date) {
    const year = date.getFullYear()
    const month = String(date.getMonth() + 1).padStart(2, '0')
    const day = String(date.getDate()).padStart(2, '0')
    return `${year}-${month}-${day}`
}

function buildCalendarDays(year: number, month: number): Date[] {
    const firstDay = new Date(year, month, 1)
    const lastDay = new Date(year, month + 1, 0)
    const days: Date[] = []

    // Pad start with days from previous month
    const startPad = firstDay.getDay()
    for (let i = startPad - 1; i >= 0; i--) {
        const d = new Date(year, month, -i)
        days.push(d)
    }

    // Current month days
    for (let d = 1; d <= lastDay.getDate(); d++) {
        days.push(new Date(year, month, d))
    }

    // Pad end to complete last row (always 6 rows = 42 cells)
    while (days.length < 42) {
        days.push(new Date(year, month + 1, days.length - startPad - lastDay.getDate() + 1))
    }

    return days
}

const STATUS_COLORS: Record<string, string> = {
    planned: 'var(--color-info)',
    in_progress: 'var(--color-warning)',
    done: 'var(--color-success)',
    cancelled: 'var(--color-error)',
}

const STATUS_LABELS: Record<string, string> = {
    planned: '📋 Planeado',
    in_progress: '🔥 Em Forno',
    done: '✅ Concluído',
    cancelled: '❌ Cancelado',
}

// ---------------------------------------------------------------------------
// Sub-components
// ---------------------------------------------------------------------------

interface PlanEventPillProps {
    plan: any
    onClick: () => void
}

function PlanEventPill({ plan, onClick }: PlanEventPillProps) {
    const color = STATUS_COLORS[plan.status] || 'var(--color-info)'
    return (
        <button
            className="production-event-pill"
            style={{ '--pill-color': color } as React.CSSProperties}
            onClick={(e) => { e.stopPropagation(); onClick() }}
            title={`${plan.product?.name} — ${plan.plannedQty} ${plan.product?.unit || 'un'}`}
        >
            <span className="production-event-dot" />
            <span className="production-event-text">
                {plan.plannedStartTime ? `${String(plan.plannedStartTime).slice(0, 5)} ` : ''}
                {plan.product?.name || 'Produto'}
            </span>
        </button>
    )
}

// ---------------------------------------------------------------------------
// Main Component
// ---------------------------------------------------------------------------
export default function BakeryProduction() {
    const workspace = useFoodBusinessWorkspace()
    const businessId = workspace.id
    const today = new Date()

    // Calendar nav
    const [viewYear, setViewYear] = useState(today.getFullYear())
    const [viewMonth, setViewMonth] = useState(today.getMonth())
    const [selectedDate, setSelectedDate] = useState(toDateStr(today))
    const [weather, setWeather] = useState('sunny')


    // Fetch all plans for the month (no date filter → use month-level query)
    const { data: allPlansRaw, isLoading } = useProductionPlans(businessId, undefined)
    const { data: products } = useProducts(businessId)
    const { data: inventory } = useInventory(businessId)
    const { data: staff = [] } = useStaff(businessId)
    const { data: recommendations } = useBatchRecommendations(businessId, selectedDate, weather)

    // Filter plans for the currently visible month
    const calendarDays = useMemo(() => buildCalendarDays(viewYear, viewMonth), [viewYear, viewMonth])

    // Group plans by date string
    const plansByDate = useMemo(() => {
        const map: Record<string, any[]> = {}
        if (!allPlansRaw) return map
        for (const plan of allPlansRaw) {
            const key = plan.plannedFor?.split('T')[0] || ''
            if (!map[key]) map[key] = []
            map[key].push(plan)
        }
        return map
    }, [allPlansRaw])

    const selectedDatePlans = useMemo(() => plansByDate[selectedDate] || [], [plansByDate, selectedDate])

    // Modals
    const [isModalOpen, setModalOpen] = useState(false)
    const [productId, setProductId] = useState('')
    const [shift, setShift] = useState('morning')
    const [plannedQty, setPlannedQty] = useState('')
    const [plannedStartTime, setPlannedStartTime] = useState('06:00')
    const [fermentationMinutes, setFermentationMinutes] = useState('120')
    const [notes, setNotes] = useState('')
    const [notificationStaffIds, setNotificationStaffIds] = useState<string[]>([])
    const [notifyOwner, setNotifyOwner] = useState(true)

    const [editingPlan, setEditingPlan] = useState<any>(null)
    const [producedQty, setProducedQty] = useState('')
    const [editStatus, setEditStatus] = useState('planned')
    const [planError, setPlanError] = useState('')

    const createPlanMutation = useCreateProductionPlan(businessId)
    // Fix: pass editingPlan?.id dynamically, not at hook call-time
    const updatePlanMutation = useUpdateProductionPlan(businessId, editingPlan?.id ?? '')

    const openNewModal = useCallback((dateStr?: string) => {
        if (dateStr) setSelectedDate(dateStr)
        setProductId(products?.[0]?.id || '')
        setShift('morning')
        setPlannedQty('')
        setPlannedStartTime('06:00')
        setFermentationMinutes('120')
        setNotes('')
        setNotificationStaffIds([])
        setNotifyOwner(true)
        setModalOpen(true)
    }, [products])

    const openEditModal = useCallback((plan: any) => {
        setEditingPlan(plan)
        setProducedQty(plan.producedQty ? String(plan.producedQty) : String(plan.plannedQty))
        setEditStatus(plan.status)
    }, [])

    const handleApplyRecommendation = useCallback((rec: any) => {
        setProductId(rec.productId)
        setShift('morning')
        setPlannedQty(String(rec.recommendedBatchQty))
        setNotes(`Recomendação IA (Clima: ${weather})`)
        setNotificationStaffIds([])
        setNotifyOwner(true)
        setModalOpen(true)
    }, [weather])

    const handleCreatePlan = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!productId || !plannedQty) return
        setPlanError('')
        try {
            await createPlanMutation.mutateAsync({
                bakeryId: businessId,
                productId,
                plannedFor: selectedDate,
                shift,
                plannedStartTime: plannedStartTime ? `${plannedStartTime}:00` : undefined,
                fermentationDurationMinutes: parseInt(fermentationMinutes, 10),
                plannedQty: parseFloat(plannedQty),
                status: 'planned',
                notes,
                notificationStaffIds,
                notifyOwner,
                startDeductions: []
            })
            setModalOpen(false)
        } catch (error) {
            setPlanError(getApiErrorMessage(error, 'Não foi possível agendar a produção.'))
        }
    }

    const handleUpdatePlan = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!editingPlan) return
        setPlanError('')
        try {
            await updatePlanMutation.mutateAsync({
                ...editingPlan,
                producedQty: producedQty ? parseFloat(producedQty) : null,
                status: editStatus
            })
            setEditingPlan(null)
        } catch (error) {
            setPlanError(getApiErrorMessage(error, 'Não foi possível confirmar a produção.'))
        }
    }

    const handleCancelPlan = async (plan: any) => {
        setPlanError('')
        try {
            await updatePlanMutation.mutateAsync({ ...plan, status: 'cancelled' })
        } catch (error) {
            setPlanError(getApiErrorMessage(error, 'Não foi possível cancelar o agendamento.'))
        }
    }

    const prevMonth = () => {
        if (viewMonth === 0) { setViewMonth(11); setViewYear(y => y - 1) }
        else setViewMonth(m => m - 1)
    }
    const nextMonth = () => {
        if (viewMonth === 11) { setViewMonth(0); setViewYear(y => y + 1) }
        else setViewMonth(m => m + 1)
    }
    const goToToday = () => {
        setViewYear(today.getFullYear())
        setViewMonth(today.getMonth())
        setSelectedDate(toDateStr(today))
    }

    const todayStr = toDateStr(today)

    return (
        <div className="page-container animate-fade-in">
            {/* Page Header */}
            <div className="card-header">
                <div>
                    <h2 className="card-title">{workspace.productionTitle}</h2>
                    <p className="text-muted text-sm mt-1">{workspace.productionDescription}</p>
                </div>
                <button className="btn btn-primary" onClick={() => openNewModal()}>
                    + Agendar Produção
                </button>
            </div>

            {/* AI Recommendations Widget */}
            <div className="card mb-6" style={{ background: 'var(--surface-elevated)', borderColor: 'var(--color-primary-600)' }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 'var(--space-3)', flexWrap: 'wrap', gap: 'var(--space-2)' }}>
                    <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                        <span style={{ fontSize: '20px' }}>🤖</span>
                        <h3 className="card-title" style={{ fontSize: '16px', color: 'var(--color-primary-400)' }}>
                            Assistente Preditivo de Produção
                        </h3>
                    </div>
                    <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
                        <span className="text-xs text-muted">Previsão Tempo:</span>
                        {(['sunny', 'rainy', 'cold'] as const).map(w => (
                            <button key={w}
                                className={`btn btn-sm ${weather === w ? 'btn-primary' : 'btn-secondary'}`}
                                onClick={() => setWeather(w)}
                            >
                                {w === 'sunny' ? '☀️ Ensolarado' : w === 'rainy' ? '🌧️ Chuvoso' : '❄️ Frio'}
                            </button>
                        ))}
                    </div>
                </div>
                {recommendations && recommendations.length > 0 ? (
                    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 'var(--space-3)' }}>
                        {recommendations.slice(0, 4).map((rec: any) => (
                            <div key={rec.productId} style={{ padding: 'var(--space-3)', border: '1px solid var(--surface-border)', borderRadius: 'var(--radius-md)', background: 'var(--surface-card)' }}>
                                <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '4px' }}>
                                    <strong style={{ color: 'var(--color-neutral-100)', fontSize: '14px' }}>{rec.productName}</strong>
                                    <span className="badge badge-completed">Rec: {rec.recommendedBatchQty} un</span>
                                </div>
                                <p className="text-xs text-muted mb-2">{rec.explanation}</p>
                                <button className="btn btn-secondary btn-sm w-full" onClick={() => handleApplyRecommendation(rec)}>
                                    ⚡ Aplicar ao Plano
                                </button>
                            </div>
                        ))}
                    </div>
                ) : (
                    <p className="text-xs text-muted">Sem recomendações disponíveis para hoje.</p>
                )}
            </div>

            {/* Calendar + Day Panel */}
            <div className="production-calendar-layout">
                {/* Calendar Grid */}
                <div className="card production-calendar-card">
                    {/* Calendar Nav */}
                    <div className="production-cal-nav">
                        <button className="btn btn-secondary btn-sm" onClick={prevMonth}>‹</button>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 'var(--space-3)' }}>
                            <h3 style={{ fontSize: '16px', fontWeight: 600, color: 'var(--color-neutral-100)' }}>
                                {MONTH_NAMES[viewMonth]} {viewYear}
                            </h3>
                            <button className="btn btn-secondary btn-sm" onClick={goToToday}>Hoje</button>
                        </div>
                        <button className="btn btn-secondary btn-sm" onClick={nextMonth}>›</button>
                    </div>

                    {/* Day headers */}
                    <div className="production-cal-weekdays">
                        {DAY_NAMES.map(d => (
                            <div key={d} className="production-cal-weekday">{d}</div>
                        ))}
                    </div>

                    {/* Day cells */}
                    {isLoading ? (
                        <div className="loading-center" style={{ padding: 'var(--space-10)' }}>
                            <span className="spinner spinner-lg" />
                        </div>
                    ) : (
                        <div className="production-cal-grid">
                            {calendarDays.map((day, idx) => {
                                const dateStr = toDateStr(day)
                                const isCurrentMonth = day.getMonth() === viewMonth
                                const isToday = dateStr === todayStr
                                const isSelected = dateStr === selectedDate
                                const dayPlans = plansByDate[dateStr] || []

                                return (
                                    <div
                                        key={idx}
                                        className={[
                                            'production-cal-day',
                                            !isCurrentMonth ? 'other-month' : '',
                                            isToday ? 'today' : '',
                                            isSelected ? 'selected' : '',
                                            dayPlans.length > 0 ? 'has-plans' : ''
                                        ].filter(Boolean).join(' ')}
                                        onClick={() => setSelectedDate(dateStr)}
                                    >
                                        <div className="production-cal-day-num">{day.getDate()}</div>
                                        <div className="production-cal-day-events">
                                            {dayPlans.slice(0, 3).map((plan: any) => (
                                                <PlanEventPill key={plan.id} plan={plan} onClick={() => openEditModal(plan)} />
                                            ))}
                                            {dayPlans.length > 3 && (
                                                <span className="production-more-badge">+{dayPlans.length - 3} mais</span>
                                            )}
                                        </div>
                                    </div>
                                )
                            })}
                        </div>
                    )}

                    {/* Legend */}
                    <div className="production-legend">
                        {Object.entries(STATUS_COLORS).map(([status, color]) => (
                            <div key={status} className="production-legend-item">
                                <span className="production-legend-dot" style={{ background: color }} />
                                <span className="text-xs text-muted">{STATUS_LABELS[status]}</span>
                            </div>
                        ))}
                    </div>
                </div>

                {/* Day Detail Panel */}
                <div className="card production-day-panel">
                    <div className="production-day-panel-header">
                        <div>
                            <h3 style={{ fontSize: '15px', fontWeight: 600, color: 'var(--color-neutral-100)' }}>
                                {new Date(selectedDate + 'T12:00:00').toLocaleDateString('pt-PT', { weekday: 'long', day: 'numeric', month: 'long' })}
                            </h3>
                            <p className="text-xs text-muted">{selectedDatePlans.length} lote(s) agendados</p>
                        </div>
                        <button className="btn btn-primary btn-sm" onClick={() => openNewModal(selectedDate)}>
                            + Agendar
                        </button>
                    </div>

                    {selectedDatePlans.length === 0 ? (
                        <div className="empty-state" style={{ padding: 'var(--space-8) var(--space-4)' }}>
                            <div className="empty-state-icon">👨‍🍳</div>
                            <h3 style={{ fontSize: '14px' }}>Nenhuma produção neste dia</h3>
                            <p style={{ fontSize: '13px' }}>Clique em "+ Agendar" para criar um lote.</p>
                        </div>
                    ) : (
                        <div className="production-plan-list">
                            {planError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{planError}</p>}
                            {selectedDatePlans.map((plan: any) => {
                                const yieldPct = plan.producedQty && plan.plannedQty
                                    ? Math.round((plan.producedQty / plan.plannedQty) * 100) : null
                                const dotColor = STATUS_COLORS[plan.status] || 'var(--color-info)'
                                return (
                                    <div key={plan.id} className="production-plan-item">
                                        <div className="production-plan-item-bar" style={{ background: dotColor }} />
                                        <div className="production-plan-item-content">
                                            <div className="production-plan-item-top">
                                                <strong style={{ color: 'var(--color-neutral-100)', fontSize: '14px' }}>
                                                    {plan.product?.name || 'Produto'}
                                                </strong>
                                                <span className={`badge badge-${plan.status === 'done' ? 'completed' : plan.status === 'in_progress' ? 'in-progress' : plan.status === 'cancelled' ? 'cancelled' : 'pending'}`}>
                                                    {STATUS_LABELS[plan.status] || plan.status}
                                                </span>
                                            </div>
                                            <div className="production-plan-item-meta">
                                                <span>
                                                    {plan.shift === 'morning' ? '🌅 Manhã' : plan.shift === 'afternoon' ? '☀️ Tarde' : '🌙 Noite'}
                                                </span>
                                                {plan.plannedStartTime && (
                                                    <span>🕐 {String(plan.plannedStartTime).slice(0, 5)}</span>
                                                )}
                                                {plan.fermentationDurationMinutes && (
                                                    <span>⏱ {plan.fermentationDurationMinutes} min</span>
                                                )}
                                                <span>📦 {plan.plannedQty} {plan.product?.unit || 'un'}</span>
                                                {plan.producedQty != null && (
                                                    <span>✔ {plan.producedQty} {plan.product?.unit || 'un'}</span>
                                                )}
                                                {yieldPct !== null && (
                                                    <span style={{ color: yieldPct >= 95 ? 'var(--color-success)' : 'var(--color-warning)', fontWeight: 600 }}>
                                                        {yieldPct}%
                                                    </span>
                                                )}
                                            </div>
                                            {plan.notes && (
                                                <p className="text-xs text-muted" style={{ marginTop: '4px' }}>{plan.notes}</p>
                                            )}
                                            <div style={{ marginTop: 'var(--space-2)' }}>
                                                <button
                                                    className="btn btn-secondary btn-sm"
                                                    onClick={() => openEditModal(plan)}
                                                >
                                                    Atualizar / Concluir
                                                </button>
                                                {plan.status === 'planned' && <button
                                                    className="btn btn-danger btn-sm"
                                                    style={{ marginLeft: 8 }}
                                                    disabled={updatePlanMutation.isPending}
                                                    onClick={() => void handleCancelPlan(plan)}
                                                >Cancelar agendamento</button>}
                                            </div>
                                        </div>
                                    </div>
                                )
                            })}
                        </div>
                    )}
                </div>
            </div>

            {/* Modal: New Production Plan */}
            {isModalOpen && (
                <div className="modal-overlay" onClick={() => setModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Agendar Lote de Produção</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setModalOpen(false)}>✕</button>
                        </div>

                        <form onSubmit={handleCreatePlan} style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-4)' }}>
                            {planError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{planError}</p>}
                            <div className="form-group">
                                <label className="form-label">Data da Produção *</label>
                                <input
                                    type="date"
                                    className="form-input"
                                    value={selectedDate}
                                    onChange={e => setSelectedDate(e.target.value)}
                                    required
                                />
                            </div>

                            <div className="form-group">
                                <label className="form-label">Produto *</label>
                                <select className="form-input" value={productId} onChange={e => setProductId(e.target.value)} required>
                                    <option value="">Selecione o produto...</option>
                                    {products?.map((prod: any) => (
                                        <option key={prod.id} value={prod.id}>{prod.name} ({prod.unit})</option>
                                    ))}
                                </select>
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Turno de Cozedura</label>
                                    <select className="form-input" value={shift} onChange={e => setShift(e.target.value)}>
                                        <option value="morning">Manhã (Primeira Fornada)</option>
                                        <option value="afternoon">Tarde (Reforço)</option>
                                        <option value="evening">Noite / Madrugada</option>
                                    </select>
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Quantidade Planeada *</label>
                                    <input
                                        type="number"
                                        step="0.1"
                                        className="form-input"
                                        placeholder="Ex: 50"
                                        value={plannedQty}
                                        onChange={e => setPlannedQty(e.target.value)}
                                        required
                                    />
                                </div>
                            </div>


                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Hora de Início *</label>
                                    <input
                                        type="time"
                                        className="form-input"
                                        value={plannedStartTime}
                                        onChange={e => setPlannedStartTime(e.target.value)}
                                        required
                                    />
                                </div>
                                <div className="form-group">
                                    <label className="form-label">{workspace.processDurationLabel} (minutos) *</label>
                                    <input
                                        type="number"
                                        min="1"
                                        step="1"
                                        className="form-input"
                                        value={fermentationMinutes}
                                        onChange={e => setFermentationMinutes(e.target.value)}
                                        required
                                    />
                                </div>
                            </div>
                            <p className="text-xs text-muted">
                                Enviaremos notificações ntfy no horário indicado e no fim de {workspace.processCompletionLabel}.
                            </p>

                            <div className="form-group">
                                <label className="form-label">Quem deve receber as notificações?</label>
                                <label className="checkbox-label"><input type="checkbox" checked={notifyOwner} onChange={e => setNotifyOwner(e.target.checked)} /> Dono da empresa</label>
                                {staff.filter((person: any) => person.isActive).length === 0 ? <p className="text-xs text-muted">Adicione funcionários na secção Funcionários para os poder selecionar.</p> : staff.filter((person: any) => person.isActive).map((person: any) => <label className="checkbox-label" key={person.id}><input type="checkbox" checked={notificationStaffIds.includes(person.id)} onChange={e => setNotificationStaffIds(current => e.target.checked ? [...current, person.id] : current.filter(id => id !== person.id))} /> {person.displayName}{!person.hasNtfyTopic ? ' (sem tópico ntfy)' : ''}</label>)}
                            </div>

                            <div className="form-group">
                                <label className="form-label">Observações</label>
                                <textarea
                                    rows={2}
                                    className="form-input"
                                    placeholder="Ex: Fermentação lenta de 18 horas..."
                                    value={notes}
                                    onChange={e => setNotes(e.target.value)}
                                />
                            </div>

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setModalOpen(false)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={createPlanMutation.isPending}>
                                    {createPlanMutation.isPending ? <span className="spinner spinner-sm" /> : 'Agendar Produção'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

            {/* Modal: Update Production Plan */}
            {editingPlan && (
                <div className="modal-overlay" onClick={() => setEditingPlan(null)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Atualizar: {editingPlan.product?.name}</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setEditingPlan(null)}>✕</button>
                        </div>

                        <p className="text-xs text-muted mb-4">
                            Ao concluir, os insumos da ficha técnica são descontados automaticamente conforme a quantidade produzida.
                        </p>

                        <form onSubmit={handleUpdatePlan} style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-4)' }}>
                            {planError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{planError}</p>}
                            <div className="form-group">
                                <label className="form-label">Estado da Produção</label>
                                <select className="form-input" value={editStatus} onChange={e => setEditStatus(e.target.value)}>
                                    <option value="planned">📋 Planeado</option>
                                    <option value="in_progress">🔥 No Forno / Em Preparação</option>
                                    <option value="done">✅ Concluído (Dedução Automática de Stock)</option>
                                    <option value="cancelled">❌ Cancelado</option>
                                </select>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Quantidade Efetivamente Produzida</label>
                                <input
                                    type="number"
                                    step="0.1"
                                    className="form-input"
                                    placeholder={`Planeado: ${editingPlan.plannedQty}`}
                                    value={producedQty}
                                    onChange={e => setProducedQty(e.target.value)}
                                />
                            </div>

                            {editingPlan.status === 'planned' && editingPlan.startDeductions?.length > 0 && <div className="form-group">
                                <label className="form-label">Insumos a retirar ao iniciar</label>
                                {editingPlan.startDeductions.map((item: any) => {
                                    const entry = inventory?.find((stockItem: any) => stockItem.id === item.inventoryItemId)
                                    return <p className="text-sm" key={item.inventoryItemId}>{entry?.name || 'Insumo'}: {item.quantity} {entry?.unit || ''}</p>
                                })}
                            </div>}

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setEditingPlan(null)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={updatePlanMutation.isPending}>
                                    {updatePlanMutation.isPending ? <span className="spinner spinner-sm" /> : 'Guardar e Descontar Stock'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}
        </div>
    )
}
