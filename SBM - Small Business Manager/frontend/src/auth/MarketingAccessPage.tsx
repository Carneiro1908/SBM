import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { authApi } from '../core/api/client'
import { useAuthStore } from '../core/store/authStore'

export default function MarketingAccessPage() {
    const setAuth = useAuthStore((state) => state.setAuth)
    const navigate = useNavigate()
    const [error, setError] = useState(false)
    const [missingBakery, setMissingBakery] = useState(false)

    useEffect(() => {
        const params = new URLSearchParams(window.location.hash.slice(1))
        const token = params.get('token')
        window.history.replaceState(null, '', `${window.location.pathname}${window.location.search}`)

        if (!token) {
            if (useAuthStore.getState().isAuthenticated) navigate('/', { replace: true })
            else setError(true)
            return
        }

        let active = true
        authApi.post('/api/auth/marketing-access', { token })
            .then(({ data }) => {
                if (active) {
                    setAuth(data.accessToken, data.user)
                    const bakeryAccess = data.user?.businessAccesses?.find(
                        (access: { businessTypeSlug: string }) => access.businessTypeSlug === 'bakery'
                    )
                    if (bakeryAccess) {
                        navigate(bakeryAccess.businessEntityId
                            ? `/bpr/bakery/${bakeryAccess.businessEntityId}`
                            : '/bpr/bakery', { replace: true })
                    } else {
                        setMissingBakery(true)
                    }
                }
            })
            .catch(() => {
                if (active) {
                    setError(true)
                }
            })

        return () => { active = false }
    }, [navigate, setAuth])

    return (
        <div className="login-page">
            <div className="login-card animate-fade-in" role="status">
                <h1 className="login-title">Small Business Manager</h1>
                {missingBakery
                    ? <p className="alert alert-error">A conta promocional não está associada a uma padaria.</p>
                    : error
                    ? <p className="alert alert-error">Este link de acesso é inválido ou já não está disponível.</p>
                    : <p>A iniciar a sessão de demonstração…</p>}
            </div>
        </div>
    )
}
