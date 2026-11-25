namespace Sitio.Domain.Sat;

/// <summary>Clave del catálogo c_ClaveProdServ del SAT (DB-009).</summary>
public sealed class ClaveProdServ
{
    public ClaveProdServ(string clave, string descripcion, bool activa = true)
    {
        Clave = clave;
        Descripcion = descripcion;
        Activa = activa;
    }

    public string Clave { get; private set; }
    public string Descripcion { get; private set; }
    public bool Activa { get; private set; }
}

/// <summary>Clave del catálogo c_ClaveUnidad del SAT (DB-009).</summary>
public sealed class ClaveUnidad
{
    public ClaveUnidad(string clave, string nombre, string? simbolo = null, bool activa = true)
    {
        Clave = clave;
        Nombre = nombre;
        Simbolo = simbolo;
        Activa = activa;
    }

    public string Clave { get; private set; }
    public string Nombre { get; private set; }
    public string? Simbolo { get; private set; }
    public bool Activa { get; private set; }
}
