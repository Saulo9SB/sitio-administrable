using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sitio.AdminApi.Modules;
using Sitio.Application.Catalogos;
using Sitio.Domain.Seguridad;
using Sitio.Integration.Tests.Database;
using static Sitio.Integration.Tests.Api.ProductosApiTests;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// API-038 (importación de productos en simulación: parseo y validación por fila sin guardar) y API-046
/// (exportación CSV/XLSX con la misma plantilla y fórmulas neutralizadas).
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ProductosImportacionApiTests(PostgreSqlFixture db) : ProductosTestBase(db)
{
    private const string Importar = $"{Productos}/import?dryRun=true";

    private static readonly string Encabezado = string.Join(',', PlantillaProductos.Columnas);

    private static MultipartFormDataContent Archivo(byte[] bytes, string nombre = "productos.csv", string tipo = "text/csv")
    {
        var contenido = new ByteArrayContent(bytes);
        contenido.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        return new MultipartFormDataContent { { contenido, "archivo", nombre } };
    }

    private static byte[] CsvConBom(params string[] lineas) => [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(string.Join("\r\n", lineas))];

    private Task<string> NombreAsync(string tabla, Guid id) => ScalarAsync<string>($"SELECT nombre FROM {tabla} WHERE id = '{id}'");

    private Task<long> TotalProductosAsync() => ScalarAsync<long>("SELECT count(*) FROM producto");

    private static async Task AssertProblemaAsync(HttpResponseMessage response, string code)
    {
        var json = await JsonAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(code, json.GetProperty("code").GetString());
    }

    private static JsonElement Fila(JsonElement reporte, int numero) =>
        reporte.GetProperty("filas").EnumerateArray().Single(f => f.GetProperty("fila").GetInt32() == numero);

    private static string[] ColumnasConError(JsonElement fila) =>
        [.. fila.GetProperty("errores").EnumerateArray().Select(e => e.GetProperty("columna").GetString()!).Distinct().Order()];

    // ---------------- API-038 ----------------

    [Fact]
    public async Task Dry_run_reports_each_row_with_the_edit_rules_and_saves_nothing()
    {
        var categoria = await CategoriaAsync();
        var marca = await MarcaAsync();
        var (catNombre, marcaNombre) = (await NombreAsync("categoria", categoria), await NombreAsync("marca", marca));
        var (_, sku, _) = await ProductoAsync();
        var codigo = Ean13();
        var codigoMalo = codigo[..12] + (char)('0' + ((codigo[12] - '0' + 1) % 10));
        var antes = await TotalProductosAsync();

        var csv = CsvConBom(
            Encabezado,
            $",{codigo},{Unico("Nuevo")},Corta,\"Larga, con coma y \"\"comillas\"\"\",10.50,pza,27111600,2,0.16,{catNombre},{marcaNombre},si,borrador",
            $"{sku},,{Unico("Editado")},,,99,PZA,,,,{catNombre},,no,",
            $",{codigoMalo},{Unico("Malo")},,,0,ZZZ,,,,Categoría que no existe,Marca que no existe,talvez,raro",
            $"NO-EXISTE-1,,{Unico("Otro")},,,5,PZA,,,,{catNombre},,si,borrador",
            ",,,,,,,,,,,,,");

        var reporte = await JsonAsync(await Client.PostAsync(Importar, Archivo(csv)), HttpStatusCode.OK);

        Assert.Equal(4, reporte.GetProperty("total").GetInt32());
        Assert.Equal(2, reporte.GetProperty("validas").GetInt32());
        Assert.Equal(2, reporte.GetProperty("conErrores").GetInt32());
        Assert.True(Fila(reporte, 2).GetProperty("valida").GetBoolean(), Fila(reporte, 2).ToString());
        Assert.True(Fila(reporte, 3).GetProperty("valida").GetBoolean(), Fila(reporte, 3).ToString());
        Assert.Equal(
            ["categorias", "codigo_barras", "estado", "marcas", "precio", "unidad", "vender_en_linea"],
            ColumnasConError(Fila(reporte, 4)));
        Assert.Equal(["sku"], ColumnasConError(Fila(reporte, 5)));
        Assert.Contains(Fila(reporte, 4).GetProperty("errores").EnumerateArray(),
            e => e.GetProperty("columna").GetString() == "marcas" && e.GetProperty("mensaje").GetString()!.Contains("Marca que no existe", StringComparison.Ordinal));

        Assert.Equal(antes, await TotalProductosAsync());
    }

    [Fact]
    public async Task Dry_run_rejects_inactive_brands_duplicates_in_the_file_and_incomplete_published_rows()
    {
        var categoria = await CategoriaAsync(clave: null, objeto: null, tasa: null);
        var marca = await MarcaAsync();
        var (catNombre, marcaNombre) = (await NombreAsync("categoria", categoria), await NombreAsync("marca", marca));
        await ExecCommittedAsync($"UPDATE marca SET activa = false WHERE id = '{marca}'");
        var nombre = Unico("Repetido");
        var codigo = Ean13();

        var csv = CsvConBom(
            Encabezado,
            $",{codigo},{nombre},,,10,PZA,,,,{catNombre},{marcaNombre},si,borrador",
            $",{codigo},{nombre.ToUpperInvariant()},,,10,PZA,,,,{catNombre},,si,borrador",
            $",,{Unico("Publicar")},,,,,,,,{catNombre},,si,publicado");

        var reporte = await JsonAsync(await Client.PostAsync(Importar, Archivo(csv)), HttpStatusCode.OK);

        Assert.Equal(["codigo_barras", "marcas", "nombre"], ColumnasConError(Fila(reporte, 2)));
        Assert.Equal(["codigo_barras", "nombre"], ColumnasConError(Fila(reporte, 3)));
        Assert.Equal(["clave_prod_serv", "objeto_impuesto", "precio", "unidad"], ColumnasConError(Fila(reporte, 4)));
    }

    [Fact]
    public async Task Dry_run_reads_the_first_sheet_of_an_xlsx()
    {
        var categoria = await NombreAsync("categoria", await CategoriaAsync());
        var hojas = Factory.Services.GetRequiredService<IHojaCalculo>();
        var xlsx = hojas.Escribir("productos", [
            [.. PlantillaProductos.Columnas],
            [null, Ean13(), Unico("Excel"), null, null, 12.5m, "PZA", "27111600", "02", 0.16m, categoria, null, "sí", "borrador"],
            [null, null, Unico("Excel malo"), null, null, -1m, "PZA", null, null, null, categoria, null, "si", null],
        ]);

        var reporte = await JsonAsync(await Client.PostAsync(Importar, Archivo(xlsx, "productos.xlsx", ProductosImportacion.ContentTypeXlsx)), HttpStatusCode.OK);

        Assert.True(Fila(reporte, 2).GetProperty("valida").GetBoolean(), Fila(reporte, 2).ToString());
        Assert.Equal(["precio"], ColumnasConError(Fila(reporte, 3)));
    }

    [Fact]
    public async Task Missing_headers_return_400_with_the_list()
    {
        var csv = CsvConBom("sku,nombre,precio", "X,Y,1");

        var json = await JsonAsync(await Client.PostAsync(Importar, Archivo(csv)), HttpStatusCode.BadRequest);

        Assert.Equal("encabezados_faltantes", json.GetProperty("code").GetString());
        var faltantes = Faltantes(json);
        Assert.Equal(PlantillaProductos.Columnas.Except(["sku", "nombre", "precio"]).Order(), faltantes.Order());
    }

    [Fact]
    public async Task Invalid_requests_return_400()
    {
        var csv = CsvConBom(Encabezado);

        await AssertProblemaAsync(await Client.PostAsync($"{Productos}/import?dryRun=false", Archivo(csv)), "importacion_no_disponible");
        await AssertProblemaAsync(await Client.PostAsync($"{Productos}/import", Archivo(csv)), "importacion_no_disponible");
        await AssertProblemaAsync(await Client.PostAsync(Importar, new MultipartFormDataContent { { new StringContent("x"), "otro" } }), "archivo_requerido");
        await AssertProblemaAsync(await Client.PostAsync(Importar, Archivo(new byte[PlantillaProductos.TamanoMaximoArchivo + 1])), "archivo_muy_grande");
        await AssertProblemaAsync(await Client.PostAsync(Importar, Archivo([0xFF, 0xFE, 0x41, 0x00])), "archivo_invalido");
        await AssertProblemaAsync(await Client.PostAsync(Importar, Archivo(CsvConBom(Encabezado, "\"sin cerrar"))), "archivo_invalido");
        await AssertProblemaAsync(await Client.PostAsync(Importar, Archivo([0x50, 0x4B, 0x03, 0x04, 1, 2, 3], "x.xlsx")), "archivo_invalido");
    }

    // ---------------- API-046 ----------------

    [Fact]
    public async Task Export_csv_has_the_template_columns_one_row_per_product_and_neutralized_formulas()
    {
        var categoria = await CategoriaAsync();
        var marca = await MarcaAsync();
        var nombre = "=HYPERLINK(\"http://x\") " + Guid.NewGuid().ToString("N")[..6];
        var (id, sku, _) = await ProductoAsync(nombre);
        await JsonAsync(await PutAsync($"{Productos}/{id}", await CompletoAsync(nombre, categoria, marca)), HttpStatusCode.OK);
        await ExecCommittedAsync($"UPDATE producto SET descripcion_corta = '-2+3', descripcion = '@SUMA(A1)', estado = 'inactivo' WHERE id = '{id}'");

        var response = await Client.GetAsync($"{Productos}/export?formato=csv");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal($"productos-{DateTime.UtcNow:yyyyMMdd}.csv", response.Content.Headers.ContentDisposition.FileName!.Trim('"'));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);

        var filas = Csv.Leer(Encoding.UTF8.GetString(bytes));
        Assert.Equal(PlantillaProductos.Columnas, filas[0].Celdas);
        Assert.Equal(await TotalProductosAsync(), filas.Count - 1);
        var fila = filas.Single(f => f.Celdas[0] == sku).Celdas;
        Assert.Equal("'" + nombre, fila[2]);
        Assert.Equal("'-2+3", fila[3]);
        Assert.Equal("'@SUMA(A1)", fila[4]);
        Assert.Equal("199.90", fila[5]);
        Assert.Equal("PZA", fila[6]);
        Assert.Equal(await NombreAsync("categoria", categoria), fila[10]);
        Assert.Equal(await NombreAsync("marca", marca), fila[11]);
        Assert.Equal("si", fila[12]);
        Assert.Equal("inactivo", fila[13]);
    }

    [Fact]
    public async Task Export_xlsx_has_the_same_columns_and_neutralized_formulas()
    {
        var nombre = "+Formula " + Guid.NewGuid().ToString("N")[..6];
        var (_, sku, _) = await ProductoAsync(nombre);

        var response = await Client.GetAsync($"{Productos}/export?formato=xlsx");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ProductosImportacion.ContentTypeXlsx, response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal($"productos-{DateTime.UtcNow:yyyyMMdd}.xlsx", response.Content.Headers.ContentDisposition.FileName!.Trim('"'));

        var filas = Factory.Services.GetRequiredService<IHojaCalculo>().LeerPrimeraHoja(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        Assert.Equal(PlantillaProductos.Columnas, filas[0].Celdas);
        var fila = filas.Single(f => f.Celdas[0] == sku).Celdas;
        Assert.Equal("'" + nombre, fila[2]);
        Assert.Equal("borrador", fila[13]);

        await AssertFieldErrorAsync(await Client.GetAsync($"{Productos}/export?formato=pdf"), "formato");
    }

    [Theory]
    [InlineData("csv")]
    [InlineData("xlsx")]
    public async Task Exported_file_imports_in_dry_run_with_the_same_template(string formato)
    {
        var categoria = await CategoriaAsync();
        var nombre = "=Formula " + Guid.NewGuid().ToString("N")[..6];
        var id = await PublicadoAsync(categoria, await MarcaAsync());
        await ExecCommittedAsync($"UPDATE producto SET nombre = '{nombre}', codigo_barras = '{Ean13()}' WHERE id = '{id}'");
        var sku = await ScalarAsync<string>($"SELECT sku FROM producto WHERE id = '{id}'");

        var exportado = await Client.GetAsync($"{Productos}/export?formato={formato}");
        var bytes = await exportado.Content.ReadAsByteArrayAsync();
        var filas = formato == "csv"
            ? Csv.Leer(Encoding.UTF8.GetString(bytes))
            : Factory.Services.GetRequiredService<IHojaCalculo>().LeerPrimeraHoja(new MemoryStream(bytes));
        var numero = filas.Single(f => f.Celdas[0] == sku).Numero;

        var reporte = await JsonAsync(await Client.PostAsync(Importar, Archivo(bytes, $"productos.{formato}", exportado.Content.Headers.ContentType!.MediaType!)), HttpStatusCode.OK);

        Assert.Equal(filas.Count - 1, reporte.GetProperty("total").GetInt32());
        Assert.True(Fila(reporte, numero).GetProperty("valida").GetBoolean(), Fila(reporte, numero).ToString());
    }

    [Fact]
    public async Task User_without_productos_ver_gets_403_on_export_and_import()
    {
        var sucursal = await SucursalAsync();
        var correo = $"u{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: sucursal);
        var rol = await JsonAsync(await PostAsync($"{Admin}/roles", new { nombre = Unico("Sin productos"), permisos = new[] { Permisos.ClientesVer } }), HttpStatusCode.Created);
        await ExecCommittedAsync($"UPDATE usuario SET rol_id = '{rol.GetProperty("id").GetGuid()}' WHERE email = '{correo}'");
        using var http = ClienteAnonimo(Factory);
        UsarTokenCsrf(http, await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));

        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"{Productos}/export?formato=csv")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"{Productos}/export?formato=xlsx")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync(Importar, Archivo(CsvConBom(Encabezado)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync($"{Productos}/images/import", Archivo([1], "x.zip", "application/zip"))).StatusCode);
    }

    private async Task<Guid> SucursalAsync()
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "I" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA IMPORTACION", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales",
            new { abreviatura = "IMP", nombre = "IMP " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        return sucursal.GetProperty("id").GetGuid();
    }
}
