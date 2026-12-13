import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { useSearchParams } from 'react-router-dom'
import { api, ApiError, roleLabel, type AuditEntry, type Role, type Team, type User } from '../api'
import { useAuth } from '../auth'

type Tab = 'users' | 'teams' | 'audit'

// E13 - Administrare: conturi, echipe, jurnal de audit
export default function AdminPage() {
  const [params, setParams] = useSearchParams()
  const tab: Tab = (['users', 'teams', 'audit'] as const).find(t => t === params.get('tab')) ?? 'users'
  const setTab = (t: Tab) => setParams({ tab: t }, { replace: true })
  const [users, setUsers] = useState<User[]>([])
  const [teams, setTeams] = useState<Team[]>([])
  const [audit, setAudit] = useState<AuditEntry[]>([])
  const [message, setMessage] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null)

  const reload = useCallback(async () => {
    const [u, t, a] = await Promise.all([api.users(), api.teams(), api.audit()])
    setUsers(u)
    setTeams(t)
    setAudit(a)
  }, [])

  useEffect(() => {
    reload().catch(e => setMessage({ kind: 'err', text: (e as Error).message }))
  }, [reload])

  // rulează o acțiune, afișează rezultatul și reîncarcă datele
  const run = async (action: () => Promise<unknown>, ok: string) => {
    setMessage(null)
    try {
      await action()
      setMessage({ kind: 'ok', text: ok })
      await reload()
      return true
    } catch (e) {
      setMessage({ kind: 'err', text: e instanceof ApiError ? e.message : 'Eroare neașteptată.' })
      return false
    }
  }

  return (
    <div>
      <div className="page-head">
        <h1>Administrare</h1>
        <p className="muted">Conturi, roluri, echipe și jurnalul de audit</p>
      </div>
      <div className="tabs">
        <button className={tab === 'users' ? 'tab active' : 'tab'} onClick={() => setTab('users')}>Conturi</button>
        <button className={tab === 'teams' ? 'tab active' : 'tab'} onClick={() => setTab('teams')}>Echipe</button>
        <button className={tab === 'audit' ? 'tab active' : 'tab'} onClick={() => setTab('audit')}>Jurnal de audit</button>
      </div>

      {message && <div className={message.kind === 'ok' ? 'alert ok' : 'alert'}>{message.text}</div>}

      {tab === 'users' && <UsersTab users={users} teams={teams} run={run} />}
      {tab === 'teams' && <TeamsTab users={users} teams={teams} run={run} />}
      {tab === 'audit' && <AuditTab audit={audit} users={users} teams={teams} />}
    </div>
  )
}

type Run = (action: () => Promise<unknown>, ok: string) => Promise<boolean>

