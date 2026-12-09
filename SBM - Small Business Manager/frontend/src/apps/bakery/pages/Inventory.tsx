// src/apps/bakery/pages/Inventory.tsx

import { useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { bprApi } from '../../../core/api/client'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import { getApiErrorMessage } from '../../../core/api/errors'
import {
    useInventory,
    useCreateInventoryItem,
    useDeleteInventoryItem,
    useRecordMovement,
    useWasteReport,
    useRecordWaste,
    useTriggerExpirationNotifications,
    useNotificationLogs
} from '../api/bakeryQueries'
import TableFilter from '../components/TableFilter'

export default function BakeryInventory() {
    const workspace = useFoodBusinessWorkspace()
    const businessId = workspace.id
    const [lowStockOnly, setLowStockOnly] = useState(false)
    const [tableFilter, setTableFilter] = useState('')
    const { data: inventory, isLoading } = useInventory(businessId, lowStockOnly)
    const { data: wasteReport } = useWasteReport(businessId)
    const { data: notificationLogs } = useNotificationLogs(businessId)

    const createItemMutation = useCreateInventoryItem(businessId)
    const deleteItemMutation = useDeleteInventoryItem(businessId)
    const recordWasteMutation = useRecordWaste(businessId)
    const triggerNotificationMutation = useTriggerExpirationNotifications(businessId)
    const sendTestNtfyMutation = useMutation({ mutationFn: () => bprApi.post(`/api/bpr/${businessId}/notifications/ntfy/test`).then(r => r.data) })

    // Modals
    const [isAddModalOpen, setAddModalOpen] = useState(false)
    const [isWasteReportModalOpen, setWasteReportModalOpen] = useState(false)
    const [isWasteEntryModalOpen, setWasteEntryModalOpen] = useState(false)
    const [isNotificationModalOpen, setNotificationModalOpen] = useState(false)
    const [selectedItemForMovement, setSelectedItemForMovement] = useState<any>(null)

    // Add Item Form
    const [name, setName] = useState('')
    const [description, setDescription] = useState('')
    const [unit, setUnit] = useState('kg')
    const [customUnit, setCustomUnit] = useState('')
    const [shelfLifeDays, setShelfLifeDays] = useState('')
    const [quantity, setQuantity] = useState('')
    const [minQuantity, setMinQuantity] = useState('')
    const [costPerUnit, setCostPerUnit] = useState('')
    const [supplierName, setSupplierName] = useState('')

    const openAddItemModal = () => {
        setName('')
        setDescription('')
        setUnit('kg')
        setCustomUnit('')
        setShelfLifeDays('')
        setQuantity('')
        setMinQuantity('')
        setCostPerUnit('')
        setSupplierName('')
        setAddModalOpen(true)
    }

    // Movement Form
    const [movementType, setMovementType] = useState('purchase')
    const [movementQty, setMovementQty] = useState('')
    const [movementNotes, setMovementNotes] = useState('')
    const [movementError, setMovementError] = useState('')
    const [inventoryActionError, setInventoryActionError] = useState('')
    const [adjustmentDirection, setAdjustmentDirection] = useState('add')

    // Record Waste Form
    const [wasteItemId, setWasteItemId] = useState('')
    const [wasteQty, setWasteQty] = useState('')
    const [wasteReason, setWasteReason] = useState('expired')
    const [wasteNotes, setWasteNotes] = useState('')
    const [wasteError, setWasteError] = useState('')

    // Notification result
    const [lastNotificationResult, setLastNotificationResult] = useState<any>(null)

    const recordMovementMutation = useRecordMovement(businessId, selectedItemForMovement?.id || '')

    const handleCreateItem = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!name) return

        await createItemMutation.mutateAsync({
            bakeryId: businessId,
            name,
            description,
            unit: unit === 'custom' ? customUnit.trim() : unit,
            shelfLifeDays: shelfLifeDays ? parseInt(shelfLifeDays, 10) : null,
            quantity: parseFloat(quantity) || 0,
            minQuantity: parseFloat(minQuantity) || 0,
            costPerUnit: costPerUnit ? parseFloat(costPerUnit) : null,
            supplierName
        })

        setAddModalOpen(false)
    }

    const handleRecordMovement = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!selectedItemForMovement || !movementQty) return

        const qty = parseFloat(movementQty)
        if (!Number.isFinite(qty) || qty <= 0) {
            setMovementError('Introduza uma quantidade maior que zero.')
            return
        }
        if ((movementType === 'usage' || movementType === 'waste') && qty > selectedItemForMovement.quantity) {
            setMovementError(`A quantidade não pode exceder o stock disponível (${selectedItemForMovement.quantity} ${selectedItemForMovement.unit}).`)
            return
        }
        setMovementError('')
        const removesStock = movementType === 'usage' || movementType === 'waste' || (movementType === 'adjustment' && adjustmentDirection === 'remove')
        if (removesStock && qty > selectedItemForMovement.quantity) {
            setMovementError(`A quantidade não pode exceder o stock disponível (${selectedItemForMovement.quantity} ${selectedItemForMovement.unit}).`)
            return
        }
        const finalQty = removesStock ? -Math.abs(qty) : Math.abs(qty)

        try {
            await recordMovementMutation.mutateAsync({
                _itemId: selectedItemForMovement.id,
                inventoryItemId: selectedItemForMovement.id,
                movementType,
                quantity: finalQty,
                notes: movementNotes
            })
            setSelectedItemForMovement(null)
        } catch (error) {
            setMovementError(getApiErrorMessage(error, 'Não foi possível atualizar o stock.'))
        }
    }

    const handleRecordWaste = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!wasteItemId || !wasteQty) return

        setWasteError('')
        try {
            await recordWasteMutation.mutateAsync({
                bakeryId: businessId,
                inventoryItemId: wasteItemId,
                quantity: parseFloat(wasteQty),
                reason: wasteReason,
                notes: wasteNotes
            })
            setWasteEntryModalOpen(false)
        } catch (error) {
            setWasteError(getApiErrorMessage(error, 'Não foi possível registar a quebra.'))
        }
    }

    const handleSendNtfyTest = async () => {
        try {
            const res = await sendTestNtfyMutation.mutateAsync()
            setLastNotificationResult({ notificationSent: res.accepted, deliveryStatus: res.status, messageText: 'Teste ntfy' })
        } catch (error: any) {
            setLastNotificationResult({
                notificationSent: false,
                deliveryStatus: 'request_failed',
                deliveryDetails: error.response?.data?.error || error.message
            })
        }
    }

    const handleSendExpirationAlert = async () => {
        try {
            const res = await triggerNotificationMutation.mutateAsync()
            setLastNotificationResult(res)
        } catch (error: any) {
            setLastNotificationResult({
                notificationSent: false,
                messageText: 'Falha ao verificar alertas.',
                deliveryStatus: 'request_failed',
                deliveryDetails: error.response?.data?.error || error.message
            })
        }
    }

    if (isLoading) return <div className="loading-center"><span className="spinner spinner-lg"></span></div>

    return (
        <div className="page-container animate-fade-in">
            <div className="card-header">
                <div>
                    <h2 className="card-title">Gestão de Stock, {workspace.inventoryItemPlural}, Validades & Alertas</h2>
                    <p className="text-muted text-sm mt-1">{workspace.inventoryDescription}</p>
                </div>
                <div style={{ display: 'flex', gap: 'var(--space-3)', flexWrap: 'wrap' }}>
                    <button
                        className="btn btn-secondary"
                        onClick={() => {
                            setLastNotificationResult(null)
                            setNotificationModalOpen(true)
                        }}
                    >
                        Notificações ntfy de Validades
                    </button>
                    <button
                        className="btn btn-secondary"
                        onClick={() => {
                            setWasteReportModalOpen(true)
                        }}
                    >
                        🗑️ Ver Relatório de Quebras
                    </button>
                    <button
                        className="btn btn-secondary"
                        onClick={() => {
                            setWasteItemId(inventory?.[0]?.id || '')
                            setWasteQty('')
                            setWasteNotes('')
                            setWasteError('')
                            setWasteEntryModalOpen(true)
                        }}
                    >
                        Registar Quebra
                    </button>
                    <button
                        className={`btn ${lowStockOnly ? 'btn-primary' : 'btn-secondary'}`}
                        onClick={() => setLowStockOnly(!lowStockOnly)}
                    >
                        {lowStockOnly ? 'Ver Todos' : '⚠️ Apenas Stock Baixo'}
                    </button>
                    <button className="btn btn-primary" onClick={openAddItemModal}>+ Novo {workspace.inventoryItemName}</button>
                </div>
            </div>

            {/* Waste Overview Banner */}
            {wasteReport && wasteReport.totalLossAmount > 0 && (
                <div className="card mb-6" style={{ background: 'rgba(239, 68, 68, 0.08)', borderColor: 'var(--color-error)' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                        <div>
                            <strong style={{ color: 'var(--color-error)', fontSize: '15px' }}>⚠️ Relatório de Quebras do Mês</strong>
                            <p className="text-xs text-muted mt-1">Perda financeira acumulada devido a validades expiradas ou desperdício de produção.</p>
                        </div>
                        <div style={{ textAlign: 'right' }}>
                            <div style={{ fontSize: '20px', fontWeight: 700, color: 'var(--color-error)' }}>
                                € {wasteReport.totalLossAmount.toFixed(2)}
                            </div>
                            <span className="text-xs text-muted">{wasteReport.wasteRecordCount} registo(s)</span>
                        </div>
                    </div>
                </div>
            )}

            <div className="card">
                {!inventory || inventory.length === 0 ? (
                    <div className="empty-state">
                        <div className="empty-state-icon">📦</div>
                        <h3>Nenhum {workspace.inventoryItemName.toLocaleLowerCase()} no stock</h3>
                        <p>{workspace.workspaceKind === 'bakery' ? `Adicione ${workspace.inventoryItemPlural.toLocaleLowerCase()} utilizados na produção.` : 'Adicione os produtos vendidos e defina quantidade mínima e validade para acompanhar a reposição.'}</p>
                        <button className="btn btn-secondary mt-4" onClick={openAddItemModal}>Adicionar {workspace.inventoryItemName}</button>
                    </div>
                ) : (
                    <div className="table-wrapper">
                        <TableFilter value={tableFilter} onChange={setTableFilter} label="Filtrar inventário" />
                        <table>
                            <thead>
                                <tr>
                                    <th>Item / Matéria-Prima</th>
                                    <th>Quantidade Atual</th>
                                    <th>Quantidade Mínima</th>
                                    <th>Custo / Unidade</th>
                                    <th>Fornecedor</th>
                                    <th>Estado</th>
                                    <th style={{ textAlign: 'right' }}>Ações</th>
                                </tr>
                            </thead>
                            <tbody>
                                {inventory.filter((item: any) => `${item.name} ${item.description || ''} ${item.supplierName || ''}`.toLocaleLowerCase().includes(tableFilter.trim().toLocaleLowerCase())).map((item: any) => {
                                    const isLow = item.quantity <= item.minQuantity
                                    return (
                                        <tr key={item.id} style={{ background: isLow ? 'rgba(239, 68, 68, 0.05)' : undefined }}>
                                            <td>
                                                <div style={{ fontWeight: 500, color: 'var(--color-neutral-100)' }}>{item.name}</div>
                                                {item.description && <div className="inventory-item-description text-xs text-muted">{item.description}</div>}
                                            </td>
                                            <td>
                                                <strong style={{ color: isLow ? 'var(--color-error)' : 'var(--color-neutral-100)', fontSize: '15px' }}>
                                                    {item.quantity} {item.unit}
                                                </strong>
                                            </td>
                                            <td>{item.minQuantity} {item.unit}</td>
                                            <td>{item.costPerUnit ? `€ ${item.costPerUnit.toFixed(2)} / ${item.unit}` : '-'}</td>
                                            <td>{item.supplierName || '-'}</td>
                                            <td>
                                                {isLow ? (
                                                    <span className="badge badge-cancelled">Stock Crítico</span>
                                                ) : (
                                                    <span className="badge badge-completed">OK</span>
                                                )}
                                            </td>
                                            <td className="inventory-actions-cell" style={{ textAlign: 'right' }}>
                                                <button
                                                    className="btn btn-secondary btn-sm inventory-action-button"
                                                    onClick={() => {
                                                        setSelectedItemForMovement(item)
                                                        setMovementType('usage')
                                                        setMovementQty('')
                                                        setMovementNotes('')
                                                        setMovementError('')
                                                    }}
                                                >
                                                    Diminuir stock
                                                </button>
                                                <button className="btn btn-secondary btn-sm inventory-action-button" style={{ marginLeft: 6 }} onClick={() => {
                                                    setSelectedItemForMovement(item); setMovementType('purchase'); setMovementQty(''); setMovementNotes(''); setMovementError('')
                                                }}>Aumentar</button>
                                                <button className="btn btn-danger btn-sm inventory-action-button" style={{ marginLeft: 6 }} onClick={async () => {
                                                    setInventoryActionError('')
                                                    if (!window.confirm(`Remover ${item.name} do inventário? O histórico será preservado.`)) return
                                                    try { await deleteItemMutation.mutateAsync(item.id) }
                                                    catch (error) { setInventoryActionError(getApiErrorMessage(error, 'Não foi possível remover o insumo.')) }
                                                }}>Remover</button>
                                            </td>
                                        </tr>
                                    )
                                })}
                            </tbody>
                        </table>
                    </div>
                )}
            </div>

            {inventoryActionError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)', marginTop: 'var(--space-3)' }}>{inventoryActionError}</p>}

            {/* Modal: ntfy Alerts */}
            {isNotificationModalOpen && (
                <div className="modal-overlay" onClick={() => setNotificationModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()} style={{ maxWidth: '640px' }}>
                        <div className="modal-header">
                            <h3 className="card-title">Notificações ntfy de Validades & Stock Crítico</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setNotificationModalOpen(false)}>✕</button>
                        </div>

                        <p className="text-xs text-muted mb-4">
                            Configure o tópico ntfy em Definições. Pode enviar um teste ou verificar alertas de validade e stock.
                        </p>

                        {/* ntfy notification controls */}
                        <div className="form-group mb-4" style={{ gap: 'var(--space-3)' }}>
                            <div className="form-group">
                                <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
                                    <button type="button" className="btn btn-primary" onClick={handleSendNtfyTest} disabled={sendTestNtfyMutation.isPending || triggerNotificationMutation.isPending}>
                                        {sendTestNtfyMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Enviar teste ntfy'}
                                    </button>
                                    <button type="button" className="btn btn-secondary" onClick={handleSendExpirationAlert} disabled={sendTestNtfyMutation.isPending || triggerNotificationMutation.isPending}>
                                        {triggerNotificationMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Verificar Alertas'}
                                    </button>
                                </div>
                            </div>
                        </div>

                        {/* Result notification */}
                        {lastNotificationResult && (
                            <div className="card mb-4" style={{ background: 'var(--surface-elevated)', borderColor: lastNotificationResult.notificationSent ? 'var(--color-success)' : lastNotificationResult.deliveryStatus === 'no_action_needed' ? 'var(--color-primary-500)' : 'var(--color-error)' }}>
                                <strong style={{ color: lastNotificationResult.notificationSent ? 'var(--color-success)' : lastNotificationResult.deliveryStatus === 'no_action_needed' ? 'var(--color-primary-400)' : 'var(--color-error)', fontSize: '14px' }}>
                                    {lastNotificationResult.notificationSent
                                        ? `ntfy aceitou a notificação (${lastNotificationResult.deliveryStatus}).`
                                        : lastNotificationResult.deliveryStatus === 'no_action_needed'
                                            ? 'Nenhum alerta de validade ou stock neste momento.'
                                            : `Notificação não enviada (${lastNotificationResult.deliveryStatus})`}
                                </strong>
                                <p className="text-xs text-muted mt-1"><strong>Mensagem:</strong> {lastNotificationResult.messageText}</p>
                                {lastNotificationResult.deliveryDetails && <p className="text-xs mt-1" style={{ color: 'var(--color-error)' }}>{lastNotificationResult.deliveryDetails}</p>}
                                <div className="text-xs mt-2" style={{ display: 'flex', gap: '12px' }}>
                                    <span>Estado: <strong>{lastNotificationResult.deliveryStatus}</strong></span>
                                </div>
                            </div>
                        )}

                        {/* Notification history */}
                        <h4 className="form-label mb-2" style={{ fontSize: '14px' }}>Notificações agendadas e enviadas</h4>
                        {!notificationLogs || notificationLogs.length === 0 ? (
                            <p className="text-xs text-muted">Nenhum registo de notificação.</p>
                        ) : (
                            <div style={{ maxHeight: '180px', overflowY: 'auto', display: 'flex', flexDirection: 'column', gap: '8px' }}>
                                {notificationLogs.map((log: any) => (
                                    <div key={log.id} style={{ padding: '8px 12px', background: 'var(--surface-elevated)', borderRadius: 'var(--radius-md)', fontSize: '12px' }}>
                                        <div style={{ display: 'flex', justifyContent: 'space-between', color: 'var(--color-neutral-100)', fontWeight: 500 }}>
                                            <span>📱 {log.recipient} [{log.status === 'scheduled' ? 'agendado' : log.status}]</span>
                                            <span>{log.status === 'scheduled' ? 'Envio previsto' : 'Enviado'}: {new Date(log.sentAt).toLocaleTimeString()}</span>
                                        </div>
                                        <div className="text-muted mt-1">{log.messageBody}</div>
                                    </div>
                                ))}
                            </div>
                        )}
                    </div>
                </div>
            )}

            {/* Modal: Waste report */}
            {isWasteReportModalOpen && (
                <div className="modal-overlay" onClick={() => setWasteReportModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()} style={{ maxWidth: '760px' }}>
                        <div className="modal-header">
                            <h3 className="card-title">🗑️ Relatório de Quebras e Desperdício</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setWasteReportModalOpen(false)}>✕</button>
                        </div>

                        <p className="text-sm text-muted mb-4">
                            Perdas registadas: {wasteReport?.wasteRecordCount ?? 0} · Total estimado: € {(wasteReport?.totalLossAmount ?? 0).toFixed(2)}
                        </p>
                        {wasteReport?.records?.length ? (
                            <div className="table-wrapper">
                                <table>
                                    <thead>
                                        <tr><th>Data</th><th>Produto / Insumo</th><th>Quantidade</th><th>Motivo</th><th>Perda estimada</th></tr>
                                    </thead>
                                    <tbody>
                                        {wasteReport.records.map((record: any) => (
                                            <tr key={record.id}>
                                                <td>{record.recordedDate ? new Date(`${record.recordedDate}T12:00:00`).toLocaleDateString() : '-'}</td>
                                                <td>{record.product?.name || record.inventoryItem?.name || '-'}</td>
                                                <td>{record.quantity} {record.inventoryItem?.unit || record.product?.unit || ''}</td>
                                                <td>{record.reason || '-'}</td>
                                                <td>€ {(record.estimatedLossAmount ?? 0).toFixed(2)}</td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            </div>
                        ) : (
                            <div className="empty-state">
                                <h3>Sem quebras registadas</h3>
                                <p>As quebras registadas serão apresentadas aqui.</p>
                            </div>
                        )}
                        <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: 'var(--space-4)' }}>
                            <button type="button" className="btn btn-secondary" onClick={() => setWasteReportModalOpen(false)}>Fechar</button>
                        </div>
                    </div>
                </div>
            )}

            {/* Modal: Record waste */}
            {isWasteEntryModalOpen && (
                <div className="modal-overlay" onClick={() => setWasteEntryModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Registar Quebra e Desperdício</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setWasteEntryModalOpen(false)}>✕</button>
                        </div>

                        <form onSubmit={handleRecordWaste} className="form-group" style={{ gap: 'var(--space-4)' }}>
                            <div className="form-group">
                                <label className="form-label">{workspace.inventoryItemName} / Matéria-prima *</label>
                                <select className="form-input" value={wasteItemId} onChange={e => setWasteItemId(e.target.value)} required>
                                    {inventory?.map((inv: any) => (
                                        <option key={inv.id} value={inv.id}>{inv.name} ({inv.unit})</option>
                                    ))}
                                </select>
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Quantidade Perdida *</label>
                                    <input
                                        type="number"
                                        step="0.001"
                                        min="0.001"
                                        max={inventory?.find((item: any) => item.id === wasteItemId)?.quantity}
                                        className="form-input"
                                        placeholder="Ex: 2"
                                        value={wasteQty}
                                        onChange={e => setWasteQty(e.target.value)}
                                        required
                                    />
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Motivo da Quebra</label>
                                    <select className="form-input" value={wasteReason} onChange={e => setWasteReason(e.target.value)}>
                                        <option value="expired">⌛ Validade Expirada</option>
                                        <option value="damaged">💔 Danificado / Danos no Transporte</option>
                                        <option value="day_old_unsold">🥐 Sobra Não Vendida do Dia Anterior</option>
                                        <option value="overproduction">🔥 Excesso de Produção</option>
                                    </select>
                                </div>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Notas</label>
                                <input
                                    type="text"
                                    className="form-input"
                                    placeholder="Ex: Saco rasgado no armazém..."
                                    value={wasteNotes}
                                    onChange={e => setWasteNotes(e.target.value)}
                                />
                            </div>
                            {wasteError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{wasteError}</p>}

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)', marginTop: 'var(--space-4)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setWasteEntryModalOpen(false)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={recordWasteMutation.isPending}>
                                    {recordWasteMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Registar Quebra'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}
            {/* Modal: Add Inventory Item */}
            {isAddModalOpen && (
                <div className="modal-overlay" onClick={() => setAddModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Novo Item de Inventário</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setAddModalOpen(false)}>✕</button>
                        </div>

                        <form onSubmit={handleCreateItem} className="form-group" style={{ gap: 'var(--space-4)' }}>
                            <div className="form-group">
                                <label className="form-label">Nome do {workspace.inventoryItemName.toLocaleLowerCase()} *</label>
                                <input
                                    type="text"
                                    className="form-input"
                                    placeholder="Ex: Farinha de Trigo T65"
                                    value={name}
                                    onChange={e => setName(e.target.value)}
                                    required
                                />
                            </div>

                            <div className="form-group">
                                <label className="form-label">Descrição</label>
                                <textarea
                                    className="form-input"
                                    value={description}
                                    onChange={(event) => setDescription(event.target.value)}
                                    maxLength={1000}
                                />
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Unidade de Medida</label>
                                    <select className="form-input" value={unit} onChange={e => setUnit(e.target.value)}>
                                        <option value="kg">Quilograma (kg)</option>
                                        <option value="g">Grama (g)</option>
                                        <option value="l">Litro (l)</option>
                                        <option value="unit">Unidade (un)</option>
                                        <option value="custom">Personalizada</option>
                                    </select>
                                    {unit === 'custom' && <input className="form-input mt-2" maxLength={20} placeholder="Ex.: caixa, pacote" value={customUnit} onChange={e => setCustomUnit(e.target.value)} required />}
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Custo por Unidade (€)</label>
                                    <input
                                        type="number"
                                        step="0.01"
                                        className="form-input"
                                        placeholder="0.00"
                                        value={costPerUnit}
                                        onChange={e => setCostPerUnit(e.target.value)}
                                    />
                                </div>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Validade após entrada no stock (dias, opcional)</label>
                                <input type="number" min="1" max="3650" className="form-input" value={shelfLifeDays} onChange={e => setShelfLifeDays(e.target.value)} />
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Quantidade Inicial *</label>
                                    <input
                                        type="number"
                                        step="0.001"
                                        className="form-input"
                                        placeholder="0"
                                        value={quantity}
                                        onChange={e => setQuantity(e.target.value)}
                                        required
                                    />
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Stock Mínimo (Alerta) *</label>
                                    <input
                                        type="number"
                                        step="0.001"
                                        className="form-input"
                                        placeholder="Alerta quando <= X"
                                        value={minQuantity}
                                        onChange={e => setMinQuantity(e.target.value)}
                                        required
                                    />
                                </div>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Nome do Fornecedor</label>
                                <input
                                    type="text"
                                    className="form-input"
                                    placeholder="Ex: Moagem Rolão"
                                    value={supplierName}
                                    onChange={e => setSupplierName(e.target.value)}
                                />
                            </div>

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)', marginTop: 'var(--space-4)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setAddModalOpen(false)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={createItemMutation.isPending}>
                                    {createItemMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Criar Item'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

            {/* Modal: Record Stock Movement */}
            {selectedItemForMovement && (
                <div className="modal-overlay" onClick={() => setSelectedItemForMovement(null)}>
                    <div className="modal" onClick={e => e.stopPropagation()}>
                        <div className="modal-header">
                            <h3 className="card-title">Movimento de Stock: {selectedItemForMovement.name}</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setSelectedItemForMovement(null)}>✕</button>
                        </div>

                        <form onSubmit={handleRecordMovement} className="form-group" style={{ gap: 'var(--space-4)' }}>
                            <div className="form-group">
                                <label className="form-label">Tipo de Movimento</label>
                                <select className="form-input" value={movementType} onChange={e => setMovementType(e.target.value)}>
                                    <option value="purchase">📥 Compra / Entrada de Stock</option>
                                    <option value="usage">📤 Utilização na Produção</option>
                                    <option value="waste">🗑️ Desperdício / Estragado</option>
                                    <option value="adjustment">⚖️ Ajuste Manual</option>
                                </select>
                            </div>

                            <div className="form-group">
                                {movementType === 'adjustment' && <label className="form-label">Direção do ajuste</label>}
                                {movementType === 'adjustment' && <select className="form-input" value={adjustmentDirection} onChange={e => setAdjustmentDirection(e.target.value)}>
                                    <option value="add">Adicionar ao stock</option><option value="remove">Retirar do stock</option>
                                </select>}
                                <label className="form-label">{movementType === 'usage' || movementType === 'waste' || (movementType === 'adjustment' && adjustmentDirection === 'remove') ? 'Quantidade a retirar' : 'Quantidade a adicionar'} ({selectedItemForMovement.unit}) *</label>
                                <input
                                    type="number"
                                    min="0.001"
                                    max={movementType === 'usage' || movementType === 'waste' ? selectedItemForMovement.quantity : undefined}
                                    step="0.001"
                                    className="form-input"
                                    placeholder="Ex: 5"
                                    value={movementQty}
                                    onChange={e => setMovementQty(e.target.value)}
                                    required
                                />
                                {(movementType === 'usage' || movementType === 'waste') && movementQty && (
                                    <span className="text-xs text-muted">
                                        Stock depois do movimento: {Math.max(0, selectedItemForMovement.quantity - (parseFloat(movementQty) || 0)).toFixed(3)} {selectedItemForMovement.unit}
                                    </span>
                                )}
                            </div>

                            <div className="form-group">
                                <label className="form-label">Notas / Referência Fatura</label>
                                <input
                                    type="text"
                                    className="form-input"
                                    placeholder="Ex: Fatura N# 1042..."
                                    value={movementNotes}
                                    onChange={e => setMovementNotes(e.target.value)}
                                />
                            </div>
                            {movementError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{movementError}</p>}

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)', marginTop: 'var(--space-4)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setSelectedItemForMovement(null)}>Cancelar</button>
                                <button type="submit" className="btn btn-primary" disabled={recordMovementMutation.isPending}>
                                    {recordMovementMutation.isPending ? <span className="spinner spinner-sm"></span> : 'Registar Movimento'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}
        </div>
    )
}
