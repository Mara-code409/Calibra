import { Link } from 'react-router-dom'

export default function ForbiddenPage() {
  return (
    <div className="page-head">
      <h1>Acces interzis</h1>
      <p className="muted">Rolul tău nu are acces la această pagină.</p>
      <Link className="btn" to="/">Înapoi acasă</Link>
    </div>
  )
}
