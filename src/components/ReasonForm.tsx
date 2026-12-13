import { useState, type FormEvent } from 'react'

interface Props {
  label: string
  submitLabel: string
  busy: boolean
  danger?: boolean
  onSave: (reason: string) => void
  onClose: () => void
}

/** Formular cu un singur câmp obligatoriu, „motiv”: contestație (E08) sau soluționare (E14). */
export default function ReasonForm({ label, submitLabel, busy, danger, onSave, onClose }: Props) {
  const [reason, setReason] = useState('')
  const trimmed = reason.trim()

  function submit(event: FormEvent) {
    event.preventDefault()
    if (trimmed) onSave(trimmed)
  }

  return <form className="sprint-form" onSubmit={submit}>
    <label>{label}
      <textarea value={reason} onChange={event => setReason(event.target.value)} maxLength={1000} rows={3} required />
    </label>
    <div className="sprint-actions">
      <button className={danger ? 'btn danger' : 'btn primary'} type="submit" disabled={busy || !trimmed}>{submitLabel}</button>
      <button className="btn" type="button" onClick={onClose} disabled={busy}>Înapoi</button>
    </div>
  </form>
}
