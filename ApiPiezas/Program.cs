using ApiPiezas;
using Serilog;
using System.Text.Json;

public partial class Program
{
    // Usamos un HashSet de strings para guardar las "huellas" de las piezas en uso
    private static HashSet<string> HuellasBloqueadas = new HashSet<string>();

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // --- Configuración de Logs (Telegram, Consola, Archivo) ---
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
        var app = builder.Build();

        string carpetaRaiz = @"C:\pruebas";
        string carpetaUsuarios = Path.Combine(carpetaRaiz, "Usuarios");
        string rutaUsuariosJson = Path.Combine(carpetaUsuarios, "usuarios.json");

        if (!Directory.Exists(carpetaUsuarios)) Directory.CreateDirectory(carpetaUsuarios);

        app.MapOpenApi();
        app.MapControllers();

        // --- 1. USUARIOS (ComboBox) ---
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

        // --- 2. PIEZAS (Con lógica de bloqueo por Huella Digital) ---
        app.MapGet("/DimePiezasLista/{nombreLista}", (string nombreLista) =>
        {
            try
            {
                string ruta = Path.Combine(carpetaRaiz, nombreLista);
                if (!File.Exists(ruta)) return Results.NotFound("Lista no encontrada.");

                string contenido = File.ReadAllText(ruta);
                List<CaracteristicasDePiezas> piezas = new();

                // Lectura inteligente (CSV / JSON)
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

                // Generamos la respuesta inyectando el estado de bloqueo
                var respuesta = piezas.Select((p, index) => {
                    // Creamos el ID visual (index+1) y la Huella única
                    p.Id = index + 1;
                    string huella = $"{p.Nombre}-{p.Color}-{p.Largo}";

                    return new
                    {
                        p.Id,
                        p.Nombre,
                        p.Color,
                        p.Largo,
                        p.Ancho,
                        // Si la huella está en el HashSet, la oficina sabrá que no puede tocarla
                        EstaBloqueada = HuellasBloqueadas.Contains(huella)
                    };
                });

                return Results.Ok(respuesta);
            }
            catch (Exception ex) { return Results.Problem("Error en formato."); }
        });

        // --- 3. GESTIÓN DE BLOQUEOS (Llamados por el trabajador) ---
        // Ahora bloqueamos por los datos de la pieza, no por un ID inventado
        app.MapPost("/Piezas/Bloquear", (CaracteristicasDePiezas p) => {
            string huella = $"{p.Nombre}-{p.Color}-{p.Largo}";
            HuellasBloqueadas.Add(huella);
            Log.Information($"🔒 Pieza bloqueada: {p.Nombre} ({p.Color})");
            return Results.Ok();
        });

        app.MapPost("/Piezas/Desbloquear", (CaracteristicasDePiezas p) => {
            string huella = $"{p.Nombre}-{p.Color}-{p.Largo}";
            HuellasBloqueadas.Remove(huella);
            Log.Information($"🔓 Pieza liberada: {p.Nombre}");
            return Results.Ok();
        });

        // --- 4. OTROS ENDPOINTS ---
        app.MapGet("/DimeListas/", () => {
            var carpeta = new DirectoryInfo(carpetaRaiz);
            return Results.Ok(carpeta.GetFiles().Select(f => f.Name));
        });

        app.MapPost("/usuarios/guardar", async (List<Usuario> lista) => {
            string json = JsonSerializer.Serialize(lista, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(rutaUsuariosJson, json);
            return Results.Ok();
        });

        app.MapPost("/turnos/iniciar", (Usuario user) => {
            GestionTurnos.RegistrarInicio(user.Pin, user.Nombre);
            return Results.Ok();
        });

        app.MapPost("/turnos/finalizar", (Usuario user) => {
            GestionTurnos.RegistrarFin(user.Pin, user.Nombre);
            return Results.Ok();
        });

        try { app.Run(); }
        finally { Log.CloseAndFlush(); }
    }
}