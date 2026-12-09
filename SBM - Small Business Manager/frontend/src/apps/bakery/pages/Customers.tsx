// src/apps/bakery/pages/Customers.tsx

import { useState } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import { useCustomers, useCreateCustomer } from '../api/bakeryQueries'
import { getApiErrorMessage } from '../../../core/api/errors'

export default function BakeryCustomers() {
    const workspace = useFoodBusinessWorkspace()
    const businessId = workspace.id
    const [search, setSearch] = useState('')
    const { data: customers, isLoading } = useCustomers(businessId, search)

    const createMutation = useCreateCustomer(businessId)
    const [isModalOpen, setModalOpen] = useState(false)
    const [createError, setCreateError] = useState('')

    // Form
    const [fullName, setFullName] = useState('')
    const [email, setEmail] = useState('')
    const [phone, setPhone] = useState('')
    const [notes, setNotes] = useState('')

    const handleCreateCustomer = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!fullName) return

        setCreateError('')
        try {
            await createMutation.mutateAsync({
                id: crypto.randomUUID(),
                bakeryId: businessId,
                fullName,
                email: email || null,
                phone: phone || null,
                notes
            })

            setFullName('')
            setEmail('')
            setPhone('')
            setNotes('')
            setModalOpen(false)
        } catch (error) {
            setCreateError(getApiErrorMessage(error, 'Não foi possível registar o cliente.'))
        }
    }

    return (
        <div className="page-container animate-fade-in">
            <div className="card-header">
                <div>
                    <h2 className="card-title">Gestão de Clientes & Fidelidade</h2>
                    <p className="text-muted text-sm mt-1">Base de dados de clientes, histórico e pontos de recompensa.</p>
                </div>
                <button className="btn btn-primary" onClick={() => setModalOpen(true)}>+ Novo Cliente</button>
            </div>

            {/* Search Bar */}
            <div style={{ marginBottom: 'var(--space-6)', maxWidth: '400px' }}>
                <input
                    type="text"
                    className="form-input"
                    aria-label="Pesquisar clientes"
                    placeholder="🔍 Pesquisar por nome, email ou telefone..."
                    value={search}
                    onChange={e => setSearch(e.target.value)}
                />
            </div>

            <div className="card">
                {isLoading ? (
                    <div className="loading-center" role="status" aria-label="A carregar clientes">
                        <span className="spinner spinner-lg"></span>
                    </div>
                ) : !customers || customers.length === 0 ? (
                    <div className="empty-state">
                        <div className="empty-state-icon">👥</div>
                        <h3>Nenhum cliente encontrado</h3>
                        <p>{workspace.customerDescription}</p>
                        <button className="btn btn-secondary mt-4" onClick={() => setModalOpen(true)}>Registar Cliente</button>
                    </div>
                ) : (
                    <div className="table-wrapper">
                        <table>
                            <thead>
                                <tr>
                                    <th>Nome Completo</th>
                                    <th>Contacto</th>
                                    <th>Email</th>
                                    <th>Pontos de Fidelidade</th>
                                    <th>Data Registo</th>
                                </tr>
                            </thead>
                            <tbody>
                                {customers.filter((c: any) => `${c.fullName} ${c.email || ''} ${c.phone || ''} ${c.notes || ''}`.toLocaleLowerCase().includes(search.trim().toLocaleLowerCase())).map((c: any) => (
                                    <tr key={c.id}>
                                        <td>
                                            <div style={{ fontWeight: 500, color: 'var(--color-neutral-100)' }}>{c.fullName}</div>
                                            {c.notes && <div className="text-xs text-muted">{c.notes}</div>}
                                        </td>
                                        <td>{c.phone || '-'}</td>
                                        <td>{c.email || '-'}</td>
                                        <td>
                                            <span className="badge badge-completed" style={{ fontSize: '12px' }}>
                                                ⭐ {c.loyaltyAccount?.pointsBalance ?? 0} pts
                                            </span>
                                        </td>
                                        <td>{new Date(c.createdAt).toLocaleDateString()}</td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                )}
            </div>

            {/* Modal: New Customer */}
            {isModalOpen && (
                <div className="modal-overlay" onClick={() => setModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Novo Cliente</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setModalOpen(false)}>✕</button>
                        </div>

                        <form onSubmit={handleCreateCustomer} className="form-group" style={{ gap: 'var(--space-4)' }}>
                            <div className="form-group">
                                <label className="form-label">Nome Completo *</label>
                                <input
                                    type="text"
                                    className="form-input"
                                    placeholder="Ex: Maria Silva"
                                    value={fullName}
                                    onChange={e => setFullName(e.target.value)}
                                    required
                                />
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Telefone / Telemóvel</label>
                                    <input
                                        type="tel"
                                        className="form-input"
                                        placeholder="+351 912 345 678"
                                        value={phone}
                                        onChange={e => setPhone(e.target.value)}
                                    />
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Endereço de Email</label>
                                    <input
                                        type="email"
                                        className="form-input"
                                        placeholder="cliente@email.pt"
                                        value={email}
                                        onChange={e => setEmail(e.target.value)}
                                    />
                                </div>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Notas / Preferências</label>
                                <textarea
                                    rows={3}
                                    className="form-input"
                                    placeholder="Ex: Preferências, alergias, datas especiais..."
                                    value={notes}
                                    onChange={e => setNotes(e.target.value)}
                                ></textarea>
                            </div>

                            {createError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{createError}</p>}

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)', marginTop: 'var(--space-4)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setModalOpen(false)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={createMutation.isPending}>
                                    {createMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Registar Cliente'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}
        </div>
    )
}
