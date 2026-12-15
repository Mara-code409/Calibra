import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth'
import { api, roleLabel, type PendingResults } from '../api'

// E02 - Pagina principală, conținut diferit în funcție de rol
export default function DashboardPage() {
  const { user } = useAuth()
  if (!user) return null
  const firstName = user.fullName.split(' ')[0]

  return (
    <div>
      <div className="page-head">
        <h1>Bună, {firstName}!</h1>
        <p className="muted">
          Ești conectat ca <strong>{roleLabel[user.role]}</strong>
          {user.teams.length > 0 && <> în echipa {user.teams.map(t => t.name).join(', ')}</>}.
        </p>
      </div>

      {user.role === 'MEMBER' && (
        <div className="grid">
          <Tile icon="🎯" title="Sprinturi" text="Vezi întrebările echipei și estimează probabilitatea de acceptare." to="/sprint" />
          <Tile icon="📈" title="Profilul meu" text="Scorul Brier, punctele adunate și insignele tale." />
        </div>
      )}
      {user.role === 'SCRUM_MASTER' && <PendingResultsNotice />}
      {user.role === 'SCRUM_MASTER' && (
        <div className="grid">
          <Tile icon="🗓️" title="Creează sprint" text="Stabilește intervalul și pregătește întrebările pentru echipă." to="/planificare" />
          <Tile icon="🎯" title="Sprinturi" text="Administrează întrebările sprinturilor echipei." to="/sprint" />
          <Tile icon="✅" title="Confirmare rezultate" text="La final marchezi ce s-a livrat conform criteriului." to="/rezultate" />
        </div>
      )}
      {user.role === 'ADMIN' && <AdminHome />}
    </div>
  )
}

// Notificarea de la încheierea sprintului (SA6): apare cât timp există rezultate neconfirmate.
function PendingResultsNotice() {
  const [pending, setPending] = useState<PendingResults[]>([])
  useEffect(() => {
    let active = true
    api.pendingResults().then(value => { if (active) setPending(value) }).catch(() => { /* notificarea e opțională */ })
    return () => { active = false }
  }, [])
  if (pending.length === 0) return null
  const unresolved = pending.reduce((sum, item) => sum + item.unresolved, 0)
  return (
    <p className="alert ok" role="status">
      {pending.length === 1 ? `Sprintul „${pending[0].sprintName}” s-a încheiat` : `${pending.length} sprinturi s-au încheiat`}
      {' '}și {unresolved} {unresolved === 1 ? 'sarcină așteaptă' : 'sarcini așteaptă'} confirmarea rezultatului.{' '}
      <Link to="/rezultate">Confirmă acum</Link>
    </p>
  )
}

function AdminHome() {
  return (
    <div className="grid">
      <Tile icon="👥" title="Conturi" text="Creezi conturi, schimbi roluri, dezactivezi accesul." to="/admin?tab=users" />
      <Tile icon="🧩" title="Echipe" text="Creezi echipe și le aloci membrii și Scrum Masterul." to="/admin?tab=teams" />
      <Tile icon="📜" title="Jurnal de audit" text="Vezi cine a făcut ce modificare și când." to="/admin?tab=audit" />
      <Tile icon="⚖️" title="Contestații" text="Admiți sau respingi motivat contestațiile rezultatelor." to="/contestatii" />
    </div>
  )
}

function Tile({ icon, title, text, to }: { icon: string; title: string; text: string; to?: string }) {
  const body = (
    <>
      <div className="icon">{icon}</div>
      <h3>{title}</h3>
      <p className="muted">{text}</p>
      {to ? <span className="btn primary">Deschide</span> : <span className="badge">în lucru</span>}
    </>
  )
  return to ? (
    <Link className="card tile" to={to}>{body}</Link>
  ) : (
    <div className="card tile">{body}</div>
  )
}
