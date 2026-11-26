// PUB-001: el bundle que llega al navegador nunca contiene la cadena de conexión.
//
// Uso (en CI, después de `npm run build` con NUXT_DATABASE_URL apuntando a un valor centinela):
//   NUXT_DATABASE_URL="postgres://centinela@host/db?application_name=CENTINELA_NO_PUBLICAR" npm run build
//   npm run verificar-bundle
//
// Revisa todos los archivos públicos del build (dist/ en Cloudflare Pages, o .output/public)
// y falla si alguno contiene "postgres://" o el valor centinela.
import { readdirSync, readFileSync, statSync, existsSync } from 'node:fs'
import { join } from 'node:path'

const CENTINELA = 'CENTINELA_NO_PUBLICAR'
const carpetas = ['dist', '.output/public'].filter((c) => existsSync(c))
if (carpetas.length === 0) {
  console.error('No hay build: ejecuta `npm run build` primero.')
  process.exit(1)
}

const archivos = (dir) =>
  readdirSync(dir).flatMap((n) => {
    const ruta = join(dir, n)
    if (statSync(ruta).isDirectory()) return n === '_worker.js' ? [] : archivos(ruta)
    return /\.(js|mjs|css|html|json|txt)$/.test(n) ? [ruta] : []
  })

const fugas = carpetas
  .flatMap(archivos)
  .filter((ruta) => {
    const texto = readFileSync(ruta, 'utf8')
    return texto.includes('postgres://') || texto.includes('postgresql://') || texto.includes(CENTINELA)
  })

if (fugas.length > 0) {
  console.error('La cadena de conexión aparece en archivos públicos:\n' + fugas.join('\n'))
  process.exit(1)
}
console.log(`Bundle público limpio (${carpetas.join(', ')}).`)
