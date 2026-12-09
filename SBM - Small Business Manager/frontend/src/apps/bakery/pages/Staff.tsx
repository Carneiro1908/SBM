import { useMemo, useState } from 'react'
import { useCreateStaff, useDeleteStaff, useSetStaffNtfyTopic, useStaff, useUpdateStaff } from '../api/bakeryQueries'
import { useOptionalFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import './Staff.css'

type StaffRecord = {
    id: string; displayName: string; role: string; bio?: string; email?: string; phone?: string
    salary?: number; isActive: boolean; hiredAt?: string; terminatedAt?: string; hasNtfyTopic: boolean
}

const blank = { displayName: '', role: '', email: '', phone: '', salary: '', hiredAt: '', terminatedAt: '', bio: '', isActive: true }
const money = (value?: number) => value == null ? '—' : new Intl.NumberFormat('pt-PT', { style: 'currency', currency: 'EUR' }).format(value)
const date = (value?: string) => value ? new Date(`${value}T00:00:00`).toLocaleDateString('pt-PT') : '—'

export default function Staff() {
    const bakeryId = useOptionalFoodBusinessWorkspace()?.id ?? ''
    const { data = [], isLoading, isError } = useStaff(bakeryId)
    const create = useCreateStaff(bakeryId)
    const update = useUpdateStaff(bakeryId)
    const remove = useDeleteStaff(bakeryId)
    const [showForm, setShowForm] = useState(false)
    const [form, setForm] = useState(blank)
    const [editing, setEditing] = useState<StaffRecord | null>(null)
    const [selected, setSelected] = useState<StaffRecord | null>(null)
    const [topic, setTopic] = useState('')
    const saveTopic = useSetStaffNtfyTopic(bakeryId, selected?.id ?? '')
    const activeCount = useMemo(() => data.filter((person: StaffRecord) => person.isActive).length, [data])

    const submit = (event: React.FormEvent) => {
        event.preventDefault()
        const payload = { ...form, salary: form.salary ? Number(form.salary) : null, hiredAt: form.hiredAt || null, terminatedAt: form.terminatedAt || null }
        const onSuccess = () => { setForm(blank); setShowForm(false); setEditing(null) }
        if (editing) update.mutate({ id: editing.id, ...payload }, { onSuccess })
        else create.mutate(payload, { onSuccess })
    }

    const startEditing = (person: StaffRecord) => {
        setEditing(person)
        setForm({ displayName: person.displayName, role: person.role ?? '', email: person.email ?? '', phone: person.phone ?? '', salary: person.salary == null ? '' : String(person.salary), hiredAt: person.hiredAt ?? '', terminatedAt: person.terminatedAt ?? '', bio: person.bio ?? '', isActive: person.isActive })
        setShowForm(true)
        window.scrollTo({ top: 0, behavior: 'smooth' })
    }

    return <main className="page-container staff-page">
        <header className="staff-heading">
            <div><span className="staff-eyebrow">GESTÃO DE EQUIPA</span><h1>Funcionários</h1><p>Contactos, dados laborais e notificações da sua equipa.</p></div>
            <button className="btn btn-primary" onClick={() => { if (showForm) { setShowForm(false); setEditing(null); setForm(blank) } else { setEditing(null); setForm(blank); setShowForm(true) } }}>{showForm ? 'Fechar formulário' : '+ Adicionar funcionário'}</button>
        </header>

        <section className="staff-stats" aria-label="Resumo da equipa">
            <div className="staff-stat"><span>Funcionários</span><strong>{data.length}</strong><small>Total registado</small></div>
            <div className="staff-stat"><span>Ativos</span><strong>{activeCount}</strong><small>Na equipa atualmente</small></div>
            <div className="staff-stat"><span>Notificações</span><strong>{data.filter((p: StaffRecord) => p.hasNtfyTopic).length}</strong><small>Com ntfy configurado</small></div>
        </section>

        {showForm && <section className="card staff-form-card"><div className="staff-section-title"><div><h2>{editing ? `Editar ${editing.displayName}` : 'Novo funcionário'}</h2><p>Preencha os dados principais do perfil laboral.</p></div></div>
            <form onSubmit={submit} className="staff-form">
                <label>Nome completo *<input required value={form.displayName} onChange={e => setForm({ ...form, displayName: e.target.value })} placeholder="Ex.: Ana Silva" /></label>
                <label>Função<input value={form.role} onChange={e => setForm({ ...form, role: e.target.value })} placeholder="Ex.: Padeiro" /></label>
                <label>Número de telefone<input type="tel" value={form.phone} onChange={e => setForm({ ...form, phone: e.target.value })} placeholder="+351 900 000 000" /></label>
                <label>Email<input type="email" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} placeholder="nome@empresa.pt" /></label>
                <label>Salário mensal (€)<input type="number" min="0" step="0.01" value={form.salary} onChange={e => setForm({ ...form, salary: e.target.value })} placeholder="0,00" /></label>
                <label>Data de contratação<input type="date" value={form.hiredAt} onChange={e => setForm({ ...form, hiredAt: e.target.value })} /></label>
                <label>Data de demissão<input type="date" value={form.terminatedAt} onChange={e => setForm({ ...form, terminatedAt: e.target.value })} /></label>
                <label>Estado<select value={form.isActive ? 'active' : 'inactive'} onChange={e => setForm({ ...form, isActive: e.target.value === 'active' })}><option value="active">Ativo</option><option value="inactive">Inativo</option></select></label>
                <label className="staff-wide">Notas<textarea rows={2} value={form.bio} onChange={e => setForm({ ...form, bio: e.target.value })} placeholder="Informação adicional sobre o funcionário" /></label>
                <div className="staff-form-actions"><button type="button" className="btn btn-secondary" onClick={() => { setShowForm(false); setEditing(null); setForm(blank) }}>Cancelar</button><button className="btn btn-primary" disabled={create.isPending || update.isPending}>{(create.isPending || update.isPending) ? 'A guardar…' : editing ? 'Guardar alterações' : 'Guardar funcionário'}</button></div>
                {(create.isError || update.isError) && <p className="staff-error">Não foi possível guardar os dados. Verifique os campos e tente novamente.</p>}
            </form>
        </section>}

        <section className="card staff-list-card"><div className="staff-section-title"><div><h2>Equipa</h2><p>Dados e estado dos funcionários registados.</p></div><span className="staff-count">{data.length} {data.length === 1 ? 'pessoa' : 'pessoas'}</span></div>
            {isLoading ? <div className="staff-empty">A carregar funcionários…</div> : isError ? <div className="staff-empty">Não foi possível carregar a equipa.</div> : data.length === 0 ? <div className="staff-empty"><span>👥</span><strong>A equipa começa aqui</strong><p>Adicione funcionários para gerir contactos e notificações num só lugar.</p><button className="btn btn-primary" onClick={() => setShowForm(true)}>Adicionar funcionário</button></div> :
                <div className="staff-grid">{data.map((person: StaffRecord) => <article className="staff-person" key={person.id}>
                    <div className="staff-person-top"><div className="staff-avatar">{person.displayName.trim().split(/\s+/).slice(0, 2).map(part => part[0]).join('').toUpperCase()}</div><div className="staff-person-name"><h3>{person.displayName}</h3><span>{person.role || 'Sem função definida'}</span></div><span className={`staff-status ${person.isActive ? 'is-active' : 'is-inactive'}`}>{person.isActive ? 'Ativo' : 'Inativo'}</span></div>
                    <div className="staff-details"><div><span>Telefone</span><strong>{person.phone || '—'}</strong></div><div><span>Email</span><strong>{person.email || '—'}</strong></div><div><span>Salário mensal</span><strong>{money(person.salary)}</strong></div><div><span>Contratação</span><strong>{date(person.hiredAt)}</strong></div><div><span>Demissão</span><strong>{date(person.terminatedAt)}</strong></div></div>
                    <div className="staff-person-footer"><span className={person.hasNtfyTopic ? 'staff-push-on' : 'staff-push-off'}>{person.hasNtfyTopic ? '● ntfy configurado' : '○ Sem tópico ntfy'}</span><div className="staff-person-actions"><button className="btn btn-secondary btn-sm" onClick={() => startEditing(person)}>Editar</button><button className="btn btn-secondary btn-sm staff-delete-button" disabled={remove.isPending} onClick={() => { if (window.confirm(`Eliminar ${person.displayName}? Esta ação remove o registo do funcionário.`)) remove.mutate(person.id) }}>Eliminar</button><button className="btn btn-secondary btn-sm" onClick={() => { setSelected(person); setTopic('') }}>{person.hasNtfyTopic ? 'Atualizar tópico' : 'Configurar notificações'}</button></div></div>
                </article>)}</div>}
        </section>

        {selected && <div className="staff-dialog-backdrop" role="presentation" onMouseDown={e => { if (e.target === e.currentTarget) setSelected(null) }}><section className="staff-dialog" role="dialog" aria-modal="true" aria-labelledby="push-title"><button className="staff-dialog-close" onClick={() => setSelected(null)} aria-label="Fechar">×</button><span className="staff-eyebrow">NOTIFICAÇÕES</span><h2 id="push-title">ntfy de {selected.displayName}</h2><p>Indique o tópico ntfy que este funcionário subscreveu na app ntfy.</p><form onSubmit={e => { e.preventDefault(); saveTopic.mutate(topic, { onSuccess: () => setSelected(null) }) }}><label>Tópico ntfy<input required autoComplete="off" value={topic} onChange={e => setTopic(e.target.value)} placeholder="Ex.: sbm-ana-9f2k" /></label>{saveTopic.isError && <p className="staff-error">Não foi possível guardar o tópico. Confirme o valor e tente novamente.</p>}<div className="staff-form-actions"><button type="button" className="btn btn-secondary" onClick={() => setSelected(null)}>Cancelar</button><button className="btn btn-primary" disabled={saveTopic.isPending}>{saveTopic.isPending ? 'A guardar…' : 'Guardar tópico'}</button></div></form></section></div>}
    </main>
}
