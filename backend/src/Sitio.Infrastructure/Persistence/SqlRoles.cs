namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Roles de PostgreSQL con privilegios mínimos (DB-003, RNF-05). Son roles de grupo
/// (<c>NOLOGIN</c>): no tienen contraseña ni se conectan. Cada aplicación se conecta con su propio
/// usuario con LOGIN, miembro de uno de ellos, que se crea fuera de las migraciones (ver
/// backend/README.md), así ninguna contraseña queda en el repositorio.
/// </summary>
/// <remarks>
/// Los roles son del servidor y no de la base, así que se crean solo si no existen y el Down no los
/// borra (pueden tener privilegios en otras bases o esquemas). Los privilegios sí son del esquema
/// actual (<c>current_schema()</c>), que en las pruebas es el esquema temporal de cada corrida.
/// </remarks>
public static class SqlRoles
{
    public const string AdminApi = "rol_admin_api";
    public const string Public = "rol_public";
    public const string Cron = "rol_cron";

    /// <summary>Tablas que la API de admin solo lee: catálogos del SAT que cargan las migraciones.</summary>
    private const string TablasSoloLectura = "tablename LIKE 'sat\\_%'";

    public const string Create =
        $$"""
        DO $$
        DECLARE
            v_rol text;
        BEGIN
            FOREACH v_rol IN ARRAY ARRAY['{{AdminApi}}', '{{Public}}', '{{Cron}}'] LOOP
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_rol) THEN
                    BEGIN
                        EXECUTE format('CREATE ROLE %I NOLOGIN', v_rol);
                    EXCEPTION WHEN duplicate_object OR unique_violation THEN
                        NULL; -- otra migración (otro esquema o base) lo creó al mismo tiempo
                    END;
                END IF;
            END LOOP;
        END;
        $$;

        DO $$
        DECLARE
            s text := current_schema();
            v_rol text;
            v_tabla text;
        BEGIN
            -- Nadie más que los roles de la app usa el esquema. En Supabase, anon y authenticated
            -- (los roles de PostgREST) tampoco: el sitio no expone la BD por la API de Supabase.
            EXECUTE format('REVOKE ALL ON SCHEMA %I FROM PUBLIC', s);
            FOREACH v_rol IN ARRAY ARRAY['anon', 'authenticated'] LOOP
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_rol) THEN
                    EXECUTE format('REVOKE ALL ON SCHEMA %I FROM %I', s, v_rol);
                    EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA %I FROM %I', s, v_rol);
                    EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA %I FROM %I', s, v_rol);
                    EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON TABLES FROM %I', s, v_rol);
                    EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON SEQUENCES FROM %I', s, v_rol);
                END IF;
            END LOOP;

            EXECUTE format('GRANT USAGE ON SCHEMA %I TO {{AdminApi}}, {{Public}}, {{Cron}}', s);

            -- API de admin: CRUD en las tablas de la app, hoy y las que creen migraciones futuras.
            EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO {{AdminApi}}', s);
            EXECUTE format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO {{AdminApi}}', s);
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {{AdminApi}}', s);
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT USAGE, SELECT ON SEQUENCES TO {{AdminApi}}', s);

            -- Excepciones: catálogos SAT de solo lectura, historial de migraciones sin acceso,
            -- bitácora sin cambios ni borrado, registros únicos y métodos de pago sin borrado.
            FOR v_tabla IN SELECT tablename FROM pg_tables WHERE schemaname = s AND {{TablasSoloLectura}} LOOP
                EXECUTE format('REVOKE INSERT, UPDATE, DELETE ON %I.%I FROM {{AdminApi}}', s, v_tabla);
            END LOOP;
            EXECUTE format('REVOKE ALL ON %I.%I FROM {{AdminApi}}', s, '__EFMigrationsHistory');
            EXECUTE format('REVOKE UPDATE, DELETE ON %I.audit_log FROM {{AdminApi}}', s);
            FOREACH v_tabla IN ARRAY ARRAY['site_settings', 'footer_settings', 'tema_configuracion', 'store_settings', 'metodo_pago'] LOOP
                EXECUTE format('REVOKE DELETE ON %I.%I FROM {{AdminApi}}', s, v_tabla);
            END LOOP;

            -- rol_public y rol_cron no tienen privilegios sobre tablas: el sitio público lee vistas
            -- (DB-034, DB-048) y ejecuta funciones (DB-044) que se le conceden una por una.
        END;
        $$;
        """;

