import { useEffect, useState } from 'react'
import { api, appealStatusLabel, type Appeal, type AppealStatus } from '../api'
import ReasonForm from '../components/ReasonForm'

const dateTime = new Intl.DateTimeFormat('ro-RO', { dateStyle: 'medium', timeStyle: 'short' })

type Review = { id: string; admit: boolean }

// E14: soluționarea contestațiilor de către administrator.
export default function AppealsPage() {
  const [status, setStatus] = useState<AppealStatus | ''>('Pending')
  const [appeals, setAppeals] = useState<Appeal[] | null>(null)
  const [review, setReview] = useState<Review | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  useEffect(() => {
    let active = true
    api.appeals(status || undefined).then(value => { if (active) { setAppeals(value); setError('') } })
      .catch((e: Error) => { if (active) setError(e.message) })
    return () => { active = false }
  }, [status])

  async function submit(appeal: Appeal, admit: boolean, reason: string) {
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await api.reviewAppeal(appeal.id, admit, reason)
      setReview(null)
      setNotice(admit
        ? 'Contestația a fost admisă. Scorurile și punctele au fost recalculate.'
        : 'Contestația a fost respinsă.')
    } catch (e) {
      setError((e as Error).message)
    } finally {
      setBusy(false)
      try { setAppeals(await api.appeals(status || undefined)) } catch { /* lista rămâne cea veche */ }
    }
  }

  return <div className="sprint-workspace">
    <header className="sprint-heading">
      <h1>Contestații</h1>
      <label>Stare
        <select value={status} onChange={event => { setAppeals(null); setReview(null); setStatus(event.target.value as AppealStatus | '') }}>
          <option value="Pending">În așteptare</option>
          <option value="Admitted">Admise</option>
          <option value="Rejected">Respinse</option>
          <option value="">Toate</option>
        </select>
      </label>
    </header>
    <p className="muted">Admiterea răstoarnă rezultatul și recalculează automat scorul Brier și punctele.
      Nu poți soluționa o contestație pentru un rezultat marcat de tine.</p>
    {error && <p className="alert" role="alert">{error}</p>}
    {notice && <p className="alert ok" role="status">{notice}</p>}
    {!appeals && !error && <p role="status">Se încarcă contestațiile…</p>}
    {appeals?.length === 0 && <p className="card">Nu există contestații pentru filtrul ales.</p>}
    <ul className="sprint-list">
      {appeals?.map(appeal => <li key={appeal.id} className="card sprint-question">
        <header className="sprint-heading">
          <div>
            <h3>{appeal.questionTitle}</h3>
            <p className="muted">{appeal.sprintName} · {appeal.teamName} · {appeal.category}</p>
          </div>
          <span className="badge">{appealStatusLabel[appeal.status]}</span>
        </header>
        <p>Rezultat curent (versiunea {appeal.outcomeRevision}):{' '}
          <span className={appeal.outcomeAccepted ? 'badge ok' : 'badge bad'}>
            {appeal.outcomeAccepted ? 'Acceptată' : 'Respinsă'}
          </span> de {appeal.confirmerName}
        </p>
        <p><strong>Motivul rezultatului</strong> {appeal.outcomeReason}</p>
        <div className="sprint-criteria">
          <strong>Contestație de la {appeal.authorName}, {dateTime.format(new Date(appeal.createdAt))}</strong>
          <p>{appeal.reason}</p>
        </div>
        {appeal.reviewReason && <p><strong>Soluționare{appeal.reviewerName ? ` de ${appeal.reviewerName}` : ''}</strong> {appeal.reviewReason}</p>}

        {appeal.status === 'Pending' && !appeal.canReview &&
          <p className="muted">Conflict de interese: nu poți soluționa această contestație.</p>}
        {appeal.canReview && review?.id !== appeal.id && <div className="sprint-actions">
          <button className="btn primary" disabled={busy} onClick={() => setReview({ id: appeal.id, admit: true })}>Admite</button>
          <button className="btn danger" disabled={busy} onClick={() => setReview({ id: appeal.id, admit: false })}>Respinge</button>
        </div>}
        {appeal.canReview && review?.id === appeal.id && <ReasonForm
          label={review.admit ? 'Motivul admiterii' : 'Motivul respingerii'}
          submitLabel={review.admit ? 'Admite contestația' : 'Respinge contestația'}
          danger={!review.admit} busy={busy}
          onSave={reason => submit(appeal, review.admit, reason)} onClose={() => setReview(null)} />}
      </li>)}
    </ul>
  </div>
}
