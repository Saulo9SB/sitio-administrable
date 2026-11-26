using System.Globalization;
using System.IO.Packaging;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Sitio.Application.Catalogos;

namespace Sitio.Infrastructure.HojasCalculo;

/// <summary>
/// API-038 / API-046: lectura (primera hoja) y escritura de XLSX con DocumentFormat.OpenXml (MIT).
/// Al leer se limita el tamaño de cada parte descomprimida para que un XLSX de 5 MB no se convierta
/// en cientos de MB de XML en memoria (un XLSX es un ZIP).
/// </summary>
public sealed class HojaCalculoXlsx : IHojaCalculo
{
    /// <summary>Máximo de caracteres por parte XML (hoja o textos compartidos) al leer.</summary>
    public const long MaxCaracteresPorParte = 64L * 1024 * 1024;

    public IReadOnlyList<FilaHoja> LeerPrimeraHoja(Stream contenido)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        try
        {
            using var documento = SpreadsheetDocument.Open(contenido, false, new OpenSettings { MaxCharactersInPart = MaxCaracteresPorParte });
            var libro = documento.WorkbookPart ?? throw new InvalidDataException("El archivo no tiene libro de Excel.");
            var hoja = libro.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault()
                ?? throw new InvalidDataException("El libro no tiene hojas.");
            if (hoja.Id?.Value is not { } id || libro.GetPartById(id) is not WorksheetPart parte)
            {
                throw new InvalidDataException("No se encontró la primera hoja.");
            }

            var compartidos = libro.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>().Select(s => s.InnerText).ToList() ?? [];
            var filas = new List<FilaHoja>();
            var datos = parte.Worksheet?.GetFirstChild<SheetData>();
            if (datos is null)
            {
                return filas;
            }

            foreach (var row in datos.Elements<Row>())
            {
                var numero = row.RowIndex?.Value is { } indice ? (int)indice : filas.Count + 1;
                var celdas = new List<string?>();
                foreach (var celda in row.Elements<Cell>())
                {
                    var columna = celda.CellReference?.Value is { } referencia ? Columna(referencia) : celdas.Count;
                    while (celdas.Count <= columna)
                    {
                        celdas.Add(null);
                    }

                    celdas[columna] = Valor(celda, compartidos);
                }

                filas.Add(new FilaHoja(numero, celdas));
            }

            return filas;
        }
        catch (Exception e) when (e is OpenXmlPackageException or FileFormatException or XmlException or IOException
            or InvalidOperationException or ArgumentException or FormatException or OverflowException)
        {
            throw new InvalidDataException("El archivo no es un libro de Excel (.xlsx) válido.", e);
        }
    }

    public byte[] Escribir(string nombreHoja, IEnumerable<IReadOnlyList<object?>> filas)
    {
        ArgumentNullException.ThrowIfNull(filas);
        using var memoria = new MemoryStream();
        using (var documento = SpreadsheetDocument.Create(memoria, SpreadsheetDocumentType.Workbook))
        {
            var libro = documento.AddWorkbookPart();
            libro.Workbook = new Workbook();
            var parte = libro.AddNewPart<WorksheetPart>();
            var datos = new SheetData();
            parte.Worksheet = new Worksheet(datos);

            uint numero = 0;
            foreach (var fila in filas)
            {
                numero++;
                var row = new Row { RowIndex = numero };
                for (var i = 0; i < fila.Count; i++)
                {
                    var referencia = Letras(i) + numero.ToString(CultureInfo.InvariantCulture);
                    switch (fila[i])
                    {
                        case null:
                            break;
                        case decimal d:
                            row.Append(new Cell { CellReference = referencia, CellValue = new CellValue(d) });
                            break;
                        case var valor:
                            row.Append(new Cell
                            {
                                CellReference = referencia,
                                DataType = CellValues.InlineString,
                                InlineString = new InlineString(new Text(valor.ToString() ?? "") { Space = SpaceProcessingModeValues.Preserve }),
                            });
                            break;
                    }
                }

                datos.Append(row);
            }

            var hojas = libro.Workbook.AppendChild(new Sheets());
            hojas.Append(new Sheet { Id = libro.GetIdOfPart(parte), SheetId = 1, Name = nombreHoja });
            libro.Workbook.Save();
        }

        return memoria.ToArray();
    }

    private static string? Valor(Cell celda, List<string> compartidos)
    {
        if (celda.DataType?.Value == CellValues.InlineString)
        {
            return celda.InlineString?.InnerText;
        }

        var texto = celda.CellValue?.Text;
        if (texto is null)
        {
            return null;
        }

        if (celda.DataType?.Value == CellValues.SharedString)
        {
            var indice = int.Parse(texto, CultureInfo.InvariantCulture);
            return indice >= 0 && indice < compartidos.Count ? compartidos[indice] : throw new InvalidDataException("Texto compartido inexistente.");
        }

        return texto;
    }

    /// <summary>"C7" → 2 (índice de columna desde 0).</summary>
    private static int Columna(string referencia)
    {
        var columna = 0;
        foreach (var c in referencia)
        {
            if (!char.IsAsciiLetter(c))
            {
                break;
            }

            columna = (columna * 26) + (char.ToUpperInvariant(c) - 'A' + 1);
            if (columna > 16_384)
            {
                throw new InvalidDataException("Referencia de celda fuera del rango de Excel.");
            }
        }

        return columna > 0 ? columna - 1 : throw new InvalidDataException("Referencia de celda inválida.");
    }

    /// <summary>2 → "C".</summary>
    private static string Letras(int indice)
    {
        var letras = "";
        for (var n = indice + 1; n > 0; n = (n - 1) / 26)
        {
            letras = (char)('A' + ((n - 1) % 26)) + letras;
        }

        return letras;
    }
}
