import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { authApi, bprApi, groceryApi } from '../core/api/client'
import { getApiErrorMessage } from '../core/api/errors'
import { useAuthStore } from '../core/store/authStore'
import { useLogout } from '../core/hooks/useAuth'
import NtfyAdminPanel from './NtfyAdminPanel'

interface AdminAccount {
    id: string
    email: string
    fullName: string
    phone: string | null
    isActive: boolean
    isPlatformAdmin: boolean
    useAuthenticator: boolean
    createdAt: string
    deletionScheduledAt: string | null
    businessAccesses: Array<{
        businessTypeSlug: string
        businessTypeName: string
        role: string
        businessEntityId: string | null
    }>
}

interface BillingInfo {
    plan: 'monthly' | 'semiannual' | 'annual'
    dueDate: string | null
    payments: Array<{ id: string; paidAt: string; amount: number; reference: string | null }>
}

const billingPlans = {
    monthly: { label: 'Mensal', monthlyPrice: 22.5, upfrontMonths: 1 },
    semiannual: { label: 'Semestral', monthlyPrice: 19.99, upfrontMonths: 3 },
    annual: { label: 'Anual', monthlyPrice: 16.99, upfrontMonths: 6 },
} as const

const dateInput = (value?: string | null) => value ? value.slice(0, 10) : ''
const localDateAfterDays = (days: number) => {
    const date = new Date()
    date.setDate(date.getDate() + days)
    return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
}
interface AccountStatusUpdate {
    account: AdminAccount
    isActive: boolean
}

interface AdminBusiness {
    id: string
    name: string
    slug: string
    ownerUserId: string
    businessTypeSlug: 'bakery' | 'pastry' | 'restaurant' | 'pequeno-restaurante' | 'mercearia' | 'frutaria'
    isActive: boolean
    deletionScheduledAt: string | null
    billingPlan?: BillingInfo['plan']
    billingDueDate?: string | null
    description?: string | null
    phone?: string | null
    email?: string | null
    addressStreet?: string | null
    addressCity?: string | null
    addressZip?: string | null
    addressCountry?: string
}

interface CompanyForm {
    name: string; slug: string; ownerUserId: string; description: string; phone: string
    email: string; addressStreet: string; addressCity: string; addressZip: string; addressCountry: string
    isActive: boolean; billingDueDate: string; businessTypeSlug: 'bakery' | 'pastry' | 'restaurant' | 'pequeno-restaurante' | 'mercearia' | 'frutaria'
}

interface AdminBusinessType { id: number; slug: string; name: string; isActive: boolean }
const BPR_SLUGS = ['bakery', 'pastry', 'restaurant', 'pequeno-restaurante']
const apiForBusinessType = (slug: string) => BPR_SLUGS.includes(slug) ? bprApi : groceryApi
const companyRouteForType = (slug: string) => BPR_SLUGS.includes(slug) ? 'bpr' : 'grocery-bakeries'
const emptyCompany: CompanyForm = { name: '', slug: '', ownerUserId: '', description: '', phone: '', email: '', addressStreet: '', addressCity: '', addressZip: '', addressCountry: 'Portugal', isActive: true, billingDueDate: localDateAfterDays(7), businessTypeSlug: 'bakery' }

interface AccountForm {
    email: string
    fullName: string
    phone: string
    password: string
    isActive: boolean
    isPlatformAdmin: boolean
    useAuthenticator: boolean
}

const emptyAccount: AccountForm = {
    email: '',
    fullName: '',
    phone: '',
    password: '',
    isActive: true,
    isPlatformAdmin: false,
    useAuthenticator: false,
}

