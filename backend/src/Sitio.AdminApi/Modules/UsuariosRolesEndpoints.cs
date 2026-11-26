using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Common;
using Sitio.Domain.Seguridad;
using Sitio.Infrastructure.Identity;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record Referencia(Guid Id, string Nombre);

public sealed record UsuarioResponse(
    Guid Id, string Nombre, string Correo, Referencia Rol, Referencia? Sucursal, bool Activo,
    bool MfaHabilitado, bool DebeCambiarContrasena, DateTime? UltimoAcceso);

public sealed record CrearUsuario(string? Nombre, string? Correo, Guid? RolId, Guid? SucursalId);

/// <summary>La contraseña temporal se muestra una sola vez; no se puede volver a consultar.</summary>
public sealed record UsuarioCreado(UsuarioResponse Usuario, string ContrasenaTemporal);

public sealed record RolResponse(Guid Id, string Nombre, bool EsSistema, bool Activo, IReadOnlyList<string> Permisos, int Usuarios);

public sealed record GuardarRol(string? Nombre, IReadOnlyList<string>? Permisos);

public sealed record AsignarPermisos(IReadOnlyList<string>? Permisos);

/// <summary>
/// API-003 (listar usuarios), API-004 (crear con contraseña temporal) y API-007 (roles y permisos).
/// Cambiar los permisos de un rol renueva el security stamp de sus usuarios: sus sesiones se cierran
/// en la siguiente petición (SEC-010).
/// </summary>
public static class UsuariosRolesEndpoints
{
    public static RouteGroupBuilder MapUsuariosRoles(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        MapUsuarios(admin.MapGroup("/users").WithTags("usuarios"));
        MapRoles(admin.MapGroup("/roles").WithTags("usuarios"));
        admin.MapGet("/permisos", () => TypedResults.Ok(Permisos.Todos.Select(p => new { clave = p.Clave, descripcion = p.Descripcion })))
            .WithTags("usuarios");
        return admin;
    }

    // ---------------- Usuarios ----------------

