import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import ReasonForm from './ReasonForm'

function setup(busy = false) {
  const onSave = vi.fn()
  const onClose = vi.fn()
  render(<ReasonForm label="Motivul contestației" submitLabel="Trimite" busy={busy} onSave={onSave} onClose={onClose} />)
  return { onSave, onClose, user: userEvent.setup() }
}

describe('ReasonForm (motiv obligatoriu)', () => {
  it('rămâne dezactivat cât timp motivul e gol sau conține doar spații', async () => {
    const { user } = setup()
    expect(screen.getByRole('button', { name: 'Trimite' })).toBeDisabled()
    await user.type(screen.getByLabelText('Motivul contestației'), '   ')
    expect(screen.getByRole('button', { name: 'Trimite' })).toBeDisabled()
  })

  it('trimite motivul fără spațiile din margini', async () => {
    const { onSave, user } = setup()
    await user.type(screen.getByLabelText('Motivul contestației'), '  PR-ul include testele.  ')
    await user.click(screen.getByRole('button', { name: 'Trimite' }))
    expect(onSave).toHaveBeenCalledTimes(1)
    expect(onSave).toHaveBeenCalledWith('PR-ul include testele.')
  })

  it('dezactivează acțiunile cât timp cererea e în curs', () => {
    setup(true)
    expect(screen.getByRole('button', { name: 'Trimite' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Înapoi' })).toBeDisabled()
  })

  it('închide formularul la „Înapoi”', async () => {
    const { onClose, onSave, user } = setup()
    await user.click(screen.getByRole('button', { name: 'Înapoi' }))
    expect(onClose).toHaveBeenCalledOnce()
    expect(onSave).not.toHaveBeenCalled()
  })
})
