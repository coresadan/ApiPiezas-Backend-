namespace ApiPiezas
{
    public class HistoricoTrabajo
    {
        public int Id { get; set; }

        public int Pieza { get; set; }
        public int Trabajador { get; set; }

        public DateTime Fecha { get; set; }
    }
}