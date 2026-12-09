// src/apps/bakery/pages/Appointments.tsx

import { useEffect, useMemo, useState } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import {
    useAppointments,
    useServices,
    useCustomers,
    useAvailableSlots,
    useCreateAppointment,
    useUpdateAppointmentStatus,
    useBakeryTimezone
} from '../api/bakeryQueries'

const MONTH_NAMES = ['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho', 'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro']
const DAY_NAMES = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']
const STATUS_COLORS: Record<string, string> = { pending: 'var(--color-warning)', confirmed: 'var(--color-success)', cancelled: 'var(--color-error)', completed: 'var(--color-info)', no_show: 'var(--color-error)' }

function buildCalendarDays(year: number, month: number) {
    const firstDay = new Date(year, month, 1)
    const startPad = firstDay.getDay()
    return Array.from({ length: 42 }, (_, index) => new Date(year, month, index - startPad + 1))
}

function appointmentTimeToUtc(date: string, time: string, timeZone: string) {
    const [year, month, day] = date.split('-').map(Number)
    const [hour, minute] = time.split(':').map(Number)
    const desiredLocalTime = Date.UTC(year, month - 1, day, hour, minute)
    let timestamp = desiredLocalTime

    // Available slots are wall-clock times in the business timezone. Resolve
    // that wall time to UTC instead of treating it as UTC (which shifts it).
    for (let attempt = 0; attempt < 3; attempt++) {
        const parts = new Intl.DateTimeFormat('en-GB', {
            timeZone,
            year: 'numeric', month: '2-digit', day: '2-digit',
            hour: '2-digit', minute: '2-digit', hourCycle: 'h23'
        }).formatToParts(new Date(timestamp))
        const values = Object.fromEntries(parts.map(part => [part.type, part.value]))
        const representedLocalTime = Date.UTC(
            Number(values.year), Number(values.month) - 1, Number(values.day),
            Number(values.hour), Number(values.minute)
        )
        const correction = desiredLocalTime - representedLocalTime
        timestamp += correction
        if (correction === 0) break
    }

    return new Date(timestamp)
}

