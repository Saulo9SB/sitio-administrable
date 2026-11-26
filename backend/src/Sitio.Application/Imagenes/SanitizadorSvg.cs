using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Sitio.Application.Imagenes;

/// <summary>Resultado: o el SVG es seguro (y trae el SVG re-serializado) o trae el código y el motivo del rechazo.</summary>
public sealed record SvgSanitizado(bool Valido, string? Codigo, string? Mensaje, byte[]? Contenido)
{
    public static SvgSanitizado Error(string codigo, string mensaje) => new(false, codigo, mensaje, null);
}

/// <summary>
/// API-069 / API-028: revisa un logo SVG con lista blanca de elementos y atributos de presentación.
/// Un SVG servido como <c>image/svg+xml</c> ejecuta scripts si se abre directo en el navegador, así
/// que lo peligroso se <b>rechaza</b> (no se limpia en silencio): <c>&lt;script&gt;</c>,
/// <c>&lt;foreignObject&gt;</c>, atributos <c>on*</c>, <c>href</c>/<c>xlink:href</c> que no sean
/// "#id" (incluye <c>&lt;use&gt;</c> externo y <c>javascript:</c>), <c>url(...)</c> externas,
/// <c>@import</c>, <c>&lt;!DOCTYPE&gt;</c> y entidades (XXE, "billion laughs"), y cualquier
/// elemento SVG fuera de la lista (animate, image, a…). Se descartan sin error los comentarios,
/// las instrucciones de proceso, <c>&lt;metadata&gt;</c>, lo que agregan los editores (Inkscape,
/// Illustrator, RDF) y los atributos inertes que no están en la lista (p. ej. <c>data-name</c>).
/// </summary>
public static partial class SanitizadorSvg
{
    public const string SvgInseguro = "svg_inseguro";
    public const string SvgInvalido = "svg_invalido";

    public const string NsSvg = "http://www.w3.org/2000/svg";
    public const string NsXlink = "http://www.w3.org/1999/xlink";

    private static readonly XNamespace Svg = NsSvg;
    private static readonly XNamespace Xlink = NsXlink;

    /// <summary>Elementos SVG permitidos (formas, texto, degradados, recortes, máscaras y filtros simples).</summary>
    private static readonly HashSet<string> Elementos = new(StringComparer.Ordinal)
    {
        "svg", "g", "defs", "symbol", "use", "title", "desc", "style",
        "path", "rect", "circle", "ellipse", "line", "polyline", "polygon",
        "text", "tspan", "textPath",
        "linearGradient", "radialGradient", "stop", "pattern", "clipPath", "mask", "marker",
        "filter", "feBlend", "feColorMatrix", "feComposite", "feDropShadow", "feFlood", "feGaussianBlur",
        "feMerge", "feMergeNode", "feMorphology", "feOffset",
    };

    /// <summary>Atributos sin espacio de nombres permitidos (geometría y presentación).</summary>
    private static readonly HashSet<string> Atributos = new(StringComparer.Ordinal)
    {
        "id", "class", "style", "transform", "version", "viewBox", "preserveAspectRatio",
        "x", "y", "x1", "y1", "x2", "y2", "cx", "cy", "r", "rx", "ry", "fx", "fy", "fr", "width", "height",
        "d", "points", "pathLength", "dx", "dy", "rotate", "textLength", "lengthAdjust", "startOffset",
        "fill", "fill-opacity", "fill-rule", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin",
        "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "stroke-opacity", "opacity",
        "clip-path", "clip-rule", "mask", "filter", "color", "display", "visibility", "overflow",
        "paint-order", "vector-effect", "shape-rendering", "color-interpolation-filters", "mix-blend-mode",
        "font-family", "font-size", "font-weight", "font-style", "font-variant", "text-anchor",
        "dominant-baseline", "alignment-baseline", "baseline-shift", "letter-spacing", "word-spacing",
        "text-decoration", "writing-mode",
        "offset", "stop-color", "stop-opacity", "gradientUnits", "gradientTransform", "spreadMethod",
        "patternUnits", "patternContentUnits", "patternTransform", "clipPathUnits", "maskUnits", "maskContentUnits",
        "markerWidth", "markerHeight", "markerUnits", "refX", "refY", "orient",
        "marker-start", "marker-mid", "marker-end",
        "filterUnits", "primitiveUnits", "in", "in2", "result", "stdDeviation", "mode", "operator",
        "k1", "k2", "k3", "k4", "type", "values", "radius", "flood-color", "flood-opacity",
    };

