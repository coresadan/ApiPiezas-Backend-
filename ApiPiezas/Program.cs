using ApiPiezas;
using Serilog;
using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Types;
using Microsoft.EntityFrameworkCore;
using ApiPiezas.Data;

public partial class Program
{
    // --- VARIABLES GLOBALES PARA EL BOT Y LA API ---
    private static HashSet<string> HuellasBloqueadas = new HashSet<string>();
    public static string UsuarioSeleccionadoOficina = "Nadie seleccionado";
    public static readonly HttpClient clientWeb = new HttpClient();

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

        app.MapPost("/oficina/seleccionar", (Usuario user) =>
        {
            UsuarioSeleccionadoOficina = user.Nombre;
            Log.Information($"🖥️ Oficina: Usuario seleccionado -> {user.Nombre}");
            return Results.Ok();
        });

        app.MapPost("/Produccion/Sincronizar", (List<CaracteristicasDePiezas> lista) =>
        {
            HuellasBloqueadas.Clear();

            PiezasTerminadasHoy = lista.Count(p => p.EstaTerminada);

            PiezasRechazadasHoy = lista.Count(p => p.Datos != null && p.Datos.Falta);

            Log.Information($"🔄 Sincronización completa: {lista.Count} piezas recibidas.");

            return Results.Ok();
        });

