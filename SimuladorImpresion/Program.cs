using System;
using System.Windows.Forms;
using SimuladorImpresion.Dominio;
using SimuladorImpresion.UI;

namespace SimuladorImpresion
{
    /// <summary>
    /// APLICACIÓN 3 (Windows Forms) — Simulador de impresión en red:
    /// spooler (Cola circular), cola de espera (Cola simple) y bandeja de salida (Pila).
    /// Argumento opcional: semilla entera para reproducir la simulación aleatoria.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            int semilla;
            GeneradorTrabajos generador = args.Length > 0 && int.TryParse(args[0], out semilla)
                ? new GeneradorTrabajos(semilla)
                : new GeneradorTrabajos();

            Application.Run(new FormPrincipal(generador));
        }
    }
}
