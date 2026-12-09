import { useState, type FormEvent } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import { useCreateService, useDeactivateService, useServices, useUpdateService } from '../api/bakeryQueries'
import TableFilter from '../components/TableFilter'

type BookableService = {
    id: string
    name: string
    description?: string | null
    durationMinutes: number
    price?: number | null
    color?: string
}

const emptyForm = { name: '', description: '', durationMinutes: '60', price: '', color: '#4A90D9' }

export default function BakeryServices() {
    const workspace = useFoodBusinessWorkspace()
    const { data: services, isLoading } = useServices(workspace.id)
    const createService = useCreateService(workspace.id)
    const updateService = useUpdateService(workspace.id)
    const deactivateService = useDeactivateService(workspace.id)
    const [editing, setEditing] = useState<BookableService | null>(null)
    const [formOpen, setFormOpen] = useState(false)
    const [form, setForm] = useState(emptyForm)
    const [error, setError] = useState('')
    const [tableFilter, setTableFilter] = useState('')

    const startCreate = () => {
        setEditing(null)
        setFormOpen(true)
        setForm(emptyForm)
        setError('')
    }

    const startEdit = (service: BookableService) => {
        setEditing(service)
        setFormOpen(true)
        setForm({
            name: service.name,
            description: service.description ?? '',
            durationMinutes: String(service.durationMinutes),
            price: service.price == null ? '' : String(service.price),
            color: service.color ?? '#4A90D9'
        })
        setError('')
    }

    const save = async (event: FormEvent) => {
        event.preventDefault()
        setError('')
        const payload = {
            name: form.name.trim(),
            description: form.description.trim() || null,
            durationMinutes: Number(form.durationMinutes),
            price: form.price === '' ? null : Number(form.price),
            isOnline: true,
            color: form.color,
            isActive: true
        }
        try {
            if (editing) await updateService.mutateAsync({ id: editing.id, ...payload })
            else await createService.mutateAsync(payload)
            setEditing(null)
            setFormOpen(false)
            setForm(emptyForm)
        } catch (cause: any) {
            setError(cause.response?.data?.error || 'Não foi possível guardar o serviço.')
        }
    }

    const remove = async (service: BookableService) => {
        if (!window.confirm(`Desativar o serviço “${service.name}”?`)) return
        setError('')
        try {
            await deactivateService.mutateAsync(service.id)
            if (editing?.id === service.id) startCreate()
        } catch {
            setError('Não foi possível desativar o serviço.')
        }
    }

    const saving = createService.isPending || updateService.isPending

    return (
        <div className="page-container animate-fade-in">
            <div className="card-header">
                <div>
                    <h2 className="card-title">Serviços</h2>
                    <p className="text-muted text-sm mt-1">Defina os serviços disponíveis para marcação e provas.</p>
                </div>
                <button className="btn btn-primary" onClick={startCreate}>+ Novo Serviço</button>
            </div>

            {error && <p className="text-sm text-danger mb-4" role="alert">{error}</p>}

            {formOpen && (
                <form onSubmit={save} className="card form-group mb-6" style={{ gap: 'var(--space-4)' }}>
                    <h3 className="card-title">{editing ? 'Editar Serviço' : 'Novo Serviço'}</h3>
                    <div className="form-group">
                        <label className="form-label" htmlFor="service-name">Nome *</label>
                        <input id="service-name" className="form-input" value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} maxLength={255} required placeholder="Ex.: Consulta de bolos" />
                    </div>
                    <div className="form-group">
                        <label className="form-label" htmlFor="service-description">Descrição</label>
                        <textarea id="service-description" className="form-input" rows={2} value={form.description} onChange={e => setForm({ ...form, description: e.target.value })} />
                    </div>
                    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))', gap: 'var(--space-4)' }}>
                        <div className="form-group">
                            <label className="form-label" htmlFor="service-duration">Duração (minutos) *</label>
                            <input id="service-duration" type="number" className="form-input" value={form.durationMinutes} onChange={e => setForm({ ...form, durationMinutes: e.target.value })} min={1} max={1440} required />
                        </div>
                        <div className="form-group">
                            <label className="form-label" htmlFor="service-price">Preço (€)</label>
                            <input id="service-price" type="number" className="form-input" value={form.price} onChange={e => setForm({ ...form, price: e.target.value })} min={0} step="0.01" placeholder="Opcional" />
                        </div>
                        <div className="form-group">
                            <label className="form-label" htmlFor="service-color">Cor na agenda</label>
                            <input id="service-color" type="color" className="form-input" value={form.color} onChange={e => setForm({ ...form, color: e.target.value })} />
                        </div>
                    </div>
                    {error && <p className="text-sm text-danger" role="alert">{error}</p>}
                    <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)' }}>
                        <button type="button" className="btn btn-secondary" onClick={() => { setFormOpen(false); setEditing(null) }}>Cancelar</button>
                        <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'A guardar...' : 'Guardar Serviço'}</button>
                    </div>
                </form>
            )}

            <div className="card">
                {isLoading ? <div className="loading-center"><span className="spinner spinner-lg" /></div> : !services?.length ? (
                    <div className="empty-state">
                        <h3>Ainda não há serviços</h3>
                        <p className="text-muted">Adicione um serviço para o poder selecionar ao criar um agendamento.</p>
                        <button className="btn btn-primary mt-4" onClick={startCreate}>+ Adicionar primeiro serviço</button>
                    </div>
                ) : (
                    <div className="table-responsive">
                        <TableFilter value={tableFilter} onChange={setTableFilter} label="Filtrar serviços" />
                        <table className="data-table">
                            <thead><tr><th>Serviço</th><th>Duração</th><th>Preço</th><th></th></tr></thead>
                            <tbody>{services.filter((service: BookableService) => `${service.name} ${service.description || ''}`.toLocaleLowerCase().includes(tableFilter.trim().toLocaleLowerCase())).map((service: BookableService) => (
                                <tr key={service.id}>
                                    <td><span style={{ display: 'inline-block', width: 10, height: 10, borderRadius: '50%', background: service.color || '#4A90D9', marginRight: 8 }} />
                                        <strong>{service.name}</strong>{service.description && <div className="text-xs text-muted">{service.description}</div>}
                                    </td>
                                    <td>{service.durationMinutes} min</td>
                                    <td>{service.price == null ? '—' : `€ ${service.price.toFixed(2)}`}</td>
                                    <td><div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-2)' }}>
                                        <button className="btn btn-secondary btn-sm" onClick={() => startEdit(service)}>Editar</button>
                                        <button className="btn btn-secondary btn-sm" onClick={() => void remove(service)} disabled={deactivateService.isPending}>Desativar</button>
                                    </div></td>
                                </tr>
                            ))}</tbody>
                        </table>
                    </div>
                )}
            </div>
        </div>
    )
}
