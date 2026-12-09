import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { bprApi } from '../core/api/client'

type NtfySettings = { serverUrl: string; isBillingRecipientConfigured: boolean }

export default function NtfyAdminPanel() {
    const qc = useQueryClient()
    const [serverUrl, setServerUrl] = useState('https://ntfy.sh')
    const [billingTopic, setBillingTopic] = useState('')
    const settings = useQuery({ queryKey: ['admin-ntfy-settings'], queryFn: () => bprApi.get<NtfySettings>('/api/admin/notifications/ntfy/settings').then(r => r.data) })
    useEffect(() => { if (settings.data?.serverUrl) setServerUrl(settings.data.serverUrl) }, [settings.data?.serverUrl])
    const save = useMutation({
        mutationFn: () => bprApi.put('/api/admin/notifications/ntfy/settings', { serverUrl, billingReminderTopic: billingTopic }),
        onSuccess: () => { setBillingTopic(''); qc.invalidateQueries({ queryKey: ['admin-ntfy-settings'] }) }
    })
    return <section className="card mb-6" aria-labelledby="ntfy-admin-title">
        <div className="card-header">
            <div>
                <h2 id="ntfy-admin-title" className="card-title">Configuração global do ntfy</h2>
                <p className="text-muted text-sm mt-1">Defina o servidor e o tópico que recebe lembretes de cobrança.</p>
            </div>
            <span className="text-sm" role="status">{settings.isLoading ? 'A verificar…' : settings.data?.isBillingRecipientConfigured ? 'Tópico de cobrança configurado' : 'Tópico por configurar'}</span>
        </div>
        <form className="form-group mt-4" onSubmit={event => { event.preventDefault(); save.mutate() }}>
            <label className="form-group" htmlFor="ntfy-server-url">Servidor ntfy
                <input id="ntfy-server-url" className="form-input" type="url" value={serverUrl} onChange={event => setServerUrl(event.target.value)} required placeholder="https://ntfy.sh" />
            </label>
            <label className="form-group" htmlFor="ntfy-billing-topic">Tópico para alertas de cobrança
                <input id="ntfy-billing-topic" className="form-input" value={billingTopic} onChange={event => setBillingTopic(event.target.value)} required placeholder="Ex.: sbm-cobrancas-7k3m" />
            </label>
            <p className="text-xs text-muted">No ntfy.sh, os tópicos são públicos. Escolha nomes difíceis de adivinhar e subscreva o tópico na app ntfy.</p>
            {settings.error && <p className="text-sm" role="alert">Não foi possível verificar a configuração do ntfy.</p>}
            {save.error && <p className="text-sm" role="alert">Não foi possível guardar a configuração ntfy.</p>}
            <button type="submit" className="btn btn-primary" disabled={save.isPending || !serverUrl.trim() || !billingTopic.trim()}>{save.isPending ? 'A guardar…' : 'Guardar configuração ntfy'}</button>
        </form>
        <p className="text-sm mt-4">Cada empresa configura o seu tópico em <strong>Configurações → Notificações ntfy</strong>. Os funcionários podem usar tópicos separados.</p>
    </section>
}
