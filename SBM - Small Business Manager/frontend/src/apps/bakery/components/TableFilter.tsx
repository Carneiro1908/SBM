type TableFilterProps = { value: string; onChange: (value: string) => void; label?: string }

export default function TableFilter({ value, onChange, label = 'Filtrar tabela' }: TableFilterProps) {
    return <div style={{ marginBottom: 'var(--space-3)', maxWidth: 420 }}>
        <label className="sr-only" htmlFor={`table-filter-${label}`}>{label}</label>
        <input id={`table-filter-${label}`} className="form-input" type="search" placeholder={`🔍 ${label}...`} value={value} onChange={event => onChange(event.target.value)} />
    </div>
}
