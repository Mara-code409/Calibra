import { useState } from 'react'

interface Props {
  initial: number
  busy: boolean
  onClose: () => void
  onSave: (probability: number) => void
}

/** E04: estimarea procentuală (0–100), cu slider și câmp numeric sincronizate. */
export default function PredictionForm({ initial, busy, onClose, onSave }: Props) {
  const [value, setValue] = useState(String(initial))
  const probability = Number(value)
  const valid = value.trim() !== '' && Number.isInteger(probability) && probability >= 0 && probability <= 100

  return <form className="sprint-form" onSubmit={event => {
    event.preventDefault()
    if (valid) onSave(probability)
  }}>
    <h3>Va fi acceptată sarcina până la finalul sprintului?</h3>
    <label>Probabilitatea de acceptare
      <input type="range" min={0} max={100} step={1} value={valid ? probability : 50}
        onChange={event => setValue(event.target.value)} />
    </label>
    <label>Procent exact (0–100)
      <input className="sprint-probability" type="number" min={0} max={100} step={1} required value={value}
        onChange={event => setValue(event.target.value)} />
    </label>
    <div className="sprint-actions">
      <button className="btn primary" disabled={busy || !valid}>Salvează estimarea</button>
      <button type="button" className="btn" onClick={onClose} disabled={busy}>Înapoi</button>
    </div>
  </form>
}
