import { useState } from 'react'
import { Navigate } from 'react-router-dom'
import { useCustomers, useCustomOrders, useCreateCustomOrder, useUpdateCustomOrderStatus } from '../api/bakeryQueries'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'

const STATUS_LABELS: Record<string, string> = {
    awaiting_approval: 'A aguardar aprovação', approved: 'Aprovada', in_production: 'Em produção', ready: 'Pronta', delivered: 'Entregue', cancelled: 'Cancelada'
}

export default function CustomOrders() {
    const workspace = useFoodBusinessWorkspace()
    const businessId = workspace.id
    const { data: customers } = useCustomers(businessId)
    const { data: orders, isLoading, isError } = useCustomOrders(businessId, workspace.slug === 'pastry')
    const createOrder = useCreateCustomOrder(businessId)
    const updateStatus = useUpdateCustomOrderStatus(businessId)
    const [referenceImage, setReferenceImage] = useState<string | null>(null)
    const [error, setError] = useState('')
    if (workspace.slug !== 'pastry') return <Navigate to={`/bpr/${workspace.slug}`} replace />

    const submit = async (event: React.FormEvent<HTMLFormElement>) => {
        event.preventDefault()
        const form = event.currentTarget
        const data = new FormData(form)
        try {
            await createOrder.mutateAsync({
                customerId: String(data.get('customerId')),
                size: String(data.get('size')),
                portionCount: Number(data.get('portionCount')),
                flavor: String(data.get('flavor')),
                filling: String(data.get('filling') || ''),
                decoration: String(data.get('decoration')),
                pickupAt: new Date(String(data.get('pickupAt'))).toISOString(),
                depositAmount: Number(data.get('depositAmount')),
                depositPaid: Number(data.get('depositPaid')),
                referenceImageDataUrl: referenceImage
            })
            form.reset()
            setReferenceImage(null)
            setError('')
        } catch (requestError: any) {
            setError(requestError?.response?.data?.error || 'Não foi possível registar a encomenda. Confirme os dados e tente novamente.')
        }
    }

    const readReference = (file?: File) => {
        setError('')
        if (!file) { setReferenceImage(null); return }
        if (file.size > 2 * 1024 * 1024 || !['image/png', 'image/jpeg', 'image/webp'].includes(file.type)) {
            setError('Escolha uma imagem PNG, JPEG ou WebP até 2 MB.')
            return
        }
        const reader = new FileReader()
        reader.onload = () => setReferenceImage(String(reader.result))
        reader.onerror = () => setError('Não foi possível ler a imagem de referência.')
        reader.readAsDataURL(file)
    }

    return <main className="page-container">
        <h1>Encomendas personalizadas de pastelaria</h1>
        <p>Registe os detalhes do bolo, a imagem de referência, a data de levantamento e o sinal. Cada pedido começa por aguardar aprovação.</p>
        {error && <p role="alert" className="form-error">{error}</p>}
        <section className="card">
            <h2 className="card-title">Nova encomenda personalizada</h2>
            <form onSubmit={submit} className="form-grid">
                <label>Cliente<select name="customerId" className="form-input" required defaultValue=""><option value="" disabled>Selecione um cliente</option>{customers?.map((customer: any) => <option key={customer.id} value={customer.id}>{customer.fullName}</option>)}</select></label>
                <label>Tamanho<input name="size" className="form-input" maxLength={80} placeholder="Ex.: 20 cm, 2 pisos" required /></label>
                <label>Número de porções<input name="portionCount" className="form-input" type="number" min="1" max="500" defaultValue="12" required /></label>
                <label>Sabor<input name="flavor" className="form-input" maxLength={160} placeholder="Ex.: chocolate" required /></label>
                <label>Recheio<input name="filling" className="form-input" maxLength={160} placeholder="Ex.: frutos vermelhos" /></label>
                <label>Data de levantamento<input name="pickupAt" className="form-input" type="datetime-local" required /></label>
                <label>Sinal acordado (€)<input name="depositAmount" className="form-input" type="number" min="0" step="0.01" defaultValue="0" required /></label>
                <label>Sinal recebido (€)<input name="depositPaid" className="form-input" type="number" min="0" step="0.01" defaultValue="0" required /></label>
                <label style={{ gridColumn: '1 / -1' }}>Decoração e instruções<textarea name="decoration" className="form-input" rows={3} maxLength={2000} required /></label>
                <label style={{ gridColumn: '1 / -1' }}>Imagem de referência<input className="form-input" type="file" accept="image/png,image/jpeg,image/webp" onChange={event => readReference(event.target.files?.[0])} /></label>
                {referenceImage && <img src={referenceImage} alt="Pré-visualização da imagem de referência" style={{ maxWidth: 240, maxHeight: 180, objectFit: 'contain', borderRadius: 8 }} />}
                <button className="btn btn-primary" disabled={createOrder.isPending || !customers?.length}>{createOrder.isPending ? 'A guardar…' : 'Registar para aprovação'}</button>
            </form>
        </section>
        <section>
            <h2>Agenda de encomendas</h2>
            {isLoading && <p>A carregar encomendas…</p>}
            {isError && <p role="alert" className="form-error">Não foi possível carregar as encomendas personalizadas.</p>}
            {!isLoading && !isError && !orders?.length && <p>Ainda não existem encomendas personalizadas.</p>}
            {orders?.map((order: any) => <article className="card" key={order.id} style={{ marginBottom: 12 }}>
                <strong>{order.customer?.fullName || 'Cliente'}</strong> · levantamento {new Date(order.pickupAt).toLocaleString('pt-PT')}
                <p>{order.size} · {order.portionCount} porções · {order.flavor}{order.filling ? ` · recheio: ${order.filling}` : ''}</p>
                <p>{order.decoration}</p>
                {order.referenceImageDataUrl && <img src={order.referenceImageDataUrl} alt="Referência da encomenda" style={{ maxWidth: 240, maxHeight: 180, objectFit: 'contain', borderRadius: 8 }} />}
                <p>Sinal: {Number(order.depositPaid).toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })} / {Number(order.depositAmount).toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })}</p>
                <label>Estado <select className="form-input" value={order.status} disabled={updateStatus.isPending} onChange={event => updateStatus.mutate({ id: order.id, status: event.target.value }, { onError: (requestError: any) => setError(requestError?.response?.data?.error || 'Não foi possível atualizar o estado da encomenda.') })}>{Object.entries(STATUS_LABELS).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label>
            </article>)}
        </section>
    </main>
}
