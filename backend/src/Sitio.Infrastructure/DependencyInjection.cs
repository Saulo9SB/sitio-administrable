using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Infrastructure.HojasCalculo;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Nombre de la cadena de conexión en la configuración (<c>ConnectionStrings:Sitio</c>).</summary>
    public const string ConnectionStringName = "Sitio";

    /// <summary>
    /// Registra EF Core con Npgsql, nombres en snake_case y el interceptor de auditoría.
    /// Falla de inmediato si falta la cadena de conexión, para que la app no arranque
    /// a medias y luego reviente con un NullReferenceException en la primera consulta.
    /// </summary>
    /// <remarks>
    /// Si quien llama no registró <see cref="ICurrentUser"/> (p. ej. la API con el usuario HTTP),
    /// se usa <see cref="SystemCurrentUser"/>: los cambios quedan como hechos por "system".
    /// </remarks>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string? connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Falta la cadena de conexión 'ConnectionStrings:{ConnectionStringName}'. " +
                "En desarrollo configúrala con: dotnet user-secrets set \"ConnectionStrings:Sitio\" \"Host=...;Port=...;Database=...;Username=...;Password=...\" " +
                "--project src/Sitio.AdminApi. En servidores, con la variable de entorno ConnectionStrings__Sitio.");
        }

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ICurrentUser, SystemCurrentUser>();
        services.TryAddScoped<IFiltroSucursal, SinFiltroSucursal>();
        services.TryAddSingleton<IHojaCalculo, HojaCalculoXlsx>(); // API-038 / API-046
        services.AddScoped<AuditingInterceptor>();
        services.AddScoped<AuditLogInterceptor>();

        // Orden: primero se llenan created_at/updated_at/updated_by; después se escribe la bitácora (API-002).
        services.AddDbContext<SitioDbContext>((provider, options) => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(SitioDbContext).Assembly.FullName))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                provider.GetRequiredService<AuditingInterceptor>(),
                provider.GetRequiredService<AuditLogInterceptor>()));

        return services;
    }
}