    /// <summary>Espacios de nombres de editores: sus elementos y atributos se descartan sin error.</summary>
    private static readonly HashSet<string> NamespacesEditor = new(StringComparer.Ordinal)
    {
        "http://www.inkscape.org/namespaces/inkscape",
        "http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd",
        "http://www.w3.org/1999/02/22-rdf-syntax-ns#",
        "http://creativecommons.org/ns#",
        "http://purl.org/dc/elements/1.1/",
        "http://ns.adobe.com/AdobeIllustrator/10.0/",
        "http://ns.adobe.com/AdobeSVGViewerExtensions/3.0/",
        "http://ns.adobe.com/Extensibility/1.0/",
        "http://ns.adobe.com/Graphs/1.0/",
        "http://ns.adobe.com/SaveForWeb/1.0/",
        "http://ns.adobe.com/Variables/1.0/",
        "http://ns.adobe.com/ImageReplacement/1.0/",
        "http://ns.adobe.com/GenericCustomNamespace/1.0/",
        "http://ns.adobe.com/XPath/1.0/",
        "http://www.bohemiancoding.com/sketch/ns",
    };

    private static ReadOnlySpan<byte> Bom => [0xEF, 0xBB, 0xBF];

    /// <summary>¿Parece texto XML/SVG? (tras un BOM opcional y espacios, empieza con "&lt;"). No dice si es seguro.</summary>
    public static bool PareceSvg(ReadOnlySpan<byte> contenido)
    {
        var b = contenido.StartsWith(Bom) ? contenido[Bom.Length..] : contenido;
        var i = 0;
        while (i < b.Length && b[i] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
        {
            i++;
        }

        return i < b.Length && b[i] == (byte)'<';
    }

    /// <summary>Revisa el SVG; si es seguro, lo devuelve re-serializado en UTF-8, sin comentarios ni metadatos.</summary>
    public static SvgSanitizado Sanitizar(byte[] contenido)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        string texto;
        try
        {
            texto = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(contenido);
        }
        catch (DecoderFallbackException)
        {
            return SvgSanitizado.Error(SvgInvalido, "El SVG debe estar en UTF-8.");
        }

        // DtdProcessing.Prohibit ya lo impide, pero así el motivo queda claro (y no se confunde con XML mal formado).
        if (DoctypeOEntidad().IsMatch(texto))
        {
            return SvgSanitizado.Error(SvgInseguro, "El SVG no puede declarar DOCTYPE ni entidades.");
        }

        XDocument documento;
        try
        {
            var opciones = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
                MaxCharactersInDocument = 4 * 1024 * 1024,
            };
            using var lector = XmlReader.Create(new StringReader(texto.TrimStart('\uFEFF')), opciones);
            documento = XDocument.Load(lector, LoadOptions.None);
        }
        catch (XmlException)
        {
            return SvgSanitizado.Error(SvgInvalido, "El archivo no es un SVG válido.");
        }

        var raiz = documento.Root;
        if (raiz is null || raiz.Name != Svg + "svg")
        {
            return SvgSanitizado.Error(SvgInvalido, "El archivo no es un SVG (falta el elemento <svg> con su espacio de nombres).");
        }

        var revision = new Revision();
        var limpio = Copiar(raiz, revision);
        if (revision.Motivo is not null || limpio is null)
        {
            return SvgSanitizado.Error(SvgInseguro, revision.Motivo ?? "El SVG no tiene contenido permitido.");
        }

        if (limpio.DescendantsAndSelf().Attributes().Any(a => a.Name.Namespace == Xlink))
        {
            limpio.SetAttributeValue(XNamespace.Xmlns + "xlink", NsXlink);
        }

