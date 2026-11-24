# Cómo contribuir

## Flujo de trabajo

1. Toma una tarea de [`task/`](task/README.md) cuyas dependencias estén terminadas.
2. Crea una rama desde `main` con el ID de la tarea:

   ```text
   <tipo>/<ID>-<descripcion-corta>
   feat/DB-012-tabla-empresa
   fix/API-053-pago-duplicado
   chore/INF-008-ci-backend
   ```

3. Una tarea = una rama = un Pull Request pequeño. Si el cambio crece más allá de lo que dice la tarea, divídelo.
4. El PR usa la plantilla y no se fusiona sin pruebas, documentación y CI en verde.
5. `main` está protegida: no se permite push directo (se configura al crear el repositorio remoto).

## Mensajes de commit

Formato [Conventional Commits](https://www.conventionalcommits.org/es/) con el ID de la tarea:

```text
feat(DB-012): crear tabla empresa con RFC único
test(QA-002): prueba de concurrencia sobre la última unidad
docs(DOC-003): matriz de permisos por rol
```

Tipos: `feat`, `fix`, `test`, `docs`, `refactor`, `chore`, `ci`, `perf`.

## Reglas que la revisión de código rechaza

- Secretos, cadenas de conexión o llaves en el repositorio (van en User Secrets o variables de entorno; ver `.env.example`).
- Usar el usuario `postgres` o la `service_role` de Supabase desde una aplicación.
- Cambios de esquema fuera de las migraciones de EF Core.
- Reglas de negocio solo en el frontend (los permisos y validaciones se aplican en el backend o en la BD).
- Una migración y el código que depende de ella en el mismo despliegue.
- Precios o totales tomados del navegador.

## Convenciones

- Código en inglés (clases, métodos, tablas); textos visibles y documentación en español.
- Tablas y columnas de PostgreSQL en `snake_case`.
- Formato según `.editorconfig`.
