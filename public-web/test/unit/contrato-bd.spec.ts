import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

import contrato from '../../server/contrato-bd.json'

/**
 * QA-009: lado del sitio del contrato con la BD. El backend comprueba que las vistas coinciden con
 * `server/contrato-bd.json`; aquí se comprueba que las consultas del servidor solo usan vistas,
 * funciones y columnas que están en ese contrato. Si una migración renombra una columna, falla la
 * prueba del backend; si el sitio pide una columna que no existe, falla esta.
 */
const vistas = contrato.vistas as Record<string, Record<string, string>>
const funciones = contrato.funciones as Record<string, string>

const DIR = join(__dirname, '../../server')
const archivos = ['utils', 'api', 'routes']
  .flatMap((d) => {
    try {
      return readdirSync(join(DIR, d), { recursive: true, encoding: 'utf8' }).map((f) => join(DIR, d, f))
    } catch {
      return []
    }
  })
  .filter((f) => f.endsWith('.ts'))

/** Plantillas SQL de postgres.js: el texto entre sql`…`. */
const consultas = archivos.flatMap((f) =>
  [...readFileSync(f, 'utf8').matchAll(/sql(?:<[^`]*?>)?`([^`]*)`/g)].map((m) => ({ archivo: f, sql: m[1]! })),
)

describe('contrato vistas públicas ↔ Nuxt (QA-009)', () => {
  it('hay consultas que revisar', () => {
    expect(consultas.length).toBeGreaterThan(5)
  })

  it('solo se usan vistas y funciones del contrato', () => {
    const usadas = consultas.flatMap((c) => [...c.sql.matchAll(/\b((?:v|fn)_public_\w+)/g)].map((m) => m[1]!))
    expect(usadas.length).toBeGreaterThan(0)
    for (const nombre of usadas) {
      expect(nombre in vistas || nombre in funciones, `${nombre} no está en contrato-bd.json`).toBe(true)
    }
  })

  it('las columnas que se piden existen en su vista', () => {
    for (const { sql } of consultas) {
      const alias = new Map<string, string>()
      for (const m of sql.matchAll(/\b(?:FROM|JOIN)\s+(v_public_\w+)(?:\s+(?!ON\b|WHERE\b|ORDER\b|LEFT\b|JOIN\b)(\w+))?/gi)) {
        alias.set(m[2] ?? m[1]!, m[1]!)
      }
      // alias.columna
      for (const m of sql.matchAll(/\b(\w+)\.(\w+)\b/g)) {
        const vista = alias.get(m[1]!)
        if (vista) expect(vistas[vista], `${vista}.${m[2]}`).toHaveProperty([m[2]!])
      }
      // SELECT a, b AS "c" FROM una_sola_vista
      const simple = /^\s*SELECT\s+([\s\S]+?)\s+FROM\s+(v_public_\w+)\s*(?:WHERE|ORDER|$)/i.exec(sql)
      if (simple && !/\bJOIN\b/i.test(sql)) {
        for (const parte of simple[1]!.split(',')) {
          const columna = parte.trim().split(/\s|::/)[0]!
          if (/^\w+$/.test(columna) && columna !== '*') {
            expect(vistas[simple[2]!], `${simple[2]}.${columna}`).toHaveProperty([columna])
          }
        }
      }
    }
  })

  it('la búsqueda devuelve las columnas que lee el listado', () => {
    const firma = funciones.fn_public_productos!
    for (const columna of ['slug', 'nombre', 'precio', 'disponible', 'imagen', 'categorias', 'marcas', 'total']) {
      expect(firma).toMatch(new RegExp(`\\b${columna} `))
    }
  })
})
