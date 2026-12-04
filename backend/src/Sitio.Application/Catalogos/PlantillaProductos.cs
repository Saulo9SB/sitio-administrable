using System.Globalization;
using System.Text;
using Sitio.Application.Common;
using Sitio.Domain.Productos;

namespace Sitio.Application.Catalogos;

/// <summary>
/// API-038 / API-046: la <b>única</b> definición de la plantilla de productos (columnas, orden y formato
/// de cada valor). La usan la importación (API-038) y la exportación (API-046) para que un archivo
/// exportado se pueda volver a importar tal cual.
/// </summary>
public static class PlantillaProductos
{
    public const string Sku = "sku";
    public const string CodigoBarras = "codigo_barras";
    public const string Nombre = "nombre";
    public const string DescripcionCorta = "descripcion_corta";
    public const string Descripcion = "descripcion";
    public const string Precio = "precio";
    public const string Unidad = "unidad";
    public const string ClaveProdServ = "clave_prod_serv";
    public const string ObjetoImpuesto = "objeto_impuesto";
    public const string TasaIva = "tasa_iva";
    public const string Categorias = "categorias";
    public const string Marcas = "marcas";
    public const string VenderEnLinea = "vender_en_linea";
    public const string Estado = "estado";

    /// <summary>API-039 (opcional): existencia con la que entra un producto nuevo al A01 de la sucursal.</summary>
    public const string ExistenciaInicial = "existencia_inicial";

    /// <summary>API-039 (opcional): abreviatura de la sucursal de la existencia inicial; vacía si solo hay una activa.</summary>
    public const string Sucursal = "sucursal";

    /// <summary>Columnas en el orden en que se exportan.</summary>
    public static readonly IReadOnlyList<string> Columnas =
    [
        Sku, CodigoBarras, Nombre, DescripcionCorta, Descripcion, Precio, Unidad, ClaveProdServ,
        ObjetoImpuesto, TasaIva, Categorias, Marcas, VenderEnLinea, Estado,
    ];

    /// <summary>
    /// API-039: columnas que se leen si vienen pero no se exigen ni se exportan (un archivo exportado
    /// se vuelve a importar sin ellas).
    /// </summary>
    public static readonly IReadOnlyList<string> ColumnasOpcionales = [ExistenciaInicial, Sucursal];

    /// <summary>Separa varias categorías o marcas en una celda (la primera categoría es la principal).</summary>
    public const char SeparadorLista = '|';

    /// <summary>Tamaño máximo del archivo de importación (CSV o XLSX).</summary>
    public const long TamanoMaximoArchivo = 5 * 1024 * 1024;

    /// <summary>
    /// Inicios que una hoja de cálculo puede interpretar como fórmula (inyección CSV/DDE):
    /// <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>, tabulador y retorno de carro.
    /// </summary>
    private const string IniciosPeligrosos = "=+-@\t\r";

    private static readonly Dictionary<string, EstadoProducto> Estados = new(StringComparer.OrdinalIgnoreCase)
    {
        ["borrador"] = EstadoProducto.Borrador,
        ["publicado"] = EstadoProducto.Publicado,
        ["inactivo"] = EstadoProducto.Inactivo,
    };

