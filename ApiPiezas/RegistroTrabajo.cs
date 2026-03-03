namespace ApiPiezas
{
    public class RegistroTrabajo
    {
        public int Id { get; set; }
        public int PiezaId { get; set; }    
        public int TrabajadorId { get; set; } 
        public DateTime Fecha { get; set; }
    }
}