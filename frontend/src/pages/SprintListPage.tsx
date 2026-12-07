import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, sprintStatusLabel, type Sprint } from '../api'
import { useAuth } from '../auth'

const dateTime = new Intl.DateTimeFormat('ro-RO', { dateStyle: 'medium', timeStyle: 'short' })

export default function SprintListPage() {
  const { user } = useAuth()
  const [sprints, setSprints] = useState<Sprint[] | null>(null)
  const [error, setError] = useState('')
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')

  useEffect(() => {
    let active = true
    const load = () => api.sprints().then(items => {
      if (active) {
        setSprints(items)
        setError('')
      }
    }).catch((e: Error) => { if (active) setError(e.message) })
    void load()
    const interval = window.setInterval(load, 30_000)
    return () => { active = false; window.clearInterval(interval) }
  }, [])

  const term = search.trim().toLocaleLowerCase('ro-RO')
  const matches = sprints?.filter(sprint =>
    (!status || sprint.status === status) &&
    [sprint.name, sprint.teamName].some(value => value.toLocaleLowerCase('ro-RO').includes(term)),
  )

  return (
    <div className="sprint-workspace">
      <header className="sprint-heading">
        <h1>Sprinturile echipei</h1>
        {user?.role === 'SCRUM_MASTER' && <Link className="btn primary" to="/planificare">Creează sprint</Link>}
      </header>
      {error && <p className="alert" role="alert">{error}</p>}
      {!sprints && !error && <p role="status">Se încarcă sprinturile…</p>}
      {sprints?.length === 0 && <p className="card">Nu există sprinturi disponibile pentru echipele tale.</p>}
      {!!sprints?.length && (
        <div className="sprint-filters">
          <label>Caută sprint sau echipă
            <input type="search" value={search} onChange={event => setSearch(event.target.value)} />
          </label>
          <label>Stare
            <select value={status} onChange={event => setStatus(event.target.value)}>
              <option value="">Toate</option>
              {Object.entries(sprintStatusLabel)
                .filter(([value]) => value !== 'Draft' || user?.role === 'SCRUM_MASTER')
                .map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </label>
        </div>
      )}
      {matches?.length === 0 && !!sprints?.length && <p>Niciun sprint nu corespunde filtrelor.</p>}
      <ul className="sprint-list">
        {matches?.map(sprint => (
          <li key={sprint.id} className="card sprint-list-item">
            <div>
              <h2>{sprint.name}</h2>
              <p>{sprint.teamName}</p>
              <p className="muted">
                <time dateTime={sprint.startAt}>{dateTime.format(new Date(sprint.startAt))}</time>
                {' – '}
                <time dateTime={sprint.endAt}>{dateTime.format(new Date(sprint.endAt))}</time>
              </p>
            </div>
            <div className="sprint-actions">
              <span className="badge">{sprintStatusLabel[sprint.status]}</span>
              <Link className="btn" to={`/sprint/${sprint.id}`} aria-label={`Deschide ${sprint.name}`}>Deschide</Link>
            </div>
          </li>
        ))}
      </ul>
    </div>
  )
}
