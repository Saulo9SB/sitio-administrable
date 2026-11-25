import { contraste, MINIMOS, NEUTROS, type Tema } from '../src'

/** Todos los pares de contraste que el tema promete (INF-020). Devuelve los que fallan. */
export function paresQueFallan(tema: Tema): string[] {
  const fallas: string[] = []
  for (const modo of ['claro', 'oscuro'] as const) {
    const t = tema[modo]
    const n = NEUTROS[modo]
    const superficies = { bg: n.bg, surface: n.surface, sunken: n.sunken }
    const pares: [string, string, string, number][] = [
      ['on-primary/primary', t['on-primary'], t.primary, MINIMOS.texto],
      ['on-primary/primary-hover', t['on-primary'], t['primary-hover'], MINIMOS.texto],
      ['primary/primary-soft', t.primary, t['primary-soft'], MINIMOS.texto],
      ['on-accent/accent', t['on-accent'], t.accent, MINIMOS.texto],
      ['accent-text/accent-soft', t['accent-text'], t['accent-soft'], MINIMOS.texto],
      ...Object.entries(superficies).flatMap(([nombre, fondo]): [string, string, string, number][] => [
        [`primary/${nombre}`, t.primary, fondo, MINIMOS.texto],
        [`accent-text/${nombre}`, t['accent-text'], fondo, MINIMOS.texto],
        [`focus-ring/${nombre}`, t['focus-ring'], fondo, MINIMOS.relleno],
      ]),
      ['accent/bg', t.accent, n.bg, MINIMOS.relleno],
      ['accent/surface', t.accent, n.surface, MINIMOS.relleno],
    ]
    for (const [nombre, a, b, min] of pares) {
      const c = contraste(a, b)
      if (c < min) fallas.push(`${modo} ${nombre}: ${c.toFixed(2)} < ${min} (${a} sobre ${b})`)
    }
  }
  return fallas
}
