using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ApiPiezas
{
    public static class EstadosPieza
    {
        public const string Pendiente = "Pendiente";
        public const string Urgente = "Urgente";
        public const string EnProceso = "En Proceso";
        public const string Terminado = "Terminado";
        public const string Falta = "FALTA/RECHAZO";
    }

    public class CaracteristicasDePiezas
    {
        
        public int Id { get; set; }
        public string Nombre { get; set; }
        public string Color { get; set; }
        public decimal Largo { get; set; }
        public decimal Ancho { get; set; }

        // Esta es la columna que manda en la DB
        public string Estado { get; set; }

        public bool Piezaurgente { get; set; }

        // Propiedades para lógica interna y Telegram
        [NotMapped]
        public bool EstaTerminada { get; set; }
        [NotMapped]
        public CaracteristicasDePiezas2 Datos { get; set; } = new();

    }

    public class CaracteristicasDePiezas2
    {
        public bool Falta { get; set; }
    }
}