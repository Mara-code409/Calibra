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
