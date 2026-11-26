using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sitio.Infrastructure.Identity;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Cli;

/// <summary>
/// SEC-004: crea el primer Administrador.
/// <code>dotnet run --project src/Sitio.AdminApi -- seed-admin --email duena@negocio.mx --name "Ana López"</code>
/// La contraseña se toma de la variable <c>SITIO_ADMIN_PASSWORD</c> o se pide sin mostrarla; nunca va
/// en la línea de comandos (quedaría en el historial). Es temporal: al entrar se pide cambiarla.
/// Si ya hay un Administrador, termina sin cambios.
/// </summary>
public static class SeedAdmin
{
    public const string Comando = "seed-admin";
    public const string VariableClave = "SITIO_ADMIN_PASSWORD";

    public const int Ok = 0;
    public const int Error = 1;
    public const int UsoIncorrecto = 2;

    public const string Uso =
        "Uso: dotnet run --project src/Sitio.AdminApi -- seed-admin --email <correo> --name <nombre>\n" +
        $"La contraseña se toma de la variable {VariableClave} o se pide en la consola.";

    public static bool EsComando(string[] args) => args.Length > 0 && args[0] == Comando;

    public static async Task<int> EjecutarAsync(string[] args, IServiceProvider services, TextWriter salida, Func<string?> leerClave)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(salida);
        ArgumentNullException.ThrowIfNull(leerClave);

        var email = Valor(args, "--email");
        var nombre = Valor(args, "--name");
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(nombre))
        {
            await salida.WriteLineAsync(Uso).ConfigureAwait(false);
            return UsoIncorrecto;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        var rolAdmin = await db.Roles.SingleAsync(r => r.EsSistema).ConfigureAwait(false);
        if (await db.Users.AnyAsync(u => u.RolId == rolAdmin.Id).ConfigureAwait(false))
        {
            await salida.WriteLineAsync("Ya existe un Administrador; no se hizo ningún cambio.").ConfigureAwait(false);
            return Ok;
        }

        var clave = leerClave();
        if (string.IsNullOrEmpty(clave))
        {
            await salida.WriteLineAsync($"Falta la contraseña ({VariableClave} o captura en la consola).").ConfigureAwait(false);
            return UsoIncorrecto;
        }

        var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var usuario = new Usuario
        {
            Nombre = nombre.Trim(),
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            RolId = rolAdmin.Id,
            DebeCambiarContrasena = true,
        };
        var resultado = await users.CreateAsync(usuario, clave).ConfigureAwait(false);
        if (!resultado.Succeeded)
        {
            foreach (var e in resultado.Errors)
            {
                await salida.WriteLineAsync(e.Description).ConfigureAwait(false);
            }

            return Error;
        }

        await salida.WriteLineAsync($"Administrador {usuario.Email} creado. Al entrar se le pedirá cambiar la contraseña.").ConfigureAwait(false);
        return Ok;
    }

    /// <summary>Contraseña de la variable de entorno o capturada sin mostrarla en la consola.</summary>
    public static string? LeerClaveDeConsola()
    {
        var deVariable = Environment.GetEnvironmentVariable(VariableClave);
        if (!string.IsNullOrEmpty(deVariable))
        {
            return deVariable;
        }

        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        Console.Write("Contraseña temporal: ");
        var texto = new System.Text.StringBuilder();
        while (true)
        {
            var tecla = Console.ReadKey(intercept: true);
            if (tecla.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return texto.ToString();
            }

            if (tecla.Key == ConsoleKey.Backspace && texto.Length > 0)
            {
                texto.Length--;
            }
            else if (!char.IsControl(tecla.KeyChar))
            {
                texto.Append(tecla.KeyChar);
            }
        }
    }

    private static string? Valor(string[] args, string nombre)
    {
        var i = Array.IndexOf(args, nombre);
        return i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[i + 1] : null;
    }
}
