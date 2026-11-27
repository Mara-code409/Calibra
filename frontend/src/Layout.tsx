import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from './auth'
import { roleLabel, type Role } from './api'

interface MenuItem { to: string; label: string; roles: Role[]; ready: boolean }

// Meniul depinde de rol. Intrările marcate ready=false vin în sprinturile următoare
// și apar dezactivate, ca structura aplicației să fie vizibilă de acum.
const menu: MenuItem[] = [
  { to: '/', label: 'Acasă', roles: ['MEMBER', 'SCRUM_MASTER', 'ADMIN'], ready: true },
  { to: '/sprint', label: 'Sprintul curent', roles: ['MEMBER', 'SCRUM_MASTER'], ready: false },
  { to: '/planificare', label: 'Planificare sprint', roles: ['SCRUM_MASTER'], ready: false },
  { to: '/rezultate', label: 'Confirmare rezultate', roles: ['SCRUM_MASTER'], ready: false },
  { to: '/profil', label: 'Profilul meu', roles: ['MEMBER', 'SCRUM_MASTER'], ready: false },
  { to: '/clasament', label: 'Clasament', roles: ['MEMBER', 'SCRUM_MASTER'], ready: false },
  { to: '/admin', label: 'Administrare', roles: ['ADMIN'], ready: true },
]

export default function Layout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  if (!user) return null

  const items = menu.filter(m => m.roles.includes(user.role))

  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">Calibra</div>
        <nav>
          {items.map(m =>
            m.ready ? (
              <NavLink key={m.to} to={m.to} end className={({ isActive }) => (isActive ? 'nav active' : 'nav')}>
                {m.label}
              </NavLink>
            ) : (
              <span key={m.to} className="nav disabled" title="Disponibil în sprinturile următoare">
                {m.label}
              </span>
            ),
          )}
        </nav>
        <div className="sidebar-footer">
          <div className="who">
            <strong>{user.fullName}</strong>
            <span className="muted">{roleLabel[user.role]}</span>
          </div>
          <button
            className="btn ghost"
            onClick={() => {
              logout()
              navigate('/login')
            }}
          >
            Ieșire
          </button>
        </div>
      </aside>
      <main className="content">
        <Outlet />
      </main>
    </div>
  )
}
