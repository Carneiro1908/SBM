// src/core/components/Layout.tsx
// Main app shell: sidebar + top bar wrapper.

import { NavLink, useLocation, useNavigate } from 'react-router-dom'
import { useEffect, useState } from 'react'
import { BUSINESS_TYPES, bprWorkspaceTypeForBusinessSlug, isBprBusinessType, isGroceryBusinessType } from '../businessTypes'
import { useAuthStore } from '../store/authStore'
import { useLogout } from '../hooks/useAuth'
import { useBakeries } from '../../apps/bakery/api/bakeryQueries'
import OfflineSyncStatus from './OfflineSyncStatus'

interface MenuItem {
    id: string
    label: string
    icon: string
    to: string
}

interface LayoutProps {
    children: React.ReactNode
    menuItems: MenuItem[]
    appName: string
    appIcon: string
    adminMode?: boolean
}

export default function Layout({ children, menuItems, appName, appIcon, adminMode = false }: LayoutProps) {
    const user = useAuthStore((s) => s.user)
    const logout = useLogout()
    const location = useLocation()
    const navigate = useNavigate()
    const [isMobileMenuOpen, setIsMobileMenuOpen] = useState(false)
    const hasBprAccess = user?.businessAccesses.some(access => isBprBusinessType(access.businessTypeSlug)) ?? false
    const { data: bprBusinesses } = useBakeries(!adminMode && hasBprAccess)

    const initials = user?.fullName
        .split(' ')
        .map((n) => n[0])
        .join('')
        .toUpperCase()
        .slice(0, 2) ?? 'U'

    const activeSection = adminMode
        ? 'Platform administration'
        : [...menuItems]
            .sort((a, b) => b.to.length - a.to.length)
            .find((item) => location.pathname === item.to || location.pathname.startsWith(`${item.to}/`))
            ?.label ?? appName

    useEffect(() => {
        document.title = activeSection
    }, [activeSection])

    const handleLogout = async () => {
        await logout.mutateAsync()
        navigate('/')
    }

    return (
        <div className="app-layout">
            {isMobileMenuOpen && (
                <button
                    type="button"
                    className="mobile-menu-backdrop"
                    aria-label="Fechar menu de navegação"
                    onClick={() => setIsMobileMenuOpen(false)}
                />
            )}

            {/* Sidebar */}
            <aside className={`sidebar${isMobileMenuOpen ? ' open' : ''}`} id="app-sidebar">
                <div className="sidebar-logo">
                    <span>{appIcon} {appName}</span>
                </div>

                <nav className="sidebar-nav">
                    {adminMode ? (
                        <NavLink to="/admin" className="nav-item" onClick={() => setIsMobileMenuOpen(false)}>
                            <span className="nav-icon">⚙️</span>
                            <span>Platform administration</span>
                        </NavLink>
                    ) : (
                        <>
                    <span className="nav-section-label">Os meus negócios</span>
                    {bprBusinesses?.map((business: any) => {
                        const workspaceType = bprWorkspaceTypeForBusinessSlug(business.businessTypeSlug)
                        const icon = workspaceType === 'restaurant' ? '🍽️' : workspaceType === 'pastry' ? '🎂' : '🥐'
                        return <NavLink
                            key={business.id}
                            id={`nav-business-${business.id}`}
                            to={`/bpr/${workspaceType}/${business.id}`}
                            title={`${business.name} · ${business.businessTypeSlug}`}
                            className={({ isActive }) => `nav-item${isActive ? ' active' : ''}`}
                            onClick={() => setIsMobileMenuOpen(false)}
                        >
                            <span className="nav-icon">{icon}</span>
                            <span>{business.name}</span>
                        </NavLink>
                    })}
                    {BUSINESS_TYPES.filter((businessType) => businessType.slug !== 'bakery' &&
                        businessType.available && user?.businessAccesses.some((access) =>
                            businessType.slug === 'mercearia'
                                ? isGroceryBusinessType(access.businessTypeSlug)
                                : access.businessTypeSlug === businessType.slug
                        )
                    ).map((businessType) => (
                        <NavLink
                            key={businessType.slug}
                            id={`nav-business-${businessType.slug}`}
                            to={`/${businessType.slug}`}
                            title={businessType.name}
                            className={({ isActive }) => `nav-item${isActive ? ' active' : ''}`}
                            onClick={() => setIsMobileMenuOpen(false)}
                        >
                            <span className="nav-icon">{businessType.icon}</span>
                            <span>{businessType.name}</span>
                        </NavLink>
                    ))}

                    <span className="nav-section-label">Navigation</span>
                    {menuItems.map((item) => (
                        <NavLink
                            key={item.id}
                            id={`nav-${item.id}`}
                            to={item.to}
                            className={({ isActive }) => `nav-item${isActive ? ' active' : ''}`}
                            onClick={() => setIsMobileMenuOpen(false)}
                        >
                            <span className="nav-icon">{item.icon}</span>
                            <span>{item.label}</span>
                        </NavLink>
                    ))}
                        </>
                    )}
                </nav>

                {/* User info at bottom */}
                <div style={{ padding: 'var(--space-4)', borderTop: '1px solid var(--surface-border)' }}>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 'var(--space-3)', marginBottom: 'var(--space-3)' }}>
                        <div className="avatar">{initials}</div>
                        <div style={{ overflow: 'hidden' }}>
                            <div style={{ fontSize: 'var(--text-sm)', fontWeight: 600, color: 'var(--color-neutral-100)', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                                {user?.fullName}
                            </div>
                            <div style={{ fontSize: 'var(--text-xs)', color: 'var(--color-neutral-500)', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                                {user?.email}
                            </div>
                        </div>
                    </div>
                    <button
                        id="btn-logout"
                        className="btn btn-secondary w-full"
                        style={{ fontSize: 'var(--text-sm)' }}
                        onClick={handleLogout}
                        disabled={logout.isPending}
                    >
                        Sign Out
                    </button>
                </div>
            </aside>

            {/* Top bar */}
            <header className="topbar" id="app-topbar">
                <button
                    type="button"
                    className="mobile-menu-toggle"
                    aria-label={isMobileMenuOpen ? 'Fechar menu' : 'Abrir menu'}
                    aria-expanded={isMobileMenuOpen}
                    aria-controls="app-sidebar"
                    onClick={() => setIsMobileMenuOpen((isOpen) => !isOpen)}
                >
                    <span aria-hidden="true">{isMobileMenuOpen ? '×' : '☰'}</span>
                </button>
                <div className="topbar-breadcrumb">
                    <strong>SBM</strong> / {activeSection}
                </div>
                <div className="topbar-actions">
                    <OfflineSyncStatus />
                    <div className="avatar" title={user?.fullName}>{initials}</div>
                </div>
            </header>

            {/* Main content */}
            <main className="main-content">
                {children}
            </main>
        </div>
    )
}
