// src/apps/bakery/pages/Products.tsx

import { useEffect, useState } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import { getApiErrorMessage } from '../../../core/api/errors'
import {
    useProducts,
    useCreateProduct,
    useUpdateProduct,
    useDeleteProduct,
    useProductCategories,
    useCreateCategory,
    useUpdateCategory,
    useDeleteCategory,
    useInventory,
    useProductRecipe,
    useSaveProductRecipe,
} from '../api/bakeryQueries'

function ProductRecipeEditor({ bakeryId, product, onClose }: { bakeryId: string; product: any; onClose: () => void }) {
    const { data: inventory } = useInventory(bakeryId)
    const { data: recipe, isLoading, isError } = useProductRecipe(bakeryId, product.id)
    const save = useSaveProductRecipe(bakeryId, product.id)
    const [rows, setRows] = useState<Array<{ inventoryItemId: string; quantityPerUnit: number }>>([])
    const [error, setError] = useState('')
    const [saved, setSaved] = useState(false)
    useEffect(() => {
        if (recipe) setRows(recipe.map((item: any) => ({ inventoryItemId: item.inventoryItemId, quantityPerUnit: Number(item.quantityPerUnit) })))
    }, [recipe])
    const available = (inventory || []).filter((item: any) => item.isActive !== false)
    const submit = async (event: React.FormEvent) => {
        event.preventDefault(); setError(''); setSaved(false)
        try { await save.mutateAsync(rows); setSaved(true) }
        catch (e) { setError(getApiErrorMessage(e, 'Não foi possível guardar a ficha técnica.')) }
    }
    return <div className="modal-overlay" onClick={onClose}><div className="modal" role="dialog" aria-modal="true" aria-labelledby="recipe-title" onClick={e => e.stopPropagation()} style={{ maxWidth: 680 }}>
        <div className="modal-header"><h3 id="recipe-title" className="card-title">Ficha técnica · {product.name}</h3><button type="button" className="btn btn-icon btn-secondary" aria-label="Fechar" onClick={onClose}>✕</button></div>
        <p className="text-sm text-muted">Defina os insumos e as quantidades usadas para produzir 1 {product.unit || 'unidade'}. Só pode selecionar itens já cadastrados no stock.</p>
        {isLoading && <p role="status">A carregar ficha técnica…</p>}{isError && <p role="alert">Não foi possível carregar a ficha técnica.</p>}
        {available.length === 0 && <p className="text-sm text-muted">Cadastre insumos no Stock antes de montar esta ficha.</p>}
        <form onSubmit={submit} className="form-group" style={{ marginTop: 16 }}>
            {rows.map((row, index) => <div key={`${index}-${row.inventoryItemId}`} style={{ display: 'grid', gridTemplateColumns: '1fr 140px auto', gap: 8, alignItems: 'end' }}>
                <label className="form-group"><span className="form-label">Insumo</span><select className="form-input" aria-label={`Insumo ${index + 1}`} value={row.inventoryItemId} required onChange={e => setRows(current => current.map((r, i) => i === index ? { ...r, inventoryItemId: e.target.value } : r))}>{available.map((item: any) => <option key={item.id} value={item.id}>{item.name} ({item.unit})</option>)}</select></label>
                <label className="form-group"><span className="form-label">Quantidade por unidade</span><input className="form-input" aria-label={`Quantidade ${index + 1}`} type="number" min="0.001" step="0.001" value={row.quantityPerUnit} required onChange={e => setRows(current => current.map((r, i) => i === index ? { ...r, quantityPerUnit: Number(e.target.value) } : r))} /></label>
                <button type="button" className="btn btn-danger btn-sm" aria-label={`Remover insumo ${index + 1}`} onClick={() => setRows(current => current.filter((_, i) => i !== index))}>Remover</button>
            </div>)}
            <button type="button" className="btn btn-secondary btn-sm" disabled={!available.length} onClick={() => setRows(current => [...current, { inventoryItemId: available[0].id, quantityPerUnit: 0.1 }])}>＋ Adicionar insumo</button>
            {error && <p role="alert" className="text-sm" style={{ color: 'var(--color-error)' }}>{error}</p>}{saved && <p role="status" className="text-sm">Ficha técnica guardada.</p>}
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}><button type="button" className="btn btn-secondary" onClick={onClose}>Fechar</button><button className="btn btn-primary" disabled={save.isPending || isLoading || isError}>{save.isPending ? 'A guardar…' : 'Guardar ficha'}</button></div>
        </form>
    </div></div>
}

