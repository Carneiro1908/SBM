import { useEffect, useState } from 'react'
import { useFoodBusinessWorkspace } from '../../shared/FoodBusinessWorkspace'
import {
    useBakeryTimezone,
    useUpdateBakeryTimezone
} from '../api/bakeryQueries'
import { bprApi } from '../../../core/api/client'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

const TIMEZONES = [
    ['Europe/Lisbon', 'Portugal continental (Lisboa)'],
    ['Atlantic/Azores', 'Açores'],
    ['Atlantic/Madeira', 'Madeira'],
    ['UTC', 'UTC'],
    ['Europe/London', 'Reino Unido (Londres)'],
    ['Europe/Paris', 'França (Paris)'],
    ['Europe/Madrid', 'Espanha (Madrid)'],
    ['Europe/Berlin', 'Alemanha (Berlim)'],
    ['Europe/Rome', 'Itália (Roma)'],
    ['Europe/Athens', 'Grécia (Atenas)'],
    ['Europe/Istanbul', 'Turquia (Istambul)'],
    ['Europe/Moscow', 'Rússia (Moscovo)'],
    ['Africa/Casablanca', 'Marrocos (Casablanca)'],
    ['Africa/Luanda', 'Angola (Luanda)'],
    ['Africa/Maputo', 'Moçambique (Maputo)'],
    ['Asia/Dubai', 'Emirados Árabes Unidos (Dubai)'],
    ['Asia/Kolkata', 'Índia (Calcutá)'],
    ['Asia/Bangkok', 'Tailândia (Banguecoque)'],
    ['Asia/Singapore', 'Singapura'],
    ['Asia/Shanghai', 'China (Xangai)'],
    ['Asia/Tokyo', 'Japão (Tóquio)'],
    ['Australia/Sydney', 'Austrália (Sydney)'],
    ['Pacific/Auckland', 'Nova Zelândia (Auckland)'],
    ['America/Sao_Paulo', 'Brasil (São Paulo)'],
    ['America/New_York', 'Estados Unidos (Nova Iorque)'],
    ['America/Chicago', 'Estados Unidos (Chicago)'],
    ['America/Denver', 'Estados Unidos (Denver)'],
    ['America/Los_Angeles', 'Estados Unidos (Los Angeles)']
] as const

