namespace ApiPiezas
{
    public class SesionTrabajo
    {
        public int Id { get; set; }
        public int TrabajadorId { get; set; }
        public DateTime InicioSesion { get; set; }
        public DateTime? FinSesion { get; set; }
        public string NombreTrabajador { get; set; }
    }
}