import { useEffect, useState } from 'react'
import { Navigate, useParams } from 'react-router-dom'
import { restaurantApi } from '../../core/api/client'
import { useAuthStore } from '../../core/store/authStore'
import { useOptionalFoodBusinessWorkspace } from '../shared/FoodBusinessWorkspace'
import { useProducts } from '../bakery/api/bakeryQueries'
import {
    type RestaurantFloor as Floor,
    type RestaurantReservation,
    type RestaurantTableSpend,
    useAddRestaurantTableSpend,
    useCreateRestaurantReservation,
    useDeleteRestaurantTableSpend,
    useRestaurantFloor,
    useRestaurantReservations,
    useRestaurantTableSpends,
    useSaveRestaurantFloor,
    useUpdateRestaurantReservationStatus
} from './api/restaurantQueries'

type RestaurantProduct = { id: string; name: string; price: number; unit?: string; isAvailable?: boolean }

export default function RestaurantFloor() {
    const { businessId } = useParams()
    const workspace = useOptionalFoodBusinessWorkspace()
    const restaurantId = workspace?.id ?? businessId ?? ''
    const user = useAuthStore(state => state.user)
    const hasAccess = user?.isPlatformAdmin === true || user?.businessAccesses.some(access =>
        ['bakery', 'pastry', 'restaurant', 'pequeno-restaurante'].includes(access.businessTypeSlug) && access.businessEntityId === restaurantId
    ) === true
    const floorQuery = useRestaurantFloor(restaurantId, hasAccess)
    const reservationsQuery = useRestaurantReservations(restaurantId, hasAccess)
    const tableSpendsQuery = useRestaurantTableSpends(restaurantId, hasAccess)
    const productsQuery = useProducts(restaurantId, hasAccess)
    const saveFloorMutation = useSaveRestaurantFloor(restaurantId)
    const createReservationMutation = useCreateRestaurantReservation(restaurantId)
    const updateStatusMutation = useUpdateRestaurantReservationStatus(restaurantId)
    const addSpendMutation = useAddRestaurantTableSpend(restaurantId)
    const deleteSpendMutation = useDeleteRestaurantTableSpend(restaurantId)
    const [floor, setFloor] = useState<Floor>({ tables: [] })
    const [dragging, setDragging] = useState<string | null>(null)
    const [error, setError] = useState('')
    const [aiDraft, setAiDraft] = useState(false)
    const [analyzing, setAnalyzing] = useState(false)
    const [aiNotes, setAiNotes] = useState<string[]>([])
    const [selectedTables, setSelectedTables] = useState<string[]>([])
    const [editingTableId, setEditingTableId] = useState<string | null>(null)
    const [tableNameDraft, setTableNameDraft] = useState('')
    const [tableSeatsDraft, setTableSeatsDraft] = useState('4')
    const [editorOpen, setEditorOpen] = useState(false)
    const [spendTableSelection, setSpendTableSelection] = useState('')
    const [selectedProductId, setSelectedProductId] = useState('')
    const [spendQuantity, setSpendQuantity] = useState('1')

    const floorSaveError = (requestError: any) => {
        const data = requestError?.response?.data
        const validationMessage = data?.errors && Object.values(data.errors).flat().find((message): message is string => typeof message === 'string')
        const message = validationMessage || data?.message || data?.detail || data?.title
        if (message) return `A planta não foi guardada: ${message}`
        if (requestError?.response?.status) return `A planta não foi guardada (erro HTTP ${requestError.response.status}).`
        return `A planta não foi guardada: ${requestError?.message || 'não foi possível contactar a API.'}`
    }

    useEffect(() => { if (floorQuery.data) setFloor(floorQuery.data) }, [floorQuery.data])
    const reservations = reservationsQuery.data ?? []
    const tableSpends = tableSpendsQuery.data ?? []
    const products = ((productsQuery.data ?? []) as RestaurantProduct[]).filter(product => product.isAvailable !== false)
    const joinedIds = new Set(floor.tables.flatMap(table => table.joinedWith ?? []))
    const visibleTables = floor.tables.filter(table => !joinedIds.has(table.id))
    const tableLabel = (table: Floor['tables'][number]) => {
        const memberIds = [table.id, ...(table.joinedWith ?? [])]
        const names = memberIds.map(id => floor.tables.find(member => member.id === id)?.name).filter((name): name is string => Boolean(name))
        if (names.length < 2) return table.name
        const numberedNames = names.map(name => name.match(/^(.*?\s)(\d+)$/))
        if (numberedNames.every(match => match && match[1] === numberedNames[0]?.[1])) {
            const numbers = numberedNames.map(match => match![2])
            return `${numberedNames[0]![1]}${numbers.slice(0, -1).join(', ')} e ${numbers[numbers.length - 1]}`
        }
        return `${names.slice(0, -1).join(', ')} e ${names[names.length - 1]}`
    }
    const editingTable = visibleTables.find(table => table.id === editingTableId) ?? null
    const spendTableId = visibleTables.some(table => table.id === spendTableSelection) ? spendTableSelection : visibleTables[0]?.id ?? ''
    const spendTable = visibleTables.find(table => table.id === spendTableId)
    const currentTableSpends = tableSpends.filter(spend => spend.tableId === spendTableId)
    const currentTableTotal = currentTableSpends.reduce((total, spend) => total + spend.amount, 0)
    const selectedSpendProduct = products.find(product => product.id === selectedProductId)
    const spendQuantityValue = Number(spendQuantity)
    const spendLineTotal = selectedSpendProduct && Number.isFinite(spendQuantityValue) && spendQuantityValue > 0
        ? Math.round(spendQuantityValue * Number(selectedSpendProduct.price) * 100) / 100
        : 0
    useEffect(() => { setTableNameDraft(editingTable?.name ?? ''); setTableSeatsDraft(String(editingTable?.seats ?? 4)) }, [editingTableId, editingTable?.name, editingTable?.seats])
    useEffect(() => {
        if (!products.some(product => product.id === selectedProductId)) setSelectedProductId(products[0]?.id ?? '')
    }, [products, selectedProductId])
    if (!hasAccess) return <Navigate to="/" replace />
    const saveFloor = async (next: Floor) => {
        setFloor(next)
        if (aiDraft) return
        try { await saveFloorMutation.mutateAsync(next); setError('') }
        catch (requestError: any) { setError(floorSaveError(requestError)) }
    }
    const addTable = () => { const table = { id: crypto.randomUUID(), name: `Mesa ${floor.tables.length + 1}`, x: 16 + (floor.tables.length % 5) * 16, y: Math.min(82, 18 + Math.floor(floor.tables.length / 5) * 18), seats: 4, shape: 'round' as const }; setEditingTableId(table.id); setTableNameDraft(table.name); setTableSeatsDraft('4'); setEditorOpen(true); void saveFloor({ ...floor, tables: [...floor.tables, table] }) }
    const updateTable = (tableId: string, patch: Partial<Floor['tables'][number]>) => void saveFloor({ ...floor, tables: floor.tables.map(table => table.id === tableId ? { ...table, ...patch } : table) })
    const adjustTableSpacing = (factor: number) => {
        if (floor.tables.length < 2) return
        const centerX = floor.tables.reduce((total, table) => total + table.x, 0) / floor.tables.length
        const centerY = floor.tables.reduce((total, table) => total + table.y, 0) / floor.tables.length
        const tables = floor.tables.map(table => ({
            ...table,
            x: Math.max(4, Math.min(96, centerX + (table.x - centerX) * factor)),
            y: Math.max(6, Math.min(94, centerY + (table.y - centerY) * factor))
        }))
        void saveFloor({ ...floor, tables })
    }
    const uploadPlan = async (file?: File) => {
        if (!file || !restaurantId) return
        setAnalyzing(true); setError(''); setAiNotes([])
        try {
            const [imageDataUrl, response] = await Promise.all([
                new Promise<string>((resolve, reject) => { const reader = new FileReader(); reader.onload = () => resolve(String(reader.result)); reader.onerror = () => reject(new Error('Não foi possível ler a imagem.')); reader.readAsDataURL(file) }),
                restaurantApi.post<{ tables: Array<{ name: string; x: number; y: number; seats: number; confidence: number }>; notes: string[] }>(`/api/restaurants/${restaurantId}/floor/parse`, (() => { const body = new FormData(); body.append('file', file); return body })(), { headers: { 'Content-Type': 'multipart/form-data' } })
            ])
            const suggestions = response.data.tables.map((table, index) => ({ id: crypto.randomUUID(), name: table.name || `Mesa ${index + 1}`, x: table.x, y: table.y, seats: table.seats }))
            setFloor({ backgroundImage: imageDataUrl, tables: suggestions })
            setAiDraft(true); setAiNotes(response.data.notes ?? [])
        } catch (requestError: any) {
            const status = requestError?.response?.status
            const data = requestError?.response?.data
            const detail = data?.detail
            const apiMessage = typeof data?.message === 'string' ? data.message
                : typeof detail?.message === 'string' ? detail.message
                    : typeof detail === 'string' ? detail
                    : typeof data?.title === 'string' ? data.title
                        : undefined
            const apiCause = typeof data?.cause === 'string' ? data.cause
                : typeof detail?.cause === 'string' ? detail.cause
                    : undefined
            const incidentId = typeof data?.incidentId === 'string' ? data.incidentId
                : typeof detail?.incidentId === 'string' ? detail.incidentId
                    : undefined
            const diagnostic = [apiMessage, apiCause, incidentId ? `Referência: ${incidentId}.` : undefined].filter(Boolean).join(' ')
            const notes = Array.isArray(data?.notes) ? data.notes.filter((note: unknown): note is string => typeof note === 'string') : []

            if (status === 422) {
                setError([apiMessage || 'A imagem não foi reconhecida como uma planta de restaurante.', ...notes].join(' '))
            } else if (status === 503) {
                setError(diagnostic || 'O serviço de análise de imagens está temporariamente indisponível. Tente novamente mais tarde.')
            } else if (apiMessage) {
                setError(apiMessage)
            } else if (status) {
                setError(`Não foi possível analisar a imagem (erro HTTP ${status}).`)
            } else {
                setError('Não foi possível enviar a imagem. Verifique a ligação e tente novamente.')
            }
        }
        finally { setAnalyzing(false) }
    }
    const confirmAiFloor = async () => {
        try { await saveFloorMutation.mutateAsync(floor); setAiDraft(false); setError('') }
        catch (requestError: any) { setError(floorSaveError(requestError)) }
    }
    const drop = (event: React.DragEvent) => {
        event.preventDefault()
        if (!dragging) return
        const box = event.currentTarget.getBoundingClientRect()
        const next = { ...floor, tables: floor.tables.map(table => table.id === dragging ? { ...table, x: ((event.clientX - box.left) / box.width) * 100, y: ((event.clientY - box.top) / box.height) * 100 } : table) }
        setDragging(null); void saveFloor(next)
    }
    const joinTables = () => {
        const selected = visibleTables.filter(table => selectedTables.includes(table.id))
        if (selected.length < 2) return
        const main = selected[0]
        const memberIds = selected.flatMap(table => [table.id, ...(table.joinedWith ?? [])]).filter(id => id !== main.id)
        const selectedIds = new Set(selected.map(table => table.id))
        const baseSeats = selected.reduce((sum, table) => sum + (table.baseSeats ?? table.seats), 0)
        void saveFloor({ ...floor, tables: floor.tables.map(table => table.id === main.id
            ? { ...table, baseSeats: main.baseSeats ?? main.seats, seats: baseSeats, joinedWith: memberIds }
            : selectedIds.has(table.id) ? { ...table, seats: table.baseSeats ?? table.seats, baseSeats: table.baseSeats ?? table.seats, joinedWith: [] } : table) })
        setSelectedTables([])
    }
    const separateTableGroup = (tableId: string) => void saveFloor({ ...floor, tables: floor.tables.map(table => table.id === tableId ? { ...table, seats: table.baseSeats ?? table.seats, baseSeats: undefined, joinedWith: [] } : table) })
    const addReservation = async (event: React.FormEvent<HTMLFormElement>) => {
        event.preventDefault()
        const form = event.currentTarget
        const data = new FormData(form)
        try {
            await createReservationMutation.mutateAsync({
                guestName: String(data.get('guestName')),
                startsAt: new Date(String(data.get('startsAt'))).toISOString(),
                partySize: Number(data.get('partySize')),
                durationMinutes: Number(data.get('durationMinutes')),
                tableIds: selectedTables,
                notes: String(data.get('notes') || '')
            })
            form.reset(); setSelectedTables([]); setError('')
        } catch (requestError: any) {
            setError(requestError?.response?.data?.message || requestError?.response?.data?.errors?.tableIds?.[0] || 'A reserva não foi criada. Verifique as mesas, capacidade e horário.')
        }
    }
    const addTableSpend = async (event: React.FormEvent<HTMLFormElement>) => {
        event.preventDefault()
        if (!spendTableId || !selectedSpendProduct || !Number.isFinite(spendQuantityValue) || spendQuantityValue <= 0) return
        try {
            await addSpendMutation.mutateAsync({
                tableId: spendTableId,
                productId: selectedSpendProduct.id,
                productName: selectedSpendProduct.name,
                quantity: spendQuantityValue,
                unit: selectedSpendProduct.unit || 'unit',
                unitPrice: Number(selectedSpendProduct.price)
            })
            setSpendQuantity('1'); setError('')
        } catch (requestError: any) {
            setError(requestError?.response?.data?.message || 'Não foi possível registar o consumo da mesa.')
        }
    }

    if (floorQuery.isLoading || reservationsQuery.isLoading || tableSpendsQuery.isLoading) return <main className="page-container"><p>A carregar sala e reservas…</p></main>
    if (floorQuery.isError || reservationsQuery.isError || tableSpendsQuery.isError) return <main className="page-container"><p role="alert" className="form-error">Não foi possível carregar os dados do restaurante. Verifique a ligação à API.</p></main>
    return <main className="page-container restaurant-floor-page">
        <header className="floor-heading"><div><span className="floor-eyebrow">GESTÃO DO RESTAURANTE</span><h1>Mesas e reservas</h1><p>Organize a sala e prepare a próxima reserva num só lugar.</p></div><div className="floor-summary"><strong>{visibleTables.length}</strong><span>{visibleTables.length === 1 ? 'mesa na sala' : 'mesas na sala'}</span></div></header>
        {error && <p role="alert" className="form-error">{error}</p>}
        <section className="floor-editor-card" aria-label="Editor da disposição de mesas">
            <div className="floor-toolbar"><div><h2>Disposição da sala</h2><p>Arraste as mesas na planta. Selecione duas ou mais para criar um grupo com capacidade conjunta.</p></div><div className="floor-actions"><div className="floor-spacing-tools" aria-label="Ajustar espaçamento das mesas"><span>Espaçamento</span><button type="button" className="btn btn-secondary" onClick={() => adjustTableSpacing(1.15)} disabled={floor.tables.length < 2} title="Afastar as mesas um pouco">＋ Afastar</button><button type="button" className="btn btn-secondary" onClick={() => adjustTableSpacing(0.87)} disabled={floor.tables.length < 2} title="Aproximar as mesas um pouco">− Aproximar</button></div><button className="btn btn-primary" onClick={addTable}>＋ Adicionar mesa</button><label className="btn btn-secondary floor-upload">{analyzing ? 'A analisar…' : '⇧ Importar planta'}<input hidden type="file" accept="image/png,image/jpeg,image/webp" disabled={analyzing} onChange={event => { void uploadPlan(event.target.files?.[0]); event.currentTarget.value = '' }} /></label></div></div>
                <div className="floor-workspace"><div className="floor-canvas-wrap"><div className="floor-canvas-hint">PLANTA DA SALA <span>{visibleTables.length} mesas</span></div><div onDragOver={event => event.preventDefault()} onDrop={drop} className={`floor-canvas${floor.backgroundImage ? ' has-background' : ''}`} style={{ backgroundImage: floor.backgroundImage ? `url(${floor.backgroundImage})` : undefined }}>
                {visibleTables.length === 0 && <div className="floor-empty"><span>＋</span><strong>A sala ainda está vazia</strong><small>Adicione uma mesa ou importe uma fotografia da planta.</small></div>}
                {visibleTables.map(table => <div key={table.id} draggable onDragStart={() => setDragging(table.id)} onClick={() => { setEditingTableId(table.id); setEditorOpen(true) }} className={`floor-table shape-${table.shape ?? 'round'}${editingTableId === table.id ? ' is-editing' : ''}${selectedTables.includes(table.id) ? ' is-selected' : ''}`} style={{ left: `${table.x}%`, top: `${table.y}%` }}>
                    <button className="floor-table-select" aria-label={`${selectedTables.includes(table.id) ? 'Desselecionar' : 'Selecionar'} ${tableLabel(table)}`} aria-pressed={selectedTables.includes(table.id)} onClick={event => { event.stopPropagation(); setSelectedTables(ids => ids.includes(table.id) ? ids.filter(id => id !== table.id) : [...ids, table.id]) }}>{selectedTables.includes(table.id) ? '✓' : ''}</button><span className="floor-table-icon">⌑</span><strong>{tableLabel(table)}</strong><small>{table.seats} lugares</small>
                </div>)}
            </div></div><aside className="floor-inspector"><div className="inspector-title"><span>⌖</span><div><small>RESUMO DA SALA</small><h3>{visibleTables.length} {visibleTables.length === 1 ? 'mesa' : 'mesas'}</h3></div></div><p className="inspector-tip">{selectedTables.length ? `${selectedTables.length} mesas selecionadas. Pode juntá-las ou criar uma reserva.` : 'Selecione uma mesa para uma reserva ou abra-a para alterar nome, formato e lugares.'}</p><div className="floor-inspector-list">{visibleTables.slice(0, 8).map(table => <button key={table.id} className={`floor-inspector-table${selectedTables.includes(table.id) ? ' active' : ''}`} onClick={() => { setEditingTableId(table.id); setEditorOpen(true) }}><span className={`floor-inspector-dot shape-${table.shape ?? 'round'}`} /><span><strong>{tableLabel(table)}</strong><small>{table.seats} lugares</small></span><b>›</b></button>)}</div>
                <div className="selection-tools"><div><strong>Seleção</strong><span>{selectedTables.length} selecionadas</span></div><button className="btn btn-secondary" onClick={joinTables} disabled={selectedTables.length < 2}>⊞ Juntar mesas</button></div>
            </aside></div>
        </section>
        <section className="floor-editor-card table-spend-section" aria-label="Controlo de gastos das mesas">
            <div className="floor-toolbar"><div><h2>Consumos das mesas</h2><p>Escolha produtos do catálogo, indique a quantidade e acompanhe a conta de cada mesa.</p></div><label>Mesa<select value={spendTableId} onChange={event => setSpendTableSelection(event.target.value)} required><option value="" disabled>Selecione uma mesa</option>{visibleTables.map(table => <option key={table.id} value={table.id}>{tableLabel(table)}</option>)}</select></label></div>
            {spendTable ? <><div className="table-spend-heading"><strong>{tableLabel(spendTable)}</strong><b>{currentTableTotal.toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })}</b></div>
                {productsQuery.isError && <p role="alert" className="form-error">Não foi possível carregar o catálogo de produtos deste negócio.</p>}
                {productsQuery.isError ? null : products.length === 0 ? <p className="inspector-tip">{productsQuery.isLoading ? 'A carregar produtos…' : 'Este negócio ainda não tem produtos disponíveis. Adicione produtos ao catálogo para registar consumos.'}</p> : <form className="table-spend-form" onSubmit={addTableSpend}>
                    <label>Produto<select value={selectedProductId} onChange={event => setSelectedProductId(event.target.value)} required><option value="" disabled>Escolha um produto</option>{products.map(product => <option key={product.id} value={product.id}>{product.name} · {Number(product.price).toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })} / {product.unit || 'un.'}</option>)}</select></label>
                    <label>Quantidade<input type="number" min="0.001" max="100000" step="0.001" value={spendQuantity} onChange={event => setSpendQuantity(event.target.value)} required /></label>
                    <div className="table-spend-price-summary"><span>Preço unitário<strong>{selectedSpendProduct ? Number(selectedSpendProduct.price).toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' }) : '—'}</strong></span><span>Total do item<strong>{spendLineTotal.toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })}</strong></span></div>
                    <button className="btn btn-primary" disabled={addSpendMutation.isPending || !selectedSpendProduct || !Number.isFinite(spendQuantityValue) || spendQuantityValue <= 0}>{addSpendMutation.isPending ? 'A registar…' : '＋ Adicionar consumo'}</button>
                </form>}
                {currentTableSpends.length === 0 ? <p className="inspector-tip">Ainda não há consumos registados nesta mesa.</p> : <ul className="table-spend-list">{currentTableSpends.map((spend: RestaurantTableSpend) => <li key={spend.id}><span><strong>{spend.productName || spend.description}</strong><small>{spend.quantity != null ? `${spend.quantity} ${spend.unit ?? ''} × ${Number(spend.unitPrice ?? 0).toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })} · ` : ''}{new Date(spend.createdAt).toLocaleString('pt-PT')}</small></span><b>{spend.amount.toLocaleString('pt-PT', { style: 'currency', currency: 'EUR' })}</b><button type="button" aria-label={`Remover ${spend.productName || spend.description}`} title="Remover consumo" disabled={deleteSpendMutation.isPending} onClick={() => deleteSpendMutation.mutate(spend.id, { onError: () => setError('Não foi possível remover o consumo.') })}>×</button></li>)}</ul>}
            </> : <p>Adicione uma mesa à planta para começar a registar gastos.</p>}
        </section>
        {editorOpen && <div className="floor-modal-backdrop" role="presentation" onMouseDown={event => { if (event.target === event.currentTarget) setEditorOpen(false) }}><section className="floor-modal" role="dialog" aria-modal="true" aria-labelledby="floor-modal-title"><header className="floor-modal-header"><div><span className="floor-eyebrow">EDITOR PROFISSIONAL DA SALA</span><h2 id="floor-modal-title">{editingTable ? `Editar ${editingTable.name}` : 'Editar disposição'}</h2><p>Configure a mesa, ajuste o formato e posicione-a na planta.</p></div><button className="floor-modal-close" aria-label="Fechar editor" onClick={() => setEditorOpen(false)}>×</button></header><div className="floor-modal-tools"><button className="btn btn-secondary" onClick={addTable}>＋ Nova mesa</button><label className="btn btn-secondary floor-upload">{analyzing ? 'A analisar planta…' : '✦ Configurar com IA'}<input hidden type="file" accept="image/png,image/jpeg,image/webp" disabled={analyzing} onChange={event => { void uploadPlan(event.target.files?.[0]); event.currentTarget.value = '' }} /></label><button className="btn btn-secondary" onClick={joinTables} disabled={selectedTables.length < 2}>Juntar {selectedTables.length > 1 ? `${selectedTables.length} mesas` : 'mesas'}</button>{aiDraft && <button className="btn btn-primary" onClick={() => void confirmAiFloor()}>Guardar sugestões IA</button>}<button className="btn btn-primary" onClick={() => { if (editingTable && tableNameDraft.trim()) updateTable(editingTable.id, { name: tableNameDraft.trim(), seats: Math.max(1, Number(tableSeatsDraft) || 1) }); setEditorOpen(false) }}>Guardar e fechar</button></div>{aiDraft && <div className="floor-modal-ai"><strong>Sugestões de IA para rever</strong><span>{aiNotes.join(' · ') || 'Revise a posição e os lugares na planta antes de guardar.'}</span></div>}<div className="floor-modal-body"><div className={`floor-modal-canvas${floor.backgroundImage ? ' has-background' : ''}`} onDragOver={event => event.preventDefault()} onDrop={drop} style={{ backgroundImage: floor.backgroundImage ? `url(${floor.backgroundImage})` : undefined }}>{visibleTables.map(table => <div key={table.id} draggable onDragStart={() => setDragging(table.id)} onClick={() => { setEditingTableId(table.id); setTableNameDraft(table.name); setTableSeatsDraft(String(table.seats)) }} className={`floor-table shape-${table.shape ?? 'round'}${editingTableId === table.id ? ' is-editing' : ''}${selectedTables.includes(table.id) ? ' is-selected' : ''}`} style={{ left: `${table.x}%`, top: `${table.y}%` }}><button className="floor-table-select" aria-label={`Selecionar ${table.name}`} aria-pressed={selectedTables.includes(table.id)} onClick={event => { event.stopPropagation(); setSelectedTables(ids => ids.includes(table.id) ? ids.filter(id => id !== table.id) : [...ids, table.id]) }}>{selectedTables.includes(table.id) ? '✓' : ''}</button><span className="floor-table-icon">⌑</span><strong>{table.name}</strong><small>{table.seats} lugares</small></div>)}</div><aside className="floor-modal-inspector">{editingTable ? <><div className="inspector-title"><span>✳</span><div><small>MESA SELECIONADA</small><h3>{tableNameDraft || editingTable.name}</h3></div></div><label>Nome da mesa<input value={tableNameDraft} maxLength={80} onChange={event => setTableNameDraft(event.target.value)} /></label><label>Lugares<input type="number" min="1" max="100" value={tableSeatsDraft} onChange={event => setTableSeatsDraft(event.target.value)} /></label><div className="shape-picker"><strong>Formato da mesa</strong><div>{(['round', 'square', 'rectangle'] as const).map(shape => <button key={shape} type="button" className={`shape-option ${(editingTable.shape ?? 'round') === shape ? 'active' : ''}`} onClick={() => updateTable(editingTable.id, { shape })}><i className={`shape-swatch ${shape}`} />{shape === 'round' ? 'Redonda' : shape === 'square' ? 'Quadrada' : 'Retangular'}</button>)}</div></div>{(editingTable.joinedWith?.length ?? 0) > 0 && <button className="btn btn-secondary" onClick={() => separateTableGroup(editingTable.id)}>Separar grupo de mesas</button>}<button className="btn btn-danger" onClick={() => { const next = { ...floor, tables: floor.tables.filter(table => table.id !== editingTable.id && !table.joinedWith?.includes(editingTable.id)) }; void saveFloor(next); setEditingTableId(null) }}>Eliminar mesa</button><p className="inspector-tip">Arraste a mesa diretamente na planta. As alterações de formato e posição são guardadas na sala.</p></> : <p className="inspector-tip">Selecione uma mesa na planta para editar as suas opções.</p>}</aside></div></section></div>}
        {aiDraft && <section className="floor-ai-review" role="status"><div><strong>Sugestões da planta para rever</strong><p>Confira a posição e os lugares de cada mesa. A análise automática é apenas uma sugestão.</p>{aiNotes.map(note => <p key={note}>{note}</p>)}</div><button className="btn btn-primary" onClick={() => void confirmAiFloor()}>Guardar planta revista</button></section>}
        <section><h2>Nova reserva</h2><p>Selecione as mesas na planta e depois preencha os dados da reserva.</p><form onSubmit={addReservation} className="form-grid">
            <label>Nome<input name="guestName" required maxLength={160} /></label><label>Data e hora<input name="startsAt" type="datetime-local" required /></label><label>Pessoas<input name="partySize" type="number" min="1" max="30" defaultValue="2" required /></label>
            <label>Duração (minutos)<select name="durationMinutes" defaultValue="90"><option value="60">60</option><option value="90">90</option><option value="120">120</option><option value="180">180</option></select></label>
            <label>Mesas selecionadas<input value={floor.tables.filter(table => selectedTables.includes(table.id)).map(table => table.name).join(', ')} readOnly required aria-label="Mesas selecionadas" /></label>
            <label>Notas<textarea name="notes" maxLength={1000} /></label>
            <button className="btn btn-primary" disabled={createReservationMutation.isPending || selectedTables.length === 0}>{createReservationMutation.isPending ? 'A guardar…' : 'Criar reserva'}</button>
        </form>
        <h2>Reservas</h2>{reservations.length === 0 && <p>Não existem reservas registadas.</p>}
        {reservations.map((item: RestaurantReservation) => <article key={item.id} className="card" style={{ marginBottom: 12 }}>
            <strong>{new Date(item.startsAt).toLocaleString('pt-PT')}</strong> · {item.guestName} · {item.partySize} pessoas · {item.durationMinutes} min
            <p>Mesas: {floor.tables.filter(table => item.tableIds.includes(table.id)).map(tableLabel).join(', ') || item.tableIds.join(', ')}</p>
            {item.notes && <p>{item.notes}</p>}
            <label>Estado <select value={item.status} disabled={updateStatusMutation.isPending} onChange={event => updateStatusMutation.mutate({ id: item.id, status: event.target.value as RestaurantReservation['status'] }, { onError: (requestError: any) => setError(requestError?.response?.data?.message || 'Não foi possível atualizar o estado da reserva.') })}><option value="confirmed">Confirmada</option><option value="cancelled">Cancelada</option><option value="completed">Concluída</option></select></label>
        </article>)}</section>
    </main>
}
