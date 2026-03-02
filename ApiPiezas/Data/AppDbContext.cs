using Microsoft.EntityFrameworkCore;
using ApiPiezas; // Para reconocer Usuario y CaracteristicasDePiezas

namespace ApiPiezas.Data
{
    public class AppDbContext : DbContext
    {
        // Tablas que Entity Framework gestionará
        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<CaracteristicasDePiezas> RegistroDePiezas { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            // Conexión a tu archivo SQLite
            options.UseSqlite("Data Source=C:\\pruebas\\BDPiezas.s3db");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Mapeo de nombres exactos para evitar errores de pluralización
            modelBuilder.Entity<CaracteristicasDePiezas>().ToTable("RegistroDePiezas");
            modelBuilder.Entity<Usuario>().ToTable("Usuarios");
        }
    }
}