    public const string Drop =
        $$"""
        DO $$
        DECLARE
            s text := current_schema();
        BEGIN
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON TABLES FROM {{AdminApi}}', s);
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON SEQUENCES FROM {{AdminApi}}', s);
            EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA %I FROM {{AdminApi}}, {{Public}}, {{Cron}}', s);
            EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA %I FROM {{AdminApi}}, {{Public}}, {{Cron}}', s);
            EXECUTE format('REVOKE ALL ON SCHEMA %I FROM {{AdminApi}}, {{Public}}, {{Cron}}', s);
        END;
        $$;
        """;

    /// <summary>DB-048: tema efectivo para el sitio público. Solo rol_public la lee (y la API de admin, sin escribir).</summary>
    public const string CreateVistaPublicaTema =
        $$"""
        CREATE VIEW v_public_tema AS
        SELECT p.clave AS paleta_clave,
               coalesce(c.color_marca, p.color_marca) AS color_marca,
               coalesce(c.color_acento, p.color_acento) AS color_acento,
               c.logo_clave,
               c.logo_alt,
               greatest(c.updated_at, p.updated_at) AS updated_at
          FROM tema_configuracion c
          JOIN paleta_tema p ON p.id = c.paleta_id;

        REVOKE ALL ON v_public_tema FROM {{AdminApi}};
        GRANT SELECT ON v_public_tema TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistaPublicaTema = "DROP VIEW v_public_tema;";

    /// <summary>
    /// DB-007: la página pública en un solo documento JSON (contrato del doc 01 §10): Home,
    /// secciones visibles en orden con sus imágenes, y footer con las redes visibles. Las imágenes
    /// van como clave + dimensiones; Nuxt arma las URL y el srcset. No expone ids internos de
    /// imágenes, auditoría ni el texto del aviso de privacidad (solo si existe).
    /// </summary>
    public const string CreateVistaPublicaPagina =
        $$"""
        CREATE VIEW v_public_page AS
        SELECT jsonb_build_object(
            'home', jsonb_build_object(
                'title', s.title,
                'objective', s.objective,
                'heroImage', CASE WHEN s.hero_image_key IS NULL THEN NULL
                                  ELSE jsonb_build_object('key', s.hero_image_key, 'alt', s.hero_image_alt) END),
            'sections', coalesce((
                SELECT jsonb_agg(jsonb_build_object(
                           'id', sec.id,
                           'title', sec.title,
                           'description', sec.description,
                           'layout', sec.layout,
                           'images', coalesce((
                               SELECT jsonb_agg(jsonb_build_object(
                                          'key', i.image_key, 'alt', i.alt_text, 'caption', i.caption,
                                          'width', i.width, 'height', i.height) ORDER BY i.sort_order)
                                 FROM section_image i WHERE i.section_id = sec.id), '[]'::jsonb))
                       ORDER BY sec.sort_order)
                  FROM section sec WHERE sec.is_visible), '[]'::jsonb),
            'footer', jsonb_build_object(
                'logo', CASE WHEN f.logo_image_key IS NULL THEN NULL
                             ELSE jsonb_build_object('key', f.logo_image_key, 'alt', f.logo_alt) END,
                'tagline', f.tagline,
                'phone', f.phone,
                'email', f.email,
                'address', f.address,
                'mapsUrl', f.maps_url,
                'whatsapp', CASE WHEN f.whatsapp_number IS NULL THEN NULL
                                 ELSE jsonb_build_object('number', f.whatsapp_number, 'message', f.whatsapp_message) END,
                'businessHours', f.business_hours,
                'copyrightName', f.copyright_name,
                'hasPrivacyNotice', f.privacy_notice IS NOT NULL,
                'socialLinks', coalesce((
                    SELECT jsonb_agg(jsonb_build_object('network', l.network, 'label', l.label, 'url', l.url) ORDER BY l.sort_order)
                      FROM social_link l WHERE l.is_visible), '[]'::jsonb)),
            'updatedAt', greatest(
                s.updated_at, f.updated_at,
                (SELECT max(updated_at) FROM section),
                (SELECT max(updated_at) FROM section_image),
                (SELECT max(updated_at) FROM social_link))
        ) AS page
          FROM site_settings s
         CROSS JOIN footer_settings f;

