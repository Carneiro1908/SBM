import { useMemo, useRef, useState } from 'react'
import {
    useFinancialSummary,
    useFinancialTransactions,
    useImportPosSales,
    useProducts,
    useCashCloseHistory,
    useImportCashClose,
    useDeleteCashClose
    ,useUpdateFinancialTransaction, useDeleteFinancialTransaction
} from '../api/bakeryQueries'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import { readPosFile } from '../utils/posFileReader'
import TableFilter from '../components/TableFilter'
import { bprApi } from '../../../core/api/client'

type ColumnField = 'product' | 'quantity' | 'amount' | 'date' | 'payment'
type SaleRow = {
    rowNumber: number
    sourceName: string
    quantity: number
    amount: number
    date: string
    payment: string
}

const toLocalDate = (date: Date) =>
    `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
const today = () => toLocalDate(new Date())
const normalize = (value: string) => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase()

function parseMoney(value: string): number | null {
    let normalized = value.replace(/[^\d,.-]/g, '')
    if (!normalized || !/\d/.test(normalized)) return null
    if (normalized.includes(',') && normalized.includes('.')) {
        normalized = normalized.lastIndexOf(',') > normalized.lastIndexOf('.')
            ? normalized.replace(/\./g, '').replace(',', '.')
            : normalized.replace(/,/g, '')
    } else if (normalized.includes(',')) {
        normalized = normalized.replace(',', '.')
    }
    const amount = Number(normalized)
    return Number.isFinite(amount) ? amount : null
}

function parseSaleDate(value: string, fallback: string): string | null {
    const text = value.trim()
    if (!text) return fallback
    const iso = text.match(/^(\d{4})-(\d{1,2})-(\d{1,2})/)
    if (iso) return `${iso[1]}-${iso[2].padStart(2, '0')}-${iso[3].padStart(2, '0')}`
    const european = text.match(/^(\d{1,2})[./-](\d{1,2})[./-](\d{4})/)
    if (!european) return null
    return `${european[3]}-${european[2].padStart(2, '0')}-${european[1].padStart(2, '0')}`
}

function suggestedColumns(headers: string[]): Partial<Record<ColumnField, string>> {
    const suggestions: Record<ColumnField, RegExp> = {
        product: /produto|designacao|descricao|artigo|item|product|sku/,
        quantity: /quantidade|qtd|qty|quantity/,
        amount: /total|valor.*(linha|venda)|amount|total.*(linha|venda)/,
        date: /data|date|dia/,
        payment: /pagamento|payment|metodo|forma/
    }
    const output: Partial<Record<ColumnField, string>> = {}
    for (const field of Object.keys(suggestions) as ColumnField[]) {
        const index = headers.findIndex(header => suggestions[field].test(normalize(header)))
        if (index >= 0) output[field] = String(index)
    }
    return output
}

function findProduct(name: string, products: any[]) {
    const key = normalize(name.trim())
    return products.find(product =>
        normalize(product.name) === key || (product.sku && normalize(product.sku) === key)
    )
}

export default function BakeryFinancial() {
    const workspace = useFoodBusinessWorkspace()
    const businessId = workspace.id
    const [from, setFrom] = useState(() => {
        const date = new Date()
        date.setDate(date.getDate() - 29)
        return toLocalDate(date)
    })
    const [to, setTo] = useState(today)
    const [headers, setHeaders] = useState<string[]>([])
    const [rows, setRows] = useState<string[][]>([])
    const [columns, setColumns] = useState<Partial<Record<ColumnField, string>>>({})
    const [selectedDate, setSelectedDate] = useState(today)
    const [file, setFile] = useState<File | null>(null)
    const [fileHash, setFileHash] = useState('')
    const [productOverrides, setProductOverrides] = useState<Record<number, string>>({})
    const [error, setError] = useState('')
    const [success, setSuccess] = useState<any>(null)
    const [cashClose, setCashClose] = useState<any>(null)
    const [cashCloseLoading, setCashCloseLoading] = useState(false)
    const [transactionFilter, setTransactionFilter] = useState('')
    const [closeFilter, setCloseFilter] = useState('')

    const { data: products } = useProducts(businessId)
    const { data: transactions, isLoading: transactionsLoading } =
        useFinancialTransactions(businessId, from, to)
    const { data: allTransactions = [] } = useFinancialTransactions(businessId)
    const { data: summary } = useFinancialSummary(businessId, from, to)
    const importMutation = useImportPosSales(businessId)
    const cashCloseMutation = useImportCashClose(businessId)
    const deleteCashClose = useDeleteCashClose(businessId)
    const updateTransaction = useUpdateFinancialTransaction(businessId)
    const deleteTransaction = useDeleteFinancialTransaction(businessId)
    const { data: cashCloseHistory = [] } = useCashCloseHistory(businessId)
    const cashCloseLock = useRef(false)

    const salesRows = useMemo(() => {
        const columnIndex = (field: ColumnField) =>
            columns[field] === undefined || columns[field] === '' ? -1 : Number(columns[field])
        const productColumn = columnIndex('product')
        const quantityColumn = columnIndex('quantity')
        const amountColumn = columnIndex('amount')
        const dateColumn = columnIndex('date')
        const paymentColumn = columnIndex('payment')

        return rows.flatMap((row, index): SaleRow[] => {
            const sourceName = row[productColumn]?.trim()
            const quantity = quantityColumn < 0 ? null : parseMoney(row[quantityColumn] || '')
            const amount = amountColumn < 0 ? null : parseMoney(row[amountColumn] || '')
            const date = dateColumn < 0 ? selectedDate : parseSaleDate(row[dateColumn] || '', selectedDate)
            if (!sourceName || !quantity || quantity <= 0 || amount === null || amount <= 0 || !date) return []
            return [{
                rowNumber: index,
                sourceName,
                quantity,
                amount,
                date,
                payment: paymentColumn < 0 ? '' : row[paymentColumn]?.trim() || ''
            }]
        })
    }, [rows, columns, selectedDate])

    const matchedRows = useMemo(() => salesRows.map(row => {
        const productId = productOverrides[row.rowNumber] || findProduct(row.sourceName, products || [])?.id || ''
        const product = products?.find((entry: any) => entry.id === productId)
        return { ...row, productId, product }
    }), [salesRows, productOverrides, products])

    const paymentTotals = useMemo<Array<[string, number]>>(() => {
        const incomeRows = ((transactions || []) as any[]).filter((transaction: any) => transaction.type === 'income')
        return Object.entries(incomeRows.reduce((totals: Record<string, number>, transaction: any) => {
            const method = transaction.paymentMethod || 'Não especificado'
            totals[method] = (totals[method] || 0) + transaction.amount
            return totals
        }, {})).sort((a, b) => b[1] - a[1]) as Array<[string, number]>
    }, [transactions])

    const financialMetrics = useMemo(() => {
        const entries = (transactions || []) as any[]
        const costOfGoods = entries
            .filter(item => item.type === 'expense' && item.category === 'cost_of_goods')
            .reduce((total, item) => total + Number(item.amount || 0), 0)
        const revenue = Number(summary?.totalIncome ?? 0)
        const grossProfit = revenue - costOfGoods
        const incomeCount = entries.filter(item => item.type === 'income').length
        return {
            costOfGoods,
            operatingExpenses: Math.max(0, Number(summary?.totalExpenses ?? 0) - costOfGoods),
            grossProfit,
            grossMargin: revenue > 0 ? grossProfit / revenue * 100 : 0,
            averageTransaction: incomeCount > 0 ? revenue / incomeCount : 0
        }
    }, [transactions, summary])

    const chartData = useMemo(() => {
        const daily = new Map<string, { income: number; expense: number }>()
        for (const transaction of (transactions || []) as any[]) {
            const day = transaction.transactionDate
            const values = daily.get(day) || { income: 0, expense: 0 }
            values[transaction.type === 'income' ? 'income' : 'expense'] += transaction.amount
            daily.set(day, values)
        }
        const range: Array<{ date: string; income: number; expense: number; profit: number }> = []
        const cursor = new Date(`${from}T12:00:00`)
        const end = new Date(`${to}T12:00:00`)
        while (cursor <= end && range.length < 92) {
            const date = toLocalDate(cursor)
            const values = daily.get(date) || { income: 0, expense: 0 }
            range.push({ date, ...values, profit: values.income - values.expense })
            cursor.setDate(cursor.getDate() + 1)
        }
        return range
    }, [transactions, from, to])

    const handleFile = async (selected: File | undefined) => {
        if (!selected) return
        setError('')
        setSuccess(null)
        setCashClose(null)
        try {
            const table = await readPosFile(selected)
            setFile(selected)
            setHeaders(table.headers)
            setRows(table.rows)
            setColumns(suggestedColumns(table.headers))
            setProductOverrides({})
            const hash = await crypto.subtle.digest('SHA-256', await selected.arrayBuffer())
            setFileHash(Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, '0')).join(''))
        } catch (cause) {
            setRows([])
            setHeaders([])
            setFile(selected)
            setCashCloseLoading(true)
            try {
                const body = new FormData()
                body.append('file', selected)
                const response = await bprApi.post(
                    `/api/bpr/${businessId}/financial/cash-closes/parse`, body,
                    { headers: { 'Content-Type': 'multipart/form-data' } }
                )
                const result = response.data
                const digest = await crypto.subtle.digest('SHA-256', await selected.arrayBuffer())
                const hash = Array.from(new Uint8Array(digest), byte => byte.toString(16).padStart(2, '0')).join('').slice(0, 32)
                const importId = `${hash.slice(0, 8)}-${hash.slice(8, 12)}-${hash.slice(12, 16)}-${hash.slice(16, 20)}-${hash.slice(20)}`
                setCashClose({ ...result, importId })
                setFile(selected)
                setSelectedDate(result.date || today())
            } catch (aiError) {
                setFile(null)
                const apiError = aiError as { response?: { data?: { detail?: string } } }
                setError(apiError.response?.data?.detail || (aiError instanceof Error ? aiError.message : cause instanceof Error ? cause.message : 'Não foi possível ler o ficheiro.'))
            } finally {
                setCashCloseLoading(false)
            }
        }
    }

    const handleCashCloseImport = async () => {
        if (!cashClose || cashCloseLock.current) return
        const payments = cashClose.payment_totals?.filter((item: any) => Number(item.amount) > 0) || []
        const entries = payments.length ? payments : Number(cashClose.grand_total) > 0
            ? [{ payment_method: 'Não especificado', amount: cashClose.grand_total }]
            : []
        if (!entries.length) {
            setError('A IA não encontrou um total de vendas válido para registar.')
            return
        }
        setError('')
        cashCloseLock.current = true
        try {
            const lines = entries.map((entry: any) => {
                const method = normalize(entry.payment_method || '')
                const paymentMethod = /dinheiro|numerario|cash/.test(method) ? 'cash'
                    : /cartao|card|multibanco|visa|mastercard/.test(method) ? 'card'
                    : /transfer|transferencia/.test(method) ? 'transfer'
                    : /mb ?way/.test(method.replace(/[^a-z]/g, '')) ? 'mbway' : 'other'
                return { paymentMethod, amount: Number(entry.amount) }
            })
            await cashCloseMutation.mutateAsync({ importId: cashClose.importId, transactionDate: cashClose.date || selectedDate, lines })
            setSuccess({ linesImported: entries.length, totalRevenue: entries.reduce((sum: number, entry: any) => sum + Number(entry.amount), 0), totalCost: 0, grossProfit: 0 })
        } catch (cause: any) {
            setError(cause.response?.data?.error || cause.message || 'Não foi possível registar o fecho.')
        } finally {
            cashCloseLock.current = false
        }
    }

    const handleImport = async () => {
        setError('')
        if (!file || !fileHash ||
            columns.product === undefined || columns.product === '' ||
            columns.quantity === undefined || columns.quantity === '' ||
            columns.amount === undefined || columns.amount === '') {
            setError('Selecione o produto, a quantidade e o valor nas colunas do ficheiro.')
            return
        }
        const unmatched = matchedRows.filter(row => !row.productId)
        if (unmatched.length > 0) {
            setError(`Associe um produto do sistema a cada linha não reconhecida (${unmatched.length}).`)
            return
        }

        try {
            const result = await importMutation.mutateAsync({
                importId: fileHash,
                lines: matchedRows.map(row => ({
                    productId: row.productId,
                    quantity: row.quantity,
                    amount: row.amount,
                    transactionDate: row.date,
                    paymentMethod: row.payment || null
                }))
            })
            setSuccess(result)
        } catch (cause: any) {
            setError(cause.response?.data?.error || cause.message || 'Não foi possível importar as vendas.')
        }
    }

    const minValue = Math.min(0, ...chartData.map(day => day.profit))
    const maxValue = Math.max(1, ...chartData.flatMap(day => [day.income, day.expense, day.profit]))
    const chartWidth = 900
    const chartHeight = 250
    const xAt = (index: number) => chartData.length < 2 ? chartWidth / 2 :
        32 + index * (chartWidth - 64) / (chartData.length - 1)
    const yAt = (value: number) => chartHeight - 24 - (value - minValue) / (maxValue - minValue || 1) * (chartHeight - 44)
    const lineFor = (field: 'income' | 'expense' | 'profit') =>
        chartData.map((day, index) => `${xAt(index)},${yAt(day[field])}`).join(' ')

    const selectPeriod = (days: number | 'month') => {
        const end = new Date()
        const start = new Date(end)
        if (days === 'month') start.setDate(1)
        else start.setDate(start.getDate() - days + 1)
        setFrom(toLocalDate(start))
        setTo(toLocalDate(end))
    }

    const exportExcel = () => {
        const esc = (value: unknown) => {
            const raw = String(value ?? '')
            const safe = /^[\s]*[=+\-@]/.test(raw) ? `'${raw}` : raw
            return safe.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;')
        }
        const lines = [['Data', 'Descrição', 'Categoria', 'Pagamento', 'Tipo', 'Valor'], ...(allTransactions as any[]).map(t => [t.transactionDate, t.description, t.category, t.paymentMethod, t.type === 'income' ? 'Receita' : 'Despesa', Number(t.amount).toFixed(2)])]
        const table = lines.map((line, row) => `<tr>${line.map(value => `<td${row === 0 ? '><b>' : '>'}${esc(value)}${row === 0 ? '</b>' : ''}</td>`).join('')}</tr>`).join('')
        const blob = new Blob([`<html><head><meta charset="utf-8"></head><body><table>${table}</table></body></html>`], { type: 'application/vnd.ms-excel;charset=utf-8' })
        const url = URL.createObjectURL(blob)
        const link = document.createElement('a')
        link.href = url
        link.download = `movimentos-financeiros-${businessId}.xls`
        link.click()
        window.setTimeout(() => URL.revokeObjectURL(url), 1000)
    }

    const editTransaction = async (transaction: any) => {
        if (transaction.reference?.startsWith('cash-close:') || transaction.reference?.startsWith('pos-import:')) {
            setError('Movimentos importados devem ser corrigidos removendo o fecho ou importação de origem.')
            return
        }
        const amountText = window.prompt('Valor (€)', String(transaction.amount))
        if (amountText === null) return
        const amount = parseMoney(amountText)
        if (!amount || amount <= 0) { setError('Indique um valor positivo.'); return }
        const description = window.prompt('Descrição', transaction.description || '')
        if (description === null) return
        try {
            await updateTransaction.mutateAsync({ ...transaction, amount, description })
            setError('')
        } catch (cause: any) { setError(cause.response?.data?.error || 'Não foi possível alterar o movimento.') }
    }

    return (
        <div className="page-container animate-fade-in">
            <div className="financial-hero">
                <div><span className="financial-eyebrow">Visão financeira</span><h2>Vendas e lucros</h2>
                    <p className="text-muted">Acompanhe receitas, custos, margem e evolução do negócio num só lugar.</p></div>
                <div className="financial-period-tools" aria-label="Período do relatório">
                    <button type="button" className="btn btn-secondary btn-sm" onClick={() => selectPeriod(7)}>7 dias</button>
                    <button type="button" className="btn btn-secondary btn-sm" onClick={() => selectPeriod(30)}>30 dias</button>
                    <button type="button" className="btn btn-secondary btn-sm" onClick={() => selectPeriod('month')}>Este mês</button>
                </div>
            </div>

            <section className="card mb-6">
                <h3 className="card-title mb-3">Importar ficha da máquina de caixa</h3>
                <p className="text-sm text-muted mb-4">
                    Aceita CSV, Excel (.xlsx) e PDF. Relatórios por artigo são importados como vendas; fechos de caixa são lidos pela IA e apresentados para revisão.
                </p>
                <div className="form-group">
                    <label className="form-label" htmlFor="pos-file">Ficheiro de vendas</label>
                    <input
                        id="pos-file"
                        className="form-input"
                        type="file"
                        accept=".csv,.xlsx,.pdf"
                        onChange={event => void handleFile(event.target.files?.[0])}
                    />
                </div>

                {cashCloseLoading && <p className="text-sm mt-3" role="status">A IA está a analisar o fecho de caixa…</p>}
                {cashClose && (
                    <div className="card mt-4">
                        <strong>Fecho reconhecido pela IA — confirme os valores</strong>
                        <p className="text-sm mt-2">Data: {cashClose.date || selectedDate} · Total: {cashClose.currency || 'EUR'} {cashClose.grand_total || 'não identificado'} · Recibos: {cashClose.receipt_count ?? 'não identificado'}</p>
                        {cashClose.payment_totals?.length > 0 && <ul className="text-sm mt-2">{cashClose.payment_totals.map((item: any, index: number) => <li key={`${item.payment_method}-${index}`}>{item.payment_method}: {cashClose.currency || 'EUR'} {item.amount}</li>)}</ul>}
                        <p className="text-xs text-muted mt-2">Confiança: {Math.round((cashClose.extraction?.confidence ?? 0) * 100)}% · Revise estes dados antes de registar.</p>
                        <button className="btn btn-primary mt-3" type="button" onClick={() => void handleCashCloseImport()} disabled={cashCloseMutation.isPending || cashCloseLock.current}>
                            {cashCloseMutation.isPending ? 'A registar…' : 'Confirmar receitas do fecho'}
                        </button>
                    </div>
                )}

                {headers.length > 0 && (
                    <>
                        <div className="form-row mt-4">
                            {([
                                ['product', 'Produto / SKU *'],
                                ['quantity', 'Quantidade *'],
                                ['amount', 'Total da venda *'],
                                ['date', 'Data da venda'],
                                ['payment', 'Forma de pagamento']
                            ] as Array<[ColumnField, string]>).map(([field, label]) => (
                                <div className="form-group" key={field}>
                                    <label className="form-label">{label}</label>
                                    <select
                                        className="form-input"
                                        value={columns[field] ?? ''}
                                        onChange={event => setColumns(current => ({ ...current, [field]: event.target.value }))}
                                    >
                                        <option value="">Não existe / escolher depois</option>
                                        {headers.map((header, index) => (
                                            <option key={`${index}-${header}`} value={String(index)}>{header || `Coluna ${index + 1}`}</option>
                                        ))}
                                    </select>
                                </div>
                            ))}
                        </div>
                        <div className="form-group mt-3">
                            <label className="form-label" htmlFor="pos-sale-date">Data usada quando a linha não tem data</label>
                            <input id="pos-sale-date" type="date" className="form-input" value={selectedDate} onChange={event => setSelectedDate(event.target.value)} />
                        </div>

                        {salesRows.length > 0 && (
                            <div className="table-wrapper mt-4">
                                <table>
                                    <thead>
                                        <tr><th>Produto na ficha</th><th>Produto associado</th><th>Qtd.</th><th>Total</th><th>Pagamento</th></tr>
                                    </thead>
                                    <tbody>
                                        {matchedRows.slice(0, 100).map(row => (
                                            <tr key={row.rowNumber}>
                                                <td>{row.sourceName}</td>
                                                <td>
                                                    <select
                                                        className="form-input"
                                                        value={row.productId}
                                                        onChange={event => setProductOverrides(current => ({
                                                            ...current,
                                                            [row.rowNumber]: event.target.value
                                                        }))}
                                                    >
                                                        <option value="">Associar produto...</option>
                                                        {(products || []).map((product: any) => (
                                                            <option key={product.id} value={product.id}>
                                                                {product.sku ? `${product.sku} — ` : ''}{product.name}
                                                            </option>
                                                        ))}
                                                    </select>
                                                </td>
                                                <td>{row.quantity}</td>
                                                <td>€ {row.amount.toFixed(2)}</td>
                                                <td>{row.payment || 'Não especificado'}</td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                                {matchedRows.length > 100 && <p className="text-xs text-muted mt-2">Pré-visualização das primeiras 100 linhas; todas serão importadas.</p>}
                            </div>
                        )}
                        {salesRows.length < rows.length && (
                            <p className="text-xs mt-2" style={{ color: 'var(--color-warning)' }}>
                                {rows.length - salesRows.length} linha(s) ignorada(s) por falta de produto, quantidade, total ou data válidos.
                            </p>
                        )}
                        {salesRows.length === 0 && <p className="text-sm text-warning mt-3">As colunas selecionadas ainda não produziram linhas de venda válidas.</p>}
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 'var(--space-3)', flexWrap: 'wrap' }} className="mt-4">
                            <span className="text-sm">Linhas reconhecidas: <strong>{salesRows.length}</strong></span>
                            <button
                                className="btn btn-primary"
                                type="button"
                                onClick={() => void handleImport()}
                                disabled={!salesRows.length || importMutation.isPending}
                            >
                                {importMutation.isPending ? 'A importar...' : 'Confirmar importação'}
                            </button>
                        </div>
                    </>
                )}
                {error && <p className="text-sm mt-3" role="alert" style={{ color: 'var(--color-error)' }}>{error}</p>}
                {success && (
                    <div className="card mt-4">
                        <strong>Importação concluída</strong>
                        <p className="text-sm mt-2">
                            {success.linesImported} linhas · Faturação € {success.totalRevenue.toFixed(2)} ·
                            Custo € {success.totalCost.toFixed(2)} · Lucro bruto € {success.grossProfit.toFixed(2)}
                        </p>
                    </div>
                )}
            </section>

            <section className="financial-kpi-grid mb-6" aria-label="Resumo do período">
                <div className="stat-card financial-kpi financial-kpi-revenue">
                    <div className="financial-kpi-icon" aria-hidden="true">↗</div><div className="stat-card-label">Vendas e receitas</div>
                    <div className="stat-card-value">€ {(summary?.totalIncome ?? 0).toFixed(2)}</div>
                    <div className="financial-kpi-note">{summary?.transactionCount ?? 0} movimentos no período</div>
                </div>
                <div className="stat-card financial-kpi financial-kpi-cost">
                    <div className="financial-kpi-icon" aria-hidden="true">−</div><div className="stat-card-label">Custo dos produtos vendidos</div>
                    <div className="stat-card-value">€ {financialMetrics.costOfGoods.toFixed(2)}</div>
                    <div className="financial-kpi-note">Custos diretos associados às vendas</div>
                </div>
                <div className="stat-card financial-kpi financial-kpi-gross">
                    <div className="financial-kpi-icon" aria-hidden="true">◇</div><div className="stat-card-label">Lucro bruto · margem {financialMetrics.grossMargin.toFixed(1)}%</div>
                    <div className="stat-card-value">€ {financialMetrics.grossProfit.toFixed(2)}</div>
                    <div className="financial-kpi-note">Vendas menos custo dos produtos</div>
                </div>
                <div className="stat-card financial-kpi financial-kpi-net">
                    <div className="financial-kpi-icon" aria-hidden="true">=</div><div className="stat-card-label">Lucro líquido</div>
                    <div className="stat-card-value" style={{ color: (summary?.netProfit ?? 0) < 0 ? 'var(--color-error)' : 'var(--color-success)' }}>
                        € {(summary?.netProfit ?? 0).toFixed(2)}
                    </div>
                    <div className="financial-kpi-note">Após € {financialMetrics.operatingExpenses.toFixed(2)} em despesas operacionais</div>
                </div>
            </section>

            <section className="financial-insight-strip mb-6">
                <div><span>Valor médio por movimento</span><strong>€ {financialMetrics.averageTransaction.toFixed(2)}</strong></div>
                <div><span>Despesas totais</span><strong>€ {(summary?.totalExpenses ?? 0).toFixed(2)}</strong></div>
                <div><span>Período selecionado</span><strong>{new Date(`${from}T12:00:00`).toLocaleDateString('pt-PT')} – {new Date(`${to}T12:00:00`).toLocaleDateString('pt-PT')}</strong></div>
            </section>

            <section className="card mb-6">
                <div className="card-header financial-chart-header">
                    <div>
                        <h3 className="card-title">Evolução diária</h3>
                        <p className="text-xs text-muted mt-1">Compare vendas, custos e lucro ao longo do período.</p>
                    </div>
                    <div className="financial-date-range">
                        <label className="text-xs">De <input className="form-input" type="date" value={from} onChange={event => setFrom(event.target.value)} /></label>
                        <label className="text-xs">Até <input className="form-input" type="date" value={to} onChange={event => setTo(event.target.value)} /></label>
                    </div>
                </div>
                {transactionsLoading ? <div className="loading-center"><span className="spinner spinner-sm"></span></div> : (
                    <div style={{ overflowX: 'auto' }}>
                        <svg viewBox={`0 0 ${chartWidth} ${chartHeight}`} role="img" aria-label="Gráfico diário de receitas, despesas e lucros" style={{ width: '100%', minWidth: '620px', height: 'auto' }}>
                            {[0, 0.25, 0.5, 0.75, 1].map(fraction => {
                                const y = 18 + fraction * (chartHeight - 42)
                                const amount = maxValue - fraction * (maxValue - minValue)
                                return <g key={fraction}><line x1="32" y1={y} x2={chartWidth - 32} y2={y} stroke="var(--surface-border)" strokeDasharray={fraction === 1 ? undefined : '3 5'} />
                                    <text x="28" y={y - 4} fill="var(--color-neutral-500)" fontSize="10" textAnchor="end">{amount.toLocaleString('pt-PT', { maximumFractionDigits: 0 })}</text></g>
                            })}
                            {chartData.length > 1 && <>
                                <polyline points={lineFor('income')} fill="none" stroke="var(--color-success)" strokeWidth="3" />
                                <polyline points={lineFor('expense')} fill="none" stroke="var(--color-error)" strokeWidth="3" />
                                <polyline points={lineFor('profit')} fill="none" stroke="var(--color-primary-400)" strokeWidth="3" />
                                {chartData.map((day, index) => <g key={`${day.date}-dots`}>
                                    <circle cx={xAt(index)} cy={yAt(day.income)} r="3.5" fill="var(--color-success)"><title>{day.date}: vendas € {day.income.toFixed(2)}</title></circle>
                                    <circle cx={xAt(index)} cy={yAt(day.expense)} r="3.5" fill="var(--color-error)"><title>{day.date}: custos € {day.expense.toFixed(2)}</title></circle>
                                    <circle cx={xAt(index)} cy={yAt(day.profit)} r="3.5" fill="var(--color-primary-400)"><title>{day.date}: lucro € {day.profit.toFixed(2)}</title></circle>
                                </g>)}
                            </>}
                            {chartData.map((day, index) => index % Math.max(1, Math.ceil(chartData.length / 8)) === 0 ? (
                                <text key={day.date} x={xAt(index)} y={chartHeight - 4} fill="currentColor" fontSize="11" textAnchor="middle">
                                    {day.date.slice(5)}
                                </text>
                            ) : null)}
                        </svg>
                        <div className="text-xs" style={{ display: 'flex', gap: 'var(--space-4)', flexWrap: 'wrap' }}>
                            <span style={{ color: 'var(--color-success)' }}>● Receitas</span>
                            <span style={{ color: 'var(--color-error)' }}>● Custos/despesas</span>
                            <span style={{ color: 'var(--color-primary-400)' }}>● Lucro líquido</span>
                        </div>
                    </div>
                )}
            </section>

            <section className="card">
                <h3 className="card-title mb-3">Pagamentos por método</h3>
                {paymentTotals.length === 0
                    ? <p className="text-sm text-muted">Sem pagamentos registados neste período.</p>
                    : <div className="table-wrapper"><table>
                        <thead><tr><th>Método</th><th>Total recebido</th></tr></thead>
                        <tbody>{paymentTotals.map(([method, amount]) => (
                            <tr key={method}><td>{method}</td><td>€ {amount.toFixed(2)}</td></tr>
                        ))}</tbody>
                    </table></div>}
            </section>

            <section className="card mt-6">
                <div className="card-header"><div><h3 className="card-title">Movimentos do período</h3><p className="text-xs text-muted mt-1">Receitas e despesas incluídas nos indicadores e no gráfico.</p></div><button className="btn btn-secondary btn-sm" type="button" onClick={exportExcel}>Exportar tudo para Excel</button><span className="financial-transaction-count">{transactions?.length ?? 0} registos</span></div>
                {!transactions?.length
                    ? <p className="text-sm text-muted">Sem movimentos financeiros neste período.</p>
                    : <div className="table-wrapper"><TableFilter value={transactionFilter} onChange={setTransactionFilter} label="Filtrar movimentos" /><table><thead><tr><th>Data</th><th>Descrição</th><th>Categoria</th><th>Pagamento</th><th>Tipo</th><th className="text-right">Valor</th><th>Ações</th></tr></thead>
                        <tbody>{(transactions as any[]).filter(transaction => `${transaction.description || ''} ${transaction.category || ''} ${transaction.paymentMethod || ''} ${transaction.type || ''}`.toLocaleLowerCase().includes(transactionFilter.trim().toLocaleLowerCase())).slice(0, 100).map(transaction => <tr key={transaction.id}>
                            <td>{new Date(`${transaction.transactionDate}T12:00:00`).toLocaleDateString('pt-PT')}</td>
                            <td>{transaction.description || '—'}</td><td>{transaction.category || '—'}</td>
                            <td>{transaction.paymentMethod || '—'}</td>
                            <td><span className={`financial-type-pill ${transaction.type === 'income' ? 'is-income' : 'is-expense'}`}>{transaction.type === 'income' ? 'Receita' : 'Despesa'}</span></td>
                            <td className="text-right" style={{ color: transaction.type === 'income' ? 'var(--color-success)' : 'var(--color-error)', fontWeight: 650 }}>{transaction.type === 'income' ? '+' : '−'} € {Number(transaction.amount).toFixed(2)}</td>
                            <td><button className="btn btn-secondary btn-sm" type="button" onClick={() => void editTransaction(transaction)}>Alterar</button>{' '}<button className="btn btn-secondary btn-sm" type="button" disabled={deleteTransaction.isPending} onClick={() => { if (window.confirm('Desfazer este movimento? Os totais financeiros serão atualizados.')) void deleteTransaction.mutateAsync(transaction.id).catch((cause: any) => setError(cause.response?.data?.error || 'Não foi possível desfazer o movimento.')) }}>Desfazer</button></td>
                        </tr>)}</tbody></table>{transactions.length > 100 && <p className="text-xs text-muted mt-3">A mostrar os primeiros 100 movimentos. Reduza o intervalo para consultar períodos menores.</p>}</div>}
            </section>

            <section className="card mt-6">
                <h3 className="card-title mb-3">Histórico de fechos de caixa</h3>
                {!cashCloseHistory.length
                    ? <p className="text-sm text-muted">Ainda não há fechos de caixa importados.</p>
                    : <div className="table-wrapper"><TableFilter value={closeFilter} onChange={setCloseFilter} label="Filtrar fechos de caixa" /><table>
                        <thead><tr><th>Registado em</th><th>Data do fecho</th><th>Resultado</th><th>Ação</th></tr></thead>
                        <tbody>{cashCloseHistory.filter((close: any) => `${close.fileName || ''} ${close.status || ''} ${close.closeDate || ''}`.toLocaleLowerCase().includes(closeFilter.trim().toLocaleLowerCase())).map((close: any) => <tr key={close.id}>
                            <td>{new Date(close.createdAt).toLocaleString('pt-PT')}</td>
                            <td>{close.transactionDate}</td>
                            <td>€ {Number(close.total).toFixed(2)}{close.lines?.length ? <div className="text-xs text-muted">{close.lines.map((line: any) => `${line.paymentMethod}: € ${Number(line.amount).toFixed(2)}`).join(' · ')}</div> : null}</td>
                            <td><button className="btn btn-secondary btn-sm" type="button" disabled={deleteCashClose.isPending} onClick={() => {
                                if (window.confirm(`Remover o fecho de ${close.transactionDate} no valor de € ${Number(close.total).toFixed(2)}? Os movimentos financeiros criados por este fecho também serão removidos.`))
                                    void deleteCashClose.mutateAsync(close.id).catch((cause: any) => setError(cause.response?.data?.error || 'Não foi possível remover este fecho.'))
                            }}>Remover fecho</button></td>
                        </tr>)}</tbody>
                    </table></div>}
                {deleteCashClose.isSuccess && <p className="text-sm mt-3" role="status">Fecho e movimentos financeiros removidos.</p>}
            </section>
        </div>
    )
}
