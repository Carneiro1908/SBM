// src/apps/bakery/pages/Orders.tsx

import { useState } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import {
    useOrders,
    useProducts,
    useCustomers,
    useCreateOrder,
    useUpdateOrderStatus
} from '../api/bakeryQueries'
import TableFilter from '../components/TableFilter'

export default function BakeryOrders() {
    const workspace = useFoodBusinessWorkspace()
    const businessId = workspace.id
    const [filter, setFilter] = useState('all')
    const [tableFilter, setTableFilter] = useState('')
    const { data: orders, isLoading } = useOrders(businessId, filter === 'all' ? undefined : filter)
    const { data: products } = useProducts(businessId)
    const { data: customers } = useCustomers(businessId)

    const createOrderMutation = useCreateOrder(businessId)
    const updateStatusMutation = useUpdateOrderStatus(businessId)

    // Modals
    const [isCreateModalOpen, setCreateModalOpen] = useState(false)
    const [selectedOrder, setSelectedOrder] = useState<any>(null)
    const [createOrderError, setCreateOrderError] = useState('')

    // New Order Form state
    const [customerId, setCustomerId] = useState('')
    const [pickupAt, setPickupAt] = useState('')
    const [deliveryType, setDeliveryType] = useState('pickup')
    const [deliveryAddress, setDeliveryAddress] = useState('')
    const [notes, setNotes] = useState('')
    const [orderItems, setOrderItems] = useState<Array<{ productId: string; quantity: number }>>([])

    const openCreateModal = () => {
        setCreateOrderError('')
        setCustomerId(customers?.[0]?.id || '')
        setPickupAt('')
        setDeliveryType('pickup')
        setDeliveryAddress('')
        setNotes('')
        setOrderItems([])
        setCreateModalOpen(true)
    }

    const addItem = () => {
        if (!products || products.length === 0) return
        setOrderItems([...orderItems, { productId: products[0].id, quantity: 1 }])
    }

    const removeItem = (index: number) => {
        setOrderItems(orderItems.filter((_, i) => i !== index))
    }

    const updateItemProduct = (index: number, pid: string) => {
        const next = [...orderItems]
        next[index].productId = pid
        setOrderItems(next)
    }

    const updateItemQty = (index: number, qty: number) => {
        const next = [...orderItems]
        next[index].quantity = qty
        setOrderItems(next)
    }

    const handleCreateOrder = async (e: React.FormEvent) => {
        e.preventDefault()
        setCreateOrderError('')
        if (!customerId || orderItems.length === 0) return

        const payload = {
            order: {
                bakeryId: businessId,
                customerId,
                pickupAt: pickupAt ? new Date(pickupAt).toISOString() : null,
                deliveryType,
                deliveryAddress: deliveryType === 'delivery' ? deliveryAddress : null,
                notes
            },
            items: orderItems
        }

        try {
            await createOrderMutation.mutateAsync(payload)
            setCreateModalOpen(false)
        } catch (error: any) {
            setCreateOrderError(
                error?.response?.data?.error ||
                'Não foi possível registar o pedido. Verifique a ligação e tente novamente.'
            )
        }
    }

    const handleUpdateStatus = async (id: string, newStatus: string) => {
        await updateStatusMutation.mutateAsync({ id, status: newStatus })
        if (selectedOrder && selectedOrder.id === id) {
            setSelectedOrder({ ...selectedOrder, status: newStatus })
        }
    }

    if (isLoading) return <div className="loading-center"><span className="spinner spinner-lg"></span></div>

    return (
        <div className="page-container animate-fade-in">
            <div className="card-header">
                <div>
                    <h2 className="card-title">Gestão de Pedidos e Encomendas</h2>
                    <p className="text-muted text-sm mt-1">{workspace.orderDescription}</p>
                </div>
                <button className="btn btn-primary" onClick={openCreateModal}>+ Novo Pedido</button>
            </div>

            {/* Filter Pills */}
            <div style={{ display: 'flex', gap: 'var(--space-2)', marginBottom: 'var(--space-6)', flexWrap: 'wrap' }}>
                <button className={`btn ${filter === 'all' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setFilter('all')}>Todos</button>
                <button className={`btn ${filter === 'pending' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setFilter('pending')}>Pendentes</button>
                <button className={`btn ${filter === 'confirmed' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setFilter('confirmed')}>Confirmados</button>
                <button className={`btn ${filter === 'preparing' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setFilter('preparing')}>Em Preparação</button>
                <button className={`btn ${filter === 'ready' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setFilter('ready')}>Pronto p/ Levantamento</button>
                <button className={`btn ${filter === 'delivered' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setFilter('delivered')}>Entregues</button>
            </div>

            <div className="card">
                {!orders || orders.length === 0 ? (
                    <div className="empty-state">
                        <div className="empty-state-icon">🛍️</div>
                        <h3>Nenhum pedido encontrado</h3>
                        <p>Não existem pedidos nesta categoria.</p>
                        <button className="btn btn-secondary mt-4" onClick={openCreateModal}>Criar Novo Pedido</button>
                    </div>
                ) : (
                    <div className="table-wrapper">
                        <TableFilter value={tableFilter} onChange={setTableFilter} label="Filtrar pedidos" />
                        <table>
                            <thead>
                                <tr>
                                    <th>Pedido #</th>
                                    <th>Cliente</th>
                                    <th>Data / Hora Entrega</th>
                                    <th>Tipo</th>
                                    <th>Total</th>
                                    <th>Pagamento</th>
                                    <th>Estado</th>
                                    <th>Ações</th>
                                </tr>
                            </thead>
                            <tbody>
                                {orders.filter((o: any) => `${o.orderNumber || ''} ${o.id} ${o.customer?.fullName || ''} ${o.status || ''} ${o.paymentStatus || ''}`.toLocaleLowerCase().includes(tableFilter.trim().toLocaleLowerCase())).map((o: any) => (
                                    <tr key={o.id}>
                                        <td><strong style={{ color: 'var(--color-primary-400)' }}>#{o.orderNumber || o.id.slice(0, 6)}</strong></td>
                                        <td>
                                            <div style={{ fontWeight: 500, color: 'var(--color-neutral-100)' }}>{o.customer?.fullName || 'Cliente'}</div>
                                            {o.customer?.phone && <div className="text-xs text-muted">{o.customer.phone}</div>}
                                        </td>
                                        <td>
                                            {o.pickupAt ? new Date(o.pickupAt).toLocaleString([], { dateStyle: 'short', timeStyle: 'short' }) : 'Imediato'}
                                        </td>
                                        <td style={{ textTransform: 'capitalize' }}>{o.deliveryType === 'delivery' ? '🚗 Entrega' : '🏪 Levantamento'}</td>
                                        <td><strong>€ {o.totalAmount?.toFixed(2)}</strong></td>
                                        <td>
                                            <span className={`badge badge-${o.paymentStatus === 'paid' ? 'completed' : 'pending'}`}>
                                                {o.paymentStatus === 'paid' ? 'Pago' : 'Pendente'}
                                            </span>
                                        </td>
                                        <td>
                                            <span className={`badge badge-${o.status === 'confirmed' ? 'confirmed' : o.status === 'preparing' ? 'preparing' : o.status === 'ready' ? 'in-progress' : o.status === 'delivered' ? 'completed' : 'pending'}`}>
                                                {o.status}
                                            </span>
                                        </td>
                                        <td>
                                            <button className="btn btn-secondary btn-sm" onClick={() => setSelectedOrder(o)}>Gerir</button>
                                        </td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                )}
            </div>

            {/* Modal: New Order */}
            {isCreateModalOpen && (
                <div className="modal-overlay" onClick={() => setCreateModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()} style={{ maxWidth: '640px' }}>
                        <div className="modal-header">
                            <h3 className="card-title">Novo Pedido / Encomenda</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setCreateModalOpen(false)}>✕</button>
                        </div>

                        <form onSubmit={handleCreateOrder} className="form-group" style={{ gap: 'var(--space-4)' }}>
                            {createOrderError && <p role="alert" className="form-error">{createOrderError}</p>}
                            <div className="form-group">
                                <label className="form-label">Cliente *</label>
                                <select
                                    className="form-input"
                                    value={customerId}
                                    onChange={e => setCustomerId(e.target.value)}
                                    required
                                >
                                    <option value="">Selecione um cliente...</option>
                                    {customers?.map((c: any) => (
                                        <option key={c.id} value={c.id}>{c.fullName} ({c.phone || c.email || 'Sem contacto'})</option>
                                    ))}
                                </select>
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Tipo de Atendimento</label>
                                    <select className="form-input" value={deliveryType} onChange={e => setDeliveryType(e.target.value)}>
                                        <option value="pickup">Levantamento na Loja</option>
                                        <option value="delivery">Entrega ao Domicílio</option>
                                    </select>
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Data e Hora de Levantamento</label>
                                    <input
                                        type="datetime-local"
                                        className="form-input"
                                        value={pickupAt}
                                        onChange={e => setPickupAt(e.target.value)}
                                    />
                                </div>
                            </div>

                            {deliveryType === 'delivery' && (
                                <div className="form-group">
                                    <label className="form-label">Morada de Entrega</label>
                                    <input
                                        type="text"
                                        className="form-input"
                                        placeholder="Rua, Número, Andar..."
                                        value={deliveryAddress}
                                        onChange={e => setDeliveryAddress(e.target.value)}
                                    />
                                </div>
                            )}

                            {/* Line items builder */}
                            <div className="form-group">
                                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                                    <label className="form-label">Itens do Pedido *</label>
                                    <button type="button" className="btn btn-secondary btn-sm" onClick={addItem}>+ Adicionar Item</button>
                                </div>

                                {orderItems.length === 0 ? (
                                    <p className="text-xs text-muted">Nenhum item adicionado ao pedido.</p>
                                ) : (
                                    <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-2)' }}>
                                        {orderItems.map((item, idx) => (
                                            <div key={idx} style={{ display: 'flex', gap: '8px', alignItems: 'center' }}>
                                                <select
                                                    className="form-input"
                                                    value={item.productId}
                                                    onChange={e => updateItemProduct(idx, e.target.value)}
                                                    style={{ flex: 1 }}
                                                >
                                                    {products?.map((p: any) => (
                                                        <option key={p.id} value={p.id}>{p.name} (€ {p.price?.toFixed(2)})</option>
                                                    ))}
                                                </select>
                                                <input
                                                    type="number"
                                                    min="1"
                                                    className="form-input"
                                                    style={{ width: '80px' }}
                                                    value={item.quantity}
                                                    onChange={e => updateItemQty(idx, parseInt(e.target.value) || 1)}
                                                />
                                                <button type="button" className="btn btn-danger btn-sm" onClick={() => removeItem(idx)}>✕</button>
                                            </div>
                                        ))}
                                    </div>
                                )}
                            </div>

                            <div className="form-group">
                                <label className="form-label">Observações / Instruções Especiais</label>
                                <textarea
                                    rows={2}
                                    className="form-input"
                                    placeholder="Ex: Alergia a frutos secos, vela com o número 5..."
                                    value={notes}
                                    onChange={e => setNotes(e.target.value)}
                                ></textarea>
                            </div>

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)', marginTop: 'var(--space-4)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setCreateModalOpen(false)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={createOrderMutation.isPending || orderItems.length === 0}>
                                    {createOrderMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Registar Pedido'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

            {/* Modal: Manage Order Details & Status */}
            {selectedOrder && (
                <div className="modal-overlay" onClick={() => setSelectedOrder(null)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Gerir Pedido #{selectedOrder.orderNumber || selectedOrder.id.slice(0, 6)}</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setSelectedOrder(null)}>✕</button>
                        </div>

                        <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-4)' }}>
                            <div>
                                <strong>Cliente:</strong> {selectedOrder.customer?.fullName}<br />
                                <strong>Contacto:</strong> {selectedOrder.customer?.phone || selectedOrder.customer?.email || 'N/A'}<br />
                                <strong>Data:</strong> {selectedOrder.pickupAt ? new Date(selectedOrder.pickupAt).toLocaleString() : 'N/A'}<br />
                                <strong>Observações:</strong> {selectedOrder.notes || 'Sem observações'}
                            </div>

                            <div className="card-header" style={{ marginBottom: 0 }}>
                                <h4 style={{ fontSize: '15px' }}>Itens</h4>
                                <strong>Total: € {selectedOrder.totalAmount?.toFixed(2)}</strong>
                            </div>

                            <div className="table-wrapper">
                                <table>
                                    <thead>
                                        <tr>
                                            <th>Produto</th>
                                            <th>Qtd</th>
                                            <th>Preço Un</th>
                                            <th>Total</th>
                                        </tr>
                                    </thead>
                                    <tbody>
                                        {selectedOrder.items?.map((item: any) => (
                                            <tr key={item.id}>
                                                <td>{item.product?.name || 'Produto'}</td>
                                                <td>{item.quantity}</td>
                                                <td>€ {item.unitPrice?.toFixed(2)}</td>
                                                <td>€ {item.totalPrice?.toFixed(2)}</td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Atualizar Estado do Pedido</label>
                                <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
                                    {['pending', 'confirmed', 'preparing', 'ready', 'delivered', 'cancelled'].map(st => (
                                        <button
                                            key={st}
                                            className={`btn btn-sm ${selectedOrder.status === st ? 'btn-primary' : 'btn-secondary'}`}
                                            onClick={() => handleUpdateStatus(selectedOrder.id, st)}
                                            style={{ textTransform: 'capitalize' }}
                                        >
                                            {st}
                                        </button>
                                    ))}
                                </div>
                            </div>
                        </div>
                    </div>
                </div>
            )}
        </div>
    )
}
