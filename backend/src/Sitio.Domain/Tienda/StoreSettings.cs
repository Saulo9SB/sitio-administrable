using Sitio.Domain.Common;

namespace Sitio.Domain.Tienda;

/// <summary>
/// Configuración de la tienda en línea (DB-026, RF-K02 a RF-K08): registro único (id = 1) que
/// solo se edita. Los métodos de pago y sus vencimientos están en <see cref="MetodoPago"/>.
/// </summary>
[Auditado]
public sealed class StoreSettings : AuditableEntity
{
    public const short SingletonId = 1;
    public const int MensajeCerradaMaxLength = 200;
    public const int SpeiBancoMaxLength = 60;
    public const int SpeiTitularMaxLength = 120;
    public const int ClabeLength = 18;
    public const int WhatsappMaxLength = 15;

    public short Id { get; private set; } = SingletonId;

    /// <summary>Con la tienda cerrada no se aceptan pedidos nuevos y se muestra el mensaje (RF-K08).</summary>
    public bool TiendaAbierta { get; private set; } = true;

    public string? MensajeCerrada { get; private set; }

    public string? SpeiBanco { get; private set; }

    public string? SpeiTitular { get; private set; }

    /// <summary>18 dígitos. El dígito de control lo valida la API.</summary>
    public string? SpeiClabe { get; private set; }

    /// <summary>WhatsApp de pedidos, puede ser distinto al del footer (RF-K06). Formato internacional sin "+".</summary>
    public string? WhatsappPedidos { get; private set; }

    /// <summary>"Últimas N piezas" cuando el disponible es menor o igual (RF-T08).</summary>
    public decimal UmbralPocasExistencias { get; private set; } = 5;

    /// <summary>Peticiones por hora por IP al crear pedidos (RN-T18). El límite por teléfono es fijo: 5 por hora.</summary>
    public int LimitePedidosPorIp { get; private set; } = 20;

    /// <summary>API-047: datos ya limpios (vacío = null) y validados.</summary>
    public void Actualizar(bool tiendaAbierta, string? mensajeCerrada, string? speiBanco, string? speiTitular, string? speiClabe,
        string? whatsappPedidos, decimal umbralPocasExistencias, int limitePedidosPorIp)
    {
        TiendaAbierta = tiendaAbierta;
        MensajeCerrada = mensajeCerrada;
        SpeiBanco = speiBanco;
        SpeiTitular = speiTitular;
        SpeiClabe = speiClabe;
        WhatsappPedidos = whatsappPedidos;
        UmbralPocasExistencias = umbralPocasExistencias;
        LimitePedidosPorIp = limitePedidosPorIp;
    }
}

/// <summary>Métodos de pago de la tienda (RF-K02). Son fijos; el negocio solo los activa y ajusta su vencimiento.</summary>
public enum ClaveMetodoPago { Tarjeta, EfectivoMostrador, EfectivoDomicilio, Spei }

/// <summary>
/// Método de pago y vencimiento de su apartado (RN-T06). El efectivo a domicilio nunca vence
/// automáticamente (07 §4): su vencimiento siempre es <c>null</c>.
/// </summary>
[Auditado]
public sealed class MetodoPago : AuditableEntity
{
    public const int NombreMaxLength = 60;
    public const int VencimientoMinimoMinutos = 5;
    public const int VencimientoMaximoMinutos = 7 * 24 * 60;

    public MetodoPago(ClaveMetodoPago clave, string nombre, int? vencimientoMinutos, int orden)
    {
        Clave = clave;
        Nombre = nombre;
        VencimientoMinutos = vencimientoMinutos;
        Orden = orden;
    }

    public ClaveMetodoPago Clave { get; private set; }

    public string Nombre { get; private set; }

    public bool Activo { get; private set; }

    /// <summary>Minutos que dura el apartado sin pago; <c>null</c> = sin vencimiento automático.</summary>
    public int? VencimientoMinutos { get; private set; }

    public int Orden { get; private set; }

    public void Configurar(bool activo, int? vencimientoMinutos)
    {
        Activo = activo;
        VencimientoMinutos = vencimientoMinutos;
    }
}
