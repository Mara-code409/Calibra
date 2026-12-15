import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import {
  api, appealStatusLabel, type CategoryStat, type FeedbackItem, type FeedbackSummary, type SprintFeedback,
} from '../api'
import ReasonForm from '../components/ReasonForm'
import { binLabels, brierBand, formatBrier, formatPoints } from '../scoring'

// E05 (feedback după sprint) și E08 (depunerea contestației). Datele sunt vizibile doar autorului.
export default function FeedbackPage() {
  const { id } = useParams()
  return id ? <Feedback key={id} id={id} /> : null
}

function Feedback({ id }: { id: string }) {
  const [data, setData] = useState<SprintFeedback | null>(null)
  const [appealing, setAppealing] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  useEffect(() => {
    let active = true
    api.feedback(id).then(value => { if (active) setData(value) })
      .catch((e: Error) => { if (active) setError(e.message) })
    return () => { active = false }
  }, [id])

  async function appeal(questionId: string, reason: string) {
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await api.createAppeal(id, questionId, reason)
      setAppealing(null)
      setNotice('Contestația a fost trimisă administratorului.')
      setData(await api.feedback(id))
    } catch (e) {
      setError((e as Error).message)
    } finally {
      setBusy(false)
    }
  }

  if (!data) {
    return <div className="sprint-workspace">
      <Link to={`/sprint/${id}`}>Înapoi la sprint</Link>
      {error ? <p className="alert" role="alert">{error}</p> : <p role="status">Se încarcă feedbackul…</p>}
    </div>
  }

  return <div className="sprint-workspace">
    <Link to={`/sprint/${id}`}>Înapoi la sprint</Link>
    <header className="sprint-heading">
      <div>
        <h1>Feedback: {data.sprint.name}</h1>
        <p className="muted">{data.sprint.teamName}</p>
      </div>
    </header>
    {error && <p className="alert" role="alert">{error}</p>}
    {notice && <p className="alert ok" role="status">{notice}</p>}
    {data.pendingResults > 0 && <p className="card" role="status">
      Mai așteaptă confirmarea {data.pendingResults} {data.pendingResults === 1 ? 'rezultat' : 'rezultate'}.
      Feedbackul pentru acestea apare imediat după confirmare.
    </p>}

    {data.items.length === 0
      ? <p className="card">Nu ai încă estimări cu rezultat confirmat în acest sprint.</p>
      : <>
        <section aria-labelledby="summary-heading">
          <h2 id="summary-heading">Rezumat</h2>
          <div className="stats">
            <Stat label="Scor Brier mediu în acest sprint" value={formatBrier(data.sprintSummary.averageBrier)} />
            <Stat label="Puncte în acest sprint" value={formatPoints(data.sprintSummary.totalPoints)} />
            <Stat label="Scor Brier mediu, toate sprinturile" value={formatBrier(data.overall.averageBrier)} />
            <Stat label="Puncte totale" value={formatPoints(data.overall.totalPoints)} />
          </div>
          <p className="muted">Scorul Brier este între 0 și 1; cu cât e mai mic, cu atât estimarea a fost mai bună.
            Punctele se acordă doar pentru sarcinile colegilor; pentru sarcinile tale primești doar feedback.</p>
        </section>

        <section aria-labelledby="items-heading">
          <h2 id="items-heading">Estimările tale</h2>
          <ul className="sprint-list">
            {data.items.map(item => <li key={item.questionId} className="card sprint-question">
              <FeedbackCard item={item} busy={busy} appealing={appealing === item.questionId}
                onAppeal={() => setAppealing(item.questionId)} onClose={() => setAppealing(null)}
                onSend={reason => appeal(item.questionId, reason)} />
            </li>)}
          </ul>
        </section>

        <CategorySection title="Erori pe categorii de sarcini" summary={data.overall} />
      </>}
  </div>
}

function Stat({ label, value }: { label: string; value: string }) {
  return <div className="card stat"><div className="value">{value}</div><div className="label">{label}</div></div>
}

function FeedbackCard({ item, busy, appealing, onAppeal, onClose, onSend }: {
  item: FeedbackItem; busy: boolean; appealing: boolean
  onAppeal: () => void; onClose: () => void; onSend: (reason: string) => void
}) {
  const band = brierBand(item.brier)
  return <>
    <header className="sprint-heading">
      <div>
        <h3>{item.title}</h3>
        <p className="muted">{item.category} · Responsabil {item.assigneeName}</p>
      </div>
      <span className={item.accepted ? 'badge ok' : 'badge bad'}>{item.accepted ? 'Acceptată' : 'Respinsă'}</span>
    </header>
    <p>Ai estimat <strong>{item.probability}%</strong> · Scor Brier <strong>{formatBrier(item.brier)}</strong>
      {' '}<span className={`badge tone-${band.tone}`}>{band.label}</span></p>
    <p>{item.ownTask
      ? <>Sarcina ta: primești doar feedback, <strong>0 puncte</strong>.</>
      : <>Puncte: <strong>{formatPoints(item.points)}</strong></>}</p>
    <p><strong>Motivul rezultatului</strong> {item.outcomeReason}
      {item.outcomeRevision > 1 && <span className="badge"> Revizuit (versiunea {item.outcomeRevision})</span>}</p>

    {item.myAppeal && <div className="sprint-outcome">
      <p><strong>Contestația ta</strong> <span className="badge">{appealStatusLabel[item.myAppeal.status]}</span></p>
      <p>{item.myAppeal.reason}</p>
      {item.myAppeal.reviewReason && <p><strong>Răspuns</strong> {item.myAppeal.reviewReason}</p>}
    </div>}
    {item.canAppeal && !appealing && <div className="sprint-actions">
      <button className="btn" onClick={onAppeal} disabled={busy}>Contestă rezultatul</button>
    </div>}
    {item.canAppeal && appealing && <ReasonForm
      label="Motivul contestației" submitLabel="Trimite contestația" busy={busy} onSave={onSend} onClose={onClose} />}
  </>
}

function CategorySection({ title, summary }: { title: string; summary: FeedbackSummary }) {
  if (summary.categories.length === 0) return null
  return <section aria-labelledby="categories-heading">
    <h2 id="categories-heading">{title}</h2>
    <div className="card">
      <table className="table">
        <thead><tr><th>Categorie</th><th>Estimări</th><th>Brier mediu</th><th>Distribuția erorilor</th></tr></thead>
        <tbody>{summary.categories.map(stat => <CategoryRow key={stat.category} stat={stat} />)}</tbody>
      </table>
      <p className="muted">Categoriile marcate „orientativ” au prea puține observații pentru o concluzie statistică.</p>
    </div>
  </section>
}

function CategoryRow({ stat }: { stat: CategoryStat }) {
  const max = Math.max(...stat.bins, 1)
  return <tr>
    <td>{stat.category}{stat.indicative && <> <span className="badge">orientativ</span></>}</td>
    <td>{stat.count}</td>
    <td>{formatBrier(stat.averageBrier)}</td>
    <td>
      <div className="bins" role="img"
        aria-label={stat.bins.map((count, index) => `${binLabels[index]}: ${count}`).join(', ')}>
        {stat.bins.map((count, index) => <span key={index} className="bin" title={`${binLabels[index]}: ${count}`}>
          <span className="bin-bar" style={{ height: `${(count / max) * 100}%` }} />
          <span className="bin-count">{count}</span>
        </span>)}
      </div>
    </td>
  </tr>
}