export default function AdminPanel() {
    const navigate = useNavigate()
    const user = useAuthStore((state) => state.user)
    const logout = useLogout()
    const queryClient = useQueryClient()
    const [editingId, setEditingId] = useState<string | null>(null)
    const [form, setForm] = useState<AccountForm>(emptyAccount)
    const businessTypes = useQuery({
        queryKey: ['admin-business-types'],
        queryFn: async () => (await authApi.get<AdminBusinessType[]>('/api/admin/business-types')).data
    })
    const [selectedBusinessIdForCompany, setSelectedBusinessIdForCompany] = useState<Record<string, string>>({})
    const [notice, setNotice] = useState('')
    const [accountSearch, setAccountSearch] = useState('')
    const [accountStatusFilter, setAccountStatusFilter] = useState('all')
    const [accountBusinessFilter, setAccountBusinessFilter] = useState('all')
    const [editingCompanyId, setEditingCompanyId] = useState<string | null>(null)
    const [companyForm, setCompanyForm] = useState<CompanyForm>(emptyCompany)
    const [billingCompanyId, setBillingCompanyId] = useState('')
    const [activeAdminTab, setActiveAdminTab] = useState<'management' | 'billing'>('management')
    const [billingPlan, setBillingPlan] = useState<BillingInfo['plan']>('monthly')
    const [billingDueDate, setBillingDueDate] = useState('')
    const [paymentDate, setPaymentDate] = useState(new Date().toISOString().slice(0, 10))
    const [paymentAmount, setPaymentAmount] = useState('')
    const [paymentReference, setPaymentReference] = useState('')

    const accounts = useQuery({
        queryKey: ['admin-accounts'],
        queryFn: async () => (await authApi.get<AdminAccount[]>('/api/admin/users')).data
    })
    const businesses = useQuery({
        queryKey: ['admin-bakeries'],
        queryFn: async () => {
            const [bakeries, groceryBusinesses] = await Promise.all([
                bprApi.get<AdminBusiness[]>('/api/admin/bpr'),
                groceryApi.get<AdminBusiness[]>('/api/admin/grocery-bakeries')
            ])
            return [
                ...bakeries.data,
                ...groceryBusinesses.data.map(company => ({ ...company, businessTypeSlug: company.businessTypeSlug === 'frutaria' ? 'frutaria' as const : 'mercearia' as const }))
            ]
        }
    })
    const billing = useQuery({
        queryKey: ['admin-billing', billingCompanyId],
        enabled: Boolean(billingCompanyId && businesses.data),
        queryFn: async () => {
            const company = businesses.data?.find(item => item.id === billingCompanyId)
            const route = companyRouteForType(company?.businessTypeSlug ?? 'bakery')
            return (await apiForBusinessType(company?.businessTypeSlug ?? 'bakery').get<BillingInfo>(`/api/admin/${route}/${billingCompanyId}/billing`)).data
        },
    })
    useEffect(() => {
        if (!billing.data) return
        setBillingPlan(billing.data.plan)
        setBillingDueDate(dateInput(billing.data.dueDate))
    }, [billing.data])
    const saveBilling = useMutation({
        mutationFn: () => {
            const company = businesses.data?.find(item => item.id === billingCompanyId)
            const route = companyRouteForType(company?.businessTypeSlug ?? 'bakery')
            return apiForBusinessType(company?.businessTypeSlug ?? 'bakery').put(`/api/admin/${route}/${billingCompanyId}/billing`, { plan: billingPlan, dueDate: billingDueDate })
        },
        onSuccess: async () => { await Promise.all([queryClient.invalidateQueries({ queryKey: ['admin-billing', billingCompanyId] }), queryClient.invalidateQueries({ queryKey: ['admin-bakeries'] })]); setNotice('Plano e data de cobrança da empresa guardados.') },
        onError: () => setNotice('Não foi possível guardar o plano de cobrança.'),
    })
    const recordPayment = useMutation({
        mutationFn: () => {
            const company = businesses.data?.find(item => item.id === billingCompanyId)
            const route = companyRouteForType(company?.businessTypeSlug ?? 'bakery')
            return apiForBusinessType(company?.businessTypeSlug ?? 'bakery').post(`/api/admin/${route}/${billingCompanyId}/billing/payments`, { paidAt: paymentDate, amount: Number(paymentAmount), reference: paymentReference || null })
        },
        onSuccess: async () => { setPaymentAmount(''); setPaymentReference(''); await Promise.all([queryClient.invalidateQueries({ queryKey: ['admin-billing', billingCompanyId] }), queryClient.invalidateQueries({ queryKey: ['admin-bakeries'] })]); setNotice('Pagamento registado.') },
        onError: () => setNotice('Não foi possível registar o pagamento.'),
    })

    const refreshAccounts = () => queryClient.invalidateQueries({ queryKey: ['admin-accounts'] })
    const saveAccount = useMutation({
        mutationFn: async () => {
            const accountRequest = { ...form, password: form.password || null }
            if (editingId)
                await authApi.put(`/api/admin/users/${editingId}`, accountRequest)
            else
                await authApi.post('/api/admin/users', accountRequest)
        },
        onSuccess: async () => {
            setNotice(editingId ? 'Conta atualizada.' : 'Conta criada com sucesso.')
            setEditingId(null)
            setForm(emptyAccount)
            await Promise.all([
                refreshAccounts(),
                queryClient.invalidateQueries({ queryKey: ['admin-bakeries'] })
            ])
        },
        onError: async (error) => {
            setNotice(getApiErrorMessage(error, 'Não foi possível guardar a conta.'))
            await refreshAccounts()
        }
    })
    const deleteAccount = useMutation({
        mutationFn: (accountId: string) => authApi.delete(`/api/admin/users/${accountId}`),
        onSuccess: async () => {
            setNotice('Account deactivated. The account will be permanently deleted after 14 days; its companies and business data will be preserved.')
            await refreshAccounts()
        },
        onError: () => setNotice('The account could not be deleted. The active administrator cannot delete their own account or the last administrator.')
    })
    const setAccountStatus = useMutation({
        mutationFn: ({ account, isActive }: AccountStatusUpdate) => authApi.put(`/api/admin/users/${account.id}`, {
            email: account.email,
            fullName: account.fullName,
            phone: account.phone,
            password: null,
            isActive,
            isPlatformAdmin: account.isPlatformAdmin,
            useAuthenticator: account.useAuthenticator,
        }),
        onSuccess: async (_data, { isActive }) => {
            setNotice(isActive
                ? 'Acesso à conta restaurado. A conta e os dados empresariais foram preservados.'
                : 'Conta bloqueada. A conta e os dados empresariais foram preservados; as sessões de renovação foram revogadas.')
            await refreshAccounts()
        },
        onError: () => setNotice('Não foi possível alterar o acesso. Verifique a ligação e confirme que esta não é a última conta de administrador ativa.')
    })
    const revokeAccess = useMutation({
        mutationFn: ({ accountId, slug, entityId }: { accountId: string; slug: string; entityId: string | null }) => {
            const typeId = businessTypes.data?.find(type => type.slug === slug)?.id ?? (slug === 'pastry' ? 5 : 1)
            const query = entityId ? `?entityId=${encodeURIComponent(entityId)}` : ''
            return authApi.delete(`/api/users/${accountId}/access/${typeId}${query}`)
        },
        onSuccess: async () => {
            setNotice('Business access revoked.')
            await refreshAccounts()
        },
        onError: () => setNotice('Could not revoke this business access.')
    })
    const linkCompanyMember = useMutation({
        mutationFn: ({ accountId, companyId, role, slug }: { accountId: string; companyId: string; role: number; slug: string }) =>
            authApi.post(`/api/users/${accountId}/access`, {
                businessTypeId: businessTypes.data?.find(type => type.slug === slug)?.id ?? 1,
                roleId: role,
                businessEntityId: companyId
            }),
        onSuccess: async () => {
            setNotice('Associação da pessoa à empresa atualizada. O acesso ao modelo é herdado da empresa.')
            await refreshAccounts()
        },
        onError: () => setNotice('Não foi possível atualizar a associação da pessoa à empresa. Confirme os limites do plano da conta responsável.')
    })
    const deleteCompany = useMutation({
        mutationFn: ({ companyId, slug }: { companyId: string; slug: string }) => apiForBusinessType(slug).delete(`/api/admin/${companyRouteForType(slug)}/${companyId}`),
        onSuccess: async () => {
            setNotice('Exclusão da empresa agendada para daqui a 14 dias. Reative-a antes dessa data para cancelar.')
            await Promise.all([refreshAccounts(), queryClient.invalidateQueries({ queryKey: ['admin-bakeries'] })])
        },
        onError: () => setNotice('Não foi possível excluir a empresa. Confirme que não há colaboradores associados.')
    })
    const setCompanyStatus = useMutation({
        mutationFn: ({ companyId, isActive, slug }: { companyId: string; isActive: boolean; slug: string }) =>
            apiForBusinessType(slug).put(`/api/admin/${companyRouteForType(slug)}/${companyId}/status`, { isActive }),
        onSuccess: async (_response, { isActive }) => {
            setNotice(isActive ? 'Empresa ativada. Qualquer exclusão agendada foi cancelada.' : 'Empresa desativada.')
            await queryClient.invalidateQueries({ queryKey: ['admin-bakeries'] })
        },
        onError: () => setNotice('Não foi possível atualizar o estado da empresa.')
    })
    const saveCompany = useMutation({
        mutationFn: async () => {
            const businessTypeSlug = companyForm.businessTypeSlug
            const request = { ...companyForm, name: companyForm.name.trim(), slug: companyForm.slug.trim().toLowerCase() }
            const api = apiForBusinessType(businessTypeSlug)
            const route = companyRouteForType(businessTypeSlug)
            if (editingCompanyId) return api.put(`/api/admin/${route}/${editingCompanyId}`, request)
            const created = await api.post<AdminBusiness>(`/api/admin/${route}`, request)
            const typeId = businessTypes.data?.find(type => type.slug === businessTypeSlug)?.id
            if (!typeId) throw new Error('Tipo de negócio não encontrado na plataforma.')
            await authApi.post(`/api/users/${companyForm.ownerUserId}/access`, { businessTypeId: typeId, roleId: 2, businessEntityId: created.data.id })
            return created
        },
        onSuccess: async () => {
            setNotice(editingCompanyId ? 'Empresa atualizada.' : 'Empresa criada.')
            setEditingCompanyId(null)
            setCompanyForm(emptyCompany)
            await Promise.all([queryClient.invalidateQueries({ queryKey: ['admin-bakeries'] }), refreshAccounts()])
        },
        onError: (error) => setNotice(getApiErrorMessage(error, 'Não foi possível guardar a empresa. Verifique o nome, slug e responsável.'))
    })
    const beginEdit = (account: AdminAccount) => {
        setEditingId(account.id)
        setForm({
            email: account.email,
            fullName: account.fullName,
            phone: account.phone ?? '',
            password: '',
            isActive: account.isActive,
            isPlatformAdmin: account.isPlatformAdmin,
            useAuthenticator: account.useAuthenticator,
        })
    }
    const filteredAccounts = (accounts.data ?? []).filter(account => {
        const search = accountSearch.trim().toLocaleLowerCase()
        const matchesSearch = !search || `${account.fullName} ${account.email}`.toLocaleLowerCase().includes(search)
        const matchesStatus = accountStatusFilter === 'all' || (accountStatusFilter === 'active' ? account.isActive : !account.isActive)
        const matchesBusiness = accountBusinessFilter === 'all' || (accountBusinessFilter === 'none'
            ? account.businessAccesses.length === 0
            : account.businessAccesses.some(access => access.businessEntityId === accountBusinessFilter))
        return matchesSearch && matchesStatus && matchesBusiness
    })

    const submitAccount = (event: React.FormEvent<HTMLFormElement>) => {
        event.preventDefault()
        saveAccount.mutate()
    }

    return (
        <main className="admin-dashboard page-container animate-fade-in" style={{ maxWidth: 1440, margin: '0 auto', padding: 'var(--space-8)' }}>
            <header className="admin-dashboard-header">
                <div>
                    <span className="admin-eyebrow">SBM · Plataforma</span>
                    <h1>Administração</h1>
                    <p className="text-muted">Contas, empresas, permissões e configuração da plataforma.</p>
                </div>
                <div className="admin-header-actions">
                    <span className="admin-signed-in">Sessão: {user?.email}</span>
                    <button className="btn btn-secondary" onClick={() => navigate('/admin/guide')}>Guia de utilização</button>
                    <button className="btn btn-secondary" onClick={() => logout.mutate()}>Sign out</button>
                </div>
            </header>

            {notice && <div className="alert">{notice}</div>}

            <nav aria-label="Secções de administração" style={{ display: 'flex', gap: 'var(--space-2)', marginBottom: 'var(--space-6)' }}>
                <button type="button" className={activeAdminTab === 'management' ? 'btn btn-primary' : 'btn btn-secondary'} onClick={() => setActiveAdminTab('management')}>Gestão</button>
                <button type="button" className={activeAdminTab === 'billing' ? 'btn btn-primary' : 'btn btn-secondary'} onClick={() => setActiveAdminTab('billing')}>Análise de cobrança</button>
            </nav>

            <div hidden={activeAdminTab !== 'management'}>

            <section className="admin-summary-grid" aria-label="Resumo da plataforma">
                <div className="admin-summary-card"><span>Contas registadas</span><strong>{accounts.data?.length ?? '—'}</strong><small>Utilizadores da plataforma</small></div>
                <div className="admin-summary-card"><span>Contas ativas</span><strong>{accounts.data?.filter(account => account.isActive).length ?? '—'}</strong><small>Acesso atualmente permitido</small></div>
                <div className="admin-summary-card"><span>Empresas</span><strong>{businesses.data?.length ?? '—'}</strong><small>Registadas na plataforma</small></div>
                <div className="admin-summary-card"><span>Administradores</span><strong>{accounts.data?.filter(account => account.isPlatformAdmin && account.isActive).length ?? '—'}</strong><small>Contas com acesso à plataforma</small></div>
            </section>

            <NtfyAdminPanel />

            <section className="surface-card admin-section" style={{ padding: 'var(--space-6)', marginBottom: 'var(--space-8)' }}>
                <div className="admin-section-heading">
                    <div><span className="admin-eyebrow">Contas</span><h2>{editingId ? 'Editar conta' : 'Criar conta'}</h2></div>
                    {editingId && <span className="admin-editing-badge">A editar utilizador</span>}
                </div>
                <form onSubmit={submitAccount} style={{ display: 'grid', gap: 'var(--space-4)', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))' }}>
                    <label className="form-group">Nome completo
                        <input className="form-input" required maxLength={255} value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} />
                    </label>
                    <label className="form-group">Email
                        <input className="form-input" type="email" required maxLength={255} value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} />
                    </label>
                    <label className="form-group">Telefone
                        <input className="form-input" maxLength={30} value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} />
                    </label>
                    <label className="form-group">{editingId ? 'Nova palavra-passe (vazio para manter)' : 'Palavra-passe (12+ caracteres)'}
                        <input className="form-input" type="password" autoComplete="new-password" minLength={12} required={!editingId} value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} />
                    </label>
                    <label><input type="checkbox" checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.target.checked })} /> Conta ativa</label>
                    <label><input type="checkbox" checked={form.isPlatformAdmin} onChange={(e) => setForm({ ...form, isPlatformAdmin: e.target.checked })} /> Administrador da plataforma</label>
                    <label><input type="checkbox" checked={form.useAuthenticator} onChange={(e) => setForm({ ...form, useAuthenticator: e.target.checked })} /> Exigir Google Authenticator</label>
                            <div style={{ display: 'flex', gap: 'var(--space-3)', alignItems: 'end' }}>
                        <button className="btn btn-primary" type="submit" disabled={saveAccount.isPending}>
                            {saveAccount.isPending ? 'Saving...' : 'Save account'}
                        </button>
                        {editingId && <button className="btn btn-secondary" type="button" onClick={() => { setEditingId(null); setForm(emptyAccount) }}>Cancel</button>}
                    </div>
                </form>
                {saveAccount.error && <p className="form-error">Save failed. Ensure the email is unique and the password meets the security rules.</p>}
            </section>

            </div>

            <section hidden={activeAdminTab !== 'billing'} className="surface-card admin-section" style={{ padding: 'var(--space-6)', marginBottom: 'var(--space-8)' }}>
                <div className="admin-section-heading"><div><span className="admin-eyebrow">Empresas</span><h2>Análise de cobrança</h2></div></div>
                <p className="text-muted">Consulte vencimentos e pagamentos por empresa. O primeiro vencimento é definido para sete dias após a criação e pode ser ajustado na gestão da empresa.</p>
                {businesses.data && <div className="table-wrapper" style={{ margin: 'var(--space-4) 0' }}><table className="data-table"><thead><tr><th>Empresa</th><th>Responsável</th><th>Próxima cobrança</th><th>Estado</th><th></th></tr></thead><tbody>
                    {businesses.data.map(company => {
                        const due = dateInput(company.billingDueDate)
                        const today = new Date().toISOString().slice(0, 10)
                        return <tr key={company.id}>
                            <td>{company.name}</td>
                            <td>{accounts.data?.find(account => account.id === company.ownerUserId)?.fullName ?? '—'}</td>
                            <td>{due ? new Date(`${due}T00:00:00`).toLocaleDateString('pt-PT') : '—'}</td>
                            <td>{!company.isActive ? 'Inativa' : due && due < today ? 'Em atraso' : due === today ? 'Vence hoje' : 'Por cobrar'}</td>
                            <td><button className="btn btn-secondary" type="button" onClick={() => {
                                setBillingCompanyId(company.id)
                                setBillingPlan(company.billingPlan ?? 'monthly')
                                setBillingDueDate(due)
                            }}>Abrir cobrança</button></td>
                        </tr>
                    })}
                    {businesses.data.length === 0 && <tr><td colSpan={5} className="text-muted">Ainda não existem empresas.</td></tr>}
                </tbody></table></div>}
                <label className="form-group" style={{ maxWidth: 520 }}>Empresa
                    <select className="form-input" value={billingCompanyId} onChange={event => {
                        const id = event.target.value
                        setBillingCompanyId(id)
                        const company = businesses.data?.find(item => item.id === id)
                        setBillingPlan(company?.billingPlan ?? 'monthly')
                        setBillingDueDate(dateInput(company?.billingDueDate))
                    }}><option value="">Selecionar empresa</option>{businesses.data?.map(company => <option key={company.id} value={company.id}>{company.name}</option>)}</select>
                </label>
                {billingCompanyId && <>
                    {billing.error && <div className="alert alert-error">Não foi possível carregar o histórico de pagamentos.</div>}
                    <div style={{ display: 'grid', gap: 'var(--space-4)', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', alignItems: 'end', marginTop: 'var(--space-4)' }}>
                        <label className="form-group">Periodicidade
                            <select className="form-input" value={billingPlan} onChange={event => setBillingPlan(event.target.value as BillingInfo['plan'])}>{Object.entries(billingPlans).map(([key, plan]) => <option key={key} value={key}>{plan.label} · € {plan.monthlyPrice.toFixed(2)}/mês</option>)}</select>
                        </label>
                        <label className="form-group">Próximo dia de cobrança<input className="form-input" type="date" required value={billingDueDate} onChange={event => setBillingDueDate(event.target.value)} /></label>
                        <button className="btn btn-primary" type="button" disabled={!billingDueDate || saveBilling.isPending} onClick={() => saveBilling.mutate()}>Guardar cobrança</button>
                    </div>
                    <div className="admin-summary-grid" style={{ margin: 'var(--space-4) 0' }}>
                        <div className="admin-summary-card"><span>Próximo vencimento</span><strong>{billingDueDate ? new Date(`${billingDueDate}T00:00:00`).toLocaleDateString('pt-PT') : '—'}</strong><small>{billing.data?.plan ? billingPlans[billing.data.plan].label : billingPlans[billingPlan].label}</small></div>
                        <div className="admin-summary-card"><span>Total recebido</span><strong>€ {(billing.data?.payments.reduce((sum, payment) => sum + payment.amount, 0) ?? 0).toFixed(2)}</strong><small>{billing.data?.payments.length ?? 0} pagamento(s) registado(s)</small></div>
                        <div className="admin-summary-card"><span>Situação</span><strong>{billingDueDate && billingDueDate < new Date().toISOString().slice(0, 10) ? 'Em atraso' : 'Por cobrar'}</strong><small>{businesses.data?.find(item => item.id === billingCompanyId)?.isActive ? 'Empresa ativa' : 'Empresa inativa'}</small></div>
                    </div>
                    <form onSubmit={event => { event.preventDefault(); recordPayment.mutate() }} style={{ display: 'grid', gap: 'var(--space-3)', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', alignItems: 'end', margin: 'var(--space-4) 0' }}>
                        <label className="form-group">Data do pagamento<input className="form-input" type="date" required value={paymentDate} onChange={event => setPaymentDate(event.target.value)} /></label>
                        <label className="form-group">Valor recebido (€)<input className="form-input" type="number" min="0.01" step="0.01" required value={paymentAmount} onChange={event => setPaymentAmount(event.target.value)} /></label>
                        <label className="form-group">Referência / nota<input className="form-input" maxLength={255} value={paymentReference} onChange={event => setPaymentReference(event.target.value)} /></label>
                        <button className="btn btn-secondary" type="submit" disabled={recordPayment.isPending}>Registar pagamento</button>
                    </form>
                    <div className="table-wrapper"><table className="data-table"><thead><tr><th>Data recebida</th><th>Valor</th><th>Referência</th></tr></thead><tbody>
                        {billing.data?.payments.map(payment => <tr key={payment.id}><td>{new Date(payment.paidAt).toLocaleDateString('pt-PT')}</td><td>€ {payment.amount.toFixed(2)}</td><td>{payment.reference || '—'}</td></tr>)}
                        {billing.data?.payments.length === 0 && <tr><td colSpan={3} className="text-muted">Ainda não há pagamentos registados.</td></tr>}
                    </tbody></table></div>
                </>}
            </section>

            <div hidden={activeAdminTab !== 'management'}>

            <section style={{ marginBottom: 'var(--space-8)' }}>
                <div className="admin-section-heading"><div><span className="admin-eyebrow">Gestão de utilizadores</span><h2>Contas</h2></div><span className="admin-editing-badge">{accounts.data?.length ?? 0} contas</span></div>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 'var(--space-3)', marginBottom: 'var(--space-4)' }}>
                    <label className="form-group">Pesquisar
                        <input className="form-input" placeholder="Nome ou email" value={accountSearch} onChange={event => setAccountSearch(event.target.value)} />
                    </label>
                    <label className="form-group">Estado
                        <select className="form-input" value={accountStatusFilter} onChange={event => setAccountStatusFilter(event.target.value)}><option value="all">Todos</option><option value="active">Ativas</option><option value="inactive">Bloqueadas</option></select>
                    </label>
                    <label className="form-group">Empresa
                        <select className="form-input" value={accountBusinessFilter} onChange={event => setAccountBusinessFilter(event.target.value)}><option value="all">Todas</option><option value="none">Sem empresa</option>{businesses.data?.map(company => <option key={company.id} value={company.id}>{company.name}</option>)}</select>
                    </label>
                </div>
                {accounts.isPending && <p>Loading accounts...</p>}
                {accounts.error && (
                    <div className="alert alert-error">
                        {getApiErrorMessage(accounts.error, 'Could not load accounts.')}
                        {' '}<button className="btn btn-secondary" type="button" onClick={() => void accounts.refetch()}>Retry</button>
                    </div>
                )}
                {accounts.data && (
                    <div style={{ overflowX: 'auto' }}>
                        <table className="data-table">
                            <thead><tr><th>Nome / Email</th><th>Estado</th><th>Autenticação</th><th>Empresas associadas</th><th>Ações</th></tr></thead>
                            <tbody>
                                {filteredAccounts.map((account) => (
                                    <tr key={account.id}>
                                        <td>{account.fullName}<br /><small>{account.email}</small></td>
                                        <td>{account.isActive ? 'Ativa' : 'Bloqueada'}{account.isPlatformAdmin ? ' · Admin' : ''}</td>
                                        <td>{account.useAuthenticator ? 'Required' : 'Off'}</td>
                                        <td>
                                            {account.businessAccesses.length === 0 && !account.isPlatformAdmin && <span className="badge badge-pending">Sem empresa associada</span>}
                                            {account.businessAccesses.map((access) => (
                                                <div key={`${access.businessTypeSlug}-${access.businessEntityId ?? 'all'}`} style={{ marginBottom: 4 }}>
                                                    {businesses.data?.find(company => company.id === access.businessEntityId)?.name ?? access.businessTypeName} · {access.role}
                                                </div>
                                            ))}
                                        </td>
                                        <td style={{ whiteSpace: 'nowrap' }}>
                                            <button className="btn btn-secondary" onClick={() => beginEdit(account)}>Edit</button>{' '}
                                            <button
                                                className="btn btn-secondary"
                                                disabled={account.id === user?.id || setAccountStatus.isPending}
                                                onClick={() => {
                                                    const isActive = !account.isActive
                                                    if (window.confirm(isActive
                                                        ? `Restore ${account.email}? This will cancel its pending deletion.`
                                                        : `Block access for ${account.email}? The account and business data will be preserved.`))
                                                        setAccountStatus.mutate({ account, isActive })
                                                }}
                                            >
                                                {account.isActive ? 'Bloquear acesso' : account.deletionScheduledAt ? 'Restore / cancel deletion' : 'Restaurar acesso'}
                                            </button>{' '}
                                            <button className="btn btn-secondary" disabled={account.id === user?.id || deleteAccount.isPending} onClick={() => {
                                                if (window.confirm(`Deactivate ${account.email} now? The account will be permanently deleted after 14 days. Its companies and business data will be preserved.`))
                                                    deleteAccount.mutate(account.id)
                                            }}>Delete</button>
                                            {account.deletionScheduledAt && (
                                                <div style={{ marginTop: 6, color: 'var(--color-warning, #b45309)' }}>
                                                    Deletion scheduled for {new Date(account.deletionScheduledAt).toLocaleString()}
                                                </div>
                                            )}
                                        </td>
                                    </tr>
                                ))}
                                {filteredAccounts.length === 0 && <tr><td colSpan={5} className="text-muted">Nenhuma conta corresponde aos filtros.</td></tr>}
                            </tbody>
                        </table>
                    </div>
                )}
            </section>

            <section className="surface-card" style={{ padding: 'var(--space-6)', marginBottom: 'var(--space-8)' }}>
                <div className="admin-section-heading"><div><span className="admin-eyebrow">Organização</span><h2>Empresas e modelos de negócio</h2><p>O modelo é atribuído à empresa. As pessoas associadas herdam o acesso.</p></div><span className="admin-editing-badge">{businesses.data?.length ?? 0} empresas</span></div>
                <form onSubmit={event => { event.preventDefault(); saveCompany.mutate() }} style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 'var(--space-3)', marginBottom: 'var(--space-6)' }}>
                    <label className="form-group">Modelo de negócio da empresa<select className="form-input" required disabled={Boolean(editingCompanyId)} value={companyForm.businessTypeSlug} onChange={event => setCompanyForm({ ...companyForm, businessTypeSlug: event.target.value as CompanyForm['businessTypeSlug'] })}>{businessTypes.data?.filter(type => type.isActive && [...BPR_SLUGS, 'mercearia', 'frutaria'].includes(type.slug)).map(type => <option key={type.id} value={type.slug}>{type.name}</option>)}</select></label>
                    <label className="form-group">Nome<input className="form-input" required value={companyForm.name} onChange={event => {
                        const name = event.target.value
                        setCompanyForm(current => ({ ...current, name, ...(!editingCompanyId && !current.slug ? { slug: name.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') } : {}) }))
                    }} /></label>
                    <label className="form-group">Slug<input className="form-input" required value={companyForm.slug} onChange={event => setCompanyForm({ ...companyForm, slug: event.target.value.toLowerCase() })} /></label>
                    <label className="form-group">Responsável<select className="form-input" required value={companyForm.ownerUserId} onChange={event => setCompanyForm({ ...companyForm, ownerUserId: event.target.value })}><option value="">Selecionar utilizador</option>{accounts.data?.filter(account => account.isActive).map(account => <option key={account.id} value={account.id}>{account.fullName} · {account.email}</option>)}</select></label>
                    <label className="form-group">Email<input className="form-input" type="email" value={companyForm.email} onChange={event => setCompanyForm({ ...companyForm, email: event.target.value })} /></label>
                    <label className="form-group">Telefone<input className="form-input" value={companyForm.phone} onChange={event => setCompanyForm({ ...companyForm, phone: event.target.value })} /></label>
                    <label className="form-group">Morada<input className="form-input" value={companyForm.addressStreet} onChange={event => setCompanyForm({ ...companyForm, addressStreet: event.target.value })} /></label>
                    <label className="form-group">Cidade<input className="form-input" value={companyForm.addressCity} onChange={event => setCompanyForm({ ...companyForm, addressCity: event.target.value })} /></label>
                    <label className="form-group">Código postal<input className="form-input" value={companyForm.addressZip} onChange={event => setCompanyForm({ ...companyForm, addressZip: event.target.value })} /></label>
                    <label className="form-group">País<input className="form-input" value={companyForm.addressCountry} onChange={event => setCompanyForm({ ...companyForm, addressCountry: event.target.value })} /></label>
                    <label className="form-group">Descrição<input className="form-input" value={companyForm.description} onChange={event => setCompanyForm({ ...companyForm, description: event.target.value })} /></label>
                    <label className="form-group">Dia de cobrança<input className="form-input" type="date" required value={companyForm.billingDueDate} onChange={event => setCompanyForm({ ...companyForm, billingDueDate: event.target.value })} /></label>
                    {editingCompanyId && <label className="form-group">Estado<select className="form-input" value={companyForm.isActive ? 'active' : 'inactive'} onChange={event => setCompanyForm({ ...companyForm, isActive: event.target.value === 'active' })}><option value="active">Ativa</option><option value="inactive">Inativa</option></select></label>}
                    <div style={{ display: 'flex', alignItems: 'end', gap: 'var(--space-2)' }}><button className="btn btn-primary" type="submit" disabled={saveCompany.isPending || !companyForm.ownerUserId}>{saveCompany.isPending ? 'A guardar…' : editingCompanyId ? 'Guardar empresa' : 'Criar empresa'}</button>{editingCompanyId && <button className="btn btn-secondary" type="button" onClick={() => { setEditingCompanyId(null); setCompanyForm(emptyCompany) }}>Cancelar</button>}</div>
                </form>
                {businesses.error && <div className="alert alert-error">Não foi possível carregar as empresas.</div>}
                {businesses.data && <div className="table-wrapper"><table className="data-table"><thead><tr><th>Empresa</th><th>Responsável</th><th>Dia de cobrança</th><th>Pessoas associadas</th><th>Ações</th></tr></thead><tbody>
                    {businesses.data.map(company => {
                        const members = accounts.data?.flatMap(account => account.businessAccesses
                            .filter(access => access.businessTypeSlug === company.businessTypeSlug && access.businessEntityId === company.id)
                            .map(access => ({ account, role: access.role.toLowerCase() }))) ?? []
                        const hasOtherPeople = members.some(member => member.account.id !== company.ownerUserId)
                        return <tr key={company.id}>
                            <td><strong>{company.name}</strong><br/><small>{businessTypes.data?.find(type => type.slug === company.businessTypeSlug)?.name ?? company.businessTypeSlug} · {company.slug}</small></td>
                            <td>{accounts.data?.find(account => account.id === company.ownerUserId)?.fullName ?? '—'}</td>
                            <td>{company.billingDueDate ? new Date(company.billingDueDate).toLocaleDateString('pt-PT') : '—'}</td>
                            <td>
                                {members.map(({ account, role }) => <div key={account.id} style={{ display: 'flex', gap: 'var(--space-2)', alignItems: 'center', marginBottom: 6 }}>
                                    <span>{account.fullName} · {account.email}</span>
                                    <select className="form-input" aria-label={`Função de ${account.fullName} em ${company.name}`} value={role === 'owner' ? 2 : 3}
                                        disabled={linkCompanyMember.isPending || account.id === company.ownerUserId}
                                        onChange={event => linkCompanyMember.mutate({ accountId: account.id, companyId: company.id, role: Number(event.target.value), slug: company.businessTypeSlug })}>
                                        <option value={2}>Responsável</option><option value={3}>Colaborador</option>
                                    </select>
                                    <button className="btn btn-secondary" type="button" disabled={revokeAccess.isPending || account.id === company.ownerUserId}
                                        onClick={() => revokeAccess.mutate({ accountId: account.id, slug: company.businessTypeSlug, entityId: company.id })}>Remover</button>
                                </div>)}
                                {members.length === 0 && <span className="text-muted">Sem pessoas associadas</span>}
                                <div style={{ display: 'flex', gap: 'var(--space-2)', marginTop: 'var(--space-2)' }}>
                                    <select className="form-input" aria-label={`Adicionar pessoa a ${company.name}`} value={selectedBusinessIdForCompany[company.id] ?? ''}
                                        onChange={event => setSelectedBusinessIdForCompany({ ...selectedBusinessIdForCompany, [company.id]: event.target.value })}>
                                        <option value="">Adicionar pessoa...</option>
                                        {accounts.data?.filter(account => account.isActive && !members.some(member => member.account.id === account.id)).map(account =>
                                            <option key={account.id} value={account.id}>{account.fullName} · {account.email}</option>)}
                                    </select>
                                    <button className="btn btn-secondary" type="button" disabled={!selectedBusinessIdForCompany[company.id] || linkCompanyMember.isPending}
                                        onClick={() => linkCompanyMember.mutate({ accountId: selectedBusinessIdForCompany[company.id], companyId: company.id, role: 3, slug: company.businessTypeSlug })}>Adicionar pessoa à empresa</button>
                                </div>
                            </td>
                            <td style={{ whiteSpace: 'nowrap' }}><button className="btn btn-secondary" type="button" onClick={() => {
                                setEditingCompanyId(company.id)
                                setCompanyForm({ ...emptyCompany, ...company, ownerUserId: company.ownerUserId, description: company.description ?? '', phone: company.phone ?? '', email: company.email ?? '', addressStreet: company.addressStreet ?? '', addressCity: company.addressCity ?? '', addressZip: company.addressZip ?? '', addressCountry: company.addressCountry ?? 'Portugal', billingDueDate: dateInput(company.billingDueDate) || emptyCompany.billingDueDate })
                            }}>Editar</button>{' '}<button className="btn btn-secondary" type="button" disabled={setCompanyStatus.isPending} onClick={() => setCompanyStatus.mutate({ companyId: company.id, isActive: company.deletionScheduledAt ? true : !company.isActive, slug: company.businessTypeSlug })}>{company.deletionScheduledAt ? 'Cancelar exclusão' : company.isActive ? 'Desativar' : 'Ativar'}</button>{' '}<button className="btn btn-secondary" type="button" disabled={hasOtherPeople || !accounts.data || deleteCompany.isPending || Boolean(company.deletionScheduledAt)} title={hasOtherPeople ? 'Remova os colaboradores associados antes de excluir.' : undefined} onClick={() => {
                                if (window.confirm(`Agendar a exclusão de ${company.name}? A empresa e os seus dados serão removidos em 14 dias. Pode reativá-la antes dessa data para cancelar.`)) deleteCompany.mutate({ companyId: company.id, slug: company.businessTypeSlug })
                            }}>{company.deletionScheduledAt ? `Exclusão em ${new Date(company.deletionScheduledAt).toLocaleDateString()}` : 'Excluir'}</button></td>
                        </tr>
                    })}
                </tbody></table></div>}
            </section>
            </div>
        </main>
    )
}
