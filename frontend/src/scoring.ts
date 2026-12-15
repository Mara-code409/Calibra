// Formatări pentru scorul Brier și puncte. Calculul rămâne pe server; aici doar afișăm.

const decimal = new Intl.NumberFormat('ro-RO', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const precise = new Intl.NumberFormat('ro-RO', { minimumFractionDigits: 2, maximumFractionDigits: 4 })

export const formatBrier = (value: number | null | undefined) =>
  value === null || value === undefined ? '–' : precise.format(value)

/** Punctele au semn explicit, ca scăderea să se vadă clar (+8,40 / −9,60). */
export function formatPoints(value: number): string {
  const text = decimal.format(Math.abs(value))
  if (value > 0) return `+${text}`
  if (value < 0) return `−${text}`
  return text
}

export interface BrierBand { label: string; tone: 'good' | 'fair' | 'poor' }

/** Interpretare scurtă a scorului: cu cât e mai mic, cu atât estimarea a fost mai bună. */
export function brierBand(brier: number): BrierBand {
  if (brier < 0.1) return { label: 'Foarte bine calibrată', tone: 'good' }
  if (brier < 0.25) return { label: 'Acceptabilă', tone: 'fair' }
  return { label: 'Departe de rezultat', tone: 'poor' }
}

export const binLabels = ['sub 0,10', '0,10–0,25', '0,25–0,50', 'peste 0,50'] as const
