import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import OutcomeForm from './OutcomeForm'

function setup() {
  const onSave = vi.fn()
  const onClose = vi.fn()
  render(<OutcomeForm title="Login API" busy={false} onSave={onSave} onClose={onClose} />)
  return { onSave, onClose, user: userEvent.setup() }
}

const confirm = () => screen.getByRole('button', { name: 'Confirmă rezultatul' })

describe('OutcomeForm (confirmare rezultat)', () => {
  it('cere atât alegerea rezultatului, cât și un motiv', async () => {
    const { user } = setup()
    expect(confirm()).toBeDisabled()
    await user.click(screen.getByLabelText('Acceptată'))
    expect(confirm()).toBeDisabled()
    await user.type(screen.getByLabelText('Motivul confirmării'), 'Testele trec.')
    expect(confirm()).toBeEnabled()
  })

  it('nu acceptă un motiv format doar din spații', async () => {
    const { user } = setup()
    await user.click(screen.getByLabelText('Respinsă'))
    await user.type(screen.getByLabelText('Motivul confirmării'), '   ')
    expect(confirm()).toBeDisabled()
  })

  it.each([['Acceptată', true], ['Respinsă', false]])('trimite rezultatul „%s” cu motivul curățat', async (label, accepted) => {
    const { onSave, user } = setup()
    await user.click(screen.getByLabelText(label))
    await user.type(screen.getByLabelText('Motivul confirmării'), '  Criteriu verificat.  ')
    await user.click(confirm())
    expect(onSave).toHaveBeenCalledTimes(1)
    expect(onSave).toHaveBeenCalledWith(accepted, 'Criteriu verificat.')
  })

  it('permite schimbarea alegerii înainte de trimitere', async () => {
    const { onSave, user } = setup()
    await user.click(screen.getByLabelText('Acceptată'))
    await user.click(screen.getByLabelText('Respinsă'))
    await user.type(screen.getByLabelText('Motivul confirmării'), 'Lipsește un test.')
    await user.click(confirm())
    expect(onSave).toHaveBeenCalledWith(false, 'Lipsește un test.')
  })
})
