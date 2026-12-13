// Client HTTP simplu: atașează tokenul și transformă erorile în mesaje lizibile.

export type Role = 'MEMBER' | 'SCRUM_MASTER' | 'ADMIN'

export interface TeamRef { id: string; name: string }

export interface User {
  id: string
  email: string
  fullName: string
  role: Role
  isActive: boolean
  teams: TeamRef[]
}

export interface LoginResponse { token: string; expiresAt: string; user: User }

export interface TeamMember { userId: string; fullName: string; email: string; role: Role }
export interface Team { id: string; name: string; members: TeamMember[] }

export interface AuditEntry {
  id: number
  actorId: string | null
  objectType: string
  objectId: string
  action: string
  beforeJson: string | null
  afterJson: string | null
  occurredAt: string
}

export const taskCategories = ['Frontend', 'Backend', 'Bug', 'Testare', 'DevOps', 'Altele'] as const
export type TaskCategory = typeof taskCategories[number]
export type SprintStatus = 'Draft' | 'Planning' | 'Active' | 'AwaitingResults' | 'Finalized' | 'Revised'

export interface Sprint {
  id: string
  teamId: string
  teamName: string
  name: string
  startAt: string
  endAt: string
  status: SprintStatus
  lockedAt: string | null
}

export interface Prediction {
  probability: number
  version: number
  lockedAt: string | null
}

export interface QuestionDraft {
  title: string
  category: TaskCategory
  assigneeId: string
  doneCriteria: string
}

export interface Outcome {
  accepted: boolean
  reason: string
  revision: number
  confirmerName: string
  confirmedAt: string
}

export interface Question extends QuestionDraft {
  id: string
  assigneeName: string
  status: 'Active' | 'Cancelled'
  cancelReason: string | null
  canEdit: boolean
  canCancel: boolean
  canEstimate: boolean
  myPrediction: Prediction | null
  canConfirm: boolean
  outcome: Outcome | null
}

export interface PendingResults {
  sprintId: string
  sprintName: string
  teamName: string
  endAt: string
  unresolved: number
  total: number
}

export type AppealStatus = 'Pending' | 'Admitted' | 'Rejected'

export interface AppealSummary {
  id: string
  status: AppealStatus
  reason: string
  reviewReason: string | null
  outcomeRevision: number
  createdAt: string
}

export interface FeedbackItem {
  questionId: string
  title: string
  category: TaskCategory
  assigneeName: string
  ownTask: boolean
  probability: number
  accepted: boolean
  outcomeReason: string
  outcomeRevision: number
  brier: number
  points: number
  canAppeal: boolean
  myAppeal: AppealSummary | null
}

export interface CategoryStat {
  category: TaskCategory
  count: number
  averageBrier: number
  indicative: boolean
  bins: number[]
}

export interface FeedbackSummary {
  count: number
  averageBrier: number | null
  totalPoints: number
  categories: CategoryStat[]
}

export interface SprintFeedback {
  sprint: Sprint
  items: FeedbackItem[]
  pendingResults: number
  sprintSummary: FeedbackSummary
  overall: FeedbackSummary
}

export interface Appeal {
  id: string
  sprintId: string
  sprintName: string
  teamName: string
  questionTitle: string
  category: TaskCategory
  outcomeAccepted: boolean
  outcomeReason: string
  outcomeRevision: number
  confirmerName: string
  authorName: string
  reason: string
  status: AppealStatus
  reviewReason: string | null
  reviewerName: string | null
  createdAt: string
  reviewedAt: string | null
  canReview: boolean
}

export interface SprintDetails { sprint: Sprint; questions: Question[]; canPublish: boolean; canAddQuestion: boolean }
export interface Assignee { id: string; fullName: string }

export const sprintStatusLabel: Record<SprintStatus, string> = {
  Draft: 'Ciornă',
  Planning: 'Planificare',
  Active: 'Activ',
  AwaitingResults: 'Așteaptă rezultate',
  Finalized: 'Finalizat',
  Revised: 'Revizuit',
}

export const appealStatusLabel: Record<AppealStatus, string> = {
  Pending: 'În așteptare',
  Admitted: 'Admisă',
  Rejected: 'Respinsă',
}

export const roleLabel: Record<Role, string> = {
  MEMBER: 'Membru',
  SCRUM_MASTER: 'Scrum Master',
  ADMIN: 'Administrator',
}

const TOKEN_KEY = 'calibra.token'

export const tokenStore = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (t: string) => localStorage.setItem(TOKEN_KEY, t),
  clear: () => localStorage.removeItem(TOKEN_KEY),
}

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

