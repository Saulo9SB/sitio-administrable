import type { Tema, TokensTema } from './tema'

const bloque = (selector: string, tokens: TokensTema) =>
  `${selector} {\n` +
  Object.entries(tokens)
    .map(([k, v]) => `  --${k}: ${v};`)
    .join('\n') +
  '\n}\n'

/**
 * Hoja de estilos con los tokens del tema como variables CSS. Solo interpola colores que
 * salieron del generador (siempre `#rrggbb`), nunca texto capturado por el usuario.
 * @param selectorOscuro dónde se activan los valores oscuros (admin: `.app-dark`).
 */
export function temaACss(tema: Tema, selectorOscuro = ':root[data-theme="dark"]'): string {
  const todos = [...Object.values(tema.claro), ...Object.values(tema.oscuro)]
  if (!todos.every((v) => /^#[0-9a-f]{6}$/.test(v))) throw new Error('El tema contiene un valor que no es un color #rrggbb')
  return bloque(':root', tema.claro) + bloque(selectorOscuro, tema.oscuro)
}
