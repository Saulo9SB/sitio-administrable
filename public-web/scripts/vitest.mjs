// Lanza Vitest con la letra de unidad en mayúscula.
//
// En Windows, si la terminal abre la carpeta como "c:\..." (minúscula, típico de VS Code),
// Vitest carga sus módulos dos veces y todas las pruebas fallan con
// "Vitest failed to find the current suite". Cambiar la carpeta desde vitest.config.ts
// llega tarde, así que se corrige aquí, antes de arrancar el proceso.
// En Linux/macOS (CI) no cambia nada.
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const upperDrive = (path) => path.replace(/^[a-z]:/, (drive) => drive.toUpperCase())

const vitestBin = upperDrive(
  fileURLToPath(new URL('../node_modules/vitest/vitest.mjs', import.meta.url)),
)
const cwd = upperDrive(process.cwd())

const result = spawnSync(process.execPath, [vitestBin, ...process.argv.slice(2)], {
  cwd,
  stdio: 'inherit',
})

process.exit(result.status ?? 1)
