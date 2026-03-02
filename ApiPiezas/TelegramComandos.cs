using Telegram.Bot;
using Telegram.Bot.Types;
using System.IO;

namespace ApiPiezas
{
    public class TelegramComandos
    {
        private readonly ITelegramBotClient _botClient;

        public TelegramComandos(string token)
        {
            _botClient = new TelegramBotClient(token);
        }

        // Método para leer el log sin bloquear el archivo (FileShare.ReadWrite)
        private string ObtenerUltimosLogs()
        {
        string nombreArchivo = $"log{DateTime.Now:yyyyMMdd}.log";
            string rutaLog = Path.Combine(@"C:\pruebas\log", nombreArchivo);
            try
            {
                if (!File.Exists(rutaLog)) return $"📭 No hay registros para hoy ({nombreArchivo}).";

                using (var fs = new FileStream(rutaLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    var todasLasLineas = new List<string>();
                    string linea;
                    while ((linea = sr.ReadLine()) != null)
                    {
                        todasLasLineas.Add(linea);
                    }

                    // Tomamos las últimas 5 líneas para que el mensaje no sea gigante
                    var ultimas = todasLasLineas.AsEnumerable().Reverse().Take(5).Reverse();
                    return string.Join("\n", ultimas);
                }
            }
            catch (Exception ex)
            {
                return $"❌ Error de acceso: {ex.Message}";
            }
        }

        public string ResponderComando(string mensaje, string usuarioActual, int piezasTerminadas, int piezasRechazadas)
        {
            string hora = DateTime.Now.ToString("HH:mm");

            // Limpiamos el mensaje: minúsculas, sin espacios y quitamos el nombre del bot
            string input = mensaje.ToLower().Trim().Split('@')[0];

            return input switch
            {
                "/start" =>
                    "<b>👋 ¡Hola Adán!</b>\nSistema conectado. Usa /ayuda para ver los comandos.",

                "/ayuda" or "ayuda" =>
                    "<b>🛠 COMANDOS DISPONIBLES:</b>\n" +
                    "🔹 <code>/estado</code> - Ver producción actual.\n" +
                    "🔹 <code>/resumen</code> - Ver eficiencia del día.\n" +
                    "🔹 <code>/log</code> - Ver últimos registros del sistema.",

                "/estado" or "estado" or "/status" =>
                    "<b>📊 DASHBOARD DE PRODUCCIÓN</b>\n" +
                    "<i>Corte de las " + hora + "</i>\n" +
                    "<code>" + new string('—', 22) + "</code>\n" +
                    "👤 <b>EN FÁBRICA:</b> <code>" + usuarioActual.ToUpper() + "</code>\n" +
                    "✅ <b>TERMINADAS:</b> <code>" + piezasTerminadas + " piezas</code>\n" +
                    "⏳ <b>RECHAZADAS:</b>      <code>" + piezasRechazadas + " piezas</code>\n" +
                    "<code>" + new string('—', 22) + "</code>",

                "/resumen" or "resumen" =>
                    $"📈 <b>BALANCE DEL DÍA</b>\n" +
                    $"Total procesadas: {piezasTerminadas + piezasRechazadas}\n" +
                    $"Eficiencia: {(piezasTerminadas + piezasRechazadas > 0 ? (piezasTerminadas * 100 / (piezasTerminadas + piezasRechazadas)) : 0)}%",

                // AQUÍ ES DONDE SE ACTIVA EL MÉTODO DE LOGS
                "/log" or "log" =>
                    "<b>📄 ÚLTIMOS REGISTROS DEL SISTEMA</b>\n" +
                    "<code>" + new string('—', 22) + "</code>\n" +
                    "<code>" + ObtenerUltimosLogs() + "</code>\n" +
                    "<code>" + new string('—', 22) + "</code>",

                _ => "❌ Comando no reconocido: <code>" + input + "</code>\nEscribe /ayuda."
            };
        }
    }
}