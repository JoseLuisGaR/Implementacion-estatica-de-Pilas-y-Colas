using System;
using SimuladorImpresion.Estructuras;

namespace SimuladorImpresion.Dominio
{
    public enum EstadoImpresora
    {
        Inactiva,
        Imprimiendo,
        BandejaLlena
    }

    public enum ResultadoEnvio
    {
        EnSpooler,  // entró directo al buffer de la impresora
        EnEspera,   // buffer lleno: quedó en la cola de espera del servidor
        Rechazado   // ambas colas llenas
    }

    /// <summary>
    /// Servidor de impresión en red. Modela tres buffers de memoria estática:
    /// <list type="bullet">
    /// <item><b>spooler</b> (COLA CIRCULAR): buffer interno de la impresora, de tamaño fijo y
    /// reutilizado continuamente (ring buffer clásico de dispositivos).</item>
    /// <item><b>espera</b> (COLA SIMPLE): desbordamiento del servidor; recibe trabajos cuando el
    /// spooler está lleno y los transfiere en orden FIFO apenas se libera espacio.</item>
    /// <item><b>bandeja</b> (PILA): bandeja de salida física. La última hoja impresa queda arriba,
    /// así que al retirarlas salen en orden inverso (LIFO).</item>
    /// </list>
    /// El tiempo es discreto: cada llamada a <see cref="AvanzarTick"/> es una unidad de tiempo
    /// en la que la impresora imprime hasta <see cref="PaginasPorTick"/> páginas.
    /// </summary>
    public class ServidorImpresion
    {
        public const int CapacidadSpooler = 5;
        public const int CapacidadEspera = 8;
        public const int CapacidadBandeja = 15;
        public const int PaginasPorTick = 2;
        public const int MaximoPaginasPorTrabajo = 50;

        private readonly ColaCircular<TrabajoImpresion> spooler = new ColaCircular<TrabajoImpresion>(CapacidadSpooler);
        private readonly ColaSimple<TrabajoImpresion> espera = new ColaSimple<TrabajoImpresion>(CapacidadEspera);
        private readonly Pila<Hoja> bandeja = new Pila<Hoja>(CapacidadBandeja);
        private readonly Action<string> notificar;

        private TrabajoImpresion actual;
        private int tick;
        private int siguienteId = 1;
        private int completados;
        private int rechazados;
        private int cancelados;
        private int paginasImpresas;

        /// <param name="notificar">Receptor de los eventos de la simulación (la UI decide cómo mostrarlos).</param>
        public ServidorImpresion(Action<string> notificar)
        {
            if (notificar == null)
                notificar = delegate (string mensaje) { };
            this.notificar = notificar;
        }

        public ColaCircular<TrabajoImpresion> Spooler { get { return spooler; } }
        public ColaSimple<TrabajoImpresion> Espera { get { return espera; } }
        public Pila<Hoja> Bandeja { get { return bandeja; } }
        public TrabajoImpresion TrabajoActual { get { return actual; } }
        public int Tick { get { return tick; } }
        public int Completados { get { return completados; } }
        public int Rechazados { get { return rechazados; } }
        public int Cancelados { get { return cancelados; } }
        public int PaginasImpresas { get { return paginasImpresas; } }

        public EstadoImpresora Estado
        {
            get
            {
                if (actual == null) return EstadoImpresora.Inactiva;
                return bandeja.IsFull() ? EstadoImpresora.BandejaLlena : EstadoImpresora.Imprimiendo;
            }
        }

        /// <summary>Recibe un trabajo desde un equipo de la red.</summary>
        public ResultadoEnvio EnviarTrabajo(string usuario, string documento, int paginas, out TrabajoImpresion trabajo)
        {
            if (paginas < 1) paginas = 1;
            if (paginas > MaximoPaginasPorTrabajo) paginas = MaximoPaginasPorTrabajo;

            trabajo = new TrabajoImpresion(siguienteId, usuario, documento, paginas, tick);

            // Para respetar el orden de llegada, si ya hay trabajos esperando, el nuevo se forma detrás.
            if (espera.IsEmpty() && spooler.Enqueue(trabajo))
            {
                siguienteId++;
                notificar("Recibido " + trabajo + " -> spooler");
                return ResultadoEnvio.EnSpooler;
            }

            if (espera.HayDesbordamientoFalso())
                espera.Reorganizar();

            if (espera.Enqueue(trabajo))
            {
                siguienteId++;
                notificar("Recibido " + trabajo + " -> cola de espera (spooler lleno)");
                return ResultadoEnvio.EnEspera;
            }

            rechazados++;
            notificar("RECHAZADO " + trabajo.Documento + " de " + trabajo.Usuario + ": servidor saturado");
            trabajo = null;
            return ResultadoEnvio.Rechazado;
        }

        /// <summary>Avanza una unidad de tiempo de la simulación.</summary>
        public void AvanzarTick()
        {
            tick++;

            // 1) mover trabajos de la espera al spooler mientras haya espacio
            TransferirDesdeEspera();

            // 2) si la impresora está libre, toma el siguiente trabajo del spooler
            if (actual == null && spooler.Dequeue(out actual))
            {
                notificar("Inicia impresion de " + actual);
                TransferirDesdeEspera(); // la celda liberada se aprovecha de inmediato
            }

            if (actual == null)
                return; // nada que imprimir

            // 3) imprimir hasta PaginasPorTick páginas
            for (int i = 0; i < PaginasPorTick && !actual.Terminado; i++)
            {
                if (bandeja.IsFull())
                {
                    notificar("PAUSA: bandeja de salida llena (" + CapacidadBandeja + " hojas). Retire las hojas.");
                    return;
                }
                int pagina = actual.ImprimirPagina();
                bandeja.Push(new Hoja(actual.Id, actual.Documento, pagina, actual.Paginas, tick));
                paginasImpresas++;
            }

            // 4) ¿terminó el trabajo?
            if (actual.Terminado)
            {
                completados++;
                notificar("Terminado " + actual + " (espera+impresion: " + (tick - actual.TickEnvio) + " ticks)");
                actual = null;
            }
            else
            {
                notificar("Imprimiendo " + actual);
            }
        }

        /// <summary>El operador retira la hoja de arriba de la bandeja (Pop).</summary>
        public bool RetirarHoja(out Hoja hoja)
        {
            return bandeja.Pop(out hoja);
        }

        /// <summary>Cancela el trabajo en impresión; sus hojas ya impresas permanecen en la bandeja.</summary>
        public bool CancelarTrabajoActual(out TrabajoImpresion cancelado)
        {
            cancelado = actual;
            if (actual == null)
                return false;

            cancelados++;
            notificar("Cancelado " + actual);
            actual = null;
            return true;
        }

        private void TransferirDesdeEspera()
        {
            TrabajoImpresion trabajo;
            while (!spooler.IsFull() && espera.Dequeue(out trabajo))
            {
                spooler.Enqueue(trabajo);
                notificar("Transferido " + trabajo + " de la espera al spooler");
            }
        }
    }
}