        REVOKE ALL ON v_public_page FROM {{AdminApi}};
        GRANT SELECT ON v_public_page TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistaPublicaPagina = "DROP VIEW v_public_page;";

    /// <summary>PUB-010: el texto del aviso de privacidad (solo si existe), para rol_public.</summary>
    public const string CreateVistaAvisoPrivacidad =
        $$"""
        CREATE VIEW v_public_aviso_privacidad AS
        SELECT privacy_notice AS texto, updated_at
          FROM footer_settings
         WHERE privacy_notice IS NOT NULL;

        REVOKE ALL ON v_public_aviso_privacidad FROM {{AdminApi}};
        GRANT SELECT ON v_public_aviso_privacidad TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistaAvisoPrivacidad = "DROP VIEW v_public_aviso_privacidad;";

    /// <summary>
    /// PUB-013: lo que el sitio público necesita para la tienda además del catálogo: sucursales
    /// activas (con sus datos de contacto, sin encargado ni auditoría), marcas activas con productos
    /// públicos y métodos de pago activos con su vencimiento.
    /// </summary>
    public const string CreateVistasPublicasTienda =
        $$"""
        CREATE VIEW v_public_sucursal AS
        SELECT s.id, s.abreviatura, s.nombre, s.direccion, s.telefono, s.horario, s.mapa_url, s.codigo_postal
          FROM sucursal s
          JOIN empresa e ON e.id = s.empresa_id AND e.activa
         WHERE s.activa;

        CREATE VIEW v_public_marca AS
        SELECT m.slug, m.nombre, m.orden, count(*) AS productos
          FROM marca m
          JOIN producto_marca pm ON pm.marca_id = m.id
          JOIN v_public_producto vp ON vp.id = pm.producto_id
         WHERE m.activa
         GROUP BY m.id;

        CREATE VIEW v_public_metodo_pago AS
        SELECT clave, nombre, vencimiento_minutos, orden
          FROM metodo_pago
         WHERE activo;

        REVOKE ALL ON v_public_sucursal, v_public_marca, v_public_metodo_pago FROM {{AdminApi}};
        GRANT SELECT ON v_public_sucursal, v_public_marca, v_public_metodo_pago TO {{AdminApi}}, {{Public}};
        """;

    /// <summary>
    /// PUB-014/PUB-015: lo disponible de cada producto público por sucursal activa. Como en
    /// v_public_producto, solo vende el almacén principal de cada sucursal.
    /// </summary>
    public const string CreateVistaDisponibilidad =
        $$"""
        CREATE VIEW v_public_disponibilidad AS
        SELECT e.producto_id, a.sucursal_id, sum(e.stock - e.reservado) AS disponible
          FROM existencia e
          JOIN almacen a ON a.id = e.almacen_id AND a.activo AND a.es_principal
          JOIN v_public_sucursal s ON s.id = a.sucursal_id
          JOIN v_public_producto p ON p.id = e.producto_id
         GROUP BY e.producto_id, a.sucursal_id;