    private static void MapUsuarios(RouteGroupBuilder usuarios)
    {
        usuarios.MapGet("/", async (string? q, int? pagina, int? tamano, SitioDbContext db, CancellationToken ct) =>
        {
            var (numero, size) = Paginacion.Normalizar(pagina, tamano);
            var consulta = db.Users.AsNoTracking();
            if (Normalizar.Texto(q) is { } texto)
            {
                var patron = $"%{texto.ToUpperInvariant()}%";
                consulta = consulta.Where(u => EF.Functions.Like(u.NormalizedEmail!, patron) || EF.Functions.ILike(u.Nombre, $"%{texto}%"));
            }

            var total = await consulta.CountAsync(ct);
            var lista = await consulta.OrderBy(u => u.Nombre).Skip((numero - 1) * size).Take(size).ToListAsync(ct);
            return TypedResults.Ok(new Pagina<UsuarioResponse>(await RespuestasAsync(db, lista, ct), total, numero, size));
        });

        usuarios.MapPost("/", async Task<IResult> (CrearUsuario cmd, SitioDbContext db, UserManager<Usuario> users, CancellationToken ct) =>
        {
            var nombre = Normalizar.Texto(cmd.Nombre);
            var correo = Normalizar.Texto(cmd.Correo)?.ToLowerInvariant();
            var errores = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (nombre is null || nombre.Length > Usuario.NombreMaxLength)
            {
                errores["nombre"] = ["Es obligatorio (máximo 100 caracteres)."];
            }

            if (correo is null || !System.Net.Mail.MailAddress.TryCreate(correo, out _))
            {
                errores["correo"] = ["Escribe un correo válido."];
            }

            var rol = cmd.RolId is { } rolId ? await db.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.Id == rolId && r.Activo, ct) : null;
            if (rol is null)
            {
                errores["rolId"] = ["Elige un rol activo."];
            }
            else if (rol.EsSistema && cmd.SucursalId is not null)
            {
                errores["sucursalId"] = ["El Administrador ve todas las sucursales; no lleva sucursal."];
            }
            else if (!rol.EsSistema && (cmd.SucursalId is not { } sucursalId || !await db.Sucursales.AnyAsync(s => s.Id == sucursalId && s.Activa, ct)))
            {
                errores["sucursalId"] = ["Elige una sucursal activa."];
            }

            if (errores.Count > 0)
            {
                return TypedResults.ValidationProblem(errores, title: "Hay datos por corregir.");
            }

            if (await users.FindByEmailAsync(correo!) is not null)
            {
                throw new BusinessRuleException("email_duplicado", "Ya existe un usuario con ese correo.");
            }

            var temporal = ContrasenaTemporal();
            var usuario = new Usuario
            {
                Nombre = nombre!, UserName = correo, Email = correo, RolId = rol!.Id,
                SucursalId = rol.EsSistema ? null : cmd.SucursalId, DebeCambiarContrasena = true,
            };
            var creado = await users.CreateAsync(usuario, temporal);
            if (!creado.Succeeded)
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["correo"] = [.. creado.Errors.Select(e => e.Description)] }, title: "Hay datos por corregir.");
            }

            var respuesta = (await RespuestasAsync(db, [usuario], ct))[0];
            return TypedResults.Created($"{AdminEndpoints.Prefix}/users/{usuario.Id}", new UsuarioCreado(respuesta, temporal));
        });
    }

    /// <summary>12 caracteres con letras y números (cumple la política de SEC-003), sin caracteres confusos.</summary>
    internal static string ContrasenaTemporal()
    {
        const string letras = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
        const string numeros = "23456789";
        var todos = letras + numeros;
        var chars = Enumerable.Range(0, 12).Select(_ => todos[RandomNumberGenerator.GetInt32(todos.Length)]).ToArray();
        chars[RandomNumberGenerator.GetInt32(6)] = letras[RandomNumberGenerator.GetInt32(letras.Length)];
        chars[6 + RandomNumberGenerator.GetInt32(6)] = numeros[RandomNumberGenerator.GetInt32(numeros.Length)];
        return new string(chars);
    }

    private static async Task<List<UsuarioResponse>> RespuestasAsync(SitioDbContext db, IReadOnlyList<Usuario> usuarios, CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Nombre, ct);
        var idsSucursal = usuarios.Where(u => u.SucursalId is not null).Select(u => u.SucursalId!.Value).Distinct().ToList();
        var sucursales = await db.Sucursales.AsNoTracking().Where(s => idsSucursal.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Nombre, ct);
        return [.. usuarios.Select(u => new UsuarioResponse(
            u.Id, u.Nombre, u.Email ?? "", new Referencia(u.RolId, roles.GetValueOrDefault(u.RolId, "")),
            u.SucursalId is { } s ? new Referencia(s, sucursales.GetValueOrDefault(s, "")) : null,
            u.Activo, u.TwoFactorEnabled, u.DebeCambiarContrasena, u.UltimoAcceso))];
    }

    // ---------------- Roles ----------------

    private static void MapRoles(RouteGroupBuilder roles)
    {
        roles.MapGet("/", async (SitioDbContext db, CancellationToken ct) =>
        {
            var lista = await db.Roles.AsNoTracking().OrderByDescending(r => r.EsSistema).ThenBy(r => r.Nombre).ToListAsync(ct);
            return TypedResults.Ok(await RespuestasAsync(db, lista, ct));
        });

        roles.MapPost("/", async Task<IResult> (GuardarRol cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (Validar(cmd.Nombre, cmd.Permisos) is { } errores)
            {
                return errores;
            }

            var rol = new Rol(Normalizar.Texto(cmd.Nombre)!);
            db.Roles.Add(rol);
            db.RolPermisos.AddRange(cmd.Permisos!.Distinct().Select(p => new RolPermiso(rol.Id, p)));
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/roles/{rol.Id}", (await RespuestasAsync(db, [rol], ct))[0]);
        });

        roles.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarRol cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Roles.SingleOrDefaultAsync(r => r.Id == id, ct) is not { } rol)
            {
                return ApiResults.NoEncontrado("El rol no existe.");
            }

            Protegido(rol);
            if (Validar(cmd.Nombre, []) is { } errores)
            {
                return errores;
            }

            rol.Renombrar(Normalizar.Texto(cmd.Nombre)!);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok((await RespuestasAsync(db, [rol], ct))[0]);
        });

        roles.MapPut("/{id:guid}/permissions", async Task<IResult> (Guid id, AsignarPermisos cmd, SitioDbContext db, UserManager<Usuario> users, CancellationToken ct) =>
        {
            if (await db.Roles.SingleOrDefaultAsync(r => r.Id == id, ct) is not { } rol)
            {
                return ApiResults.NoEncontrado("El rol no existe.");
            }

            Protegido(rol);
            if (Validar("x", cmd.Permisos) is { } errores)
            {
                return errores;
            }

            db.RolPermisos.RemoveRange(db.RolPermisos.Where(rp => rp.RolId == id));
            db.RolPermisos.AddRange(cmd.Permisos!.Distinct().Select(p => new RolPermiso(id, p)));
            await db.SaveChangesAsync(ct);

            // SEC-010: las sesiones abiertas de los usuarios del rol se cierran en su siguiente petición.
            foreach (var usuario in await db.Users.Where(u => u.RolId == id).ToListAsync(ct))
            {
                await users.UpdateSecurityStampAsync(usuario);
            }

            return TypedResults.Ok((await RespuestasAsync(db, [rol], ct))[0]);
        });

        roles.MapDelete("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Roles.SingleOrDefaultAsync(r => r.Id == id, ct) is not { } rol)
            {
                return ApiResults.NoEncontrado("El rol no existe.");
            }

            Protegido(rol);
            if (await db.Users.AnyAsync(u => u.RolId == id, ct))
            {
                throw new BusinessRuleException("rol_con_usuarios", "El rol tiene usuarios; asígnales otro rol antes de eliminarlo.");
            }

            db.Roles.Remove(rol);
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        });
    }

    private static void Protegido(Rol rol)
    {
        if (rol.EsSistema)
        {
            throw new BusinessRuleException("rol_protegido", "El rol Administrador viene de fábrica: no se edita ni se elimina.");
        }
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ValidationProblem? Validar(string? nombre, IReadOnlyList<string>? permisos)
    {
        var errores = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (Normalizar.Texto(nombre) is not { Length: <= Rol.NombreMaxLength })
        {
            errores["nombre"] = ["Es obligatorio (máximo 60 caracteres)."];
        }

        var validos = Permisos.Todos.Select(p => p.Clave).ToHashSet(StringComparer.Ordinal);
        if (permisos is null || permisos.Any(p => !validos.Contains(p)))
        {
            errores["permisos"] = ["Hay permisos que no existen."];
        }

        return errores.Count == 0 ? null : TypedResults.ValidationProblem(errores, title: "Hay datos por corregir.");
    }

    private static async Task<List<RolResponse>> RespuestasAsync(SitioDbContext db, IReadOnlyList<Rol> roles, CancellationToken ct)
    {
        var ids = roles.Select(r => r.Id).ToList();
        var permisos = (await db.RolPermisos.AsNoTracking().Where(rp => ids.Contains(rp.RolId)).ToListAsync(ct))
            .GroupBy(rp => rp.RolId).ToDictionary(g => g.Key, g => g.Select(rp => rp.Permiso).Order(StringComparer.Ordinal).ToList());
        var usuarios = await db.Users.AsNoTracking().Where(u => ids.Contains(u.RolId)).GroupBy(u => u.RolId)
            .Select(g => new { g.Key, Total = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        return [.. roles.Select(r => new RolResponse(
            r.Id, r.Nombre, r.EsSistema, r.Activo,
            r.EsSistema ? [.. Permisos.Todos.Select(p => p.Clave)] : permisos.GetValueOrDefault(r.Id, []),
            usuarios.GetValueOrDefault(r.Id)))];
    }
}
