import { Link } from 'react-router-dom'
import { useAuth } from '../auth'
import { roleLabel } from '../api'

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
          <Tile icon="🎯" title="Sprintul curent" text="Estimezi cât de probabil e ca fiecare task din sprint să fie livrat." />
          <Tile icon="📈" title="Profilul meu" text="Scorul Brier, punctele adunate și insignele tale." />
          <Tile icon="🏆" title="Clasament" text="Poziția ta în echipă, după cât de bine îți calibrezi estimările." />
        </div>
      )}
      {user.role === 'SCRUM_MASTER' && (
        <div className="grid">
          <Tile icon="🗓️" title="Planificare sprint" text="Creezi sprintul și câte o întrebare pentru fiecare task." />
          <Tile icon="✅" title="Confirmare rezultate" text="La final marchezi ce s-a livrat conform criteriului." />
          <Tile icon="⚖️" title="Contestații" text="Analizezi contestațiile trimise de membri." />
        </div>
      )}
      {user.role === 'ADMIN' && <AdminHome />}
    </div>
  )
}

function AdminHome() {
  return (
    <div className="grid">
      <Tile icon="👥" title="Conturi" text="Creezi conturi, schimbi roluri, dezactivezi accesul." to="/admin?tab=users" />
      <Tile icon="🧩" title="Echipe" text="Creezi echipe și le aloci membrii și Scrum Masterul." to="/admin?tab=teams" />
      <Tile icon="📜" title="Jurnal de audit" text="Vezi cine a făcut ce modificare și când." to="/admin?tab=audit" />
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