        return new SvgSanitizado(true, null, null, Serializar(limpio));
    }

    /// <summary>Copia el elemento con solo lo permitido. <c>null</c>: se descarta, o se rechazó (ver <see cref="Revision.Motivo"/>).</summary>
    private static XElement? Copiar(XElement origen, Revision revision)
    {
        var nombre = origen.Name.LocalName;
        var ns = origen.Name.NamespaceName;
        if (string.Equals(nombre, "script", StringComparison.OrdinalIgnoreCase))
        {
            return revision.Rechazar("El SVG contiene <script>.");
        }

        if (string.Equals(nombre, "foreignObject", StringComparison.OrdinalIgnoreCase))
        {
            return revision.Rechazar("El SVG contiene <foreignObject>.");
        }

        if (ns != NsSvg)
        {
            return NamespacesEditor.Contains(ns)
                ? null
                : revision.Rechazar($"El SVG contiene un elemento no permitido: <{nombre}>.");
        }

        if (nombre == "metadata")
        {
            return null;
        }

        if (!Elementos.Contains(nombre))
        {
            return revision.Rechazar($"El SVG contiene un elemento no permitido: <{nombre}>.");
        }

        var copia = new XElement(origen.Name);
        foreach (var atributo in origen.Attributes())
        {
            var permitido = Atributo(atributo, revision);
            if (revision.Motivo is not null)
            {
                return null;
            }

            if (permitido is not null)
            {
                copia.Add(permitido);
            }
        }

        foreach (var nodo in origen.Nodes())
        {
            if (nodo is XElement hijo)
            {
                var limpio = Copiar(hijo, revision);
                if (revision.Motivo is not null)
                {
                    return null;
                }

                if (limpio is not null)
                {
                    copia.Add(limpio);
                }
            }
            else if (nodo is XText texto)
            {
                if (nombre == "style" && !CssSeguro(texto.Value, revision))
                {
                    return null;
                }

                copia.Add(new XText(texto.Value));
            }
        }

        return copia;
    }

    /// <summary>El atributo revisado, o <c>null</c> para descartarlo (o porque se rechazó: ver <see cref="Revision.Motivo"/>).</summary>
    private static XAttribute? Atributo(XAttribute a, Revision revision)
    {
        if (a.IsNamespaceDeclaration)
        {
            return null;
        }

        var nombre = a.Name.LocalName;
        if (nombre.StartsWith("on", StringComparison.OrdinalIgnoreCase))
        {
            revision.Rechazar($"El SVG contiene el manejador de eventos '{nombre}'.");
            return null;
        }

        var ns = a.Name.Namespace;
        if (nombre == "href" && (ns == XNamespace.None || ns == Xlink))
        {
            var destino = a.Value.Trim();
            if (!destino.StartsWith('#'))
            {
                revision.Rechazar("El SVG contiene un enlace externo (solo se permiten referencias internas \"#id\").");
                return null;
            }

            return new XAttribute(a.Name, destino);
        }

        if (ns == XNamespace.Xml && nombre == "space")
        {
            return new XAttribute(a.Name, a.Value);
        }

        if (ns != XNamespace.None || !Atributos.Contains(nombre))
        {
            return null;
        }

        return CssSeguro(a.Value, revision) ? new XAttribute(a.Name, a.Value) : null;
    }

    /// <summary>Valores de atributo y CSS: sin <c>javascript:</c>, <c>@import</c>, <c>expression()</c> ni <c>url()</c> externas.</summary>
    private static bool CssSeguro(string valor, Revision revision)
    {
        var compacto = SinEspacios().Replace(valor, string.Empty);
        if (compacto.Contains("javascript:", StringComparison.OrdinalIgnoreCase)
            || compacto.Contains("vbscript:", StringComparison.OrdinalIgnoreCase))
        {
            revision.Rechazar("El SVG contiene un enlace javascript:.");
            return false;
        }

        if (compacto.Contains("@import", StringComparison.OrdinalIgnoreCase)
            || compacto.Contains("expression(", StringComparison.OrdinalIgnoreCase)
            || compacto.Contains("-moz-binding", StringComparison.OrdinalIgnoreCase))
        {
            revision.Rechazar("El SVG contiene CSS que carga recursos externos.");
            return false;
        }

        // Las secuencias de escape de CSS (\75 rl…) podrían esconder un url(): se rechazan.
        if (valor.Contains('\\', StringComparison.Ordinal))
        {
            revision.Rechazar("El SVG contiene secuencias de escape en CSS.");
            return false;
        }

        foreach (Match m in UrlCss().Matches(valor))
        {
            var destino = m.Groups["destino"].Value.Trim().Trim('"', '\'').Trim();
            if (!destino.StartsWith('#'))
            {
                revision.Rechazar("El SVG contiene una url(...) externa (solo se permiten referencias internas \"#id\").");
                return false;
            }
        }

        return true;
    }

    private static byte[] Serializar(XElement raiz)
    {
        var opciones = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            OmitXmlDeclaration = false,
            Indent = false,
        };
        using var memoria = new MemoryStream();
        using (var escritor = XmlWriter.Create(memoria, opciones))
        {
            new XDocument(raiz).Save(escritor);
        }

        return memoria.ToArray();
    }

    [GeneratedRegex(@"<!\s*(DOCTYPE|ENTITY)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DoctypeOEntidad();

    [GeneratedRegex(@"url\s*\((?<destino>[^)]*)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlCss();

    [GeneratedRegex(@"[\s\u0000-\u001f]+")]
    private static partial Regex SinEspacios();

    /// <summary>Motivo del primer hallazgo peligroso; en cuanto existe, el recorrido se corta.</summary>
    private sealed class Revision
    {
        public string? Motivo { get; private set; }

        /// <summary>Anota el motivo (si no había uno) y devuelve <c>null</c> para cortar el recorrido.</summary>
        public XElement? Rechazar(string motivo)
        {
            Motivo ??= motivo;
            return null;
        }
    }
}