export default function BakeryAppointments() {
    const workspace = useFoodBusinessWorkspace()
    const businessId = workspace.id
    const formatLocalDate = (date: Date) => {
        const year = date.getFullYear()
        const month = String(date.getMonth() + 1).padStart(2, '0')
        const day = String(date.getDate()).padStart(2, '0')
        return `${year}-${month}-${day}`
    }
    const today = new Date()
    const todayStr = formatLocalDate(today)
    const [viewYear, setViewYear] = useState(today.getFullYear())
    const [viewMonth, setViewMonth] = useState(today.getMonth())
    const [selectedDate, setSelectedDate] = useState(todayStr)

    const { data: appointments, isLoading } = useAppointments(businessId)
    const { data: services } = useServices(businessId)
    const { data: customers } = useCustomers(businessId)
    const { data: timezoneSettings } = useBakeryTimezone(businessId)
    const businessTimeZone = timezoneSettings?.timezone || 'Europe/Lisbon'

    const createAppointmentMutation = useCreateAppointment(businessId)
    const updateStatusMutation = useUpdateAppointmentStatus(businessId)

    // Booking modal
    const [isModalOpen, setModalOpen] = useState(false)
    const [serviceId, setServiceId] = useState('')
    const [customerId, setCustomerId] = useState('')
    const [slotTime, setSlotTime] = useState('')
    const [notes, setNotes] = useState('')
    const [sendReminderNotification, setSendReminderNotification] = useState(false)
    const [isOnline, setIsOnline] = useState(navigator.onLine)

    const { data: slots } = useAvailableSlots(businessId, serviceId, selectedDate)
    const calendarDays = useMemo(() => buildCalendarDays(viewYear, viewMonth), [viewYear, viewMonth])
    const appointmentsByDate = useMemo(() => {
        const grouped: Record<string, any[]> = {}
        for (const appointment of appointments || []) {
            const date = appointment.scheduledAt?.slice(0, 10)
            if (date) (grouped[date] ||= []).push(appointment)
        }
        return grouped
    }, [appointments])
    const selectedDateAppointments = appointmentsByDate[selectedDate] || []

    const selectedAppointmentDate = slotTime ? appointmentTimeToUtc(selectedDate, slotTime, businessTimeZone) : null
    const bookingDateError = selectedDate < formatLocalDate(new Date())
        ? 'Não é possível marcar para um dia que já passou. Escolha hoje ou uma data futura.'
        : selectedAppointmentDate && selectedAppointmentDate.getTime() <= Date.now()
            ? 'Não é possível marcar para um horário que já passou. Escolha um horário futuro.'
            : ''

    useEffect(() => {
        const onOnline = () => setIsOnline(true)
        const onOffline = () => setIsOnline(false)
        window.addEventListener('online', onOnline)
        window.addEventListener('offline', onOffline)
        return () => {
            window.removeEventListener('online', onOnline)
            window.removeEventListener('offline', onOffline)
        }
    }, [])

    const openBookingModal = () => {
        setServiceId(services?.[0]?.id || '')
        setCustomerId(customers?.[0]?.id || '')
        setSlotTime('')
        setNotes('')
        setSendReminderNotification(false)
        setModalOpen(true)
    }

    const handleCreateAppointment = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!serviceId || !customerId || !slotTime) return
        if (bookingDateError) return

        const scheduledAt = appointmentTimeToUtc(selectedDate, slotTime, businessTimeZone).toISOString()

        await createAppointmentMutation.mutateAsync({
            bakeryId: businessId,
            serviceId,
            customerId,
            scheduledAt,
            status: 'confirmed',
            customerNotes: notes,
            sendReminderNotification: isOnline && sendReminderNotification
        })

        setModalOpen(false)
    }

    const handleStatusChange = async (id: string, status: string) => {
        await updateStatusMutation.mutateAsync({ id, status })
    }

    const changeMonth = (offset: number) => {
        const next = new Date(viewYear, viewMonth + offset, 1)
        setViewYear(next.getFullYear())
        setViewMonth(next.getMonth())
    }

    const canSendReminderNotification = isOnline

    if (isLoading) return <div className="loading-center"><span className="spinner spinner-lg"></span></div>

    return (
        <div className="page-container animate-fade-in">
            <div className="card-header">
                <div>
                    <h2 className="card-title">Agendamentos & Consultas</h2>
                    <p className="text-muted text-sm mt-1">{workspace.appointmentDescription}</p>
                </div>
                <button className="btn btn-primary" onClick={openBookingModal}>+ Novo Agendamento</button>
            </div>

            <div className="production-calendar-layout">
                <div className="card production-calendar-card">
                    <div className="production-cal-nav">
                        <button className="btn btn-secondary btn-sm" onClick={() => changeMonth(-1)} aria-label="Mês anterior">‹</button>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 'var(--space-3)' }}>
                            <h3 style={{ fontSize: 16, fontWeight: 600 }}>{MONTH_NAMES[viewMonth]} {viewYear}</h3>
                            <button className="btn btn-secondary btn-sm" onClick={() => { setViewYear(today.getFullYear()); setViewMonth(today.getMonth()); setSelectedDate(todayStr) }}>Hoje</button>
                        </div>
                        <button className="btn btn-secondary btn-sm" onClick={() => changeMonth(1)} aria-label="Mês seguinte">›</button>
                    </div>
                    <div className="production-cal-weekdays">{DAY_NAMES.map(day => <div key={day} className="production-cal-weekday">{day}</div>)}</div>
                    {isLoading ? <div className="loading-center"><span className="spinner spinner-lg" /></div> : (
                        <div className="production-cal-grid">
                            {calendarDays.map((day, index) => {
                                const date = formatLocalDate(day)
                                const dayAppointments = appointmentsByDate[date] || []
                                return <div key={index} className={['production-cal-day', day.getMonth() !== viewMonth ? 'other-month' : '', date < todayStr ? 'past' : '', date === todayStr ? 'today' : '', date === selectedDate ? 'selected' : '', dayAppointments.length ? 'has-plans' : ''].filter(Boolean).join(' ')} onClick={() => setSelectedDate(date)}>
                                    <div className="production-cal-day-num">{day.getDate()}</div>
                                    <div className="production-cal-day-events">
                                        {dayAppointments.slice(0, 3).map((apt: any) => <div key={apt.id} className="production-event-pill" style={{ '--pill-color': STATUS_COLORS[apt.status] || 'var(--color-info)' } as React.CSSProperties} title={`${apt.service?.name || 'Serviço'} — ${apt.customer?.fullName || 'Cliente'}`}>
                                            <span className="production-event-dot" /><span className="production-event-text">{new Date(apt.scheduledAt).toLocaleTimeString('pt-PT', { hour: '2-digit', minute: '2-digit' })} {apt.customer?.fullName || apt.service?.name || 'Agendamento'}</span>
                                        </div>)}
                                        {dayAppointments.length > 3 && <span className="production-more-badge">+{dayAppointments.length - 3} mais</span>}
                                    </div>
                                </div>
                            })}
                        </div>
                    )}
                    <div className="production-legend">{[['confirmed', 'Confirmado'], ['pending', 'Pendente'], ['cancelled', 'Cancelado']].map(([status, label]) => <div key={status} className="production-legend-item"><span className="production-legend-dot" style={{ background: STATUS_COLORS[status] }} /><span className="text-xs text-muted">{label}</span></div>)}</div>
                </div>
                <div className="card production-day-panel">
                    <div className="production-day-panel-header"><div><h3 style={{ fontSize: 15, fontWeight: 600 }}>{new Date(`${selectedDate}T12:00:00`).toLocaleDateString('pt-PT', { weekday: 'long', day: 'numeric', month: 'long' })}</h3><p className="text-xs text-muted">{selectedDateAppointments.length} agendamento(s)</p></div><button className="btn btn-primary btn-sm" onClick={() => openBookingModal()}>+ Marcar</button></div>
                    {selectedDateAppointments.length === 0 ? <div className="empty-state" style={{ padding: 'var(--space-8) var(--space-4)' }}><div className="empty-state-icon">📅</div><h3 style={{ fontSize: 14 }}>Sem agendamentos neste dia</h3><p style={{ fontSize: 13 }}>Selecione outro dia ou marque um agendamento.</p></div> : <div className="production-plan-list">{selectedDateAppointments.map((apt: any) => <div key={apt.id} className="production-plan-item" style={{ display: 'block' }}>
                        <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8 }}><strong>{new Date(apt.scheduledAt).toLocaleTimeString('pt-PT', { hour: '2-digit', minute: '2-digit' })} · {apt.service?.name || 'Serviço'}</strong><span className={`badge badge-${apt.status === 'confirmed' ? 'completed' : apt.status === 'cancelled' ? 'cancelled' : apt.status === 'pending' ? 'pending' : 'in-progress'}`}>{apt.status}</span></div>
                        <p className="text-sm text-muted">{apt.customer?.fullName || 'Cliente'} · {apt.service?.durationMinutes || 60} min</p>
                        {apt.customerNotes && <p className="text-xs text-muted">{apt.customerNotes}</p>}
                        {apt.status !== 'cancelled' && <button className="btn btn-danger btn-sm mt-2" onClick={() => handleStatusChange(apt.id, 'cancelled')}>Cancelar</button>}
                    </div>)}</div>}
                </div>
            </div>

            {/* Modal: New Booking */}
            {isModalOpen && (
                <div className="modal-overlay" onClick={() => setModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Marcar Agendamento</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setModalOpen(false)}>✕</button>
                        </div>

                        <form onSubmit={handleCreateAppointment} className="form-group" style={{ gap: 'var(--space-4)' }}>
                            {bookingDateError && (
                                <div role="alert" style={{ padding: 'var(--space-4)', border: '2px solid var(--color-danger-500, #dc2626)', borderRadius: 'var(--radius-md, 8px)', background: 'rgba(220, 38, 38, 0.14)', color: 'var(--color-danger-300, #fca5a5)', fontSize: '1.1rem', fontWeight: 700 }}>
                                    ⚠️ {bookingDateError}
                                </div>
                            )}
                            <div className="form-group">
                                <label className="form-label">Serviço *</label>
                                <select className="form-input" value={serviceId} onChange={e => setServiceId(e.target.value)} required>
                                    <option value="">Selecione o serviço...</option>
                                    {services?.map((s: any) => (
                                        <option key={s.id} value={s.id}>{s.name} ({s.durationMinutes} min - € {s.price?.toFixed(2) || '0.00'})</option>
                                    ))}
                                </select>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Cliente *</label>
                                <select className="form-input" value={customerId} onChange={e => setCustomerId(e.target.value)} required>
                                    <option value="">Selecione o cliente...</option>
                                    {customers?.map((c: any) => (
                                        <option key={c.id} value={c.id}>{c.fullName}</option>
                                    ))}
                                </select>
                            </div>

                            {/* Time Slot Picker */}
                            <div className="form-group">
                                <label className="form-label">Horários Disponíveis ({selectedDate}) *</label>
                                {!slots || slots.length === 0 ? (
                                    <p className="text-xs text-muted">Sem horários livres para esta data/serviço.</p>
                                ) : (
                                    <div className="slot-grid">
                                        {slots.map((st: string) => (
                                            <button
                                                key={st}
                                                type="button"
                                                className={`slot-btn ${slotTime === st ? 'selected' : ''}`}
                                                onClick={() => setSlotTime(st)}
                                            >
                                                {st}
                                            </button>
                                        ))}
                                    </div>
                                )}
                            </div>

                            <div className="form-group">
                                <label className="form-label">Notas do Cliente</label>
                                <textarea
                                    rows={2}
                                    className="form-input"
                                    placeholder="Ex: Prova de sabores, decoração, quantidade de convidados..."
                                    value={notes}
                                    onChange={e => setNotes(e.target.value)}
                                ></textarea>
                            </div>

                            <div className="appointment-notification-option">
                                <label className="appointment-notification-label">
                                    <input
                                        type="checkbox"
                                        checked={sendReminderNotification}
                                        disabled={!canSendReminderNotification}
                                        onChange={event => setSendReminderNotification(event.target.checked)}
                                    />
                                    <span>Enviar lembrete ntfy à empresa 1 hora antes da marcação</span>
                                </label>
                                <p className="text-xs text-muted">
                                    {!isOnline
                                        ? 'Sem ligação: as marcações criadas offline não podem agendar notificações.'
                                        : 'O servidor envia a notificação para a conta ntfy da empresa, mesmo que o seu dispositivo esteja offline.'}
                                </p>
                            </div>

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)', marginTop: 'var(--space-4)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setModalOpen(false)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={createAppointmentMutation.isPending || !slotTime || !!bookingDateError}>
                                    {createAppointmentMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Marcar Agendamento'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

        </div>
    )
}
