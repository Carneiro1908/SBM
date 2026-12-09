import { useMemo, useState } from 'react'
import { useInventory } from '../api/bakeryQueries'
import { useCreatePurchaseOrder, useCreateSupplier, usePurchaseOrders, useReceivePurchaseOrder, useSuppliers, useUpdatePurchaseOrderStatus } from '../api/bakeryQueries'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'

type DraftLine = { inventoryItemId: string; orderedQuantity: number; unitCost: number }
const ORDER_STATUS: Record<string, string> = { draft: 'Rascunho', ordered: 'Enviado', partially_received: 'Receção parcial', received: 'Recebido', cancelled: 'Cancelado' }

export default function Purchasing() {
    const { id: businessId } = useFoodBusinessWorkspace()
    const { data: inventory } = useInventory(businessId)
    const { data: suppliers } = useSuppliers(businessId)
    const { data: orders, isLoading, isError } = usePurchaseOrders(businessId)
    const createSupplier = useCreateSupplier(businessId)
    const createOrder = useCreatePurchaseOrder(businessId)
    const updateStatus = useUpdatePurchaseOrderStatus(businessId)
    const receiveLine = useReceivePurchaseOrder(businessId)
    const [selectedSupplier, setSelectedSupplier] = useState('')
    const [lines, setLines] = useState<DraftLine[]>([])
    const [error, setError] = useState('')
    const activeInventory = inventory?.filter((item: any) => item.isActive) ?? []
    const lowStock = activeInventory.filter((item: any) => Number(item.quantity) <= Number(item.minQuantity))

    const latestPurchaseBySupplier = useMemo(() => {
        const result = new Map<string, { lastReceivedAt: string; prices: string[]; seen: Set<string> }>()
        for (const order of [...(orders ?? [])].sort((a: any, b: any) => new Date(b.lastReceivedAt || b.createdAt).getTime() - new Date(a.lastReceivedAt || a.createdAt).getTime())) {
            if (!order.lastReceivedAt) continue
            const entry: { lastReceivedAt: string; prices: string[]; seen: Set<string> } = result.get(order.supplierId) ?? { lastReceivedAt: order.lastReceivedAt, prices: [], seen: new Set<string>() }
            for (const line of order.lines) {
                const itemId = line.inventoryItemId
                if (Number(line.receivedQuantity) > 0 && !entry.seen.has(itemId)) {
                    entry.seen.add(itemId)
                    entry.prices.push(`${line.inventoryItem?.name || 'Artigo'}: ${Number(line.unitCost).toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })}`)
                }
            }
            result.set(order.supplierId, entry)
        }
        return result
    }, [orders])

    const submitSupplier = async (event: React.FormEvent<HTMLFormElement>) => {
        event.preventDefault()
        const form = event.currentTarget
        const data = new FormData(form)
        try {
            await createSupplier.mutateAsync({ name: data.get('name'), email: data.get('email'), phone: data.get('phone'), address: data.get('address'), notes: data.get('notes') })
            form.reset(); setError('')
        } catch (requestError: any) { setError(requestError?.response?.data?.error || 'Não foi possível guardar o fornecedor.') }
    }

    const submitOrder = async (event: React.FormEvent<HTMLFormElement>) => {
        event.preventDefault()
        const data = new FormData(event.currentTarget)
        try {
            await createOrder.mutateAsync({ supplierId: selectedSupplier, expectedAt: data.get('expectedAt') ? new Date(String(data.get('expectedAt'))).toISOString() : null, notes: data.get('notes'), lines })
            setLines([]); setError('')
        } catch (requestError: any) { setError(requestError?.response?.data?.error || 'Não foi possível criar o pedido de compra.') }
    }

    const setLine = (itemId: string, field: 'orderedQuantity' | 'unitCost', value: number) => setLines(current => current.map(line => line.inventoryItemId === itemId ? { ...line, [field]: value } : line))
    const addLine = (itemId: string) => {
        const item = activeInventory.find((entry: any) => entry.id === itemId)
        if (!item || lines.some(line => line.inventoryItemId === itemId)) return
        setLines(current => [...current, { inventoryItemId: itemId, orderedQuantity: Math.max(1, Number(item.minQuantity) - Number(item.quantity)), unitCost: Number(item.costPerUnit || 0) }])
    }

    return <main className="page-container">
        <h1>Compras e fornecedores</h1>
        <p>Prepare pedidos a partir dos alertas de stock, acompanhe preços de compra e registe receções parciais ou completas.</p>
        {error && <p role="alert" className="form-error">{error}</p>}
        <section className="card">
            <h2 className="card-title">Fornecedores</h2>
            <form onSubmit={submitSupplier} className="form-grid">
                <label>Nome<input className="form-input" name="name" maxLength={160} required /></label>
                <label>Email<input className="form-input" name="email" type="email" maxLength={254} /></label>
                <label>Telefone<input className="form-input" name="phone" maxLength={50} /></label>
                <label>Morada<input className="form-input" name="address" maxLength={500} /></label>
                <label>Notas<input className="form-input" name="notes" maxLength={1000} /></label>
                <button className="btn btn-primary" disabled={createSupplier.isPending}>Registar fornecedor</button>
            </form>
            <div className="table-container"><table><thead><tr><th>Fornecedor</th><th>Contacto</th><th>Última compra recebida</th><th>Preços por artigo</th></tr></thead>
                <tbody>{suppliers?.map((supplier: any) => {
                    const last = latestPurchaseBySupplier.get(supplier.id)
                    return <tr key={supplier.id}><td>{supplier.name}<small>{supplier.address}</small></td><td>{supplier.email || supplier.phone || '—'}</td>
                        <td>{last ? new Date(last.lastReceivedAt).toLocaleDateString('pt-PT') : 'Sem compras recebidas'}</td>
                        <td>{last?.prices.join(' · ') || '—'}</td></tr>
                })}</tbody></table></div>
        </section>

        <section className="card">
            <h2 className="card-title">Criar pedido de compra</h2>
            {lowStock.length > 0 && <p>Alertas de stock: {lowStock.map((item: any) => item.name).join(', ')}</p>}
            <form onSubmit={submitOrder} className="form-grid">
                <label>Fornecedor<select className="form-input" required value={selectedSupplier} onChange={event => setSelectedSupplier(event.target.value)}><option value="">Selecione</option>{suppliers?.map((supplier: any) => <option value={supplier.id} key={supplier.id}>{supplier.name}</option>)}</select></label>
                <label>Entrega prevista<input className="form-input" name="expectedAt" type="date" /></label>
                <label>Adicionar artigo<select className="form-input" value="" onChange={event => addLine(event.target.value)}><option value="">Escolha do stock</option>{activeInventory.map((item: any) => <option value={item.id} key={item.id}>{lowStock.includes(item) ? '⚠ ' : ''}{item.name} · stock {item.quantity} {item.unit}</option>)}</select></label>
                <label>Notas<input className="form-input" name="notes" maxLength={1000} /></label>
                {lines.map(line => {
                    const item = activeInventory.find((entry: any) => entry.id === line.inventoryItemId)
                    return <div key={line.inventoryItemId} className="form-grid" style={{ gridColumn: '1 / -1', alignItems: 'end' }}>
                        <strong>{item?.name || 'Artigo'} ({item?.unit})</strong>
                        <label>Quantidade<input className="form-input" type="number" min="0.001" step="0.001" value={line.orderedQuantity} onChange={event => setLine(line.inventoryItemId, 'orderedQuantity', Number(event.target.value))} /></label>
                        <label>Preço unitário (€)<input className="form-input" type="number" min="0" step="0.0001" value={line.unitCost} onChange={event => setLine(line.inventoryItemId, 'unitCost', Number(event.target.value))} /></label>
                        <button type="button" className="btn btn-secondary" onClick={() => setLines(current => current.filter(entry => entry.inventoryItemId !== line.inventoryItemId))}>Remover</button>
                    </div>
                })}
                <button className="btn btn-primary" disabled={createOrder.isPending || !selectedSupplier || !lines.length}>Criar rascunho</button>
            </form>
        </section>

        <section>
            <h2>Pedidos e receções</h2>
            {isLoading && <p>A carregar pedidos…</p>}{isError && <p role="alert" className="form-error">Não foi possível carregar os pedidos de compra.</p>}
            {orders?.map((order: any) => <article className="card" key={order.id} style={{ marginBottom: 12 }}>
                <h3>{order.supplier?.name || 'Fornecedor'} · {ORDER_STATUS[order.status] || order.status}</h3>
                <p>Criado em {new Date(order.createdAt).toLocaleDateString('pt-PT')}{order.expectedAt ? ` · previsto ${new Date(order.expectedAt).toLocaleDateString('pt-PT')}` : ''}{order.lastReceivedAt ? ` · última receção ${new Date(order.lastReceivedAt).toLocaleDateString('pt-PT')}` : ''}</p>
                <ul>{order.lines.map((line: any) => <li key={line.id}>{line.inventoryItem?.name || 'Artigo'}: {line.receivedQuantity} / {line.orderedQuantity} {line.inventoryItem?.unit} · {Number(line.unitCost).toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })}/un.</li>)}</ul>
                {order.status === 'draft' && <button className="btn btn-primary" disabled={updateStatus.isPending} onClick={() => updateStatus.mutate({ id: order.id, status: 'ordered' }, { onError: (requestError: any) => setError(requestError?.response?.data?.error || 'Não foi possível atualizar o pedido.') })}>Marcar como enviado</button>}
                {['ordered', 'partially_received'].includes(order.status) && <div>{order.lines.filter((line: any) => Number(line.receivedQuantity) < Number(line.orderedQuantity)).map((line: any) => <label key={line.id} style={{ display: 'flex', gap: 8, alignItems: 'center', margin: '8px 0' }}>
                    Receber {line.inventoryItem?.name}: <input aria-label={`Quantidade recebida de ${line.inventoryItem?.name}`} className="form-input" type="number" min="0.001" max={Number(line.orderedQuantity) - Number(line.receivedQuantity)} step="0.001" defaultValue={Number(line.orderedQuantity) - Number(line.receivedQuantity)} style={{ maxWidth: 120 }} />
                    <button className="btn btn-secondary" disabled={receiveLine.isPending} onClick={event => { const input = event.currentTarget.parentElement?.querySelector('input'); const quantity = Number(input?.value); if (quantity > 0) receiveLine.mutate({ id: order.id, lineId: line.id, quantity }, { onError: (requestError: any) => setError(requestError?.response?.data?.error || 'Não foi possível registar a receção.') }) }}>Registar receção</button>
                </label>)}</div>}
            </article>)}
        </section>
    </main>
}
