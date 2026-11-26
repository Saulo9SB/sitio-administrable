namespace Sitio.Integration.Tests.Database;

/// <summary>
/// QA-001: datos base para pruebas de integración, en SQL, para ejecutarse dentro de la transacción
/// que la prueba revierte (cada prueba arranca limpia). Ids deterministas (<c>md5('qa:…')</c>) para
/// referirse a ellos sin consultarlos:
/// <list type="bullet">
/// <item>1 empresa; 2 sucursales (CENTRO y NORTE) con 3 almacenes: CENTRO-A01, CENTRO-A02 y NORTE-A01.</item>
/// <item>5 productos: 3 por pieza (sin decimales) y 2 por kilo (3 decimales).</item>
/// <item>Un usuario por rol: Administrador (sin sucursal), Encargado, Vendedor y Almacenista (CENTRO).</item>
/// </list>
/// </summary>
public static class DatosPrueba
{
    public static string Id(string clave) => $"md5('qa:{clave}')::uuid";

    public static readonly string Empresa = Id("empresa");
    public static readonly string Centro = Id("sucursal:centro");
    public static readonly string Norte = Id("sucursal:norte");
    public static readonly string CentroA02 = Id("almacen:centro:a02");

    /// <summary>A01 de una sucursal (lo crea el trigger de DB-014, con id propio).</summary>
    public static string A01(string sucursal) => $"(SELECT id FROM almacen WHERE sucursal_id = {sucursal} AND codigo = 'A01')";

    public static readonly string[] ProductosPieza = [Id("producto:martillo"), Id("producto:pinza"), Id("producto:desarmador")];
    public static readonly string[] ProductosKilo = [Id("producto:clavo"), Id("producto:alambre")];

    public static string Producto(int i) => i < 3 ? ProductosPieza[i] : ProductosKilo[i - 3];

    public static readonly string Base = Construir();

    private static string Construir()
    {
        var sql = new System.Text.StringBuilder();
        sql.AppendLine(
            "INSERT INTO empresa (id, abreviatura, razon_social, tipo_persona, rfc, regimen_fiscal, uso_cfdi, codigo_postal_fiscal, activa, created_at, updated_at, updated_by) " +
            $"VALUES ({Empresa}, 'QAEMP', 'EMPRESA DE PRUEBA', 'moral', 'QAE150312AB1', '601', 'G03', '37000', true, now(), now(), 'qa');");
        foreach (var (id, abreviatura, nombre) in new[] { (Centro, "CENTRO", "Sucursal Centro"), (Norte, "NORTE", "Sucursal Norte") })
        {
            sql.AppendLine(
                "INSERT INTO sucursal (id, empresa_id, abreviatura, nombre, activa, created_at, updated_at, updated_by) " +
                $"VALUES ({id}, {Empresa}, '{abreviatura}', '{nombre}', true, now(), now(), 'qa');");
        }

        sql.AppendLine(
            "INSERT INTO almacen (id, sucursal_id, codigo, nombre, es_principal, activo, created_at, updated_at, updated_by) " +
            $"VALUES ({CentroA02}, {Centro}, 'A02', 'Bodega', false, true, now(), now(), 'qa');");

        string[] nombres = ["Martillo", "Pinza", "Desarmador", "Clavo", "Alambre"];
        for (var i = 0; i < nombres.Length; i++)
        {
            var unidad = i < 3 ? "PZA" : "KG";
            sql.AppendLine(
                "INSERT INTO producto (id, nombre, slug, estado, unidad_medida_id, vender_en_linea, created_at, updated_at, updated_by) " +
                $"VALUES ({Producto(i)}, '{nombres[i]} QA', 'qa-{nombres[i].ToLowerInvariant()}', 'borrador', (SELECT id FROM unidad_medida WHERE clave = '{unidad}'), false, now(), now(), 'qa');");
        }

        foreach (var (rol, sucursal) in new[] { ("administrador", "NULL"), ("encargado", Centro), ("vendedor", Centro), ("almacenista", Centro) })
        {
            var correo = $"{rol}@qa.test";
            sql.AppendLine(
                "INSERT INTO usuario (id, nombre, rol_id, sucursal_id, activo, debe_cambiar_contrasena, user_name, normalized_user_name, email, normalized_email, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count, created_at, updated_at, updated_by) " +
                $"VALUES ({Id("usuario:" + rol)}, 'QA {rol}', md5('rol:{rol}')::uuid, {sucursal}, true, false, '{correo}', upper('{correo}'), '{correo}', upper('{correo}'), true, false, false, true, 0, now(), now(), 'qa');");
        }

        return sql.ToString();
    }
}