        REVOKE ALL ON v_public_disponibilidad FROM {{AdminApi}};
        GRANT SELECT ON v_public_disponibilidad TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistaDisponibilidad = "DROP VIEW v_public_disponibilidad;";

    /// <summary>PUB-034: catálogo de códigos postales para el checkout (colonias por CP).</summary>
    public const string CreateVistaCodigoPostal =
        $$"""
        CREATE VIEW v_public_codigo_postal AS
        SELECT cp, asentamiento, tipo_asentamiento, municipio, estado, ciudad FROM codigo_postal;

        REVOKE ALL ON v_public_codigo_postal FROM {{AdminApi}};
        GRANT SELECT ON v_public_codigo_postal TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistaCodigoPostal = "DROP VIEW v_public_codigo_postal;";

    /// <summary>
    /// PUB-026: zonas de entrega activas de cada sucursal pública, con costo y compra mínima, para el
    /// paso Entrega del checkout. fn_crear_pedido vuelve a validar la zona contra la sucursal.
    /// </summary>
    public const string CreateVistaZonaEntrega =
        $$"""
        CREATE VIEW v_public_zona_entrega AS
        SELECT z.id, z.sucursal_id, z.nombre, z.costo, z.minimo_compra
          FROM zona_entrega z
          JOIN v_public_sucursal s ON s.id = z.sucursal_id
         WHERE z.activa;

        REVOKE ALL ON v_public_zona_entrega FROM {{AdminApi}};
        GRANT SELECT ON v_public_zona_entrega TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistaZonaEntrega = "DROP VIEW v_public_zona_entrega;";

    /// <summary>
    /// PUB-028: catálogos del SAT para "Necesito factura": regímenes con el tipo de persona al que
    /// aplican y los usos de CFDI que admite cada uno. Son catálogos públicos, sin datos personales.
    /// </summary>
    public const string CreateVistasSatPublicas =
        $$"""
        CREATE VIEW v_public_regimen_fiscal AS
        SELECT r.clave, r.descripcion, r.aplica_fisica, r.aplica_moral,
               coalesce((SELECT jsonb_agg(x.uso_cfdi_clave ORDER BY x.uso_cfdi_clave)
                           FROM sat_regimen_fiscal_uso_cfdi x WHERE x.regimen_fiscal_clave = r.clave), '[]'::jsonb) AS usos
          FROM sat_regimen_fiscal r;

        CREATE VIEW v_public_uso_cfdi AS
        SELECT u.clave, u.descripcion, u.aplica_fisica, u.aplica_moral FROM sat_uso_cfdi u;

        REVOKE ALL ON v_public_regimen_fiscal, v_public_uso_cfdi FROM {{AdminApi}};
        GRANT SELECT ON v_public_regimen_fiscal, v_public_uso_cfdi TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistasSatPublicas = "DROP VIEW v_public_uso_cfdi; DROP VIEW v_public_regimen_fiscal;";

    /// <summary>
    /// DB-042: datos para volver a pagar con tarjeta (nueva preferencia de Mercado Pago) a partir
    /// del token público. Solo si el pago sigue pendiente y no ha vencido; si no, la excepción
    /// <c>pedido_no_reintentable</c>. SECURITY DEFINER: el sitio no lee la tabla pedido.
    /// </summary>
    public const string CreateFnReintentarPago =
        $$"""
        CREATE FUNCTION fn_reintentar_pago(p_token text)
        RETURNS TABLE (pedido_id uuid, folio bigint, total numeric, cliente_nombre text, cliente_correo text,
                       expires_at timestamptz, lineas jsonb)
        LANGUAGE plpgsql STABLE SECURITY DEFINER SET search_path FROM CURRENT AS $$
        DECLARE
            v pedido;
        BEGIN
            SELECT * INTO v FROM pedido p WHERE p.token = p_token;
            IF NOT FOUND OR v.metodo_pago <> 'tarjeta' OR v.estado_pago <> 'pendiente'
               OR v.expires_at IS NULL OR v.expires_at <= now() THEN
                RAISE EXCEPTION 'El pedido no se puede volver a pagar: ya está pagado, venció o no es con tarjeta.'
                    USING ERRCODE = 'check_violation', CONSTRAINT = 'pedido_no_reintentable';
            END IF;
            RETURN QUERY
            SELECT v.id, v.folio, v.total, v.cliente_nombre::text, v.cliente_correo::text, v.expires_at,
                   coalesce((SELECT jsonb_agg(jsonb_build_object('nombre', l.nombre, 'cantidad', l.cantidad,
                                                                  'precio', l.precio_unitario, 'unidad', l.unidad) ORDER BY l.nombre)
                               FROM linea_pedido l WHERE l.pedido_id = v.id), '[]'::jsonb);
        END;
        $$;

