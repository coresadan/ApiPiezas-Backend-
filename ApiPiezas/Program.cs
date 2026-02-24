using ApiPiezas;
using Serilog;
using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Types;

public partial class Program
{
    // --- VARIABLES GLOBALES PARA EL BOT Y LA API ---
    private static HashSet<string> HuellasBloqueadas = new HashSet<string>();
    public static string UsuarioSeleccionadoOficina = "Nadie seleccionado";

    // Estas son las que te faltaban definir:
    public static string OperarioActual = "Nadie logueado";
    public static int PiezasTerminadasHoy = 0;
    public static int PiezasRechazadasHoy = 0;

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.UseUrls("http://localhost:5106");

        // --- Configuración de Logs ---
        Log.Logger = new LoggerConfiguration()
             .MinimumLevel.Information()
             .Enrich.WithProperty("NombrePrograma", "🌐 API-SANTOS-DB")
             .WriteTo.Async(wt => wt.Console())
             .WriteTo.Async(wt => wt.Telegram(
                 botToken: "8572448307:AAEpWviIJ0qqd1YPBXysRjl2SpsXmUprVIw",
                 chatId: "5688537233",
                 outputTemplate: "{NombrePrograma} | {Level:u3} | 📝 {Message:lj}{NewLine}{Exception}"
             ))
             .WriteTo.Async(wt => wt.File(
                 path: @"C:\pruebas\log\log.log",
                 rollingInterval: RollingInterval.Day,
                 outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}"
             ))
             .CreateLogger();

        builder.Services.AddControllers();
        builder.Services.AddOpenApi();
        builder.Services.AddCors(options => options.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
        var app = builder.Build();

        string carpetaRaiz = @"C:\pruebas";
        string carpetaUsuarios = Path.Combine(carpetaRaiz, "Usuarios");
        string rutaUsuariosJson = Path.Combine(carpetaUsuarios, "usuarios.json");

        if (!Directory.Exists(carpetaUsuarios)) Directory.CreateDirectory(carpetaUsuarios);

        app.MapOpenApi();
        app.MapControllers();

        // --- 1. USUARIOS ---
        app.MapGet("/Usuarios", async () =>
        {
            try
            {
                if (!File.Exists(rutaUsuariosJson)) return Results.NotFound("No hay usuarios.");
                string contenido = await File.ReadAllTextAsync(rutaUsuariosJson);
                var usuarios = JsonSerializer.Deserialize<List<Usuario>>(contenido,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return Results.Ok(usuarios);
            }
            catch (Exception ex) { return Results.Problem(ex.Message); }
        });

        // --- 2. PIEZAS ---
        app.MapGet("/DimePiezasLista/{nombreLista}", (string nombreLista) =>
        {
            try
            {
                string ruta = Path.Combine(carpetaRaiz, nombreLista);
                if (!File.Exists(ruta)) return Results.NotFound("Lista no encontrada.");
                string contenido = File.ReadAllText(ruta);
                List<CaracteristicasDePiezas> piezas = new();

                if (contenido.Trim().StartsWith("["))
                {
                    piezas = JsonSerializer.Deserialize<List<CaracteristicasDePiezas>>(contenido,
                             new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
                }
                else
                {
                    var lineas = contenido.Split(new[] { "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var linea in lineas)
                    {
                        var d = linea.Split(';');
                        if (d.Length >= 4)
                        {
                            piezas.Add(new CaracteristicasDePiezas
                            {
                                Nombre = d[0],
                                Color = d[1],
                                Largo = decimal.TryParse(d[2], out var l) ? l : 0m,
                                Ancho = decimal.TryParse(d[3], out var a) ? a : 0m
                            });
                        }
                    }
                }

                var respuesta = piezas.Select((p, index) =>
                {
                    p.Id = index + 1;
                    string huella = $"{p.Nombre}-{p.Color}-{p.Largo}";
                    return new { p.Id, p.Nombre, p.Color, p.Largo, p.Ancho, EstaBloqueada = HuellasBloqueadas.Contains(huella) };
                });
                return Results.Ok(respuesta);
            }
            catch (Exception) { return Results.Problem("Error en formato."); }
        });

        // --- 3. BLOQUEOS Y CONTADORES (Aquí actualizamos los datos para el Bot) ---
        app.MapPost("/Piezas/Bloquear", (CaracteristicasDePiezas p) =>
        {
            string huella = $"{p.Nombre}-{p.Color}-{p.Largo}";
            HuellasBloqueadas.Add(huella);
            // Actualizamos la pieza en curso para el bot
            Log.Information($"🔒 Pieza bloqueada: {p.Nombre} ({p.Color})");
            return Results.Ok();
        });

        app.MapPost("/Piezas/Desbloquear", (CaracteristicasDePiezas p) =>
        {
            string huella = $"{p.Nombre}-{p.Color}-{p.Largo}";
            if (HuellasBloqueadas.Contains(huella))
            {
                HuellasBloqueadas.Remove(huella);
                PiezasTerminadasHoy++; // <--- ¡CADA VEZ QUE SE DESBLOQUEA, SUMAMOS UNA PIEZA!
                Log.Information($"✅ Pieza terminada y liberada: {p.Nombre}. Total hoy: {PiezasTerminadasHoy}");
            }
            return Results.Ok();
        });

        app.MapPost("/turnos/iniciar", (Usuario user) =>
        {
            OperarioActual = user.Nombre; // <--- EL BOT YA SABE QUIÉN ES
            GestionTurnos.RegistrarInicio(user.Pin, user.Nombre);
            return Results.Ok();
        });

        app.MapPost("/turnos/finalizar", (Usuario user) =>
        {
            OperarioActual = "Nadie logueado"; // <--- EL BOT LIMPIA EL NOMBRE
            GestionTurnos.RegistrarFin(user.Pin, user.Nombre);
            return Results.Ok();
        });

        // --- OTROS ENDPOINTS ---
        app.MapGet("/DimeListas/", () =>
        {
            var carpeta = new DirectoryInfo(carpetaRaiz);
            return Results.Ok(carpeta.GetFiles().Select(f => f.Name));
        });

        app.MapPost("/usuarios/guardar", async (List<Usuario> lista) =>
        {
            string json = JsonSerializer.Serialize(lista, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(rutaUsuariosJson, json);
            return Results.Ok();
        });

        app.MapPost("/oficina/seleccionar", (Usuario user) =>
        {
            UsuarioSeleccionadoOficina = user.Nombre;
            Log.Information($"🖥️ Oficina: Usuario seleccionado -> {user.Nombre}");
            return Results.Ok();
        });

        app.MapPost("/Produccion/Sincronizar", (List<CaracteristicasDePiezas> lista) =>
        {
            // Filtramos la lista según tus propiedades
            PiezasTerminadasHoy = lista.Count(p => p.EstaTerminada);

            // Contamos las que faltan (que es lo que tú querías controlar)
            PiezasRechazadasHoy = lista.Count(p => p.Datos != null && p.Datos.Falta);

            return Results.Ok();
        });


        // --- MOTOR TELEGRAM INTERACTIVO (Versión 22.x) ---
        var token = "8572448307:AAEpWviIJ0qqd1YPBXysRjl2SpsXmUprVIw";
        var botClient = new TelegramBotClient(token);
        var comandos = new TelegramComandos(token);

        botClient.StartReceiving(
            updateHandler: async (client, update, tokenCancel) =>
            {
                // Verificamos que sea un mensaje de texto
                if (update.Message?.Text is not { } messageText) return;

                // 🔒 SEGURIDAD: Solo responde a tu ChatId
                if (update.Message.Chat.Id != 5688537233) return;

                // Generamos la respuesta con tu clase TelegramComando
                var respuesta = comandos.ResponderComando(messageText, OperarioActual, PiezasTerminadasHoy, PiezasRechazadasHoy);

                // FUNCIÓN MODERNA: En la v22 se usa SendMessage
                await client.SendMessage(
                    chatId: update.Message.Chat.Id,
                    text: respuesta,
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Html,
                    cancellationToken: tokenCancel // Es buena práctica pasar el token de cancelación
                );
            },
            errorHandler: async (client, ex, tokenCancel) =>
            {
                Log.Error($"❌ Error en receptor Telegram: {ex.Message}");
            }
        );
        // --- FIN MOTOR TELEGRAM ---

        try { app.Run(); }
        finally { Log.CloseAndFlush(); }
    }
}