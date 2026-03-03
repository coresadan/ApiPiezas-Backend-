using System.ComponentModel.DataAnnotations;

namespace ApiPiezas
{
    public class HistoricoTrabajo
    {
        [Key]
        public int Id { get; set; }

        public int Pieza { get; set; }
        public int Trabajador { get; set; }

        public DateTime Fecha { get; set; }

        public string Estado { get; set; }
    }
}