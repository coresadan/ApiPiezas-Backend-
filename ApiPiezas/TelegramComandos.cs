using Telegram.Bot;
using Telegram.Bot.Types;

namespace ApiPiezas
{
    public class TelegramComandos
    {
        // En la v22.9, usamos ITelegramBotClient para las interfaces
        private readonly ITelegramBotClient _botClient;

        public TelegramComandos(string token)
        {
            _botClient = new TelegramBotClient(token);
        }
        public string ResponderComando(string mensaje, string usuarioActual, int piezasTerminadas, int piezasRechazadas)
        {
            string hora = DateTime.Now.ToString("HH:mm");

            // Limpiamos el mensaje: minúsculas, sin espacios y quitamos el nombre del bot si lo trae
            string input = mensaje.ToLower().Trim().Split('@')[0];

            return input switch
            {
                "/start" => "<b>👋 ¡Hola Adán!</b>\nSistema conectado. Usa /ayuda para ver los comandos.",

                "/ayuda" or "ayuda" =>
                    "<b>🛠 COMANDOS DISPONIBLES:</b>\n" +
                    "🔹 <code>/estado</code> - Ver producción actual.\n" +
                    "🔹 <code>/resumen</code> - Ver eficiencia del día.",

                "/estado" or "estado" or "/status" =>
                    "<b>📊 DASHBOARD DE PRODUCCIÓN</b>\n" +
                    "<i>Corte de las " + hora + "</i>\n" +
                    "<code>" + new string('—', 22) + "</code>\n" +
                    "👤 <b>EN FÁBRICA:</b> <code>" + usuarioActual.ToUpper() + "</code>\n" +
                    "✅ <b>TERMINADAS:</b> <code>" + piezasTerminadas + " piezas</code>\n" +
                    "⏳ <b>FALTAN:</b>     <code>" + piezasRechazadas + " piezas</code>\n" +
                    "<code>" + new string('—', 22) + "</code>",

                "/resumen" or "resumen" =>
                    $"📈 <b>BALANCE DEL DÍA</b>\n" +
                    $"Total procesadas: {piezasTerminadas + piezasRechazadas}\n" +
                    $"Eficiencia: {(piezasTerminadas + piezasRechazadas > 0 ? (piezasTerminadas * 100 / (piezasTerminadas + piezasRechazadas)) : 0)}%",

                _ => "❌ Comando no reconocido: <code>" + input + "</code>\nEscribe /ayuda."
            };
        }
    }
}