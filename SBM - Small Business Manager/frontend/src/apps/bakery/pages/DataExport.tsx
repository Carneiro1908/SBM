import { useMemo } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import {
    useAppointments,
    useCustomers,
    useFinancialTransactions,
    useInventory,
    useOrders,
    useProducts,
    useProductionPlans,
    useServices
} from '../api/bakeryQueries'

const today = new Date().toISOString().slice(0, 10)
const escapeHtml = (value: unknown) => String(value ?? '')
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;').replace(/'/g, '&#39;')

function download(name: string, content: string, type: string) {
    const url = URL.createObjectURL(new Blob([content], { type }))
    const link = document.createElement('a')
    link.href = url
    link.download = name
    link.click()
    URL.revokeObjectURL(url)
}

export default function BakeryDataExport() {
    const workspace = useFoodBusinessWorkspace()
    const id = workspace.id
    const products = useProducts(id)
    const customers = useCustomers(id)
    const appointments = useAppointments(id)
    const services = useServices(id)
    const orders = useOrders(id)
    const inventory = useInventory(id)
    const plans = useProductionPlans(id)
    const finance = useFinancialTransactions(id)
    const queries = [products, customers, appointments, services, orders, inventory, plans, finance]
    const loading = queries.some(query => query.isLoading)
    const failed = queries.some(query => query.isError)

    const data = useMemo(() => ({
        exportedAt: new Date().toISOString(),
        business: { id, name: workspace.name, type: workspace.slug },
        products: products.data ?? [],
        customers: customers.data ?? [],
        appointments: appointments.data ?? [],
        services: services.data ?? [],
        orders: orders.data ?? [],
        inventory: inventory.data ?? [],
        productionPlans: plans.data ?? [],
        financialTransactions: finance.data ?? []
    }), [id, workspace.name, workspace.slug, products.data, customers.data, appointments.data,
        services.data, orders.data, inventory.data, plans.data, finance.data])

    const downloadJson = () => download(`sbm-${workspace.slug}-dados-${today}.json`,
        JSON.stringify(data, null, 2), 'application/json;charset=utf-8')

    const printPdf = () => {
        const sections: Array<[string, any[]]> = [
            ['Produtos', data.products], ['Clientes', data.customers], ['Marcações', data.appointments],
            ['Serviços', data.services], ['Encomendas', data.orders], ['Stock', data.inventory],
            ['Planos de produção', data.productionPlans], ['Movimentos financeiros', data.financialTransactions]
        ]
        const htmlSections = sections.map(([title, entries]) => {
            const rows = entries.length
                ? entries.map(entry => `<tr><td>${escapeHtml(entry.name ?? entry.customerName ?? entry.description ?? entry.id)}</td><td>${escapeHtml(JSON.stringify(entry))}</td></tr>`).join('')
                : '<tr><td colspan="2">Sem registos</td></tr>'
            return `<section><h2>${escapeHtml(title)} (${entries.length})</h2><table><thead><tr><th>Registo</th><th>Dados</th></tr></thead><tbody>${rows}</tbody></table></section>`
        }).join('')
        const popup = window.open('', '_blank')
        if (!popup) return
        popup.document.write(`<!doctype html><html lang="pt"><head><meta charset="utf-8"><title>Exportação SBM — ${escapeHtml(workspace.name)}</title><style>body{font:12px Arial,sans-serif;color:#17202a;margin:28px}h1{font-size:22px}h2{font-size:16px;margin:24px 0 8px}p{color:#555}table{width:100%;border-collapse:collapse;table-layout:fixed}th,td{border:1px solid #ccd2d8;padding:6px;text-align:left;vertical-align:top;overflow-wrap:anywhere}th:first-child,td:first-child{width:22%}tr{break-inside:avoid}section{break-inside:auto}@media print{body{margin:12mm}h2{break-after:avoid}}</style></head><body><h1>Exportação de dados — ${escapeHtml(workspace.name)}</h1><p>Gerado em ${escapeHtml(new Date().toLocaleString('pt-PT'))}. Este relatório contém os dados disponíveis nos módulos da conta.</p>${htmlSections}<script>window.onload=()=>window.print()</script></body></html>`)
        popup.document.close()
    }

    return <div className="page-container animate-fade-in">
        <div className="card-header"><div><h2 className="card-title">Exportar os seus dados</h2>
            <p className="text-muted text-sm mt-1">Guarde uma cópia dos dados do negócio, para consulta ou para sair do SBM.</p></div></div>
        {loading ? <div className="loading-center"><span className="spinner spinner-lg" /></div> : failed ?
            <div className="card" role="alert"><p>Não foi possível carregar todos os dados. Verifique a ligação e tente novamente antes de exportar.</p></div> : <>
                <section className="card mb-6"><h3 className="card-title mb-2">Arquivo completo</h3>
                    <p className="text-sm text-muted mb-4">O ficheiro JSON inclui os registos estruturados disponíveis: produtos, clientes, marcações, serviços, encomendas, stock, produção e movimentos financeiros. É o formato recomendado para conservar os dados para uma futura migração.</p>
                    <button className="btn btn-primary" type="button" onClick={downloadJson}>Descarregar arquivo JSON</button>
                </section>
                <section className="card"><h3 className="card-title mb-2">Relatório em PDF</h3>
                    <p className="text-sm text-muted mb-4">Abre uma versão formatada para impressão. Na janela de impressão, escolha “Guardar como PDF”. O relatório apresenta os registos por módulo.</p>
                    <button className="btn btn-secondary" type="button" onClick={printPdf}>Preparar relatório PDF</button>
                </section>
            </>}
    </div>
}