    private static readonly Dictionary<string, bool> Booleanos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["si"] = true, ["sí"] = true, ["true"] = true, ["verdadero"] = true, ["1"] = true,
        ["no"] = false, ["false"] = false, ["falso"] = false, ["0"] = false,
    };

    /// <summary>
    /// API-046: un texto que empieza con <c>= + - @</c>, tabulador o retorno se prefija con un apóstrofo
    /// para que Excel o LibreOffice no lo ejecuten como fórmula.
    /// </summary>
    public static string? Neutralizar(string? valor) =>
        valor is { Length: > 0 } && IniciosPeligrosos.Contains(valor[0], StringComparison.Ordinal) ? "'" + valor : valor;

    /// <summary>API-038: deshace <see cref="Neutralizar"/> al importar (un archivo exportado vuelve igual).</summary>
    public static string? QuitarNeutralizacion(string? valor) =>
        valor is { Length: > 1 } && valor[0] == '\'' && IniciosPeligrosos.Contains(valor[1], StringComparison.Ordinal) ? valor[1..] : valor;

    /// <summary>
    /// Igual que la función <c>normalizar_nombre</c> de la BD: espacios simples, recortado, minúsculas
    /// y sin acentos. Sirve para comparar nombres de productos, categorías y marcas sin ir a la BD.
    /// </summary>
    public static string ClaveNombre(string nombre)
    {
        ArgumentNullException.ThrowIfNull(nombre);
        var resultado = new StringBuilder(nombre.Length);
        var espacio = false;
        foreach (var c in nombre.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                espacio = true;
                continue;
            }

            if (espacio && resultado.Length > 0)
            {
                resultado.Append(' ');
            }

            espacio = false;
            resultado.Append(SinAcento(c));
        }

        return resultado.ToString().ToLowerInvariant();
    }

    private static char SinAcento(char c) => c switch
    {
        'Á' or 'À' or 'Â' or 'Ä' or 'Ã' or 'Å' => 'A',
        'á' or 'à' or 'â' or 'ä' or 'ã' or 'å' => 'a',
        'É' or 'È' or 'Ê' or 'Ë' => 'E',
        'é' or 'è' or 'ê' or 'ë' => 'e',
        'Í' or 'Ì' or 'Î' or 'Ï' => 'I',
        'í' or 'ì' or 'î' or 'ï' => 'i',
        'Ó' or 'Ò' or 'Ô' or 'Ö' or 'Õ' => 'O',
        'ó' or 'ò' or 'ô' or 'ö' or 'õ' => 'o',
        'Ú' or 'Ù' or 'Û' or 'Ü' => 'U',
        'ú' or 'ù' or 'û' or 'ü' => 'u',
        'Ñ' => 'N',
        'ñ' => 'n',
        'Ç' => 'C',
        'ç' => 'c',
        'Ý' => 'Y',
        'ý' or 'ÿ' => 'y',
        _ => c,
    };

    /// <summary>
    /// API-038: ubica cada columna de la plantilla en la fila de encabezados (sin importar mayúsculas,
    /// espacios ni BOM). Las columnas que sobran se ignoran; las que faltan se devuelven en orden.
    /// </summary>
    public static (IReadOnlyDictionary<string, int> Indices, IReadOnlyList<string> Faltantes) Encabezados(IReadOnlyList<string?> encabezados)
    {
        ArgumentNullException.ThrowIfNull(encabezados);
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < encabezados.Count; i++)
        {
            var nombre = encabezados[i]?.Trim().Trim('\uFEFF').Trim().ToLowerInvariant();
            if (nombre is not null && (Columnas.Contains(nombre) || ColumnasOpcionales.Contains(nombre)) && !indices.ContainsKey(nombre))
            {
                indices[nombre] = i;
            }
        }

        return (indices, [.. Columnas.Where(c => !indices.ContainsKey(c))]);
    }

    /// <summary>¿La fila está vacía (todas las celdas en blanco)? Esas filas se saltan.</summary>
    public static bool EstaVacia(FilaHoja fila)
    {
        ArgumentNullException.ThrowIfNull(fila);
        return fila.Celdas.All(c => string.IsNullOrWhiteSpace(c));
    }

    /// <summary>
    /// API-038: convierte una fila del archivo a valores tipados. Los errores de formato (número,
    /// sí/no, estado) se acumulan con su columna; las reglas de negocio las revisa quien llama.
    /// </summary>
    public static FilaProductoImportada Interpretar(FilaHoja fila, IReadOnlyDictionary<string, int> indices)
    {
        ArgumentNullException.ThrowIfNull(fila);
        ArgumentNullException.ThrowIfNull(indices);
        var errores = new List<ErrorImportacion>();

        string? Celda(string columna)
        {
            if (!indices.TryGetValue(columna, out var i))
            {
                return null;
            }

            var valor = i < fila.Celdas.Count ? fila.Celdas[i] : null;
            return Normalizar.Texto(QuitarNeutralizacion(valor));
        }

        decimal? Numero(string columna, string mensaje)
        {
            var texto = Celda(columna);
            if (texto is null)
            {
                return null;
            }

            if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor))
            {
                errores.Add(new ErrorImportacion(columna, mensaje));
                return null;
            }

            // Excel guarda los números como double: 199.9 puede llegar como 199.90000000000001.
            var redondeado = decimal.Round(valor, 2);
            return Math.Abs(valor - redondeado) < 0.000001m ? redondeado : valor;
        }

        var objeto = Celda(ObjetoImpuesto);
        if (objeto is { Length: 1 } && char.IsAsciiDigit(objeto[0]))
        {
            // Excel quita el cero a la izquierda de "02".
            objeto = "0" + objeto;
        }

        var venderEnLinea = false;
        if (Celda(VenderEnLinea) is { } textoVender && !Booleanos.TryGetValue(textoVender, out venderEnLinea))
        {
            errores.Add(new ErrorImportacion(VenderEnLinea, "Escribe sí o no."));
        }

        var estado = EstadoProducto.Borrador;
        if (Celda(Estado) is { } textoEstado && !Estados.TryGetValue(textoEstado, out estado))
        {
            errores.Add(new ErrorImportacion(Estado, "El estado es borrador, publicado o inactivo."));
        }

        return new FilaProductoImportada(
            fila.Numero,
            Normalizar.Mayusculas(Celda(Sku)),
            Celda(CodigoBarras),
            Celda(Nombre),
            Celda(DescripcionCorta),
            Celda(Descripcion),
            Numero(Precio, "El precio debe ser un número con punto decimal (ej. 199.90)."),
            Normalizar.Mayusculas(Celda(Unidad)),
            Celda(ClaveProdServ),
            objeto,
            Numero(TasaIva, "La tasa de IVA debe ser un número (0.16, 0.08 o 0)."),
            Lista(Celda(Categorias)),
            Lista(Celda(Marcas)),
            venderEnLinea,
            estado,
            errores)
        {
            ExistenciaInicial = Numero(ExistenciaInicial, "La existencia inicial debe ser un número (ej. 12 o 2.5)."),
            Sucursal = Normalizar.Mayusculas(Celda(Sucursal)),
        };
    }

    private static IReadOnlyList<string> Lista(string? texto) =>
        texto is null ? [] : [.. texto.Split(SeparadorLista).Select(t => Normalizar.Texto(t)).OfType<string>()];

    /// <summary>
    /// API-046: celdas de un producto en el orden de <see cref="Columnas"/>. Los textos ya van
    /// neutralizados contra fórmulas; precio y tasa de IVA van como <see cref="decimal"/> (número en XLSX).
    /// </summary>
    public static IReadOnlyList<object?> Celdas(ProductoExportado p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return
        [
            Neutralizar(p.Sku),
            Neutralizar(p.CodigoBarras),
            Neutralizar(p.Nombre),
            Neutralizar(p.DescripcionCorta),
            Neutralizar(p.Descripcion),
            p.Precio,
            Neutralizar(p.Unidad),
            Neutralizar(p.ClaveProdServ),
            Neutralizar(p.ObjetoImpuesto),
            p.TasaIva,
            Neutralizar(string.Join(SeparadorLista, p.Categorias)),
            Neutralizar(string.Join(SeparadorLista, p.Marcas)),
            p.VenderEnLinea ? "si" : "no",
            p.Estado.ToString().ToLowerInvariant(),
        ];
    }

    /// <summary>Texto de una celda para CSV (los números con punto decimal, sin separador de miles).</summary>
    public static string? Texto(object? celda) => celda switch
    {
        null => null,
        decimal d => d.ToString(CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => celda.ToString(),
    };
}

