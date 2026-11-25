using Sitio.Domain.Common;

namespace Sitio.Domain.Empresas;

/// <summary>
/// Régimen capital de una persona moral (DB-011): "S.A. de C.V.", "S.C."… No es catálogo del SAT,
/// lo administra el negocio (RF-E06). La razón social se guarda sin él (CFDI 4.0, doc 04 §2).
/// </summary>
[Auditado]
public sealed class RegimenCapital : AuditableEntity
{
    public const int AbreviaturaMaxLength = 30;
    public const int DescripcionMaxLength = 120;

    public RegimenCapital(string abreviatura, string descripcion, int orden)
    {
        Abreviatura = abreviatura;
        Descripcion = descripcion;
        Orden = orden;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Como se escribe tras la razón social: "S.A. de C.V.". Única sin importar mayúsculas.</summary>
    public string Abreviatura { get; private set; }

    /// <summary>Nombre completo: "Sociedad Anónima de Capital Variable".</summary>
    public string Descripcion { get; private set; }

    public bool Activo { get; private set; } = true;

    public int Orden { get; private set; }

    public void Editar(string abreviatura, string descripcion, int orden)
    {
        Abreviatura = abreviatura;
        Descripcion = descripcion;
        Orden = orden;
    }

    public void CambiarEstado(bool activo) => Activo = activo;
}
