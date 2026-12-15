import { useEffect, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import {
  api, ApiError, sprintStatusLabel, taskCategories,
  type Assignee, type Question, type QuestionDraft, type SprintDetails,
} from '../api'
import { useAuth } from '../auth'
import OutcomeForm from '../components/OutcomeForm'
import PredictionForm from '../components/PredictionForm'

const dateTime = new Intl.DateTimeFormat('ro-RO', { dateStyle: 'medium', timeStyle: 'short' })

type QuestionAction =
  | { kind: 'new' }
  | { kind: 'edit' | 'delete' | 'cancel' | 'estimate' | 'confirm'; id: string }

export default function SprintDetailsPage() {
  const { id } = useParams()
  return id ? <SprintWorkspace key={id} id={id} /> : null
}

function SprintWorkspace({ id }: { id: string }) {
  const { user } = useAuth()
  const manage = user?.role === 'SCRUM_MASTER'
  const [details, setDetails] = useState<SprintDetails | null>(null)
  const [assignees, setAssignees] = useState<Assignee[] | null>(null)
  const [action, setAction] = useState<QuestionAction | null>(null)
  const [search, setSearch] = useState('')
  const [category, setCategory] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  useEffect(() => {
    let active = true
    api.sprint(id).then(value => { if (active) setDetails(value) })
      .catch((e: Error) => { if (active) setError(e.message) })
    return () => { active = false }
  }, [id])

  const teamId = details?.sprint.teamId
  useEffect(() => {
    if (!manage || !teamId) return
    let active = true
    api.assignees(teamId).then(value => { if (active) setAssignees(value) })
      .catch((e: Error) => { if (active) setError(e.message) })
    return () => { active = false }
  }, [manage, teamId])

  const sprint = details?.sprint
  const boundary = sprint?.status === 'Planning' || sprint?.status === 'Draft' ? sprint.startAt
    : sprint?.status === 'Active' ? sprint.endAt : null
  useEffect(() => {
    if (!boundary) return
    let active = true
    const remaining = new Date(boundary).getTime() - Date.now()
    // O verificare periodică recuperează și tranzițiile după ce revii într-un tab inactiv.
    const timeout = window.setTimeout(() => {
      api.sprint(id).then(value => { if (active) setDetails(value) })
        .catch((e: Error) => { if (active) setError(e.message) })
    }, Math.min(Math.max(remaining + 100, 1000), 30_000))
    return () => { active = false; window.clearTimeout(timeout) }
  }, [boundary, id, details])

  async function mutate(operation: () => Promise<unknown>, message: string) {
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await operation()
      setAction(null)
      setNotice(message)
      setDetails(await api.sprint(id))
    } catch (e) {
      setError((e as Error).message)
      if (e instanceof ApiError && e.status === 409) {
        try {
          setDetails(await api.sprint(id))
        } catch (refreshError) {
          setError(`${e.message} ${(refreshError as Error).message}`)
        }
      }
    } finally {
      setBusy(false)
    }
  }

  if (!details || !sprint) {
    return <div className="sprint-workspace">
      <Link to="/sprint">Înapoi la sprinturi</Link>
      {error ? <p className="alert" role="alert">{error}</p> : <p role="status">Se încarcă sprintul…</p>}
    </div>
  }

  const term = search.trim().toLocaleLowerCase('ro-RO')
  const questions = details.questions.filter(question =>
    (!category || category === question.category) && question.title.toLocaleLowerCase('ro-RO').includes(term),
  )
  const activeQuestion = action && 'id' in action ? questions.find(question => question.id === action.id) : null
  const activeForm = action?.kind === 'new' ? details.canAddQuestion
    : action?.kind === 'estimate' ? activeQuestion?.canEstimate
    : action?.kind === 'cancel' ? activeQuestion?.canCancel
    : action?.kind === 'confirm' ? activeQuestion?.canConfirm
    : activeQuestion?.canEdit

  return (
    <div className="sprint-workspace">
      <Link to="/sprint">Înapoi la sprinturi</Link>
      <header className="sprint-heading">
        <div>
          <h1>{sprint.name}</h1>
          <p>{sprint.teamName} <span className="badge">{sprintStatusLabel[sprint.status]}</span></p>
        </div>
        {!manage && details.questions.some(question => question.outcome) &&
          <Link className="btn primary" to={`/sprint/${id}/feedback`}>Vezi feedbackul meu</Link>}
        {details.canPublish && <button className="btn primary" disabled={busy || Boolean(activeForm)}
          onClick={() => mutate(() => api.publishSprint(id), 'Sprintul a fost publicat. Membrii pot estima.')}>
          Publică sprintul
        </button>}
      </header>
      <div className="card sprint-dates">
        <div><strong>Începe</strong><time dateTime={sprint.startAt}>{dateTime.format(new Date(sprint.startAt))}</time></div>
        <div><strong>Se încheie</strong><time dateTime={sprint.endAt}>{dateTime.format(new Date(sprint.endAt))}</time></div>
        {sprint.lockedAt && <div><strong>Estimări blocate</strong>
          <time dateTime={sprint.lockedAt}>{dateTime.format(new Date(sprint.lockedAt))}</time>
        </div>}
      </div>
      {sprint.status === 'Draft' && details.questions.length === 0 &&
        <p className="muted">Adaugă o întrebare pentru a putea publica sprintul.</p>}
      {manage && details.questions.some(question => question.canConfirm) &&
        <p className="alert ok" role="status">
          Sprintul s-a încheiat. Confirmă rezultatul fiecărei sarcini, pe baza criteriului „gata”.
        </p>}
      {error && <p className="alert" role="alert">{error}</p>}
      {notice && <p className="alert ok" role="status">{notice}</p>}

      <section aria-labelledby="questions-heading">
        <header className="sprint-heading">
          <h2 id="questions-heading">{manage ? 'Administrează întrebările' : 'Întrebări de sprint'}</h2>
          {details.canAddQuestion && <button className="btn" disabled={busy} onClick={() => setAction({ kind: 'new' })}>
            Adaugă întrebare
          </button>}
        </header>
        {action?.kind === 'new' && details.canAddQuestion &&
          <QuestionForm assignees={assignees} busy={busy} onClose={() => setAction(null)}
            onSave={input => mutate(() => api.addQuestion(id, input), 'Întrebarea a fost adăugată.')} />}
        {details.questions.length > 0 && <div className="sprint-filters">
          <label>Caută întrebare<input type="search" value={search} onChange={event => setSearch(event.target.value)} /></label>
          <label>Categorie<select value={category} onChange={event => setCategory(event.target.value)}>
            <option value="">Toate</option>
            {taskCategories.map(value => <option key={value}>{value}</option>)}
          </select></label>
        </div>}
        {questions.length === 0 && <p>{details.questions.length > 0
          ? 'Nicio întrebare nu corespunde filtrelor.'
          : 'Sprintul nu are întrebări.'}</p>}
        <ul className="sprint-list">
          {questions.map(question => {
            const selected = activeForm && activeQuestion?.id === question.id ? action?.kind : null
            return (
              <li key={question.id} className="card sprint-question">
                <header className="sprint-heading">
                  <div>
                    <h3>{question.title}</h3>
                    <p className="muted">{question.category} · Responsabil {question.assigneeName}</p>
                  </div>
                  {question.status === 'Cancelled' && <span className="badge">Anulată</span>}
                </header>
                <div className="sprint-criteria"><strong>Criteriu „gata”</strong><p>{question.doneCriteria}</p></div>
                {question.cancelReason && <p><strong>Motivul anulării</strong> {question.cancelReason}</p>}
                {question.outcome && <div className="sprint-outcome">
                  <p>
                    <span className={question.outcome.accepted ? 'badge ok' : 'badge bad'}>
                      {question.outcome.accepted ? 'Acceptată' : 'Respinsă'}
                    </span>
                    {question.outcome.revision > 1 && <span className="badge"> Revizuit (versiunea {question.outcome.revision})</span>}
                  </p>
                  <p><strong>Motiv</strong> {question.outcome.reason}</p>
                  <p className="muted">
                    Marcat de {question.outcome.confirmerName}, {dateTime.format(new Date(question.outcome.confirmedAt))}
                  </p>
                </div>}
                {question.myPrediction && <p>Estimarea mea <strong>{question.myPrediction.probability}%</strong>
                  {question.myPrediction.lockedAt && <span className="muted"> · Blocată</span>}
                </p>}
                {!selected && (
                  <div className="sprint-actions">
                    {question.canEstimate && <button className="btn primary" disabled={busy}
                      onClick={() => setAction({ kind: 'estimate', id: question.id })}>
                      {question.myPrediction ? 'Modifică estimarea' : 'Estimează'}
                    </button>}
                    {question.canEdit && <>
                      <button className="btn" disabled={busy} onClick={() => setAction({ kind: 'edit', id: question.id })}>Editează</button>
                      <button className="btn danger" disabled={busy} onClick={() => setAction({ kind: 'delete', id: question.id })}>Șterge</button>
                    </>}
                    {question.canConfirm && <button className="btn primary" disabled={busy}
                      onClick={() => setAction({ kind: 'confirm', id: question.id })}>Confirmă rezultatul</button>}
                    {question.canCancel && <button className="btn danger" disabled={busy}
                      onClick={() => setAction({ kind: 'cancel', id: question.id })}>Anulează întrebarea</button>}
                  </div>
                )}
                {selected === 'edit' && question.canEdit && <QuestionForm
                  question={question} assignees={assignees} busy={busy} onClose={() => setAction(null)}
                  onSave={input => mutate(() => api.editQuestion(id, question.id, input), 'Întrebarea a fost actualizată.')} />}
                {selected === 'delete' && question.canEdit && <div className="sprint-form">
                  <p>Ștergi întrebarea „{question.title}” din sprint?</p>
                  <div className="sprint-actions">
                    <button className="btn danger" disabled={busy}
                      onClick={() => mutate(() => api.deleteQuestion(id, question.id), 'Întrebarea a fost ștearsă.')}>
                      Confirmă ștergerea
                    </button>
                    <button className="btn" disabled={busy} onClick={() => setAction(null)}>Înapoi</button>
                  </div>
                </div>}
                {selected === 'cancel' && question.canCancel && <CancelForm busy={busy} onClose={() => setAction(null)}
                  onSave={reason => mutate(() => api.cancelQuestion(id, question.id, reason), 'Întrebarea a fost anulată.')} />}
                {selected === 'confirm' && question.canConfirm && <OutcomeForm
                  title={question.title} busy={busy} onClose={() => setAction(null)}
                  onSave={(accepted, reason) => mutate(
                    () => api.confirmOutcome(id, question.id, accepted, reason), 'Rezultatul a fost confirmat.',
                  )} />}
                {selected === 'estimate' && question.canEstimate && <PredictionForm
                  key={question.myPrediction?.version ?? 0}
                  initial={question.myPrediction?.probability ?? 50} busy={busy} onClose={() => setAction(null)}
                  onSave={probability => mutate(
                    () => api.savePrediction(id, question.id, probability, question.myPrediction?.version ?? 0),
                    'Estimarea a fost salvată.',
                  )} />}
              </li>
            )
          })}
        </ul>
      </section>
    </div>
  )
}