/// <summary>API-038: una fila leída del archivo (número de fila de la hoja, 1 = encabezados) con sus celdas.</summary>
public sealed record FilaHoja(int Numero, IReadOnlyList<string?> Celdas);

/// <summary>API-038: error de una fila, con la columna de la plantilla que lo causó.</summary>
public sealed record ErrorImportacion(string Columna, string Mensaje);

/// <summary>API-038: resultado de una fila en la simulación (<c>dryRun</c>).</summary>
public sealed record FilaReporteImportacion(int Fila, bool Valida, IReadOnlyList<ErrorImportacion> Errores);

/// <summary>API-038: reporte de la simulación; no se guardó nada.</summary>
public sealed record ReporteImportacion(int Total, int Validas, int ConErrores, IReadOnlyList<FilaReporteImportacion> Filas);

/// <summary>API-038: fila ya interpretada. <c>Categorias</c> y <c>Marcas</c> son nombres o slugs, en orden.</summary>
public sealed record FilaProductoImportada(
    int Fila, string? Sku, string? CodigoBarras, string? Nombre, string? DescripcionCorta, string? Descripcion,
    decimal? Precio, string? Unidad, string? ClaveProdServ, string? ObjetoImpuesto, decimal? TasaIva,
    IReadOnlyList<string> Categorias, IReadOnlyList<string> Marcas, bool VenderEnLinea, EstadoProducto Estado,
    IReadOnlyList<ErrorImportacion> Errores)
{
    /// <summary>API-039: existencia inicial (columna opcional); solo para productos nuevos.</summary>
    public decimal? ExistenciaInicial { get; init; }

    /// <summary>API-039: abreviatura de la sucursal donde entra la existencia inicial.</summary>
    public string? Sucursal { get; init; }
}

/// <summary>API-039: resultado de una fila al guardar: <c>creado</c>, <c>actualizado</c> o <c>error</c>.</summary>
public sealed record FilaResultadoImportacion(
    int Fila, string Resultado, string? Sku, string? Estado, IReadOnlyList<string> Avisos, IReadOnlyList<ErrorImportacion> Errores);

/// <summary>API-039: resultado de la importación que guarda. Las filas con error no se guardaron; las demás sí.</summary>
public sealed record ResultadoImportacion(
    int Total, int Creados, int Actualizados, int Publicados, int ConErrores, IReadOnlyList<FilaResultadoImportacion> Filas);