export default function BakeryNotifications() {
    const workspace = useFoodBusinessWorkspace()
    const isBakery = workspace.workspaceKind === 'bakery'
    const businessId = workspace.id
    const queryClient = useQueryClient()
    const { data: settings, isLoading } = useQuery({
        queryKey: ['bakery', businessId, 'ntfy-settings'],
        queryFn: () => bprApi.get<{ isConfigured: boolean }>(`/api/bpr/${businessId}/notifications/ntfy/settings`).then(r => r.data),
        enabled: !!businessId
    })
    const { data: timezoneSettings, isLoading: isTimezoneLoading } = useBakeryTimezone(businessId)
    const updateTimezone = useUpdateBakeryTimezone(businessId)
    const updateSettings = useMutation({
        mutationFn: (topic: string) => bprApi.put(`/api/bpr/${businessId}/notifications/ntfy/settings`, { topic }),
        onSuccess: () => queryClient.invalidateQueries({ queryKey: ['bakery', businessId, 'ntfy-settings'] })
    })
    const sendTest = useMutation({
        mutationFn: () => bprApi.post(`/api/bpr/${businessId}/notifications/ntfy/test`)
    })
    const [topic, setTopic] = useState('')
    const [feedback, setFeedback] = useState('')
    const [timezoneFeedback, setTimezoneFeedback] = useState('')
    const [timezone, setTimezone] = useState('Europe/Lisbon')

    useEffect(() => {
        if (timezoneSettings?.timezone) setTimezone(timezoneSettings.timezone)
    }, [timezoneSettings])

    const handleSave = async (event: React.FormEvent) => {
        event.preventDefault()
        setFeedback('')
        try {
            await updateSettings.mutateAsync(topic.trim())
            setTopic('')
            setFeedback('Tópico ntfy guardado.')
        } catch (error: any) {
            setFeedback(error.response?.data?.error || error.message || 'Não foi possível guardar o tópico.')
        }
    }

    const handleTest = async () => {
        setFeedback('')
        try {
            await sendTest.mutateAsync()
            setFeedback('ntfy aceitou a notificação de teste.')
        } catch (error: any) {
            setFeedback(error.response?.data?.error || error.message || 'Não foi possível enviar a notificação.')
        }
    }

    const handleTimezoneSave = async (event: React.FormEvent) => {
        event.preventDefault()
        setTimezoneFeedback('')
        try {
            await updateTimezone.mutateAsync(timezone)
            setTimezoneFeedback('Fuso horário guardado.')
        } catch (error: any) {
            setTimezoneFeedback(error.response?.data?.error || error.message || 'Não foi possível guardar o fuso horário.')
        }
    }

    if (isLoading || isTimezoneLoading) return <div className="loading-center"><span className="spinner spinner-lg"></span></div>

    return (
        <div className="page-container animate-fade-in">
            <div className="card-header">
                <div>
                    <h2 className="card-title">Configurações</h2>
                    <p className="text-muted text-sm mt-1">Configure o fuso horário e as notificações da {workspace.name.toLocaleLowerCase()}.</p>
                </div>
            </div>

            <section className="card mb-6">
                <h3 className="card-title">Localização e fuso horário</h3>
                <p className="text-sm text-muted mt-1 mb-4">{isBakery ? 'Os horários de marcações e alertas automáticos seguem este fuso horário.' : 'Os alertas automáticos usam o fuso horário configurado para a loja.'}</p>
                <form onSubmit={handleTimezoneSave} className="form-group">
                    <div className="form-group">
                        <label className="form-label" htmlFor="business-timezone">Localização</label>
                        <select id="business-timezone" className="form-input" value={timezone} onChange={event => setTimezone(event.target.value)}>
                            {!TIMEZONES.some(([id]) => id === timezone) && <option value={timezone}>{timezone}</option>}
                            {TIMEZONES.map(([id, label]) => <option key={id} value={id}>{label}</option>)}
                        </select>
                    </div>
                    <button className="btn btn-primary" type="submit" disabled={updateTimezone.isPending}>
                        {updateTimezone.isPending ? 'A guardar...' : 'Guardar fuso horário'}
                    </button>
                </form>
                {timezoneFeedback && <p className="text-sm mt-3" role="status">{timezoneFeedback}</p>}
            </section>

            <section className="card mb-6">
                <h3 className="card-title">Notificações ntfy</h3>
                <p className="text-sm text-muted mt-1 mb-4">Estado: {settings?.isConfigured ? 'tópico configurado' : 'por configurar'}. Crie/ escolha um tópico na app ntfy e subscreva-o no dispositivo.</p>
                <p className="text-xs text-muted mt-1 mb-3">No ntfy.sh, qualquer pessoa que conheça o tópico pode ler e publicar mensagens. Use um nome difícil de adivinhar.</p>
                <form onSubmit={handleSave} className="form-group">
                    <div className="form-group">
                        <label className="form-label" htmlFor="ntfy-topic">Tópico ntfy da empresa</label>
                        <input id="ntfy-topic" type="text" autoComplete="off" className="form-input" value={topic} onChange={event => setTopic(event.target.value)} placeholder="Ex.: sbm-minha-empresa-7k3m" required />
                    </div>
                    <div style={{ display: 'flex', gap: 'var(--space-3)', flexWrap: 'wrap' }}>
                        <button className="btn btn-primary" type="submit" disabled={!topic.trim() || updateSettings.isPending}>
                            {updateSettings.isPending ? 'A guardar...' : 'Guardar tópico'}
                        </button>
                        <button
                            className="btn btn-secondary"
                            type="button"
                            onClick={handleTest}
                            disabled={!settings?.isConfigured || sendTest.isPending}
                        >
                            {sendTest.isPending ? 'A enviar...' : 'Enviar teste ntfy'}
                        </button>
                    </div>
                </form>
                {feedback && <p className="text-sm mt-3" role="status">{feedback}</p>}
            </section>

            <section className="card">
                <h3 className="card-title mb-3">Alertas automáticos</h3>
                <ul className="text-sm" style={{ paddingLeft: '1.25rem', display: 'grid', gap: 'var(--space-2)' }}>
                    <li>Stock baixo de inventário e insumos (quando a quantidade fica abaixo do mínimo).</li>
                    <li>Produtos marcados como produto do dia/desconto, sinalizados como perto de perecer.</li>
                    {isBakery && <li>Início da produção e {workspace.processCompletionLabel}, conforme cada plano.</li>}
                </ul>
                {isBakery && <p className="text-xs text-muted mt-3">Os alertas de produção usam a hora e a duração da preparação definidas ao agendar cada plano.</p>}
            </section>
        </div>
    )
}