        REVOKE ALL ON FUNCTION fn_reintentar_pago(text) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION fn_reintentar_pago(text) TO {{AdminApi}}, {{Public}};
        """;

    public const string DropFnReintentarPago = "DROP FUNCTION fn_reintentar_pago(text);";

    /// <summary>
    /// PUB-014: búsqueda del catálogo público. El término se normaliza igual que <c>busqueda</c> (sin
    /// acentos) y se escapan los comodines de LIKE. Orden: relevancia (empieza con el término, lo
    /// contiene en el nombre, en otro campo), precio o nombre. Con sucursal, el disponible es el de
    /// su almacén principal; sin ella, el total. <c>total</c> repite el número de coincidencias.
    /// </summary>
    public const string CreateFnPublicProductos =
        $$"""
        CREATE FUNCTION fn_public_productos(p_q text, p_categoria text, p_marca text, p_sucursal uuid,
                                            p_orden text, p_limite int, p_desplazamiento int)
        RETURNS TABLE (slug text, nombre text, descripcion_corta text, precio numeric, unidad_abreviatura text,
                       unidad_decimales int, unidad_cantidad_minima numeric, unidad_incremento numeric,
                       disponible numeric, imagen jsonb, categorias jsonb, marcas jsonb, total bigint)
        LANGUAGE sql STABLE AS $$
            WITH t AS (
                SELECT replace(replace(replace(normalizar_nombre(nullif(btrim(p_q), '')), '\', '\'), '%', '\%'), '_', '\_') AS q
            ), f AS (
                SELECT p.*,
                       CASE WHEN p_sucursal IS NULL THEN p.disponible ELSE coalesce(d.disponible, 0) END AS disp,
                       CASE WHEN t.q IS NULL THEN 0
                            WHEN normalizar_nombre(p.nombre) LIKE t.q || '%' THEN 0
                            WHEN normalizar_nombre(p.nombre) LIKE '%' || t.q || '%' THEN 1
                            ELSE 2 END AS relevancia
                  FROM v_public_producto p
                 CROSS JOIN t
                  LEFT JOIN v_public_disponibilidad d ON d.producto_id = p.id AND d.sucursal_id = p_sucursal
                 WHERE (t.q IS NULL OR p.busqueda LIKE '%' || t.q || '%')
                   AND (p_categoria IS NULL OR p.categorias @> jsonb_build_array(jsonb_build_object('slug', p_categoria)))
                   AND (p_marca IS NULL OR p.marcas @> jsonb_build_array(jsonb_build_object('slug', p_marca)))
            )
            SELECT f.slug::text, f.nombre::text, f.descripcion_corta::text, f.precio::numeric, f.unidad_abreviatura::text,
                   f.unidad_decimales::int, f.unidad_cantidad_minima::numeric, f.unidad_incremento::numeric,
                   f.disp::numeric, f.imagenes -> 0, f.categorias, f.marcas, count(*) OVER ()
              FROM f
             ORDER BY CASE WHEN p_orden = 'precio_asc' THEN f.precio END ASC NULLS LAST,
                      CASE WHEN p_orden = 'precio_desc' THEN f.precio END DESC NULLS LAST,
                      CASE WHEN p_orden = 'relevancia' THEN f.relevancia END,
                      normalizar_nombre(f.nombre), f.slug
             LIMIT p_limite OFFSET p_desplazamiento
        $$;

        REVOKE ALL ON FUNCTION fn_public_productos(text, text, text, uuid, text, int, int) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION fn_public_productos(text, text, text, uuid, text, int, int) TO {{AdminApi}}, {{Public}};
        """;

    public const string DropFnPublicProductos = "DROP FUNCTION fn_public_productos(text, text, text, uuid, text, int, int);";

    public const string DropVistasPublicasTienda = "DROP VIEW v_public_metodo_pago; DROP VIEW v_public_marca; DROP VIEW v_public_sucursal;";

    /// <summary>
    /// DB-034: catálogo de la tienda en línea. Solo productos publicados y con "vender en línea".
    /// <list type="bullet">
    /// <item><c>disponible</c> = suma de físico − apartado en el almacén principal A01 de cada
    /// sucursal activa de una empresa activa; las bodegas secundarias no cuentan para la venta en
    /// línea. Sin existencias es 0 y el sitio lo muestra como agotado (no se oculta).</item>
    /// <item>Imágenes con la principal primero; categorías (la principal primero) y marcas solo
    /// activas.</item>
    /// <item><c>busqueda</c>: nombre, SKU, código de barras, descripción corta, marcas y categorías
    /// normalizados con <c>normalizar_nombre</c>; el sitio normaliza el término igual y usa LIKE.</item>
    /// </list>
    /// No expone datos fiscales (clave SAT, objeto de impuesto, IVA), estado ni auditoría.
    /// </summary>
    public const string CreateVistasPublicasCatalogo =
        $$"""
        CREATE VIEW v_public_producto AS
        SELECT p.id,
               p.slug,
               p.sku,
               p.nombre,
               p.descripcion_corta,
               p.descripcion,
               p.precio,
               u.abreviatura AS unidad_abreviatura,
               u.nombre AS unidad_nombre,
               u.nombre_plural AS unidad_nombre_plural,
               u.decimales AS unidad_decimales,
               u.cantidad_minima AS unidad_cantidad_minima,
               u.incremento AS unidad_incremento,
               coalesce(d.disponible, 0) AS disponible,
               img.imagenes,
               cat.categorias,
               mar.marcas,
               normalizar_nombre(concat_ws(' ', p.nombre, p.sku, p.codigo_barras, p.descripcion_corta, mar.nombres, cat.nombres)) AS busqueda,
               p.published_at,
               p.updated_at
          FROM producto p
          JOIN unidad_medida u ON u.id = p.unidad_medida_id
          LEFT JOIN LATERAL (
                SELECT sum(e.stock - e.reservado) AS disponible
                  FROM existencia e
                  JOIN almacen a ON a.id = e.almacen_id AND a.es_principal AND a.activo
                  JOIN sucursal s ON s.id = a.sucursal_id AND s.activa
                  JOIN empresa em ON em.id = s.empresa_id AND em.activa
                 WHERE e.producto_id = p.id) d ON true
         CROSS JOIN LATERAL (
                SELECT coalesce(jsonb_agg(jsonb_build_object(
                           'key', i.imagen_clave, 'alt', i.texto_alternativo, 'width', i.ancho, 'height', i.alto)
                           ORDER BY i.es_principal DESC, i.orden), '[]'::jsonb) AS imagenes
                  FROM producto_imagen i
                 WHERE i.producto_id = p.id) img
         CROSS JOIN LATERAL (
                SELECT coalesce(jsonb_agg(jsonb_build_object('slug', c.slug, 'nombre', c.nombre)
                           ORDER BY pc.es_principal DESC, c.orden, c.nombre), '[]'::jsonb) AS categorias,
                       string_agg(c.nombre, ' ') AS nombres
                  FROM producto_categoria pc
                  JOIN categoria c ON c.id = pc.categoria_id AND c.activa
                 WHERE pc.producto_id = p.id) cat
         CROSS JOIN LATERAL (
                SELECT coalesce(jsonb_agg(jsonb_build_object('slug', m.slug, 'nombre', m.nombre)
                           ORDER BY pm.orden), '[]'::jsonb) AS marcas,
                       string_agg(m.nombre, ' ') AS nombres
                  FROM producto_marca pm
                  JOIN marca m ON m.id = pm.marca_id AND m.activa
                 WHERE pm.producto_id = p.id) mar
         WHERE p.estado = 'publicado' AND p.vender_en_linea;

        CREATE VIEW v_public_categoria AS
        SELECT c.slug, c.nombre, c.orden, c.mostrar_en_menu, count(*) AS productos
          FROM categoria c
          JOIN producto_categoria pc ON pc.categoria_id = c.id
          JOIN v_public_producto vp ON vp.id = pc.producto_id
         WHERE c.activa
         GROUP BY c.id;

        CREATE VIEW v_public_tienda AS
        SELECT t.tienda_abierta, t.mensaje_cerrada, t.umbral_pocas_existencias, t.whatsapp_pedidos
          FROM store_settings t;

        REVOKE ALL ON v_public_producto, v_public_categoria, v_public_tienda FROM {{AdminApi}};
        GRANT SELECT ON v_public_producto, v_public_categoria, v_public_tienda TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistasPublicasCatalogo =
        "DROP VIEW v_public_tienda; DROP VIEW v_public_categoria; DROP VIEW v_public_producto;";

    /// <summary>DB-044: lista blanca y aislamiento de funciones públicas de pedidos.</summary>
    public const string HardeningPedidosSql =
        $$"""
        ALTER FUNCTION fn_crear_pedido(jsonb) SET search_path FROM CURRENT;
        ALTER FUNCTION fn_consultar_pedido_token(text) SET search_path FROM CURRENT;
        ALTER FUNCTION fn_reintentar_pago(text) SET search_path FROM CURRENT;
        ALTER FUNCTION fn_registrar_pago_mp(text,uuid,numeric,text,jsonb) SET search_path FROM CURRENT;

        REVOKE EXECUTE ON FUNCTION fn_crear_pedido(jsonb) FROM PUBLIC;
        REVOKE EXECUTE ON FUNCTION fn_consultar_pedido_token(text) FROM PUBLIC;
        REVOKE EXECUTE ON FUNCTION fn_reintentar_pago(text) FROM PUBLIC;
        REVOKE EXECUTE ON FUNCTION fn_registrar_pago_mp(text,uuid,numeric,text,jsonb) FROM PUBLIC;
        REVOKE EXECUTE ON FUNCTION fn_aplicar_movimiento(uuid,uuid,text,numeric,text,text,uuid) FROM PUBLIC;
        REVOKE EXECUTE ON FUNCTION fn_convertir_reserva_venta(uuid,text) FROM PUBLIC;
        REVOKE EXECUTE ON FUNCTION fn_liberar_reserva(uuid,text) FROM PUBLIC;
        REVOKE EXECUTE ON FUNCTION fn_expirar_pedidos() FROM PUBLIC;

        GRANT EXECUTE ON FUNCTION fn_crear_pedido(jsonb) TO {{AdminApi}}, {{Public}};
        GRANT EXECUTE ON FUNCTION fn_consultar_pedido_token(text) TO {{AdminApi}}, {{Public}};
        GRANT EXECUTE ON FUNCTION fn_reintentar_pago(text) TO {{AdminApi}}, {{Public}};
        GRANT EXECUTE ON FUNCTION fn_registrar_pago_mp(text,uuid,numeric,text,jsonb) TO {{AdminApi}};
        GRANT EXECUTE ON FUNCTION fn_expirar_pedidos() TO {{Cron}};
        """;
}