/// <summary>API-046: datos de un producto para exportar (categorías con la principal primero; marcas en su orden).</summary>
public sealed record ProductoExportado(
    string Sku, string? CodigoBarras, string Nombre, string? DescripcionCorta, string? Descripcion, decimal? Precio,
    string? Unidad, string? ClaveProdServ, string? ObjetoImpuesto, decimal? TasaIva,
    IReadOnlyList<string> Categorias, IReadOnlyList<string> Marcas, bool VenderEnLinea, EstadoProducto Estado);

/// <summary>API-040: imagen del ZIP que no se asignó, con el motivo.</summary>
public sealed record ImagenRechazada(string Archivo, string Motivo);

/// <summary>
/// API-040: reporte de la importación de imágenes. <c>Asignadas</c> = quedaron como principal (el producto
/// no tenía); <c>Agregadas</c> = se sumaron a la galería.
/// </summary>
public sealed record ReporteImagenesZip(int Asignadas, int Agregadas, IReadOnlyList<string> NoEncontrados, IReadOnlyList<ImagenRechazada> Rechazadas);

/// <summary>
/// API-038 / API-046: lee y escribe hojas de cálculo XLSX. La implementación (OpenXML) vive en
/// Infrastructure para que Application no dependa de la biblioteca.
/// </summary>
public interface IHojaCalculo
{
    /// <summary>Filas de la primera hoja; lanza <see cref="InvalidDataException"/> si el archivo no es un XLSX válido.</summary>
    IReadOnlyList<FilaHoja> LeerPrimeraHoja(Stream contenido);

    /// <summary>Libro con una hoja. Cada celda es <see cref="string"/>, <see cref="decimal"/> (número) o <c>null</c>.</summary>
    byte[] Escribir(string nombreHoja, IEnumerable<IReadOnlyList<object?>> filas);
}

/// <summary>
/// API-038 / API-046: CSV con separador coma, comillas dobles (RFC 4180) y saltos CRLF o LF.
/// </summary>
public static class Csv
{
    /// <summary>
    /// Separa el texto en filas y celdas (el BOM inicial se ignora). Lanza <see cref="InvalidDataException"/>
    /// si quedan comillas sin cerrar. La fila 1 es la de encabezados.
    /// </summary>
    public static IReadOnlyList<FilaHoja> Leer(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var filas = new List<FilaHoja>();
        var celdas = new List<string?>();
        var actual = new StringBuilder();
        var entreComillas = false;
        var conComillas = false;

        void CerrarCelda()
        {
            celdas.Add(actual.ToString());
            actual.Clear();
            conComillas = false;
        }

        void CerrarFila()
        {
            CerrarCelda();
            filas.Add(new FilaHoja(filas.Count + 1, celdas));
            celdas = [];
        }

        var i = texto.Length > 0 && texto[0] == '\uFEFF' ? 1 : 0;
        for (; i < texto.Length; i++)
        {
            var c = texto[i];
            if (entreComillas)
            {
                if (c != '"')
                {
                    actual.Append(c);
                }
                else if (i + 1 < texto.Length && texto[i + 1] == '"')
                {
                    actual.Append('"');
                    i++;
                }
                else
                {
                    entreComillas = false;
                }

                continue;
            }

            switch (c)
            {
                case '"' when actual.Length == 0 && !conComillas:
                    entreComillas = true;
                    conComillas = true;
                    break;
                case ',':
                    CerrarCelda();
                    break;
                case '\r':
                    if (i + 1 < texto.Length && texto[i + 1] == '\n')
                    {
                        i++;
                    }

                    CerrarFila();
                    break;
                case '\n':
                    CerrarFila();
                    break;
                default:
                    actual.Append(c);
                    break;
            }
        }

        if (entreComillas)
        {
            throw new InvalidDataException("El CSV tiene comillas sin cerrar.");
        }

        if (actual.Length > 0 || celdas.Count > 0 || conComillas)
        {
            CerrarFila();
        }

        return filas;
    }

    /// <summary>Escribe las filas con CRLF; entrecomilla las celdas con coma, comillas, saltos o espacios en los extremos.</summary>
    public static string Escribir(IEnumerable<IReadOnlyList<string?>> filas)
    {
        ArgumentNullException.ThrowIfNull(filas);
        var texto = new StringBuilder();
        foreach (var fila in filas)
        {
            texto.AppendJoin(',', fila.Select(Celda)).Append("\r\n");
        }

        return texto.ToString();
    }

    private static string Celda(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return "";
        }

        var comillas = valor.AsSpan().IndexOfAny(",\"\r\n") >= 0 || char.IsWhiteSpace(valor[0]) || char.IsWhiteSpace(valor[^1]);
        return comillas ? "\"" + valor.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : valor;
    }
}
