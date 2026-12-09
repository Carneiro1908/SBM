import { useState } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import { getApiErrorMessage } from '../../../core/api/errors'
import {
    useAiSetupUsage, useAnalyzeAiSetup, useCreateProduct, useCreateInventoryItem,
    useCreateService, useCreateCategory, useProducts, useInventory,
} from '../api/bakeryQueries'

type SetupProduct = { name: string; price: string | null; category?: string | null; description?: string | null; unit?: string | null; contains_gluten?: boolean | null; contains_eggs?: boolean | null; contains_lactose?: boolean | null; contains_nuts?: boolean | null; is_vegan?: boolean | null; confidence: number }
type SetupInventory = { name: string; quantity: string | null; unit?: string | null; minimum_stock?: string | null; cost_price?: string | null; confidence: number }
type SetupService = { name: string; description?: string | null; duration_minutes?: number | null; price?: string | null; confidence: number }
type SetupDraft = { products: SetupProduct[]; inventory: SetupInventory[]; services: SetupService[]; notes: string[]; uncertain_fields: string[]; confidence: number }

export default function AiSetup() {
    const workspace = useFoodBusinessWorkspace()
    const { data: products = [] } = useProducts(workspace.id)
    const { data: inventory = [] } = useInventory(workspace.id)
    const { data: usage, isLoading: loadingUsage } = useAiSetupUsage(workspace.id)
    const analyzeMutation = useAnalyzeAiSetup(workspace.id)
    const createProduct = useCreateProduct(workspace.id)
    const createInventory = useCreateInventoryItem(workspace.id)
    const createService = useCreateService(workspace.id)
    const createCategory = useCreateCategory(workspace.id)
    const [draft, setDraft] = useState<SetupDraft | null>(null)
    const [error, setError] = useState('')
    const [notice, setNotice] = useState('')
    const [busy, setBusy] = useState(false)

    const analyze = async (file: File) => {
        setError(''); setNotice('A enviar o documento para análise segura com Gemini…')
        try {
            const result = await analyzeMutation.mutateAsync(file) as SetupDraft & { document_type?: string }
            setDraft(result)
            setNotice('Análise concluída. Reveja os campos e valores antes de os adicionar ao programa.')
        } catch (cause) {
            setNotice('')
            setError(getApiErrorMessage(cause, 'Não foi possível analisar o documento. A utilização de hoje foi contabilizada.'))
        }
    }

    const apply = async () => {
        if (!draft) return
        setBusy(true); setError(''); setNotice('')
        let count = 0
        const failures: string[] = []
        const completed = new Set<string>()
        const categoryIds = new Map<string, string>()
        const productIds = new Map<string, string>(products.map((item: any) => [item.name.trim().toLocaleLowerCase(), item.id]))
        const inventoryIds = new Map<string, string>(inventory.map((item: any) => [item.name.trim().toLocaleLowerCase(), item.id]))
        for (const item of draft.products) {
            try {
                const productKey = item.name.trim().toLocaleLowerCase()
                if (productIds.has(productKey)) {
                    completed.add(`p:${productKey}`)
                    continue
                }
                if (!item.price || !Number.isFinite(Number(item.price)) || Number(item.price) <= 0) {
                    failures.push(`${item.name} (preço em falta)`)
                    continue
                }
                const categoryName = item.category?.trim()
                let categoryId: string | null = null
                if (categoryName) {
                    if (!categoryIds.has(categoryName.toLocaleLowerCase())) {
                        const category = await createCategory.mutateAsync({ bakeryId: workspace.id, name: categoryName }) as { id: string }
                        categoryIds.set(categoryName.toLocaleLowerCase(), category.id)
                    }
                    categoryId = categoryIds.get(categoryName.toLocaleLowerCase()) || null
                }
                const saved = await createProduct.mutateAsync({ bakeryId: workspace.id, name: item.name, price: Number(item.price), costPrice: null, description: item.description || 'Importado com Gemini; confirmar os dados originais', categoryId, sku: null, unit: item.unit || 'unit', shelfLifeDays: 1, isAvailable: true, containsGluten: item.contains_gluten ?? false, containsEggs: item.contains_eggs ?? false, containsLactose: item.contains_lactose ?? false, containsNuts: item.contains_nuts ?? false, isVegan: item.is_vegan ?? false }) as { id: string }
                productIds.set(productKey, saved.id)
                completed.add(`p:${productKey}`)
                count += 1
            } catch { failures.push(item.name) }
        }
        for (const item of draft.inventory) {
            try {
                const inventoryKey = item.name.trim().toLocaleLowerCase()
                if (inventoryIds.has(inventoryKey)) {
                    completed.add(`i:${inventoryKey}`)
                    continue
                }
                const saved = await createInventory.mutateAsync({ bakeryId: workspace.id, name: item.name, unit: item.unit || 'unit', quantity: Number(item.quantity ?? 0), minQuantity: Number(item.minimum_stock ?? 0), costPerUnit: item.cost_price ? Number(item.cost_price) : null, description: 'Importado com Gemini; confirmar os dados originais' }) as { id: string }
                inventoryIds.set(inventoryKey, saved.id)
                completed.add(`i:${inventoryKey}`)
                count += 1
            } catch { failures.push(item.name) }
        }
        for (const item of draft.services) {
            try {
                await createService.mutateAsync({ bakeryId: workspace.id, name: item.name, description: item.description || 'Importado com Gemini; confirmar os dados originais', durationMinutes: item.duration_minutes || 60, price: item.price ? Number(item.price) : null })
                completed.add(`s:${item.name.trim().toLocaleLowerCase()}`)
                count += 1
            } catch { failures.push(item.name) }
        }
        setBusy(false)
        if (completed.size) setDraft(current => current ? ({
            ...current,
            products: current.products.filter(item => !completed.has(`p:${item.name.trim().toLocaleLowerCase()}`)),
            inventory: current.inventory.filter(item => !completed.has(`i:${item.name.trim().toLocaleLowerCase()}`)),
            services: current.services.filter(item => !completed.has(`s:${item.name.trim().toLocaleLowerCase()}`)),
        }) : current)
        setNotice(`${count} registo(s) adicionados. Confirme os dados na respetiva área.`)
        if (failures.length) setError(`Não foi possível adicionar: ${failures.join(', ')}.`)
    }

    const total = draft ? draft.products.length + draft.inventory.length + draft.services.length : 0
    const existingNames = new Set(products.map((product: any) => product.name?.trim().toLocaleLowerCase()))
    return <div className="page-container">
        <div className="page-header"><div><h1>Configuração com IA</h1><p>Use o Gemini para preparar o catálogo e os dados iniciais do negócio a partir dos seus documentos.</p></div></div>
        <section className="card" style={{ maxWidth: 900, marginBottom: 24 }}>
            <h2>1. Envie documentos ou fotografias</h2>
            <p>O Gemini pode ler PDFs pesquisáveis ou digitalizados, folhas Excel/CSV e fotografias de listas, desenhos e apontamentos manuscritos. São preparados produtos, preços, categorias, stock e serviços que estejam explícitos nos documentos.</p>
            <p>Os ficheiros são enviados ao serviço Gemini configurado pela empresa para análise. Não envie documentos com dados pessoais desnecessários.</p>
            <label className="form-label" htmlFor="ai-setup-file">Documento (PDF, Excel, CSV ou imagem)</label>
            <input id="ai-setup-file" className="form-input" type="file" accept=".pdf,.xlsx,.csv,.png,.jpg,.jpeg,.webp,application/pdf,image/*" disabled={loadingUsage || usage?.usedToday || analyzeMutation.isPending} onChange={(event) => { const file = event.target.files?.[0]; if (file) void analyze(file); event.currentTarget.value = '' }} />
            <p style={{ marginTop: 12, color: 'var(--color-neutral-500)' }}>{loadingUsage ? 'A verificar disponibilidade diária…' : usage?.usedToday ? 'Já utilizou a análise de IA hoje. Pode voltar a usar amanhã (UTC).' : 'Disponível: uma análise por utilizador em cada dia (UTC).'}</p>
        </section>
        <section className="card" style={{ maxWidth: 900 }}>
            <h2>2. Reveja e configure</h2>
            <p>A IA prepara um rascunho. Nada é gravado sem a sua confirmação; valores pouco claros devem ser confirmados no documento original.</p>
            {notice && <div role="status" className="alert alert-success" style={{ marginBottom: 12 }}>{notice}</div>}
            {error && <div role="alert" className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
            {draft && <>
                <p>Confiança global da leitura: {Math.round(draft.confidence * 100)}%.</p>
                {!!draft.uncertain_fields?.length && <div className="alert alert-error">Confirme estes campos: {draft.uncertain_fields.join(', ')}</div>}
                {!!draft.notes?.length && <ul>{draft.notes.map((note, index) => <li key={index}>{note}</li>)}</ul>}
                <h3>Produtos ({draft.products.length})</h3>
                {draft.products.map((item, index) => <p key={`p${index}`}>{item.name} · {item.price ? `${item.price} €` : 'sem preço'} · {item.category || 'sem categoria'} · confiança {Math.round(item.confidence * 100)}% {existingNames.has(item.name.toLocaleLowerCase()) ? '· já existe no catálogo' : ''}</p>)}
                <h3>Stock ({draft.inventory.length})</h3>
                {draft.inventory.map((item, index) => <p key={`i${index}`}>{item.name} · {item.quantity ?? 'quantidade por confirmar'} {item.unit || ''} · confiança {Math.round(item.confidence * 100)}%</p>)}
                <h3>Serviços ({draft.services.length})</h3>
                {draft.services.map((item, index) => <p key={`s${index}`}>{item.name} · {item.duration_minutes ?? 'duração por confirmar'} min · {item.price ? `${item.price} €` : 'sem preço'} · confiança {Math.round(item.confidence * 100)}%</p>)}
                <button className="btn btn-primary" style={{ marginTop: 16 }} disabled={busy || !total} onClick={() => void apply()}>{busy ? 'A guardar…' : 'Confirmar e adicionar ao programa'}</button>
            </>}
        </section>
    </div>
}
