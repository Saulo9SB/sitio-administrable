import { describe, expect, it } from 'vitest'

import { isForbiddenNodeImport, isProjectFile } from '../../build/forbid-node-modules'

describe('isForbiddenNodeImport', () => {
  it.each(['fs', 'node:fs', 'node:fs/promises', 'child_process', 'node:worker_threads'])(
    'bloquea %s',
    (id) => expect(isForbiddenNodeImport(id)).toBe(true),
  )

  it.each(['node:crypto', 'node:buffer', 'events', 'h3', './util', 'fsx', 'node:fsx'])(
    'permite %s',
    (id) => expect(isForbiddenNodeImport(id)).toBe(false),
  )
})

describe('isProjectFile', () => {
  const winRoot = 'C:\\repo\\public-web'
  const posixRoot = '/repo/public-web'

  it('trata como propio un archivo dentro del proyecto', () => {
    expect(isProjectFile('C:\\repo\\public-web\\server\\api\\x.ts', winRoot)).toBe(true)
    expect(isProjectFile('c:/repo/public-web/server/api/x.ts', winRoot)).toBe(true)
    expect(isProjectFile('/repo/public-web/server/api/x.ts', posixRoot)).toBe(true)
  })

  it('ignora dependencias', () => {
    expect(isProjectFile('C:\\repo\\public-web\\node_modules\\pkg\\index.js', winRoot)).toBe(false)
    expect(isProjectFile('/repo/public-web/node_modules/pkg/index.js', posixRoot)).toBe(false)
  })

  it('ignora módulos virtuales, archivos fuera del proyecto y entradas sin importador', () => {
    expect(isProjectFile('\0virtual:nitro-dev', posixRoot)).toBe(false)
    expect(isProjectFile('/repo/public-web-otro/x.ts', posixRoot)).toBe(false)
    expect(isProjectFile(undefined, posixRoot)).toBe(false)
  })
})
