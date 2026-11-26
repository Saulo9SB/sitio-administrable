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

    /// <summary>
    /// Índice único de nombre normalizado (D-55) entre las filas que cumplen <paramref name="where"/>.
    /// </summary>
    public static string CreateNombreUnicoNormalizado(string index, string table, string column, string? where = null) =>
        $"CREATE UNIQUE INDEX {index} ON {table} (normalizar_nombre({column})){(where is null ? "" : " WHERE " + where)};";

    /// <summary>
    /// DB-022: un producto tiene como máximo <paramref name="max"/> imágenes. Bloquea la fila del
    /// producto para que dos altas simultáneas no pasen las dos el conteo.
    /// </summary>
    public static string CreateLimitarImagenesProducto(int max) =>
        $$"""
        CREATE FUNCTION limitar_imagenes_producto() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            PERFORM 1 FROM producto WHERE id = NEW.producto_id FOR UPDATE;
            IF (SELECT count(*) FROM producto_imagen WHERE producto_id = NEW.producto_id AND id <> NEW.id) >= {{max}} THEN
                RAISE EXCEPTION 'Un producto puede tener como máximo {{max}} imágenes.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_producto_imagen_maximo';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_producto_imagen_maximo BEFORE INSERT OR UPDATE OF producto_id ON producto_imagen
            FOR EACH ROW EXECUTE FUNCTION limitar_imagenes_producto();
        """;

    public const string DropLimitarImagenesProducto =
        """
        DROP TRIGGER tg_producto_imagen_maximo ON producto_imagen;
        DROP FUNCTION limitar_imagenes_producto();
        """;

    /// <summary>DB-051: una marca inactiva no se asigna a un producto (las que ya tenía se conservan).</summary>
    public const string CreateMarcaActivaEnProducto =
        """
        CREATE FUNCTION exigir_marca_activa() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF EXISTS (SELECT 1 FROM marca WHERE id = NEW.marca_id AND NOT activa) THEN
                RAISE EXCEPTION 'La marca está inactiva y no se puede asignar a un producto.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_producto_marca_activa';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_producto_marca_activa BEFORE INSERT OR UPDATE OF marca_id ON producto_marca
            FOR EACH ROW EXECUTE FUNCTION exigir_marca_activa();
        """;

    public const string DropMarcaActivaEnProducto =
        """
        DROP TRIGGER tg_producto_marca_activa ON producto_marca;
        DROP FUNCTION exigir_marca_activa();
        """;

    /// <summary>
    /// DB-050 (ajusta DB-021): si un producto tiene categorías, exactamente una es principal; si está
    /// publicado, su categoría principal existe y está activa. Son triggers de restricción
    /// DIFERIDOS: se revisan al confirmar la transacción, así se puede cambiar la principal o
    /// publicar y asignar categorías en cualquier orden. El error lleva el nombre de restricción
    /// para que la API responda 409 con un código estable.
    /// </summary>
    public const string CreateValidarCategoriasProducto =
        """
        CREATE FUNCTION validar_categorias_producto(p_producto_id uuid) RETURNS void
        LANGUAGE plpgsql AS $$
        DECLARE
            v_estado text;
            v_total int;
            v_principales int;
            v_principal_activa boolean;
        BEGIN
            SELECT estado INTO v_estado FROM producto WHERE id = p_producto_id;
            IF NOT FOUND THEN
                RETURN; -- el producto se borró (y sus categorías en cascada)
            END IF;
            SELECT count(*), count(*) FILTER (WHERE pc.es_principal), bool_or(pc.es_principal AND c.activa)
              INTO v_total, v_principales, v_principal_activa
              FROM producto_categoria pc JOIN categoria c ON c.id = pc.categoria_id
             WHERE pc.producto_id = p_producto_id;
            IF v_total > 0 AND v_principales <> 1 THEN
                RAISE EXCEPTION 'El producto debe tener exactamente una categoría principal.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_producto_categoria_principal';
            END IF;
            IF v_estado = 'publicado' AND NOT coalesce(v_principal_activa, false) THEN
                RAISE EXCEPTION 'Un producto publicado necesita una categoría principal activa.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_producto_publicado_categoria';
            END IF;
        END;
        $$;

        CREATE FUNCTION tg_validar_categorias_desde_relacion() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF TG_OP IN ('UPDATE', 'DELETE') THEN
                PERFORM validar_categorias_producto(OLD.producto_id);
            END IF;
            IF TG_OP IN ('INSERT', 'UPDATE') THEN
                PERFORM validar_categorias_producto(NEW.producto_id);
            END IF;
            RETURN NULL;
        END;
        $$;

        CREATE FUNCTION tg_validar_categorias_desde_producto() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            PERFORM validar_categorias_producto(NEW.id);
            RETURN NULL;
        END;
        $$;

        CREATE FUNCTION tg_validar_categorias_desde_categoria() RETURNS trigger
        LANGUAGE plpgsql AS $$
        DECLARE
            v_producto_id uuid;
        BEGIN
            FOR v_producto_id IN SELECT producto_id FROM producto_categoria WHERE categoria_id = NEW.id LOOP
                PERFORM validar_categorias_producto(v_producto_id);
            END LOOP;
            RETURN NULL;
        END;
        $$;

        CREATE CONSTRAINT TRIGGER tg_producto_categoria_validar
            AFTER INSERT OR UPDATE OR DELETE ON producto_categoria
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
            EXECUTE FUNCTION tg_validar_categorias_desde_relacion();

        CREATE CONSTRAINT TRIGGER tg_producto_validar_categorias
            AFTER INSERT OR UPDATE OF estado ON producto
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
            EXECUTE FUNCTION tg_validar_categorias_desde_producto();

        CREATE CONSTRAINT TRIGGER tg_categoria_validar_productos
            AFTER UPDATE OF activa ON categoria
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
            WHEN (OLD.activa AND NOT NEW.activa)
            EXECUTE FUNCTION tg_validar_categorias_desde_categoria();
        """;

    public const string DropValidarCategoriasProducto =
        """
        DROP TRIGGER tg_categoria_validar_productos ON categoria;
        DROP TRIGGER tg_producto_validar_categorias ON producto;
        DROP TRIGGER tg_producto_categoria_validar ON producto_categoria;
        DROP FUNCTION tg_validar_categorias_desde_categoria();
        DROP FUNCTION tg_validar_categorias_desde_producto();
        DROP FUNCTION tg_validar_categorias_desde_relacion();
        DROP FUNCTION validar_categorias_producto(uuid);
        """;

    /// <summary>
    /// DB-012: el régimen fiscal y el uso CFDI de la empresa aplican a su tipo de persona y son
    /// compatibles entre sí (catálogo c_UsoCFDI, columna "Régimen Fiscal Receptor").
    /// </summary>
    public const string CreateValidarDatosFiscalesEmpresa =
        """
        CREATE FUNCTION validar_datos_fiscales_empresa() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM sat_regimen_fiscal r WHERE r.clave = NEW.regimen_fiscal
                           AND CASE NEW.tipo_persona WHEN 'moral' THEN r.aplica_moral ELSE r.aplica_fisica END) THEN
                RAISE EXCEPTION 'El régimen fiscal % no aplica a persona %.', NEW.regimen_fiscal, NEW.tipo_persona
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_empresa_regimen_tipo_persona';
            END IF;
            IF NOT EXISTS (SELECT 1 FROM sat_uso_cfdi u WHERE u.clave = NEW.uso_cfdi
                           AND CASE NEW.tipo_persona WHEN 'moral' THEN u.aplica_moral ELSE u.aplica_fisica END) THEN
                RAISE EXCEPTION 'El uso CFDI % no aplica a persona %.', NEW.uso_cfdi, NEW.tipo_persona
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_empresa_uso_tipo_persona';
            END IF;
            IF NOT EXISTS (SELECT 1 FROM sat_regimen_fiscal_uso_cfdi x
                           WHERE x.regimen_fiscal_clave = NEW.regimen_fiscal AND x.uso_cfdi_clave = NEW.uso_cfdi) THEN
                RAISE EXCEPTION 'El uso CFDI % no es compatible con el régimen %.', NEW.uso_cfdi, NEW.regimen_fiscal
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_empresa_uso_regimen';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_empresa_datos_fiscales BEFORE INSERT OR UPDATE OF tipo_persona, regimen_fiscal, uso_cfdi ON empresa
            FOR EACH ROW EXECUTE FUNCTION validar_datos_fiscales_empresa();
        """;

    public const string DropValidarDatosFiscalesEmpresa =
        """
        DROP TRIGGER tg_empresa_datos_fiscales ON empresa;
        DROP FUNCTION validar_datos_fiscales_empresa();
        """;

    /// <summary>
    /// DB-014: al insertar una sucursal se crea su almacén principal A01 en la misma transacción
    /// (si la sucursal se revierte, el A01 también). El id es uuid v4 (<c>gen_random_uuid</c>,
    /// nativo desde PostgreSQL 13 y con pgcrypto en el local).
    /// </summary>
    public const string CreateAlmacenPrincipal =
        """
        CREATE FUNCTION crear_almacen_principal() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            INSERT INTO almacen (id, sucursal_id, codigo, nombre, es_principal, activo, created_at, updated_at, updated_by)
            VALUES (gen_random_uuid(), NEW.id, 'A01', 'Almacén principal', true, true, now(), now(), NEW.updated_by);
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_sucursal_crear_a01 AFTER INSERT ON sucursal
            FOR EACH ROW EXECUTE FUNCTION crear_almacen_principal();
        """;

    public const string DropAlmacenPrincipal =
        """
        DROP TRIGGER tg_sucursal_crear_a01 ON sucursal;
        DROP FUNCTION crear_almacen_principal();
        """;

    /// <summary>
    /// DB-015: reglas del almacén. Ninguno se borra ni cambia de sucursal. El A01 no cambia de
    /// código, no deja de ser principal y no se desactiva mientras su sucursal esté activa;
    /// renombrarlo sí se permite. Cada error lleva su nombre de restricción.
    /// </summary>
    public const string CreateProtegerAlmacen =
        """
        CREATE FUNCTION proteger_almacen() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF TG_OP = 'DELETE' THEN
                RAISE EXCEPTION 'Los almacenes no se eliminan; se desactivan.'
                    USING ERRCODE = 'restrict_violation', CONSTRAINT = 'ck_almacen_no_borrar';
            END IF;
            IF NEW.sucursal_id <> OLD.sucursal_id THEN
                RAISE EXCEPTION 'Un almacén no cambia de sucursal.'
                    USING ERRCODE = 'restrict_violation', CONSTRAINT = 'ck_almacen_sucursal_fija';
            END IF;
            IF OLD.es_principal THEN
                IF NEW.codigo <> OLD.codigo THEN
                    RAISE EXCEPTION 'El almacén principal no puede cambiar de código'
                        USING ERRCODE = 'restrict_violation', CONSTRAINT = 'ck_almacen_principal_codigo';
                END IF;
                IF NOT NEW.es_principal THEN
                    RAISE EXCEPTION 'El almacén principal no puede dejar de serlo'
                        USING ERRCODE = 'restrict_violation', CONSTRAINT = 'ck_almacen_principal_marca';
                END IF;
                IF OLD.activo AND NOT NEW.activo
                   AND EXISTS (SELECT 1 FROM sucursal WHERE id = NEW.sucursal_id AND activa) THEN
                    RAISE EXCEPTION 'El almacén principal no se desactiva mientras la sucursal esté activa'
                        USING ERRCODE = 'restrict_violation', CONSTRAINT = 'ck_almacen_principal_activo';
                END IF;
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_almacen_proteger BEFORE UPDATE OR DELETE ON almacen
            FOR EACH ROW EXECUTE FUNCTION proteger_almacen();
        """;

    public const string DropProtegerAlmacen =
        """
        DROP TRIGGER tg_almacen_proteger ON almacen;
        DROP FUNCTION proteger_almacen();
        """;

    /// <summary>
    /// DB-016: (1) todo usuario que no sea Administrador tiene sucursal, y el Administrador no tiene
    /// (RN-E13); (2) el rol de sistema no se borra ni pierde su marca, y ningún otro la obtiene.
    /// </summary>
    public const string CreateReglasSeguridad =
        """
        CREATE FUNCTION validar_sucursal_usuario() RETURNS trigger
        LANGUAGE plpgsql AS $$
        DECLARE
            v_sistema boolean;
        BEGIN
            SELECT es_sistema INTO v_sistema FROM rol WHERE id = NEW.rol_id;
            IF NOT coalesce(v_sistema, false) AND NEW.sucursal_id IS NULL THEN
                RAISE EXCEPTION 'Un usuario que no es Administrador necesita sucursal.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_usuario_sucursal_obligatoria';
            END IF;
            IF coalesce(v_sistema, false) AND NEW.sucursal_id IS NOT NULL THEN
                RAISE EXCEPTION 'El Administrador ve todas las sucursales; no lleva sucursal.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_usuario_admin_sin_sucursal';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_usuario_sucursal BEFORE INSERT OR UPDATE OF rol_id, sucursal_id ON usuario
            FOR EACH ROW EXECUTE FUNCTION validar_sucursal_usuario();

        CREATE FUNCTION proteger_rol_sistema() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF TG_OP = 'DELETE' THEN
                IF OLD.es_sistema THEN
                    RAISE EXCEPTION 'El rol Administrador no se puede borrar.'
                        USING ERRCODE = 'restrict_violation', CONSTRAINT = 'ck_rol_sistema';
                END IF;
                RETURN OLD;
            END IF;
            IF (TG_OP = 'INSERT' AND NEW.es_sistema AND EXISTS (SELECT 1 FROM rol WHERE es_sistema AND id <> NEW.id))
               OR (TG_OP = 'UPDATE' AND NEW.es_sistema IS DISTINCT FROM OLD.es_sistema)
               OR (TG_OP = 'UPDATE' AND OLD.es_sistema AND NOT NEW.activo) THEN
                RAISE EXCEPTION 'El rol Administrador es único, viene de fábrica y no se desactiva.'
                    USING ERRCODE = 'restrict_violation', CONSTRAINT = 'ck_rol_sistema';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_rol_sistema BEFORE INSERT OR UPDATE OR DELETE ON rol
            FOR EACH ROW EXECUTE FUNCTION proteger_rol_sistema();
        """;

    public const string DropReglasSeguridad =
        """
        DROP TRIGGER tg_rol_sistema ON rol;
        DROP FUNCTION proteger_rol_sistema();
        DROP TRIGGER tg_usuario_sucursal ON usuario;
        DROP FUNCTION validar_sucursal_usuario();
        """;

    /// <summary>
    /// DB-024: movimientos de inventario solo-inserción (mismo trato que audit_log) y el almacén
    /// debe ser de la sucursal del movimiento.
    /// </summary>
    public const string CreateReglasMovimiento =
        """
        CREATE FUNCTION impedir_modificar_movimiento() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'Los movimientos de inventario solo se agregan; para corregir, registra un ajuste.'
                USING ERRCODE = 'restrict_violation';
        END;
        $$;
        CREATE TRIGGER tg_movimiento_solo_agregar BEFORE UPDATE OR DELETE ON movimiento_inventario
            FOR EACH ROW EXECUTE FUNCTION impedir_modificar_movimiento();
        CREATE TRIGGER tg_movimiento_no_vaciar BEFORE TRUNCATE ON movimiento_inventario
            FOR EACH STATEMENT EXECUTE FUNCTION impedir_modificar_movimiento();

        CREATE FUNCTION validar_almacen_movimiento() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM almacen WHERE id = NEW.almacen_id AND sucursal_id = NEW.sucursal_id) THEN
                RAISE EXCEPTION 'El almacén no pertenece a la sucursal del movimiento.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_almacen_sucursal';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_movimiento_almacen_sucursal BEFORE INSERT ON movimiento_inventario
            FOR EACH ROW EXECUTE FUNCTION validar_almacen_movimiento();

        REVOKE UPDATE, DELETE, TRUNCATE ON movimiento_inventario FROM rol_admin_api;
        """;

    public const string DropReglasMovimiento =
        """
        DROP TRIGGER tg_movimiento_almacen_sucursal ON movimiento_inventario;
        DROP FUNCTION validar_almacen_movimiento();
        DROP TRIGGER tg_movimiento_no_vaciar ON movimiento_inventario;
        DROP TRIGGER tg_movimiento_solo_agregar ON movimiento_inventario;
        DROP FUNCTION impedir_modificar_movimiento();
        """;

    /// <summary>
    /// DB-025: única puerta para cambiar existencias. En una sola transacción bloquea la existencia,
    /// la crea si no existe, aplica el tipo de movimiento e inserta el renglón en
    /// movimiento_inventario. Toda falla deja todo como estaba y lleva nombre de restricción.
    /// entrada: físico + cantidad · ajuste: físico ± cantidad (con motivo) · reserva: apartado +
    /// cantidad si hay disponible · liberacion: apartado − cantidad · entrega: surte lo apartado de
    /// un pedido (físico y apartado − cantidad) · venta: salida directa de mostrador desde lo
    /// disponible (físico − cantidad). La cantidad respeta los decimales de la unidad del producto.
    /// </summary>
    public const string CreateAplicarMovimiento =
        """
        CREATE FUNCTION fn_aplicar_movimiento(
            p_producto_id uuid, p_almacen_id uuid, p_tipo text, p_cantidad numeric,
            p_motivo text, p_usuario text, p_pedido_id uuid DEFAULT NULL)
        RETURNS existencia
        LANGUAGE plpgsql AS $$
        DECLARE
            v_sucursal uuid;
            v_decimales smallint;
            v_e existencia;
        BEGIN
            SELECT sucursal_id INTO v_sucursal FROM almacen WHERE id = p_almacen_id AND activo;
            IF v_sucursal IS NULL THEN
                RAISE EXCEPTION 'El almacén no existe o está inactivo.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_almacen_activo';
            END IF;

            SELECT u.decimales INTO v_decimales
              FROM producto p LEFT JOIN unidad_medida u ON u.id = p.unidad_medida_id
             WHERE p.id = p_producto_id;
            IF NOT FOUND THEN
                RAISE EXCEPTION 'El producto no existe.' USING ERRCODE = 'foreign_key_violation';
            END IF;
            IF p_cantidad IS NULL OR round(p_cantidad, coalesce(v_decimales, 3)) <> p_cantidad THEN
                RAISE EXCEPTION 'La cantidad % tiene más decimales de los que permite la unidad (%).', p_cantidad, coalesce(v_decimales, 3)
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_precision';
            END IF;

            INSERT INTO existencia (producto_id, almacen_id, stock, reservado, minimo, created_at, updated_at, updated_by)
            VALUES (p_producto_id, p_almacen_id, 0, 0, 0, now(), now(), p_usuario)
            ON CONFLICT (producto_id, almacen_id) DO NOTHING;

            SELECT * INTO v_e FROM existencia WHERE producto_id = p_producto_id AND almacen_id = p_almacen_id FOR UPDATE;

            CASE p_tipo
                WHEN 'entrada', 'ajuste' THEN
                    v_e.stock := v_e.stock + p_cantidad;
                WHEN 'reserva' THEN
                    IF v_e.stock - v_e.reservado < p_cantidad THEN
                        RAISE EXCEPTION 'No hay disponible suficiente: hay %, se piden %.', v_e.stock - v_e.reservado, p_cantidad
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_disponible';
                    END IF;
                    v_e.reservado := v_e.reservado + p_cantidad;
                WHEN 'liberacion' THEN
                    v_e.reservado := v_e.reservado - p_cantidad;
                WHEN 'entrega' THEN
                    v_e.stock := v_e.stock - p_cantidad;
                    v_e.reservado := v_e.reservado - p_cantidad;
                WHEN 'venta' THEN
                    IF v_e.stock - v_e.reservado < p_cantidad THEN
                        RAISE EXCEPTION 'No hay disponible suficiente: hay %, se piden %.', v_e.stock - v_e.reservado, p_cantidad
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_disponible';
                    END IF;
                    v_e.stock := v_e.stock - p_cantidad;
                ELSE
                    RAISE EXCEPTION 'Tipo de movimiento desconocido: %', p_tipo
                        USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_inventario_tipo';
            END CASE;

            IF v_e.reservado < 0 THEN
                RAISE EXCEPTION 'No se puede liberar o entregar más de lo apartado.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_reservado';
            END IF;
            IF v_e.stock < v_e.reservado OR v_e.stock < 0 THEN
                RAISE EXCEPTION 'El físico no puede quedar por debajo de lo apartado ni en negativo.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_movimiento_disponible';
            END IF;

            UPDATE existencia
               SET stock = v_e.stock, reservado = v_e.reservado, updated_at = now(), updated_by = p_usuario
             WHERE producto_id = p_producto_id AND almacen_id = p_almacen_id
            RETURNING * INTO v_e;

            INSERT INTO movimiento_inventario (sucursal_id, almacen_id, producto_id, tipo, cantidad, motivo, usuario, pedido_id)
            VALUES (v_sucursal, p_almacen_id, p_producto_id, p_tipo, p_cantidad, nullif(btrim(p_motivo), ''), p_usuario, p_pedido_id);

            RETURN v_e;
        END;
        $$;
        REVOKE EXECUTE ON FUNCTION fn_aplicar_movimiento(uuid, uuid, text, numeric, text, text, uuid) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION fn_aplicar_movimiento(uuid, uuid, text, numeric, text, text, uuid) TO rol_admin_api;
        """;

    public const string DropAplicarMovimiento = "DROP FUNCTION fn_aplicar_movimiento(uuid, uuid, text, numeric, text, text, uuid);";

    /// <summary>DB-033: la bitácora solo crece. Nadie la edita, la borra ni la vacía.</summary>
    public const string CreateAuditLogSoloAgregar =
        """
        CREATE FUNCTION impedir_modificar_audit_log() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'La bitácora de auditoría solo admite agregar renglones.'
                USING ERRCODE = 'restrict_violation';
        END;
        $$;
        CREATE TRIGGER tg_audit_log_solo_agregar BEFORE UPDATE OR DELETE ON audit_log
            FOR EACH ROW EXECUTE FUNCTION impedir_modificar_audit_log();
        CREATE TRIGGER tg_audit_log_no_vaciar BEFORE TRUNCATE ON audit_log
            FOR EACH STATEMENT EXECUTE FUNCTION impedir_modificar_audit_log();
        """;

    public const string DropAuditLogSoloAgregar =
        """
        DROP TRIGGER tg_audit_log_no_vaciar ON audit_log;
        DROP TRIGGER tg_audit_log_solo_agregar ON audit_log;
        DROP FUNCTION impedir_modificar_audit_log();
        """;

    /// <summary>
    /// DB-027: un CP (o una colonia de ese CP) aparece una sola vez por zona. La colonia es opcional,
    /// por eso el índice usa <c>coalesce</c> (sin NULLS NOT DISTINCT, que el local no tiene).
    /// </summary>
    public const string CreateZonaCpUnica =
        "CREATE UNIQUE INDEX ux_zona_entrega_cp ON zona_entrega_cp (zona_id, cp, coalesce(lower(colonia), ''));";

    public const string DropZonaCpUnica = "DROP INDEX ux_zona_entrega_cp;";

    /// <summary>
    /// DB-028: reglas del cliente que cruzan tablas.
    /// <list type="bullet">
    /// <item>Cliente que factura: régimen y uso CFDI aplican a su tipo de persona y son compatibles.</item>
    /// <item>Un teléfono pertenece a un solo cliente (D-35): el de un cliente no puede ser el de un
    /// contacto activo de otro, ni al revés. Entre clientes y entre contactos lo cubren índices únicos.</item>
    /// </list>
    /// Semilla de tipos de venta: Contado (activo) y Crédito 30 días (inactivo hasta habilitar crédito).
    /// </summary>
    public const string CreateReglasCliente =
        """
        CREATE FUNCTION validar_datos_fiscales_cliente() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF NEW.es_generico THEN
                RETURN NEW;
            END IF;
            IF NOT EXISTS (SELECT 1 FROM sat_regimen_fiscal r WHERE r.clave = NEW.regimen_fiscal
                           AND CASE NEW.tipo_persona WHEN 'moral' THEN r.aplica_moral ELSE r.aplica_fisica END) THEN
                RAISE EXCEPTION 'El régimen fiscal % no aplica a persona %.', NEW.regimen_fiscal, NEW.tipo_persona
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_cliente_regimen_tipo_persona';
            END IF;
            IF NOT EXISTS (SELECT 1 FROM sat_uso_cfdi u WHERE u.clave = NEW.uso_cfdi
                           AND CASE NEW.tipo_persona WHEN 'moral' THEN u.aplica_moral ELSE u.aplica_fisica END) THEN
                RAISE EXCEPTION 'El uso CFDI % no aplica a persona %.', NEW.uso_cfdi, NEW.tipo_persona
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_cliente_uso_tipo_persona';
            END IF;
            IF NOT EXISTS (SELECT 1 FROM sat_regimen_fiscal_uso_cfdi x
                           WHERE x.regimen_fiscal_clave = NEW.regimen_fiscal AND x.uso_cfdi_clave = NEW.uso_cfdi) THEN
                RAISE EXCEPTION 'El uso CFDI % no es compatible con el régimen %.', NEW.uso_cfdi, NEW.regimen_fiscal
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_cliente_uso_regimen';
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_cliente_datos_fiscales
            BEFORE INSERT OR UPDATE OF es_generico, tipo_persona, regimen_fiscal, uso_cfdi ON cliente
            FOR EACH ROW EXECUTE FUNCTION validar_datos_fiscales_cliente();

        CREATE FUNCTION validar_telefono_cliente() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            IF TG_TABLE_NAME = 'cliente' THEN
                IF EXISTS (SELECT 1 FROM cliente_contacto k
                            WHERE k.telefono = NEW.telefono AND k.activo AND k.cliente_id <> NEW.id) THEN
                    RAISE EXCEPTION 'El teléfono % ya es de un contacto de otro cliente.', NEW.telefono
                        USING ERRCODE = 'unique_violation', CONSTRAINT = 'ux_telefono_cliente';
                END IF;
            ELSIF NEW.activo AND NEW.telefono IS NOT NULL THEN
                IF EXISTS (SELECT 1 FROM cliente c WHERE c.telefono = NEW.telefono AND c.id <> NEW.cliente_id) THEN
                    RAISE EXCEPTION 'El teléfono % ya es de otro cliente.', NEW.telefono
                        USING ERRCODE = 'unique_violation', CONSTRAINT = 'ux_telefono_cliente';
                END IF;
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_cliente_telefono BEFORE INSERT OR UPDATE OF telefono ON cliente
            FOR EACH ROW EXECUTE FUNCTION validar_telefono_cliente();
        CREATE TRIGGER tg_contacto_telefono BEFORE INSERT OR UPDATE OF telefono, activo, cliente_id ON cliente_contacto
            FOR EACH ROW EXECUTE FUNCTION validar_telefono_cliente();

        INSERT INTO tipo_venta (id, clave, nombre, es_credito, dias_credito, metodo_pago_sat, forma_pago_sat, activo, created_at, updated_at, updated_by)
        VALUES (md5('tipo_venta:CONT')::uuid, 'CONT', 'Contado', false, 0, 'PUE', NULL, true, now(), now(), 'system'),
               (md5('tipo_venta:CRED30')::uuid, 'CRED30', 'Crédito 30 días', true, 30, 'PPD', '99', false, now(), now(), 'system')
        ON CONFLICT (clave) DO NOTHING;
        """;

    public const string DropReglasCliente =
        """
        DROP TRIGGER tg_contacto_telefono ON cliente_contacto;
        DROP TRIGGER tg_cliente_telefono ON cliente;
        DROP FUNCTION validar_telefono_cliente();
        DROP TRIGGER tg_cliente_datos_fiscales ON cliente;
        DROP FUNCTION validar_datos_fiscales_cliente();
        """;

    /// <summary>
    /// DB-030: las copias de la línea de pedido son inmutables (RN-C15). Solo se permite borrar la
    /// línea junto con su pedido.
    /// </summary>
    public const string CreateLineaInmutable =
        """
        CREATE FUNCTION impedir_cambiar_linea_pedido() RETURNS trigger
        LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'Las líneas de un pedido no se modifican: guardan el precio y los datos con los que se pidió.'
                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_linea_pedido_inmutable';
        END;
        $$;
        CREATE TRIGGER tg_linea_pedido_inmutable
            BEFORE UPDATE OF pedido_id, producto_id, nombre, sku, unidad, clave_prod_serv, precio_unitario, cantidad, subtotal
            ON linea_pedido FOR EACH ROW EXECUTE FUNCTION impedir_cambiar_linea_pedido();
        """;

    public const string DropLineaInmutable =
        """
        DROP TRIGGER tg_linea_pedido_inmutable ON linea_pedido;
        DROP FUNCTION impedir_cambiar_linea_pedido();
        """;

    /// <summary>
    /// DB-032: cada cambio de estado_pago o estado_entrega queda en historial_pedido. El usuario es
    /// el updated_by del pedido ("system" si no hay); el motivo se pasa en la transacción con
    /// <c>SET LOCAL sitio.motivo = '…'</c>.
    /// </summary>
    public const string CreateHistorialPedido =
        """
        CREATE FUNCTION registrar_historial_pedido() RETURNS trigger
        LANGUAGE plpgsql AS $$
        DECLARE
            v_usuario text := coalesce(nullif(btrim(NEW.updated_by), ''), 'system');
            v_motivo text := nullif(btrim(current_setting('sitio.motivo', true)), '');
        BEGIN
            IF TG_OP = 'INSERT' THEN
                INSERT INTO historial_pedido (pedido_id, campo, valor_anterior, valor_nuevo, motivo, usuario)
                VALUES (NEW.id, 'estado_pago', NULL, NEW.estado_pago, v_motivo, v_usuario),
                       (NEW.id, 'estado_entrega', NULL, NEW.estado_entrega, v_motivo, v_usuario);
                RETURN NEW;
            END IF;
            IF NEW.estado_pago IS DISTINCT FROM OLD.estado_pago THEN
                INSERT INTO historial_pedido (pedido_id, campo, valor_anterior, valor_nuevo, motivo, usuario)
                VALUES (NEW.id, 'estado_pago', OLD.estado_pago, NEW.estado_pago, v_motivo, v_usuario);
            END IF;
            IF NEW.estado_entrega IS DISTINCT FROM OLD.estado_entrega THEN
                INSERT INTO historial_pedido (pedido_id, campo, valor_anterior, valor_nuevo, motivo, usuario)
                VALUES (NEW.id, 'estado_entrega', OLD.estado_entrega, NEW.estado_entrega, v_motivo, v_usuario);
            END IF;
            RETURN NEW;
        END;
        $$;
        CREATE TRIGGER tg_pedido_historial
            AFTER INSERT OR UPDATE OF estado_pago, estado_entrega ON pedido
            FOR EACH ROW EXECUTE FUNCTION registrar_historial_pedido();
        """;

    public const string DropHistorialPedido =
        """
        DROP TRIGGER tg_pedido_historial ON pedido;
        DROP FUNCTION registrar_historial_pedido();
        """;

    /// <summary>
    /// DB-046: búsqueda de productos en el admin por nombre (sin acentos), SKU o código de barras en
    /// cualquier parte del texto (LIKE '%…%') con índices trigram. La extensión vive en <c>public</c>
    /// (en Supabase también se puede) y la clase de operadores se nombra completa para no depender
    /// del search_path.
    /// </summary>
    public const string CreateIndicesBusquedaProducto =
        """
        CREATE EXTENSION IF NOT EXISTS pg_trgm WITH SCHEMA public;
        CREATE INDEX ix_producto_nombre_trgm ON producto USING gin (normalizar_nombre(nombre) public.gin_trgm_ops);
        CREATE INDEX ix_producto_sku_trgm ON producto USING gin (sku public.gin_trgm_ops);
        CREATE INDEX ix_producto_codigo_barras_trgm ON producto USING gin (codigo_barras public.gin_trgm_ops);
        """;

    public const string DropIndicesBusquedaProducto =
        """
        DROP INDEX ix_producto_codigo_barras_trgm;
        DROP INDEX ix_producto_sku_trgm;
        DROP INDEX ix_producto_nombre_trgm;
        """;
}
