using System;

namespace SimuladorImpresion.Dominio
{
    /// <summary>Genera trabajos de impresión pseudoaleatorios para la simulación.</summary>
    public class GeneradorTrabajos
    {
        // arreglos de tamaño fijo con datos de ejemplo (no colecciones dinámicas)
        private static readonly string[] Usuarios = { "PC-Contab", "PC-Ventas", "PC-Direccion", "PC-RH", "Laptop-Ana", "Laptop-Luis" };
        private static readonly string[] Documentos = { "Factura.pdf", "Reporte.docx", "Nomina.xlsx", "Contrato.pdf", "Memo.txt", "Plano.dwg", "Inventario.csv" };

        private readonly Random azar;

        /// <param name="semilla">Semilla opcional para reproducir la misma simulación.</param>
        public GeneradorTrabajos(int? semilla = null)
        {
            azar = semilla.HasValue ? new Random(semilla.Value) : new Random();
        }

        /// <summary>Envía un trabajo aleatorio (1 a 8 páginas) al servidor.</summary>
        public ResultadoEnvio EnviarAleatorio(ServidorImpresion servidor)
        {
            string usuario = Usuarios[azar.Next(Usuarios.Length)];
            string documento = Documentos[azar.Next(Documentos.Length)];
            int paginas = azar.Next(1, 9);
            TrabajoImpresion trabajo;
            return servidor.EnviarTrabajo(usuario, documento, paginas, out trabajo);
        }

        /// <summary>True con la probabilidad indicada (0-100).</summary>
        public bool Ocurre(int porcentaje)
        {
            return azar.Next(100) < porcentaje;
        }
    }
}
