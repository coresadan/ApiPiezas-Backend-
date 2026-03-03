using Microsoft.Data.Sqlite;
using System;
using Serilog;
using ApiPiezas.Data; // Para los logs

namespace ApiPiezas
{
    public class DatabaseService
    {
        public static void GuardarHistoricoDinamico(int idPieza, int idTrabajador, string estado)
        {
            try
            {
                using (var db = new AppDbContext())
                {
                    db.HistoricoDelTrabajo.Add(new HistoricoTrabajo
                    {
                        Pieza = idPieza,
                        Trabajador = idTrabajador,
                        Fecha = DateTime.Now,
                        Estado = estado
                    });

                    db.SaveChanges();
                    Log.Information($"✅ [EF OK] Histórico registrado: Pieza {idPieza} como '{estado}'");

                    var historico = from h in db.HistoricoDelTrabajo
                                    join u in db.Usuarios on h.Trabajador equals u.Id
                                    join p in db.RegistroDePiezas on h.Pieza equals p.Id
                                    select new { h.Pieza, h.Trabajador, h.Fecha, h.Estado, u.Nombre, p.Largo };
                }
            }
            catch (Exception ex)
            {
                Log.Error($"❌ Error en EF: {ex.Message}");
            }
        }
    }
}