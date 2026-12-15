import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import PredictionForm from './PredictionForm'

function setup(initial = 50) {
  const onSave = vi.fn()
  const onClose = vi.fn()
  render(<PredictionForm initial={initial} busy={false} onSave={onSave} onClose={onClose} />)
  return { onSave, onClose, user: userEvent.setup() }
}

const percent = () => screen.getByLabelText(/Procent exact/) as HTMLInputElement
const save = () => screen.getByRole('button', { name: 'Salvează estimarea' })

describe('PredictionForm (estimare 0–100%)', () => {
  it('pornește de la valoarea salvată și sincronizează câmpul numeric cu slider-ul', () => {
    setup(72)
    expect(percent().value).toBe('72')
    expect((screen.getByLabelText(/Probabilitatea de acceptare/) as HTMLInputElement).value).toBe('72')
  })

  it('salvează un procent întreg valid', async () => {
    const { onSave, user } = setup()
    await user.clear(percent())
    await user.type(percent(), '85')
    await user.click(save())
    expect(onSave).toHaveBeenCalledTimes(1)
    expect(onSave).toHaveBeenCalledWith(85)
  })

  it.each(['', '-1', '101', '45.5'])('blochează salvarea pentru „%s”', async value => {
    const { onSave, user } = setup()
    await user.clear(percent())
    if (value) await user.type(percent(), value)
    expect(save()).toBeDisabled()
    expect(onSave).not.toHaveBeenCalled()
  })

  it('acceptă limitele 0 și 100', async () => {
    const { onSave, user } = setup()
    for (const value of ['0', '100']) {
      await user.clear(percent())
      await user.type(percent(), value)
      await user.click(save())
    }
    expect(onSave.mock.calls).toEqual([[0], [100]])
  })

  it('revine fără salvare', async () => {
    const { onSave, onClose, user } = setup()
    await user.click(screen.getByRole('button', { name: 'Înapoi' }))
    expect(onClose).toHaveBeenCalledOnce()
    expect(onSave).not.toHaveBeenCalled()
  })
})
