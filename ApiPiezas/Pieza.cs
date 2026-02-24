namespace ApiPiezas
{
    public class CaracteristicasDePiezas
    {
        public int Id { get; set; }
        public string Nombre { get; set; }
        public string Color { get; set; }
        public decimal Largo { get; set; }
        public decimal Ancho { get; set; }

        // Propiedades necesarias para el conteo de Telegram
        public bool EstaTerminada { get; set; }
        public CaracteristicasDePiezas2 Datos { get; set; } = new();
    }

    public class CaracteristicasDePiezas2
    {
        public bool Falta { get; set; }
    }
}