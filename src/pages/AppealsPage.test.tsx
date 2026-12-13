import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Appeal } from '../api'

vi.mock('../api', async importOriginal => {
  const original = await importOriginal<typeof import('../api')>()
  return { ...original, api: { appeals: vi.fn(), reviewAppeal: vi.fn() } }
})

import { api } from '../api'
import AppealsPage from './AppealsPage'

const appeal = (overrides: Partial<Appeal>): Appeal => ({
  id: 'a1', sprintId: 's1', sprintName: 'Sprint 3', teamName: 'Phoenix', questionTitle: 'Login API',
  category: 'Backend', outcomeAccepted: false, outcomeReason: 'Lipsesc testele.', outcomeRevision: 1,
  confirmerName: 'Radu Ene', authorName: 'Mihai Stan', reason: 'Testele există.', status: 'Pending',
  reviewReason: null, reviewerName: null, createdAt: '2026-12-10T10:00:00Z', reviewedAt: null, canReview: true,
  ...overrides,
})

describe('AppealsPage (E14)', () => {
  beforeEach(() => vi.resetAllMocks())

  it('cere motiv și trimite admiterea', async () => {
    vi.mocked(api.appeals).mockResolvedValueOnce([appeal({})]).mockResolvedValueOnce([])
    vi.mocked(api.reviewAppeal).mockResolvedValue()
    const user = userEvent.setup()
    render(<AppealsPage />)

    await user.click(await screen.findByRole('button', { name: 'Admite' }))
    expect(screen.getByRole('button', { name: 'Admite contestația' })).toBeDisabled()
    await user.type(screen.getByLabelText('Motivul admiterii'), 'Testele au fost găsite.')
    await user.click(screen.getByRole('button', { name: 'Admite contestația' }))

    expect(api.reviewAppeal).toHaveBeenCalledTimes(1)

    expect(api.reviewAppeal).toHaveBeenCalledWith('a1', true, 'Testele au fost găsite.')
    expect(await screen.findByText(/Contestația a fost admisă/)).toBeInTheDocument()
    expect(screen.getByText('Nu există contestații pentru filtrul ales.')).toBeInTheDocument()
  })

  it('trimite respingerea cu motivul ei', async () => {
    vi.mocked(api.appeals).mockResolvedValue([appeal({})])
    vi.mocked(api.reviewAppeal).mockResolvedValue()
    const user = userEvent.setup()
    render(<AppealsPage />)

    await user.click(await screen.findByRole('button', { name: 'Respinge' }))
    await user.type(screen.getByLabelText('Motivul respingerii'), 'Rezultatul este corect.')
    await user.click(screen.getByRole('button', { name: 'Respinge contestația' }))

    expect(api.reviewAppeal).toHaveBeenCalledTimes(1)

    expect(api.reviewAppeal).toHaveBeenCalledWith('a1', false, 'Rezultatul este corect.')
  })

  it('nu oferă acțiuni când există conflict de interese', async () => {
    vi.mocked(api.appeals).mockResolvedValue([appeal({ canReview: false })])
    render(<AppealsPage />)

    expect(await screen.findByText(/Conflict de interese/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Admite' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Respinge' })).not.toBeInTheDocument()
  })

  it('arată soluționarea deja dată și cere filtrul „Pending” la prima încărcare', async () => {
    vi.mocked(api.appeals).mockResolvedValue([
      appeal({ status: 'Admitted', canReview: false, reviewReason: 'Corect.', reviewerName: 'Admin' }),
    ])
    render(<AppealsPage />)

    const card = (await screen.findByRole('heading', { name: 'Login API' })).closest('li')!
    expect(within(card).getByText('Admisă')).toBeInTheDocument()
    expect(within(card).getByText(/Corect\./)).toBeInTheDocument()
    expect(api.appeals).toHaveBeenCalledWith('Pending')
  })

  it('arată eroarea serverului și păstrează lista', async () => {
    vi.mocked(api.appeals).mockResolvedValue([appeal({})])
    vi.mocked(api.reviewAppeal).mockRejectedValue(new Error('Contestația a fost deja soluționată.'))
    const user = userEvent.setup()
    render(<AppealsPage />)

    await user.click(await screen.findByRole('button', { name: 'Admite' }))
    await user.type(screen.getByLabelText('Motivul admiterii'), 'Motiv.')
    await user.click(screen.getByRole('button', { name: 'Admite contestația' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Contestația a fost deja soluționată.')
  })
})
