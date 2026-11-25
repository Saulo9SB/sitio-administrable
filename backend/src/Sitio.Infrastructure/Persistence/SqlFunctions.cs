namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Funciones y triggers de PostgreSQL que las migraciones crean con SQL directo, porque EF Core
/// no los modela. Cada uno tiene su <c>Create…</c> (Up) y su <c>Drop…</c> (Down).
/// </summary>
public static class SqlFunctions
{
    /// <summary>
    /// Impide borrar la fila de una tabla de registro único (site_settings, footer_settings,
    /// tema_configuracion). Esas tablas solo se editan (RN-01, RN-17).
    /// </summary>
    public const string CreateImpedirBorrarRegistroUnico =
        """
        CREATE FUNCTION impedir_borrar_registro_unico() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'La tabla % tiene un registro único que solo se edita; no se puede borrar.', TG_TABLE_NAME
                USING ERRCODE = 'restrict_violation';
        END;
        $$;
        """;

    public const string DropImpedirBorrarRegistroUnico = "DROP FUNCTION impedir_borrar_registro_unico();";

    /// <summary>Trigger que protege la fila única de <paramref name="table"/>.</summary>
    public static string CreateTriggerRegistroUnico(string table) =>
        $"CREATE TRIGGER tg_{table}_no_borrar BEFORE DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION impedir_borrar_registro_unico();";

    public static string DropTriggerRegistroUnico(string table) => $"DROP TRIGGER tg_{table}_no_borrar ON {table};";

    /// <summary>
    /// Forma normalizada de un nombre para compararlo: minúsculas, sin acentos ni diéresis,
    /// sin espacios en los extremos y con los espacios internos colapsados. "  Pétalos  Del Sur"
    /// y "petalos del sur" dan lo mismo. La usan los índices de nombre único (marca en DB-049;
    /// después producto, DB-020).
    /// </summary>
    /// <remarks>
    /// Se hace con <c>translate</c> y no con la extensión <c>unaccent</c> a propósito: es IMMUTABLE
    /// de verdad (un índice no se corrompe si cambia el diccionario de unaccent), no necesita
    /// superusuario y no hay que envolverla. Cubre el español y las vocales con acento de uso
    /// común; "ñ" se compara como "n", igual que unaccent. La búsqueda difusa (pg_trgm) es otra cosa.
    /// </remarks>
    public const string CreateNormalizarNombre =
        """
        CREATE FUNCTION normalizar_nombre(texto text) RETURNS text
        LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE AS $$
            SELECT lower(translate(
                btrim(regexp_replace(texto, '\s+', ' ', 'g')),
                'ÁÀÂÄÃÅáàâäãåÉÈÊËéèêëÍÌÎÏíìîïÓÒÔÖÕóòôöõÚÙÛÜúùûüÑñÇçÝýÿ',
                'AAAAAAaaaaaaEEEEeeeeIIIIiiiiOOOOOoooooUUUUuuuuNnCcYyy'))
        $$;
        """;

    public const string DropNormalizarNombre = "DROP FUNCTION normalizar_nombre(text);";

    /// <summary>Las paletas predefinidas del sistema de diseño no se borran (DB-047).</summary>
    public const string CreateImpedirBorrarPaletaPredefinida =
        """
        CREATE FUNCTION impedir_borrar_paleta_predefinida() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF OLD.es_predefinida THEN
                RAISE EXCEPTION 'La paleta "%" es predefinida y no se puede borrar.', OLD.nombre
                    USING ERRCODE = 'restrict_violation';
            END IF;
            RETURN OLD;
        END;
        $$;
        CREATE TRIGGER tg_paleta_tema_no_borrar_predefinida BEFORE DELETE ON paleta_tema
            FOR EACH ROW EXECUTE FUNCTION impedir_borrar_paleta_predefinida();
        """;

    public const string DropImpedirBorrarPaletaPredefinida =
        """
        DROP TRIGGER tg_paleta_tema_no_borrar_predefinida ON paleta_tema;
        DROP FUNCTION impedir_borrar_paleta_predefinida();
        """;
}