function UsersTab({ users, teams, run }: { users: User[]; teams: Team[]; run: Run }) {
  const { user: me } = useAuth()
  const [form, setForm] = useState({ email: '', fullName: '', password: '', role: 'MEMBER' as Role, teamId: '' })
  const [editing, setEditing] = useState<string | null>(null)
  const [editRole, setEditRole] = useState<Role>('MEMBER')

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    const ok = await run(
      () => api.createUser({ ...form, teamId: form.role === 'ADMIN' || !form.teamId ? null : form.teamId }),
      `Contul ${form.email} a fost creat.`,
    )
    if (ok) setForm({ email: '', fullName: '', password: '', role: 'MEMBER', teamId: '' })
  }

  return (
    <>
      <form className="card form-row" onSubmit={submit}>
        <h3>Cont nou</h3>
        <input placeholder="Nume complet" value={form.fullName} onChange={e => setForm({ ...form, fullName: e.target.value })} required />
        <input placeholder="Email" type="email" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} required />
        <input placeholder="Parolă inițială (min. 8, o cifră, o majusculă)" type="password" value={form.password}
          onChange={e => setForm({ ...form, password: e.target.value })} required minLength={8} />
        <select value={form.role} onChange={e => setForm({ ...form, role: e.target.value as Role })}>
          {(Object.keys(roleLabel) as Role[]).map(r => <option key={r} value={r}>{roleLabel[r]}</option>)}
        </select>
        <select value={form.teamId} onChange={e => setForm({ ...form, teamId: e.target.value })} disabled={form.role === 'ADMIN'}>
          <option value="">Fără echipă</option>
          {teams.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}
        </select>
        <button className="btn primary" type="submit">Creează</button>
      </form>

      <table className="table">
        <thead>
          <tr><th>Nume</th><th>Email</th><th>Rol</th><th>Echipe</th><th>Stare</th><th /></tr>
        </thead>
        <tbody>
          {users.map(u => (
            <tr key={u.id} className={u.isActive ? '' : 'inactive'}>
              <td>{u.fullName}</td>
              <td>{u.email}</td>
              <td>
                {editing === u.id ? (
                  <span className="inline">
                    <select value={editRole} onChange={e => setEditRole(e.target.value as Role)}>
                      {(Object.keys(roleLabel) as Role[]).map(r => <option key={r} value={r}>{roleLabel[r]}</option>)}
                    </select>
                    <button className="btn small" onClick={async () => {
                      if (await run(() => api.updateUser(u.id, { fullName: u.fullName, role: editRole }), 'Rol actualizat.')) setEditing(null)
                    }}>Salvează</button>
                    <button className="btn small ghost" onClick={() => setEditing(null)}>Renunță</button>
                  </span>
                ) : (
                  roleLabel[u.role]
                )}
              </td>
              <td>{u.teams.map(t => t.name).join(', ') || '-'}</td>
              <td>{u.isActive ? 'activ' : 'dezactivat'}</td>
              <td className="actions">
                {editing !== u.id && (
                  <button className="btn small ghost" onClick={() => { setEditing(u.id); setEditRole(u.role) }}>Schimbă rolul</button>
                )}
                {u.id !== me?.id && (
                  u.isActive ? (
                    <button className="btn small danger" onClick={() => {
                      if (confirm(`Dezactivezi contul ${u.email}? Utilizatorul nu se va mai putea autentifica.`))
                        run(() => api.setActive(u.id, false), `Contul ${u.email} a fost dezactivat.`)
                    }}>Dezactivează</button>
                  ) : (
                    <button className="btn small" onClick={() => run(() => api.setActive(u.id, true), `Contul ${u.email} a fost reactivat.`)}>
                      Reactivează
                    </button>
                  )
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  )
}

function TeamsTab({ users, teams, run }: { users: User[]; teams: Team[]; run: Run }) {
  const [name, setName] = useState('')
  const [pick, setPick] = useState<Record<string, string>>({})

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (await run(() => api.createTeam(name), `Echipa ${name} a fost creată.`)) setName('')
  }

  return (
    <>
      <form className="card form-row" onSubmit={submit}>
        <h3>Echipă nouă</h3>
        <input placeholder="Numele echipei" value={name} onChange={e => setName(e.target.value)} required />
        <button className="btn primary" type="submit">Creează</button>
      </form>

      <div className="grid">
        {teams.map(t => {
          const candidates = users.filter(u => u.isActive && u.role !== 'ADMIN' && !t.members.some(m => m.userId === u.id))
          return (
            <div key={t.id} className="card">
              <h3>{t.name}</h3>
              {t.members.length === 0 && <p className="muted">Niciun membru încă.</p>}
              <ul className="members">
                {t.members.map(m => (
                  <li key={m.userId}>
                    <span>{m.fullName} <span className="muted">· {roleLabel[m.role]}</span></span>
                    <button className="btn small ghost" onClick={() => run(() => api.removeMember(t.id, m.userId), `${m.fullName} a fost scos din ${t.name}.`)}>
                      Scoate
                    </button>
                  </li>
                ))}
              </ul>
              {candidates.length > 0 && (
                <div className="inline">
                  <select value={pick[t.id] ?? ''} onChange={e => setPick({ ...pick, [t.id]: e.target.value })}>
                    <option value="">Alege un utilizator</option>
                    {candidates.map(u => <option key={u.id} value={u.id}>{u.fullName}</option>)}
                  </select>
                  <button className="btn small" disabled={!pick[t.id]}
                    onClick={() => run(() => api.addMember(t.id, pick[t.id]), 'Membru adăugat.').then(() => setPick({ ...pick, [t.id]: '' }))}>
                    Adaugă
                  </button>
                </div>
              )}
            </div>
          )
        })}
      </div>
    </>
  )
}

const parse = (json: string | null): Record<string, unknown> => {
  try { return json ? JSON.parse(json) : {} } catch { return {} }
}
const roleName = (r: unknown) => (typeof r === 'string' && r in roleLabel ? roleLabel[r as Role] : String(r ?? ''))

function AuditTab({ audit, users, teams }: { audit: AuditEntry[]; users: User[]; teams: Team[] }) {
  const userName = (id: string | null) => {
    const u = users.find(x => x.id === id)
    return u ? `${u.fullName} (${u.email})` : 'un cont șters'
  }
  const teamName = (id: string) => teams.find(t => t.id === id)?.name ?? 'o echipă ștearsă'

  // transformă un eveniment din jurnal într-o propoziție
  const describe = (a: AuditEntry): { what: string; details: string } => {
    const before = parse(a.beforeJson)
    const after = parse(a.afterJson)
    if (a.objectType === 'USER') {
      const who = userName(a.objectId)
      switch (a.action) {
        case 'CREATE': {
          const team = after.TeamId ? `, echipa ${teamName(String(after.TeamId))}` : ', fără echipă'
          return { what: `a creat contul ${who}`, details: `rol ${roleName(after.Role)}${team}` }
        }
        case 'UPDATE': {
          const changes: string[] = []
          if (before.Role !== after.Role) changes.push(`rol schimbat din ${roleName(before.Role)} în ${roleName(after.Role)}`)
          if (before.FullName !== after.FullName) changes.push(`nume schimbat din ${before.FullName} în ${after.FullName}`)
          return { what: `a modificat contul ${who}`, details: changes.join('; ') }
        }
        case 'DEACTIVATE': return { what: `a dezactivat contul ${who}`, details: '' }
        case 'ACTIVATE': return { what: `a reactivat contul ${who}`, details: '' }
      }
    }
    if (a.objectType === 'TEAM' && a.action === 'CREATE')
      return { what: `a creat echipa ${String(after.Name ?? teamName(a.objectId))}`, details: '' }
    if (a.objectType === 'MEMBERSHIP') {
      const [teamId, userId] = a.objectId.split(':')
      return a.action === 'ADD'
        ? { what: `a adăugat în echipa ${teamName(teamId)}: ${userName(userId)}`, details: '' }
        : { what: `a scos din echipa ${teamName(teamId)}: ${userName(userId)}`, details: '' }
    }
    return { what: `${a.action} ${a.objectType}`, details: a.afterJson ?? '' }
  }

  return (
    <table className="table">
      <thead><tr><th>Când</th><th>Cine</th><th>Ce a făcut</th><th>Detalii</th></tr></thead>
      <tbody>
        {audit.length === 0 && <tr><td colSpan={4} className="muted">Nicio acțiune înregistrată încă.</td></tr>}
        {audit.map(a => {
          const d = describe(a)
          return (
            <tr key={a.id}>
              <td className="nowrap">{new Date(a.occurredAt).toLocaleString('ro-RO')}</td>
              <td className="nowrap">{users.find(u => u.id === a.actorId)?.fullName ?? 'sistemul'}</td>
              <td>{d.what}</td>
              <td className="muted">{d.details}</td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}