function QuestionForm({ question, assignees, busy, onClose, onSave }: {
  question?: Question; assignees: Assignee[] | null; busy: boolean
  onClose: () => void; onSave: (draft: QuestionDraft) => void
}) {
  const [error, setError] = useState('')
  const selectedAssignee = assignees?.find(person => person.id === question?.assigneeId)?.id ?? ''

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const values = new FormData(event.currentTarget)
    const title = String(values.get('title')).trim()
    const doneCriteria = String(values.get('doneCriteria')).trim()
    const assigneeId = String(values.get('assigneeId'))
    const category = values.get('category') as QuestionDraft['category']
    if (!title || !doneCriteria) {
      setError('Completează titlul și criteriul „gata”.')
      return
    }
    setError('')
    onSave({ title, doneCriteria, assigneeId, category })
  }

  return <form className={question ? 'sprint-form' : 'card sprint-form'} onSubmit={submit}>
    {error && <p className="alert" role="alert">{error}</p>}
    <label>Titlul sarcinii<input name="title" defaultValue={question?.title} maxLength={200} required /></label>
    <div className="sprint-fields">
      <label>Categorie<select name="category" defaultValue={question?.category ?? ''} required>
        <option value="">Alege categoria</option>
        {taskCategories.map(category => <option key={category}>{category}</option>)}
      </select></label>
      <label>Responsabil<select key={selectedAssignee} name="assigneeId" defaultValue={selectedAssignee} required>
        <option value="">Alege un membru</option>
        {assignees?.map(person => <option key={person.id} value={person.id}>{person.fullName}</option>)}
      </select></label>
    </div>
    {assignees?.length === 0 && <p className="muted">Echipa nu are membri activi care pot fi desemnați responsabili.</p>}
    <label>Criteriu „gata”<textarea name="doneCriteria" defaultValue={question?.doneCriteria} required rows={3} /></label>
    <div className="sprint-actions">
      <button className="btn primary" type="submit" disabled={busy || !assignees?.length}>
        {question ? 'Salvează modificările' : 'Adaugă întrebarea'}
      </button>
      <button type="button" className="btn" onClick={onClose} disabled={busy}>Înapoi</button>
    </div>
  </form>
}

function CancelForm({ busy, onClose, onSave }: { busy: boolean; onClose: () => void; onSave: (reason: string) => void }) {
  const [reason, setReason] = useState('')
  return <form className="sprint-form" onSubmit={event => {
    event.preventDefault()
    if (reason.trim()) onSave(reason.trim())
  }}>
    <label>Motivul anulării<textarea value={reason} onChange={event => setReason(event.target.value)} required rows={3} /></label>
    <div className="sprint-actions">
      <button className="btn danger" disabled={busy || !reason.trim()}>Confirmă anularea</button>
      <button type="button" className="btn" onClick={onClose} disabled={busy}>Înapoi</button>
    </div>
  </form>
}
