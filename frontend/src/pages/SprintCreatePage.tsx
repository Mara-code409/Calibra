import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, type TeamRef } from '../api'

export default function SprintCreatePage() {
  const navigate = useNavigate()
  const [teams, setTeams] = useState<TeamRef[] | null>(null)
  const [teamId, setTeamId] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    let active = true
    api.myTeams().then(items => {
      if (!active) return
      setTeams(items)
      if (items.length === 1) setTeamId(items[0].id)
    }).catch((e: Error) => { if (active) setError(e.message) })
    return () => { active = false }
  }, [])

  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const values = new FormData(event.currentTarget)
    const name = String(values.get('name')).trim()
    const start = new Date(String(values.get('start')))
    const end = new Date(String(values.get('end')))
    if (!name || !teamId || !(start.getTime() > Date.now()) || !(end > start)) {
      setError('Completează numele și echipa, apoi alege un început în viitor și o încheiere ulterioară.')
      return
    }

    setError('')
    setBusy(true)
    try {
      const sprint = await api.createSprint({ teamId, name, startAt: start.toISOString(), endAt: end.toISOString() })
      navigate(`/sprint/${sprint.id}`)
    } catch (e) {
      setError((e as Error).message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="sprint-workspace">
      <Link to="/sprint">Înapoi la sprinturi</Link>
      <header className="sprint-heading"><h1>Creează un sprint</h1></header>
      {error && <p className="alert" role="alert">{error}</p>}
      {!teams && !error && <p role="status">Se încarcă echipele…</p>}
      {teams?.length === 0 && <p className="card">Contul tău trebuie să aparțină unei echipe pentru a crea un sprint.</p>}
      {!!teams?.length && (
        <form className="card sprint-form" onSubmit={create}>
          <label>Nume<input name="name" required maxLength={80} /></label>
          <label>Echipă
            <select value={teamId} onChange={event => setTeamId(event.target.value)} required>
              <option value="">Alege echipa</option>
              {teams.map(team => <option value={team.id} key={team.id}>{team.name}</option>)}
            </select>
          </label>
          <div className="sprint-fields">
            <label>Data și ora de început<input type="datetime-local" name="start" required /></label>
            <label>Data și ora de încheiere<input type="datetime-local" name="end" required /></label>
          </div>
          <p className="muted">Orele sunt în fusul orar al dispozitivului tău.</p>
          <div className="sprint-actions">
            <button type="submit" className="btn primary" disabled={busy}>{busy ? 'Se salvează…' : 'Salvează ciorna'}</button>
            <Link to="/sprint" className="btn">Renunță</Link>
          </div>
        </form>
      )}
    </div>
  )
}
