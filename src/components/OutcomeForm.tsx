import { useState, type FormEvent } from 'react'

interface Props {
  title: string
  busy: boolean
  onSave: (accepted: boolean, reason: string) => void
  onClose: () => void
}

/** E11: Scrum Masterul marchează motivat o sarcină ca Acceptată sau Respinsă. */
export default function OutcomeForm({ title, busy, onSave, onClose }: Props) {
  const [accepted, setAccepted] = useState<boolean | null>(null)
  const [reason, setReason] = useState('')
  const trimmed = reason.trim()
  const valid = accepted !== null && trimmed.length > 0

  function submit(event: FormEvent) {
    event.preventDefault()
    if (valid) onSave(accepted, trimmed)
  }

  return <form className="sprint-form" onSubmit={submit} aria-label={`Confirmă rezultatul pentru ${title}`}>
    <fieldset className="outcome-choice">
      <legend>Rezultatul pe baza criteriului „gata”</legend>
      <label className="choice"><input type="radio" name="accepted" checked={accepted === true}
        onChange={() => setAccepted(true)} /> Acceptată</label>
      <label className="choice"><input type="radio" name="accepted" checked={accepted === false}
        onChange={() => setAccepted(false)} /> Respinsă</label>
    </fieldset>
    <label>Motivul confirmării
      <textarea value={reason} onChange={event => setReason(event.target.value)} maxLength={1000} rows={3} required />
    </label>
    <div className="sprint-actions">
      <button className="btn primary" type="submit" disabled={busy || !valid}>Confirmă rezultatul</button>
      <button className="btn" type="button" onClick={onClose} disabled={busy}>Înapoi</button>
    </div>
  </form>
}
