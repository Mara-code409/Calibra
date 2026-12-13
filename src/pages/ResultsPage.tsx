import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, type PendingResults } from '../api'

const dateTime = new Intl.DateTimeFormat('ro-RO', { dateStyle: 'medium', timeStyle: 'short' })

// E11: sprinturile încheiate cu rezultate neconfirmate (notificarea Scrum Masterului).
export default function ResultsPage() {
  const [pending, setPending] = useState<PendingResults[] | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    let active = true
    api.pendingResults().then(value => { if (active) setPending(value) })
      .catch((e: Error) => { if (active) setError(e.message) })
    return () => { active = false }
  }, [])

  return <div className="sprint-workspace">
    <header className="sprint-heading"><h1>Confirmare rezultate</h1></header>
    <p className="muted">La încheierea unui sprint, marchezi motivat fiecare sarcină ca acceptată sau respinsă,
      pe baza criteriului „gata”. Din acel moment membrii văd scorul Brier și punctele.</p>
    {error && <p className="alert" role="alert">{error}</p>}
    {!pending && !error && <p role="status">Se încarcă…</p>}
    {pending?.length === 0 && <p className="card">Nu ai rezultate de confirmat.</p>}
    <ul className="sprint-list">
      {pending?.map(item => <li key={item.sprintId} className="card sprint-list-item">
        <div>
          <h2>{item.sprintName}</h2>
          <p className="muted">{item.teamName} · s-a încheiat {dateTime.format(new Date(item.endAt))}</p>
          <p><strong>{item.unresolved}</strong> din {item.total} sarcini așteaptă confirmarea</p>
        </div>
        <Link className="btn primary" to={`/sprint/${item.sprintId}`}>Confirmă rezultatele</Link>
      </li>)}
    </ul>
  </div>
}