// apelat de AuthContext când serverul spune că tokenul nu mai e valid
let onUnauthorized: (() => void) | null = null
export const setUnauthorizedHandler = (fn: () => void) => { onUnauthorized = fn }

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const headers: Record<string, string> = {}
  const token = tokenStore.get()
  if (token) headers.Authorization = `Bearer ${token}`
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  const res = await fetch(`/api${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (res.status === 401 && token && path !== '/auth/login') onUnauthorized?.()

  if (!res.ok) {
    let message = 'A apărut o eroare. Încearcă din nou.'
    try {
      const p = await res.json()
      if (p?.errors) message = Object.values(p.errors as Record<string, string[]>).flat().join(' ')
      else if (p?.title) message = p.title
    } catch { /* răspuns fără corp */ }
    if (res.status === 403) message = 'Nu ai drepturi pentru această acțiune.'
    throw new ApiError(res.status, message)
  }
  if (res.status === 204) return undefined as T
  return res.json() as Promise<T>
}

export const api = {
  login: (email: string, password: string) =>
    request<LoginResponse>('POST', '/auth/login', { email, password }),
  me: () => request<User>('GET', '/auth/me'),
  myTeams: () => request<TeamRef[]>('GET', '/teams/mine'),

  sprints: () => request<Sprint[]>('GET', '/sprints'),
  sprint: (id: string) => request<SprintDetails>('GET', `/sprints/${id}`),
  createSprint: (input: { teamId: string; name: string; startAt: string; endAt: string }) =>
    request<Sprint>('POST', '/sprints', input),
  publishSprint: (id: string) => request<void>('POST', `/sprints/${id}/publish`),
  assignees: (teamId: string) => request<Assignee[]>('GET', `/sprints/assignees/${teamId}`),
  addQuestion: (sprintId: string, input: QuestionDraft) =>
    request<{ id: string }>('POST', `/sprints/${sprintId}/questions`, input),
  editQuestion: (sprintId: string, id: string, input: QuestionDraft) =>
    request<void>('PUT', `/sprints/${sprintId}/questions/${id}`, input),
  deleteQuestion: (sprintId: string, id: string) =>
    request<void>('DELETE', `/sprints/${sprintId}/questions/${id}`),
  cancelQuestion: (sprintId: string, id: string, reason: string) =>
    request<void>('POST', `/sprints/${sprintId}/questions/${id}/cancel`, { reason }),
  savePrediction: (sprintId: string, questionId: string, probability: number, version: number) =>
    request<Prediction>('PUT', `/sprints/${sprintId}/questions/${questionId}/prediction`, { probability, version }),

  pendingResults: () => request<PendingResults[]>('GET', '/sprints/pending-results'),
  confirmOutcome: (sprintId: string, questionId: string, accepted: boolean, reason: string) =>
    request<void>('POST', `/sprints/${sprintId}/questions/${questionId}/outcome`, { accepted, reason }),
  feedback: (sprintId: string) => request<SprintFeedback>('GET', `/sprints/${sprintId}/feedback`),
  createAppeal: (sprintId: string, questionId: string, reason: string) =>
    request<{ id: string }>('POST', `/sprints/${sprintId}/questions/${questionId}/appeals`, { reason }),
  appeals: (status?: AppealStatus) =>
    request<Appeal[]>('GET', `/admin/appeals${status ? `?status=${status}` : ''}`),
  reviewAppeal: (id: string, admit: boolean, reason: string) =>
    request<void>('POST', `/admin/appeals/${id}/review`, { admit, reason }),

  users: () => request<User[]>('GET', '/admin/users'),
  createUser: (u: { email: string; fullName: string; password: string; role: Role; teamId: string | null }) =>
    request<User>('POST', '/admin/users', u),
  updateUser: (id: string, u: { fullName: string; role: Role }) =>
    request<User>('PUT', `/admin/users/${id}`, u),
  setActive: (id: string, active: boolean) =>
    request<User>('POST', `/admin/users/${id}/${active ? 'activate' : 'deactivate'}`),

  teams: () => request<Team[]>('GET', '/admin/teams'),
  createTeam: (name: string) => request<Team>('POST', '/admin/teams', { name }),
  addMember: (teamId: string, userId: string) =>
    request<void>('POST', `/admin/teams/${teamId}/members`, { userId }),
  removeMember: (teamId: string, userId: string) =>
    request<void>('DELETE', `/admin/teams/${teamId}/members/${userId}`),

  audit: () => request<AuditEntry[]>('GET', '/admin/audit?take=30'),
}
