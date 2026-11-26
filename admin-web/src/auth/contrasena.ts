/** SEC-003 en el navegador: 10+ caracteres con al menos una letra y un número. La API vuelve a validar. */
export function reglaContrasena(valor: string): string | undefined {
  if (valor.length < 10) return 'Debe tener al menos 10 caracteres.'
  if (!/[A-Za-zÁÉÍÓÚÑáéíóúñ]/.test(valor)) return 'Debe tener al menos una letra.'
  if (!/[0-9]/.test(valor)) return 'Debe tener al menos un número.'
  return undefined
}
