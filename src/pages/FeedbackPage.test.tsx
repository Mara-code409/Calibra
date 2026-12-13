import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FeedbackItem, FeedbackSummary, SprintFeedback } from '../api'

vi.mock('../api', async importOriginal => {
  const original = await importOriginal<typeof import('../api')>()
  return { ...original, api: { feedback: vi.fn(), createAppeal: vi.fn() } }
})

import { api } from '../api'
import FeedbackPage from './FeedbackPage'

const item = (overrides: Partial<FeedbackItem>): FeedbackItem => ({
  questionId: 'q1', title: 'Login API', category: 'Backend', assigneeName: 'Ana Pop', ownTask: false,
  probability: 20, accepted: false, outcomeReason: 'Lipsesc testele.', outcomeRevision: 1,
  brier: 0.04, points: 8.4, canAppeal: true, myAppeal: null, ...overrides,
})

const summary = (overrides: Partial<FeedbackSummary> = {}): FeedbackSummary => ({
  count: 2, averageBrier: 0.025, totalPoints: 8.4,
  categories: [{ category: 'Backend', count: 2, averageBrier: 0.025, indicative: true, bins: [2, 0, 0, 0] }],
  ...overrides,
})

const feedback = (items: FeedbackItem[], pendingResults = 0): SprintFeedback => ({
  sprint: {
    id: 's1', teamId: 't1', teamName: 'Phoenix', name: 'Sprint 3', startAt: '2026-12-08T09:00:00Z',
    endAt: '2026-12-09T09:00:00Z', status: 'Finalized', lockedAt: '2026-12-08T09:00:00Z',
  },
  items, pendingResults, sprintSummary: summary(), overall: summary({ totalPoints: 12.5, averageBrier: 0.1 }),
})

function renderPage() {
  render(<MemoryRouter initialEntries={['/sprint/s1/feedback']}>
    <Routes><Route path="/sprint/:id/feedback" element={<FeedbackPage />} /></Routes>
  </MemoryRouter>)
  return userEvent.setup()
}

describe('FeedbackPage (E05 + E08)', () => {
  beforeEach(() => vi.resetAllMocks())

  it('arată punctele pentru sarcinile colegilor și doar feedback pentru cele proprii', async () => {
    vi.mocked(api.feedback).mockResolvedValue(feedback([
      item({ questionId: 'q1', title: 'Sarcina colegului', points: 8.4 }),
      item({ questionId: 'q2', title: 'Sarcina mea', ownTask: true, points: 0, brier: 0.01, accepted: true }),
    ]))
    renderPage()

    const colleague = (await screen.findByRole('heading', { name: 'Sarcina colegului' })).closest('li')!
    expect(within(colleague).getByText('+8,40')).toBeInTheDocument()
    const own = screen.getByRole('heading', { name: 'Sarcina mea' }).closest('li')!
    expect(within(own).getByText('0 puncte')).toBeInTheDocument()
    expect(within(own).getByText(/doar feedback/)).toBeInTheDocument()
  })

  it('marchează „orientativ” categoriile cu puține observații', async () => {
    vi.mocked(api.feedback).mockResolvedValue(feedback([item({})]))
    renderPage()
    const row = (await screen.findByRole('cell', { name: /Backend/ })).closest('tr')!
    expect(within(row).getByText('orientativ')).toBeInTheDocument()
  })

  it('anunță rezultatele încă neconfirmate', async () => {
    vi.mocked(api.feedback).mockResolvedValue(feedback([item({})], 2))
    renderPage()
    expect(await screen.findByText(/Mai așteaptă confirmarea 2 rezultate/)).toBeInTheDocument()
  })

  it('explică lipsa feedbackului când nu există estimări evaluate', async () => {
    vi.mocked(api.feedback).mockResolvedValue(feedback([]))
    renderPage()
    expect(await screen.findByText(/Nu ai încă estimări cu rezultat confirmat/)).toBeInTheDocument()
  })

  it('trimite contestația cu motivul introdus și reîncarcă feedbackul', async () => {
    vi.mocked(api.feedback)
      .mockResolvedValueOnce(feedback([item({})]))
      .mockResolvedValueOnce(feedback([item({
        canAppeal: false,
        myAppeal: { id: 'a1', status: 'Pending', reason: 'Testele există.', reviewReason: null, outcomeRevision: 1, createdAt: '2026-12-10T10:00:00Z' },
      })]))
    vi.mocked(api.createAppeal).mockResolvedValue({ id: 'a1' })
    const user = renderPage()

    await user.click(await screen.findByRole('button', { name: 'Contestă rezultatul' }))
    await user.type(screen.getByLabelText('Motivul contestației'), 'Testele există.')
    await user.click(screen.getByRole('button', { name: 'Trimite contestația' }))

    expect(api.createAppeal).toHaveBeenCalledTimes(1)

    expect(api.createAppeal).toHaveBeenCalledWith('s1', 'q1', 'Testele există.')
    expect(await screen.findByText('Contestația a fost trimisă administratorului.')).toBeInTheDocument()
    expect(screen.getByText('În așteptare')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Contestă rezultatul' })).not.toBeInTheDocument()
  })

  it('afișează eroarea serverului când contestația este refuzată', async () => {
    vi.mocked(api.feedback).mockResolvedValue(feedback([item({})]))
    vi.mocked(api.createAppeal).mockRejectedValue(new Error('Ai contestat deja această versiune a rezultatului.'))
    const user = renderPage()

    await user.click(await screen.findByRole('button', { name: 'Contestă rezultatul' }))
    await user.type(screen.getByLabelText('Motivul contestației'), 'Motiv.')
    await user.click(screen.getByRole('button', { name: 'Trimite contestația' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Ai contestat deja această versiune a rezultatului.')
  })
})
