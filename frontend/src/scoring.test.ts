import { describe, expect, it } from 'vitest'
import { brierBand, formatBrier, formatPoints } from './scoring'

describe('formatPoints', () => {
  it('pune semn explicit și folosește virgula zecimală', () => {
    expect(formatPoints(8.4)).toBe('+8,40')
    expect(formatPoints(-9.6)).toBe('−9,60')
    expect(formatPoints(0)).toBe('0,00')
  })
})

describe('formatBrier', () => {
  it('afișează până la patru zecimale și liniuță când nu există medie', () => {
    expect(formatBrier(0.3969)).toBe('0,3969')
    expect(formatBrier(0.5)).toBe('0,50')
    expect(formatBrier(null)).toBe('–')
    expect(formatBrier(undefined)).toBe('–')
  })
})

describe('brierBand', () => {
  it.each([
    [0, 'good'], [0.0999, 'good'], [0.1, 'fair'], [0.2499, 'fair'], [0.25, 'poor'], [1, 'poor'],
  ] as const)('scor %s → %s', (brier, tone) => {
    expect(brierBand(brier).tone).toBe(tone)
  })
})
