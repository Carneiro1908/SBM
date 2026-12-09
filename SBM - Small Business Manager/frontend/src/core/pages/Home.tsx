// src/core/pages/Home.tsx
// Home screen showing the available business types the user can manage.

import { useNavigate } from 'react-router-dom'
import { BUSINESS_TYPES, bprWorkspaceTypeForBusinessSlug, isBprBusinessType, isGroceryBusinessType } from '../businessTypes'
import { FOOD_BUSINESSES } from '../../apps/shared/FoodBusinessWorkspace'
import { useBakeries } from '../../apps/bakery/api/bakeryQueries'
import { useAuthStore } from '../store/authStore'
import { useLogout } from '../hooks/useAuth'

export default function Home() {
    const navigate = useNavigate()
    const user = useAuthStore(s => s.user)
    const logout = useLogout()
    const hasBprAccess = user?.businessAccesses.some(access => isBprBusinessType(access.businessTypeSlug)) ?? false
    const { data: bprBusinesses, isLoading: isLoadingBprBusinesses, isError: isBprBusinessesError } = useBakeries(hasBprAccess)

    const handleSelect = (slug: string, available: boolean) => {
        const selectedAccess = user?.businessAccesses.find(access =>
            slug === 'bakery' ? isBprBusinessType(access.businessTypeSlug)
                : slug === 'mercearia' ? isGroceryBusinessType(access.businessTypeSlug)
                    : access.businessTypeSlug === slug
        )
        const hasAccess = Boolean(selectedAccess)
        if (available && hasAccess) {
            const workspaceType = selectedAccess && isBprBusinessType(selectedAccess.businessTypeSlug)
                ? bprWorkspaceTypeForBusinessSlug(selectedAccess.businessTypeSlug)
                : slug
            navigate(isBprBusinessType(workspaceType) ? `/bpr/${workspaceType}` : `/${slug}`)
        } else if (!hasAccess) {
            alert('Your account does not have access to this business type.')
        } else {
            alert('This business type is coming soon!')
        }
    }

    const handleLogout = async () => {
        await logout.mutateAsync()
    }

    return (
        <div className="business-selector animate-fade-in">
            <div style={{ position: 'absolute', top: 'var(--space-6)', right: 'var(--space-8)', display: 'flex', alignItems: 'center', gap: 'var(--space-4)' }}>
                <div style={{ textAlign: 'right' }}>
                    <div style={{ fontWeight: 600 }}>{user?.fullName}</div>
                    <div style={{ fontSize: 'var(--text-xs)', color: 'var(--color-neutral-400)' }}>{user?.email}</div>
                </div>
                <button className="btn btn-secondary" onClick={handleLogout}>Sign Out</button>
            </div>

            <div style={{ textAlign: 'center', marginBottom: 'var(--space-10)' }}>
                <h1 style={{ fontSize: 'var(--text-4xl)', marginBottom: 'var(--space-2)' }}>Choose your workspace</h1>
                <p className="text-muted">Select the type of business you want to manage today.</p>
            </div>

            <div className="business-grid">
                {bprBusinesses?.map((business: any) => {
                    const workspaceType = bprWorkspaceTypeForBusinessSlug(business.businessTypeSlug)
                    const workspace = FOOD_BUSINESSES[workspaceType]
                    return <div
                        key={business.id}
                        className="business-type-card"
                        style={{ cursor: 'pointer' }}
                        onClick={() => navigate(`/bpr/${workspaceType}/${business.id}`)}
                    >
                        <div className="business-type-icon">{workspace.icon}</div>
                        <div className="business-type-name">{business.name}</div>
                        <div className="business-type-desc">{workspace.name}{business.addressCity ? ` · ${business.addressCity}` : ''}</div>
                    </div>
                })}
                {hasBprAccess && isLoadingBprBusinesses && <p role="status">A carregar padarias, pastelarias e restaurantes…</p>}
                {hasBprAccess && isBprBusinessesError && <p role="alert" className="form-error">Não foi possível carregar os seus negócios. Atualize a página e tente novamente.</p>}
                {hasBprAccess && !isLoadingBprBusinesses && !isBprBusinessesError && !bprBusinesses?.length && <div
                    className="business-type-card"
                    style={{ cursor: 'pointer' }}
                    onClick={() => handleSelect('bakery', true)}
                >
                    <div className="business-type-icon">🍽️</div>
                    <div className="business-type-name">Padarias, Pastelarias e Restaurantes</div>
                    <div className="business-type-desc">Abrir o espaço empresarial BPR</div>
                </div>}
                {BUSINESS_TYPES.filter(bt => bt.slug !== 'bakery').map(bt => {
                    const hasAccess = user?.businessAccesses.some((access) =>
                        bt.slug === 'bakery' ? isBprBusinessType(access.businessTypeSlug)
                            : bt.slug === 'mercearia' ? isGroceryBusinessType(access.businessTypeSlug)
                                : access.businessTypeSlug === bt.slug
                    ) ?? false

                    return (
                        <div
                            key={bt.slug}
                            className="business-type-card"
                            style={{ opacity: bt.available && hasAccess ? 1 : 0.5, cursor: bt.available && hasAccess ? 'pointer' : 'not-allowed' }}
                            onClick={() => handleSelect(bt.slug, bt.available)}
                        >
                            <div className="business-type-icon">{bt.icon}</div>
                            <div className="business-type-name">{bt.name}</div>
                            <div className="business-type-desc">{bt.description}</div>
            {!bt.available && (
                                <div style={{ marginTop: 'var(--space-3)' }}>
                                    <span className="badge badge-pending">Coming soon</span>
                                </div>
                            )}
                            {bt.available && !hasAccess && (
                                <div style={{ marginTop: 'var(--space-3)' }}>
                                    <span className="badge badge-pending">No access</span>
                                </div>
                            )}
                        </div>
                    )
                })}
            </div>
        </div>
    )
}