function ProductRecipeSummary({ bakeryId, productId }: { bakeryId: string; productId: string }) {
    const { data: recipe, isLoading, isError } = useProductRecipe(bakeryId, productId)
    if (isLoading) return <p className="text-xs text-muted">A carregar ficha técnica…</p>
    if (isError) return <p className="text-xs text-muted" role="status">Ficha técnica indisponível</p>
    if (!recipe?.length) return <p className="text-xs text-muted">Sem ingredientes registados</p>
    return <ul className="recipe-table-ingredients" aria-label="Ingredientes por unidade">
        {recipe.map((item: any) => <li key={item.inventoryItemId}>
            <span>{item.name}</span><strong>{Number(item.quantityPerUnit).toLocaleString('pt-PT')} {item.unit}</strong>
        </li>)}
    </ul>
}

export default function BakeryProducts() {
    const workspace = useFoodBusinessWorkspace()
    const isBakery = workspace.workspaceKind === 'bakery'
    const businessId = workspace.id
    const { data: products, isLoading } = useProducts(businessId)
    const { data: categories } = useProductCategories(businessId)
    const createMutation = useCreateProduct(businessId)
    const deleteMutation = useDeleteProduct(businessId)
    const createCategoryMutation = useCreateCategory(businessId)
    const updateCategoryMutation = useUpdateCategory(businessId)
    const deleteCategoryMutation = useDeleteCategory(businessId)

    const [isModalOpen, setModalOpen] = useState(false)
    const [tableFilter, setTableFilter] = useState('')
    const [categoryFilter, setCategoryFilter] = useState('all')
    const [availabilityFilter, setAvailabilityFilter] = useState('all')
    const [editingProduct, setEditingProduct] = useState<any>(null)
    const [productError, setProductError] = useState('')
    const [deleteError, setDeleteError] = useState('')
    const [deleteNotice, setDeleteNotice] = useState('')
    const [categoryModalOpen, setCategoryModalOpen] = useState(false)
    const [categoryName, setCategoryName] = useState('')
    const [editingCategoryId, setEditingCategoryId] = useState('')
    const [categoryError, setCategoryError] = useState('')
    const [recipeProduct, setRecipeProduct] = useState<any>(null)

    // Form state
    const [name, setName] = useState('')
    const [price, setPrice] = useState('')
    const [costPrice, setCostPrice] = useState('')
    const [description, setDescription] = useState('')
    const [categoryId, setCategoryId] = useState('')
    const [sku, setSku] = useState('')
    const [unit, setUnit] = useState('unit')
    const [shelfLifeDays, setShelfLifeDays] = useState('')
    const [customUnit, setCustomUnit] = useState('')
    const [containsGluten, setContainsGluten] = useState(false)
    const [containsEggs, setContainsEggs] = useState(false)
    const [containsLactose, setContainsLactose] = useState(false)
    const [isVegan, setIsVegan] = useState(false)

    const updateMutation = useUpdateProduct(businessId, editingProduct?.id || '')
    const allProducts = products ?? []
    const activeProducts = allProducts.filter((product: any) => product.isAvailable)
    const filteredProducts = allProducts.filter((product: any) => {
        const searchMatch = `${product.name} ${product.sku || ''} ${product.category?.name || ''}`
            .toLocaleLowerCase().includes(tableFilter.trim().toLocaleLowerCase())
        const categoryMatch = categoryFilter === 'all' || (categoryFilter === 'none'
            ? !product.categoryId
            : product.categoryId === categoryFilter)
        const availabilityMatch = availabilityFilter === 'all'
            || (availabilityFilter === 'available' ? product.isAvailable : !product.isAvailable)
        return searchMatch && categoryMatch && availabilityMatch
    })

    const openAddModal = () => {
        setEditingProduct(null)
        setName('')
        setPrice('')
        setCostPrice('')
        setDescription('')
        setCategoryId(categories?.[0]?.id || '')
        setSku('')
        setUnit('unit')
        setShelfLifeDays('')
        setCustomUnit('')
        setContainsGluten(false)
        setContainsEggs(false)
        setContainsLactose(false)
        setIsVegan(false)
        setModalOpen(true)
    }

    const openEditModal = (p: any) => {
        setEditingProduct({ ...p })
        setName(p.name || '')
        setPrice(p.price ? String(p.price) : '')
        setCostPrice(p.costPrice ? String(p.costPrice) : '')
        setDescription(p.description || '')
        setCategoryId(p.categoryId || categories?.[0]?.id || '')
        setSku(p.sku || '')
        setUnit(['unit', 'kg', 'g', 'l', 'slice'].includes(p.unit) ? p.unit : 'custom')
        setCustomUnit(['unit', 'kg', 'g', 'l', 'slice'].includes(p.unit) ? '' : (p.unit || ''))
        setShelfLifeDays(p.shelfLifeDays ? String(p.shelfLifeDays) : '')
        setContainsGluten(!!p.containsGluten)
        setContainsEggs(!!p.containsEggs)
        setContainsLactose(!!p.containsLactose)
        setIsVegan(!!p.isVegan)
        setModalOpen(true)
    }

    const handleDeleteProduct = async (product: any) => {
        if (!window.confirm(`Eliminar definitivamente “${product.name}”? Esta ação não pode ser desfeita.`)) return
        setDeleteError('')
        setDeleteNotice('')
        try {
            const response = await deleteMutation.mutateAsync(product.id)
            setDeleteNotice(response?.headers?.['x-sbm-offline-queued'] === 'true'
                ? `A exclusão de “${product.name}” ficou guardada e será aplicada quando a API voltar.`
                : `“${product.name}” foi eliminado do catálogo.`)
        } catch (error) {
            setDeleteError(getApiErrorMessage(error, 'Não foi possível eliminar o produto.'))
        }
    }

    const saveCategory = async (event: React.FormEvent) => {
        event.preventDefault()
        const trimmedName = categoryName.trim()
        if (!trimmedName) return
        setCategoryError('')
        try {
            if (editingCategoryId) await updateCategoryMutation.mutateAsync({ id: editingCategoryId, name: trimmedName })
            else await createCategoryMutation.mutateAsync({ name: trimmedName })
            setCategoryName('')
            setEditingCategoryId('')
        } catch (error) {
            setCategoryError(getApiErrorMessage(error, 'Não foi possível guardar a categoria.'))
        }
    }

    const removeCategory = async (category: any) => {
        setCategoryError('')
        try {
            await deleteCategoryMutation.mutateAsync(category.id)
            if (editingCategoryId === category.id) { setEditingCategoryId(''); setCategoryName('') }
        } catch (error) {
            setCategoryError(getApiErrorMessage(error, 'Não foi possível eliminar a categoria.'))
        }
    }

    const handleSubmit = async (e: React.FormEvent) => {
        e.preventDefault()
        if (!name.trim()) return

        const payload = {
            bakeryId: businessId,
            name: name.trim(),
            price: price ? parseFloat(price) : 0,
            costPrice: costPrice ? parseFloat(costPrice) : null,
            description,
            categoryId: categoryId || null,
            sku: sku || null,
            unit: unit === 'custom' ? (customUnit.trim() || 'unit') : unit,
            shelfLifeDays: shelfLifeDays ? parseInt(shelfLifeDays) : null,
            isAvailable: true,
            containsGluten,
            containsEggs,
            containsLactose,
            isVegan
        }

        setProductError('')
        try {
            if (editingProduct) {
                await updateMutation.mutateAsync({ id: editingProduct.id, ...payload })
            } else {
                await createMutation.mutateAsync(payload)
            }
            setModalOpen(false)
        } catch (error) {
            setProductError(getApiErrorMessage(error, 'Não foi possível guardar o produto.'))
        }
    }

    if (isLoading) return <div className="loading-center"><span className="spinner spinner-lg"></span></div>

    return (
        <div className="page-container animate-fade-in">
            <section className="products-hero">
                <div>
                    <span className="products-eyebrow">CATÁLOGO · {workspace.productExamples}</span>
                    <h1>{workspace.productsTitle}</h1>
                    <p>{isBakery ? 'Organize produtos, preços e informação alimentar num só lugar.' : 'Organize o catálogo, preços, categorias, unidades de venda e validade.'}</p>
                </div>
                <div className="products-hero-actions">
                    <button className="btn btn-secondary" onClick={() => { setCategoryError(''); setCategoryModalOpen(true) }}>Gerir categorias</button>
                    <button className="btn btn-primary" onClick={openAddModal}>＋ Novo produto</button>
                </div>
            </section>

            <section className="products-overview" aria-label="Resumo do catálogo">
                <article className="products-overview-card"><span>Produtos no catálogo</span><strong>{allProducts.length}</strong><small>Todos os registos</small></article>
                <article className="products-overview-card"><span>Disponíveis</span><strong>{activeProducts.length}</strong><small>Visíveis para venda</small></article>
                <article className="products-overview-card"><span>Categorias</span><strong>{categories?.length ?? 0}</strong><small>Organização do catálogo</small></article>
                <article className="products-overview-card"><span>Com preço definido</span><strong>{allProducts.filter((item: any) => Number(item.price) > 0).length}</strong><small>Prontos para encomendas</small></article>
            </section>

            {(deleteError || deleteNotice) && <div className="products-feedback">
                {deleteError && <p className="offline-storage-error" role="alert">{deleteError}</p>}
                {deleteNotice && <p className="text-sm text-muted" role="status">{deleteNotice}</p>}
            </div>}

            <section className="products-catalog card" aria-label="Catálogo de produtos">
                <div className="products-catalog-heading">
                    <div><h2 className="card-title">Os seus produtos</h2><p className="text-sm text-muted">Consulte detalhes e atualize o catálogo.</p></div>
                    <span className="products-result-count">{filteredProducts.length} {filteredProducts.length === 1 ? 'produto' : 'produtos'}</span>
                </div>
                <div className="products-filters">
                    <label className="products-search"><span aria-hidden="true">⌕</span><input aria-label="Pesquisar produtos" placeholder="Pesquisar por nome, SKU ou categoria" value={tableFilter} onChange={event => setTableFilter(event.target.value)} /></label>
                    <select aria-label="Filtrar por categoria" className="form-input" value={categoryFilter} onChange={event => setCategoryFilter(event.target.value)}>
                        <option value="all">Todas as categorias</option><option value="none">Sem categoria</option>
                        {categories?.map((category: any) => <option key={category.id} value={category.id}>{category.name}</option>)}
                    </select>
                    <select aria-label="Filtrar por disponibilidade" className="form-input" value={availabilityFilter} onChange={event => setAvailabilityFilter(event.target.value)}>
                        <option value="all">Todos os estados</option><option value="available">Disponíveis</option><option value="inactive">Desativados</option>
                    </select>
                </div>
                {allProducts.length === 0 ? (
                    <div className="products-empty"><div className="empty-state-icon">{workspace.productIcon}</div><h3>O catálogo está pronto para começar</h3><p>{isBakery ? 'Adicione o primeiro produto para organizar preços e alergénios.' : 'Adicione produtos com unidade de venda, preço e prazo de validade.'}</p><button className="btn btn-primary" onClick={openAddModal}>＋ Adicionar primeiro produto</button></div>
                ) : filteredProducts.length === 0 ? (
                    <div className="products-empty"><h3>Nenhum produto encontrado</h3><p>Experimente ajustar a pesquisa ou os filtros.</p><button className="btn btn-secondary" onClick={() => { setTableFilter(''); setCategoryFilter('all'); setAvailabilityFilter('all') }}>Limpar filtros</button></div>
                ) : <div className="products-grid">{filteredProducts.map((p: any) => (
                    <article className={`product-card${p.isAvailable ? '' : ' product-card-inactive'}`} key={p.id}>
                        <div className="product-card-top"><div className="product-card-mark">{workspace.productIcon}</div><span className={`product-status ${p.isAvailable ? 'is-available' : 'is-inactive'}`}>{p.isAvailable ? 'Disponível' : 'Desativado'}</span></div>
                        <div className="product-card-title"><div><h3>{p.name}</h3><p>{p.category?.name || 'Sem categoria'}{p.sku ? ` · ${p.sku}` : ''}</p></div><strong>€ {Number(p.price || 0).toFixed(2)}</strong></div>
                        {p.description && <p className="product-description">{p.description}</p>}
                        {isBakery && <section className="product-card-recipe" aria-label={`Ficha técnica de ${p.name}`}>
                            <h4 className="text-xs">Ingredientes por {p.unit || 'unidade'}</h4>
                            <ProductRecipeSummary bakeryId={businessId} productId={p.id} />
                        </section>}
                        <div className="product-meta"><span>Unidade <b>{p.unit || 'un'}</b></span><span>Validade <b>{p.shelfLifeDays ? `${p.shelfLifeDays} dias` : '—'}</b></span></div>
                        {isBakery && <div className="product-tags">{p.containsGluten && <span className="badge badge-pending">Glúten</span>}{p.containsLactose && <span className="badge badge-pending">Lactose</span>}{p.containsEggs && <span className="badge badge-pending">Ovos</span>}{p.isVegan && <span className="badge badge-completed">Vegan</span>}{!p.containsGluten && !p.containsLactose && !p.containsEggs && !p.isVegan && <span className="text-xs text-muted">Sem informação alimentar</span>}</div>}
                        <div className="product-card-actions">
                            {isBakery && <button className="btn btn-secondary btn-sm" onClick={() => setRecipeProduct(p)}>Ficha técnica</button>}
                            <button className="btn btn-secondary btn-sm" onClick={() => openEditModal(p)}>Editar</button>
                            <button className="btn btn-danger btn-sm" aria-label={`Eliminar ${p.name}`} onClick={() => void handleDeleteProduct(p)} disabled={deleteMutation.isPending}>Eliminar</button>
                        </div>
                    </article>
                ))}</div>}
            </section>

            {/* Modal: Create/Edit Product */}
            {recipeProduct && <ProductRecipeEditor bakeryId={businessId} product={recipeProduct} onClose={() => setRecipeProduct(null)} />}
            {isModalOpen && (
                <div className="modal-overlay" onClick={() => setModalOpen(false)}>
                    <div className="modal" onClick={e => e.stopPropagation()} style={{ maxWidth: '640px' }}>
                        <div className="modal-header">
                            <h3 className="card-title">{editingProduct ? 'Editar Produto' : 'Novo Produto'}</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setModalOpen(false)}>✕</button>
                        </div>

                        <form onSubmit={handleSubmit} className="form-group" style={{ gap: 'var(--space-4)' }}>
                            {productError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{productError}</p>}
                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Nome do Produto *</label>
                                    <input
                                        type="text"
                                        className="form-input"
                                        placeholder="Ex: Baguete de Sésamo"
                                        value={name}
                                        onChange={e => setName(e.target.value)}
                                        required
                                    />
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Categoria</label>
                                    <select
                                        className="form-input"
                                        value={categoryId}
                                        onChange={e => setCategoryId(e.target.value)}
                                    >
                                        <option value="">Sem categoria</option>
                                        {categories?.map((cat: any) => (
                                            <option key={cat.id} value={cat.id}>{cat.name}</option>
                                        ))}
                                    </select>
                                    <button type="button" className="btn btn-secondary btn-sm mt-2" onClick={() => setCategoryModalOpen(true)}>Gerir categorias</button>
                                </div>
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Preço (€)</label>
                                    <input
                                        type="number"
                                        step="0.01"
                                        className="form-input"
                                        placeholder="0.00"
                                        value={price}
                                        onChange={e => setPrice(e.target.value)}
                                    />
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Custo Produção (€)</label>
                                    <input
                                        type="number"
                                        step="0.01"
                                        className="form-input"
                                        placeholder="0.00"
                                        value={costPrice}
                                        onChange={e => setCostPrice(e.target.value)}
                                    />
                                </div>
                            </div>

                            <div className="form-row">
                                <div className="form-group">
                                    <label className="form-label">Validade (Dias de Prateleira)</label>
                                    <input
                                        type="number"
                                        min="1"
                                        className="form-input"
                                        value={shelfLifeDays}
                                        onChange={e => setShelfLifeDays(e.target.value)}
                                    />
                                </div>
                                <div className="form-group">
                                    <label className="form-label">Unidade Medida</label>
                                    <select className="form-input" value={unit} onChange={e => setUnit(e.target.value)}>
                                        <option value="unit">Unidade (un)</option>
                                        <option value="kg">Quilograma (kg)</option>
                                        <option value="g">Grama (g)</option>
                                        <option value="l">Litro (l)</option>
                                        <option value="slice">Fatia / Dose</option>
                                        <option value="custom">Personalizada</option>
                                    </select>
                                    {unit === 'custom' && <input className="form-input mt-2" maxLength={20} placeholder="Ex.: caixa, tabuleiro" value={customUnit} onChange={e => setCustomUnit(e.target.value)} />}
                                </div>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Descrição / Apontamentos</label>
                                <textarea
                                    rows={3}
                                    className="form-input"
                                    placeholder="Descrição detalhada..."
                                    value={description}
                                    onChange={e => setDescription(e.target.value)}
                                ></textarea>
                            </div>

                            <div className="form-group">
                                <label className="form-label">Informação Alergénica</label>
                                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 'var(--space-2)' }}>
                                    <label style={{ display: 'flex', alignItems: 'center', gap: '8px', fontSize: '14px', cursor: 'pointer' }}>
                                        <input type="checkbox" checked={containsGluten} onChange={e => setContainsGluten(e.target.checked)} /> Contém Glúten
                                    </label>
                                    <label style={{ display: 'flex', alignItems: 'center', gap: '8px', fontSize: '14px', cursor: 'pointer' }}>
                                        <input type="checkbox" checked={containsLactose} onChange={e => setContainsLactose(e.target.checked)} /> Contém Lactose
                                    </label>
                                    <label style={{ display: 'flex', alignItems: 'center', gap: '8px', fontSize: '14px', cursor: 'pointer' }}>
                                        <input type="checkbox" checked={containsEggs} onChange={e => setContainsEggs(e.target.checked)} /> Contém Ovos
                                    </label>
                                    <label style={{ display: 'flex', alignItems: 'center', gap: '8px', fontSize: '14px', cursor: 'pointer' }}>
                                        <input type="checkbox" checked={isVegan} onChange={e => setIsVegan(e.target.checked)} /> Apto Vegan
                                    </label>
                                </div>
                            </div>

                            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 'var(--space-3)', marginTop: 'var(--space-4)' }}>
                                <button type="button" className="btn btn-secondary" onClick={() => setModalOpen(false)}>Cancelar</button>
                                <button
                                    type="submit"
                                    className="btn btn-primary"
                                    disabled={createMutation.isPending || updateMutation.isPending}
                                >
                                    {(createMutation.isPending || updateMutation.isPending) ? <span className="spinner spinner-sm"></span> : 'Guardar Produto'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

            {categoryModalOpen && (
                <div className="modal-overlay" onClick={() => setCategoryModalOpen(false)}>
                    <div className="modal" onClick={event => event.stopPropagation()} style={{ maxWidth: '520px' }}>
                        <div className="modal-header">
                            <h3 className="card-title">Categorias de produtos</h3>
                            <button className="btn btn-icon btn-secondary" onClick={() => setCategoryModalOpen(false)}>✕</button>
                        </div>
                        {categoryError && <p className="text-sm" role="alert" style={{ color: 'var(--color-error)' }}>{categoryError}</p>}
                        <form onSubmit={saveCategory} className="form-group">
                            <label className="form-label" htmlFor="product-category-name">{editingCategoryId ? 'Editar categoria' : 'Nova categoria'}</label>
                            <div style={{ display: 'flex', gap: 'var(--space-2)' }}>
                                <input id="product-category-name" className="form-input" maxLength={100} required value={categoryName} onChange={event => setCategoryName(event.target.value)} placeholder="Ex.: Bolos" />
                                <button className="btn btn-primary" type="submit" disabled={createCategoryMutation.isPending || updateCategoryMutation.isPending}>Guardar</button>
                            </div>
                            {editingCategoryId && <button type="button" className="btn btn-secondary btn-sm" onClick={() => { setEditingCategoryId(''); setCategoryName('') }}>Cancelar edição</button>}
                        </form>
                        <ul style={{ marginTop: 'var(--space-4)' }}>
                            {categories?.map((category: any) => (
                                <li key={category.id} style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 'var(--space-2)', padding: 'var(--space-2) 0', borderBottom: '1px solid var(--color-border)' }}>
                                    <span>{category.name}</span>
                                    <div style={{ display: 'flex', gap: 'var(--space-2)' }}>
                                        <button type="button" className="btn btn-secondary btn-sm" onClick={() => { setEditingCategoryId(category.id); setCategoryName(category.name) }}>Editar</button>
                                        <button type="button" className="btn btn-danger btn-sm" disabled={deleteCategoryMutation.isPending} onClick={() => void removeCategory(category)}>Eliminar</button>
                                    </div>
                                </li>
                            ))}
                            {(!categories || categories.length === 0) && <li className="text-sm text-muted">Ainda não há categorias.</li>}
                        </ul>
                    </div>
                </div>
            )}
        </div>
    )
}