        // Inicios de sesión //
        app.MapPost("/turnos/iniciar", async (ApiPiezas.Usuario user) =>
        {
            Log.Information($"📩 Recibida petición de login para: {user.Nombre} (PIN: {user.Pin})");

            try
            {
                using var db = new AppDbContext();

                var usuarioExistente = await db.Usuarios
                    .FirstOrDefaultAsync(u => u.Pin == user.Pin);

                int idReal;
                string nombreReal;

                if (usuarioExistente == null)
                {
                    db.Usuarios.Add(user);
                    await db.SaveChangesAsync();
                    idReal = user.Id;
                    nombreReal = user.Nombre;
                    Log.Information($"✨ NUEVO USUARIO REGISTRADO: {nombreReal} (ID: {idReal})");
                }
                else
                {
                    idReal = usuarioExistente.Id;
                    nombreReal = usuarioExistente.Nombre;
                    Log.Information($"👤 Usuario reconocido: {nombreReal} (ID: {idReal})");
                }

                var nuevaSesion = new SesionTrabajo
                {
                    TrabajadorId = idReal,
                    NombreTrabajador = nombreReal,
                    InicioSesion = DateTime.Now
                };

                db.SesionesDeTrabajo.Add(nuevaSesion);
                await db.SaveChangesAsync();

                // 🚀 --- WEBHOOK: AVISAR A BLAZOR DEL NUEVO OPERARIO ---
                _ = Task.Run(async () =>
                {
                    try
                    {
                        // Puerto 5194 de tu web Blazor
                        await clientWeb.PostAsync("http://localhost:5194/api/notificar-cambio", null);
                        Log.Information($"📢 Webhook: Panel de sesiones actualizado para {nombreReal}");
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"No se pudo avisar a la web del inicio de sesión: {ex.Message}");
                    }
                });

                OperarioActual = nombreReal;
                GestionTurnos.RegistrarInicio(user.Pin, nombreReal);

                return Results.Ok(new
                {
                    mensaje = "Login OK",
                    usuario = nombreReal,
                    usuarioId = idReal
                });
            }
            catch (Exception ex)
            {
                Log.Error($"❌ Error procesando el inicio de turno: {ex.Message}");
                return Results.Problem("Error interno en la base de datos.");
            }
        });

        // --- ENDPOINT PARA ACTUALIZAR ESTADOS ---
        app.MapPost("/Produccion/ActualizarEstado", async (int id, string nuevoEstado, int? usuarioId) =>
        {
            try
            {
                using var db = new ApiPiezas.Data.AppDbContext();
                var pieza = await db.RegistroDePiezas.FindAsync(id);

                if (pieza == null) return Results.NotFound(new { error = $"Pieza {id} no encontrada" });

                pieza.Estado = nuevoEstado;
                await db.SaveChangesAsync();

                // 🚀 LÓGICA DE CONTADORES EN TIEMPO REAL
                if (nuevoEstado.ToUpper().Contains("TERMINADO") || nuevoEstado.ToUpper().Contains("ACABADA"))
                {
                    PiezasTerminadasHoy++;
                    Log.Information($"✅ PIEZA FINALIZADA: {id}. Total hoy: {PiezasTerminadasHoy}");
                }
                else if (nuevoEstado.ToUpper().Contains("FALTA") || nuevoEstado.ToUpper().Contains("RECHAZO"))
                {
                    PiezasRechazadasHoy++;
                    Log.Warning($"⚠️ INCIDENCIA REGISTRADA: Pieza {id}. Total hoy: {PiezasRechazadasHoy}");
                }

                if (usuarioId.HasValue)
                {
                    DatabaseService.GuardarHistoricoDinamico(id, usuarioId.Value, nuevoEstado);
                    Log.Information($"🕵️‍♂️ [HISTÓRICO] Registro creado para pieza {id} por usuario {usuarioId}");
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        // Usamos el puerto 5194 que es donde está escuchando tu Blazor
                        await clientWeb.PostAsync("http://localhost:5194/api/notificar-cambio", null);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"No se pudo notificar al panel visual (Blazor): {ex.Message}");
                    }
                });

                return Results.Ok(new { status = "success", id, nuevoEstado });
            }
            catch (Exception ex)
            {
                Log.Error($"❌ Error en ActualizarEstado: {ex.Message}");
                return Results.Problem("Error interno.");
            }
        });

        // --- Endpoint para saber qué lista estaba abierta ---
        app.MapGet("/DimePiezasLista/{nombreLista}", async (string nombreLista) =>
        {
            try
            {
                string ruta = Path.Combine(carpetaRaiz, nombreLista);
                if (!File.Exists(ruta)) return Results.NotFound("Lista no encontrada.");

                // 📝 MEMORIA: Guardamos que esta es la última lista abierta
                await File.WriteAllTextAsync(Path.Combine(carpetaRaiz, "ultima_sesion.txt"), nombreLista);

                List<CaracteristicasDePiezas> piezas = new();

                string contenido = await File.ReadAllTextAsync(ruta);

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
                                Ancho = decimal.TryParse(d[3], out var a) ? a : 0m,
                                Estado = EstadosPieza.Pendiente
                            });
                        }
                    }
                }
                return Results.Ok(piezas);
            }
            catch (Exception ex)
            {
                Log.Error($"Error al leer lista: {ex.Message}");
                return Results.Problem("Error en formato o lectura.");
            }
        });

        app.MapPost("/turnos/finalizar", async (ApiPiezas.Usuario user) =>
        {
            using var db = new AppDbContext();

            Log.Information($"BT Intentando cerrar sesión para: {user.Nombre} (ID: {user.Id})");

            var sesionAbierta = await db.SesionesDeTrabajo
                .Where(s => s.TrabajadorId == user.Id && s.FinSesion == null)
                .OrderByDescending(s => s.InicioSesion)
                .FirstOrDefaultAsync();

            if (sesionAbierta != null)
            {
                sesionAbierta.FinSesion = DateTime.Now;
                await db.SaveChangesAsync();

                // 🚀 --- WEBHOOK: NOTIFICAR CIERRE DE SESIÓN ---
                _ = Task.Run(async () =>
                {
                    try
                    {
                        // Avisamos a Blazor para que cambie el badge a "DESCONECTADO"
                        await clientWeb.PostAsync("http://localhost:5194/api/notificar-cambio", null);
                        Log.Information($"📢 Webhook: Notificado cierre de sesión de {user.Nombre}");
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"No se pudo notificar el fin de turno: {ex.Message}");
                    }
                });

                Log.Information($"🚪 SESIÓN CERRADA: {user.Nombre} a las {sesionAbierta.FinSesion}");
                return Results.Ok(new { mensaje = "Sesión cerrada correctamente" });
            }
            else
            {
                Log.Warning($"⚠️ No se encontró sesión abierta para ID: {user.Id}");
                return Results.NotFound("No hay sesión abierta.");
            }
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