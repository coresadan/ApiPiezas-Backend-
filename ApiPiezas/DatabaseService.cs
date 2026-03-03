using ApiPiezas.Data;
using Microsoft.Data.Sqlite;
using Serilog;
using System.Text.Json;
using System.IO;
using System;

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

                    var historicoCompleto = (from h in db.HistoricoDelTrabajo
                                             join u in db.Usuarios on h.Trabajador equals u.Id
                                             join p in db.RegistroDePiezas on h.Pieza equals p.Id
                                             select new
                                             {
                                                 ID_Pieza = h.Pieza,
                                                 Nombre = p.Nombre,
                                                 Color = p.Color,
                                                 Longitud = p.Largo,
                                                 Ancho = p.Ancho,
                                                 Operario = u.Nombre,
                                                 Fecha = h.Fecha.ToString("yyyy-MM-dd HH:mm:ss"),
                                                 Estado = h.Estado
                                                 
                                             }).ToList();

                    string carpetaBase = @"C:\pruebas";

                    if (!Directory.Exists(carpetaBase))
                    {
                        Directory.CreateDirectory(carpetaBase);
                    }
                    string rutaJson = Path.Combine(carpetaBase, "web_report.json");

                    var opciones = new JsonSerializerOptions { WriteIndented = true };
                    string jsonString = JsonSerializer.Serialize(historicoCompleto, opciones);
                    File.WriteAllText(rutaJson, jsonString);

                    Log.Information($"📄 [JSON OK] Reporte actualizado en: {rutaJson}");
                }
            }
            catch (Exception ex)
            {
                Log.Error($"❌ Error en EF: {ex.Message}");
            }
        }
    }
}