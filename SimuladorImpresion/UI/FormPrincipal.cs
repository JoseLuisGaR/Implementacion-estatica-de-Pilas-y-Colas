using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using SimuladorImpresion.Dominio;
using SimuladorImpresion.Estructuras;

namespace SimuladorImpresion.UI
{
    /// <summary>Panel con doble búfer para dibujar sin parpadeo.</summary>
    internal class PanelDoble : Panel
    {
        public PanelDoble()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    /// <summary>
    /// Ventana del simulador: spooler (Cola circular dibujada como anillo de celdas),
    /// cola de espera (Cola simple), bandeja de salida (Pila) y bitácora de eventos.
    /// </summary>
    public class FormPrincipal : Form
    {
        private const int ProbabilidadLlegadaPorTick = 45; // % de que llegue un trabajo en cada tick automático
        private const int MaximoBitacora = 60000;

        private readonly GeneradorTrabajos generador;
        private readonly ServidorImpresion servidor;
        private readonly Timer reloj = new Timer();

        private Label barra;
        private TextBox txtUsuario, txtDocumento, txtEspera, txtBandeja, txtBitacora;
        private NumericUpDown numPaginas, numRafaga, numIntervalo;
        private CheckBox chkRetiroAuto;
        private Button btnAuto, btnRetirarHoja, btnRetirarTodas, btnCancelar;
        private PanelDoble panelSpooler;
        private Label lblActual, lblEstadisticas, lblEstado;
        private ProgressBar barraProgreso;

        public FormPrincipal(GeneradorTrabajos generador)
        {
            this.generador = generador;
            servidor = new ServidorImpresion(Registrar);

            Controles.ConfigurarVentana(this, "Simulador de impresion en red | Estructuras lineales estaticas", 1000, 640);

            Panel contenido = new Panel();
            contenido.Dock = DockStyle.Fill;
            Controls.Add(contenido);
            barra = Controles.BarraEstado(this);

            Construir(contenido);

            reloj.Tick += delegate { PasoAutomatico(); };
            FormClosing += delegate { reloj.Stop(); };
            Refrescar();
        }

        // ================================================================ construcción

        private void Construir(Control p)
        {
            // --- envío de trabajos
            GroupBox gE = Controles.Grupo(p, "Enviar trabajo desde la red", 10, 5, 570, 100);
            Controles.Etiqueta(gE, "Equipo:", 10, 28).Font = Controles.Normal;
            txtUsuario = Controles.Caja(gE, 65, 25, 120);
            txtUsuario.Text = "PC-Ventas";
            Controles.Etiqueta(gE, "Documento:", 195, 28).Font = Controles.Normal;
            txtDocumento = Controles.Caja(gE, 275, 25, 140);
            txtDocumento.Text = "Reporte.pdf";
            Controles.Etiqueta(gE, "Pag:", 425, 28).Font = Controles.Normal;
            numPaginas = Controles.Numero(gE, 460, 22, 50, 1, ServidorImpresion.MaximoPaginasPorTrabajo, 4);
            Controles.Boton(gE, "Enviar trabajo", 10, 58, 130, delegate { EnviarManual(); }).Font = Controles.Normal;
            Controles.Etiqueta(gE, "Rafaga aleatoria de", 160, 65).Font = Controles.Normal;
            numRafaga = Controles.Numero(gE, 290, 58, 50, 1, 20, 6);
            Controles.Boton(gE, "Enviar rafaga", 350, 58, 130, delegate { Rafaga(); }).Font = Controles.Normal;

            // --- control de la simulación
            GroupBox gC = Controles.Grupo(p, "Control de la simulacion", 590, 5, 400, 100);
            Controles.Boton(gC, "Avanzar 1 tick", 10, 22, 120, delegate { servidor.AvanzarTick(); Refrescar(); }).Font = Controles.Normal;
            btnAuto = Controles.Boton(gC, "Iniciar automatico", 140, 22, 140, delegate { AlternarAutomatico(); });
            btnAuto.Font = Controles.Normal;
            Controles.Etiqueta(gC, "ms/tick:", 290, 29).Font = Controles.Normal;
            numIntervalo = Controles.Numero(gC, 345, 22, 45, 100, 3000, 600);
            numIntervalo.Increment = 100;
            numIntervalo.ValueChanged += delegate { reloj.Interval = (int)numIntervalo.Value; };
            chkRetiroAuto = new CheckBox();
            chkRetiroAuto.Text = "El operador retira las hojas cuando la bandeja se llena";
            chkRetiroAuto.Font = Controles.Normal;
            chkRetiroAuto.AutoSize = true;
            chkRetiroAuto.Checked = true;
            chkRetiroAuto.Location = new Point(10, 62);
            gC.Controls.Add(chkRetiroAuto);

            // --- spooler (cola circular)
            GroupBox gS = Controles.Grupo(p, "Spooler de la impresora (Cola circular, " + ServidorImpresion.CapacidadSpooler + " celdas)", 10, 110, 570, 175);
            panelSpooler = new PanelDoble();
            panelSpooler.Location = new Point(10, 22);
            panelSpooler.Size = new Size(550, 85);
            panelSpooler.BackColor = Color.White;
            panelSpooler.Paint += DibujarSpooler;
            gS.Controls.Add(panelSpooler);
            lblEstado = Controles.Etiqueta(gS, "", 10, 112, 550);
            lblEstado.Font = Controles.Negrita;
            lblActual = Controles.Etiqueta(gS, "", 10, 132, 330);
            lblActual.Font = Controles.Normal;
            barraProgreso = new ProgressBar();
            barraProgreso.Location = new Point(345, 135);
            barraProgreso.Size = new Size(215, 20);
            gS.Controls.Add(barraProgreso);

            // --- cola de espera (cola simple)
            GroupBox gW = Controles.Grupo(p, "Cola de espera del servidor (Cola simple, " + ServidorImpresion.CapacidadEspera + " celdas)", 10, 290, 570, 150);
            txtEspera = Controles.Area(gW, 10, 22, 550, 118);

            // --- bandeja (pila)
            GroupBox gB = Controles.Grupo(p, "Bandeja de salida (Pila, " + ServidorImpresion.CapacidadBandeja + " hojas)", 590, 110, 400, 330);
            txtBandeja = Controles.Area(gB, 10, 22, 380, 250);
            btnRetirarHoja = Controles.Boton(gB, "Retirar hoja (Pop)", 10, 285, 125, delegate { RetirarHoja(); });
            btnRetirarTodas = Controles.Boton(gB, "Retirar todas", 140, 285, 110, delegate { RetirarTodas(); });
            btnCancelar = Controles.Boton(gB, "Cancelar trabajo", 255, 285, 135, delegate { Cancelar(); });
            btnRetirarHoja.Font = btnRetirarTodas.Font = btnCancelar.Font = Controles.Normal;

            // --- bitácora y estadísticas
            GroupBox gL = Controles.Grupo(p, "Bitacora de eventos", 10, 445, 700, 160);
            txtBitacora = Controles.Area(gL, 10, 22, 680, 128);
            txtBitacora.Font = new Font("Consolas", 8.5F);
            GroupBox gT = Controles.Grupo(p, "Estadisticas", 720, 445, 270, 160);
            lblEstadisticas = Controles.Etiqueta(gT, "", 10, 22, 250);
            lblEstadisticas.Font = Controles.Normal;
            lblEstadisticas.Size = new Size(250, 130);
        }

        // ================================================================ acciones

        private void EnviarManual()
        {
            string usuario = txtUsuario.Text.Trim();
            string documento = txtDocumento.Text.Trim();
            if (usuario.Length == 0 || documento.Length == 0)
            {
                Controles.Mensaje(barra, "Indica el equipo y el nombre del documento.", Controles.ColorAviso);
                return;
            }

            TrabajoImpresion trabajo;
            switch (servidor.EnviarTrabajo(usuario, documento, (int)numPaginas.Value, out trabajo))
            {
                case ResultadoEnvio.EnSpooler:
                    Controles.Mensaje(barra, "Trabajo J" + trabajo.Id.ToString("D3") + " recibido en el spooler.", Controles.ColorExito);
                    break;
                case ResultadoEnvio.EnEspera:
                    Controles.Mensaje(barra, "Spooler lleno: J" + trabajo.Id.ToString("D3") + " quedo en la cola de espera.", Controles.ColorAviso);
                    break;
                default:
                    Controles.Mensaje(barra, "Servidor saturado: trabajo rechazado.", Controles.ColorError);
                    break;
            }
            Refrescar();
        }

        private void Rafaga()
        {
            int n = (int)numRafaga.Value;
            int rechazados = 0;
            for (int i = 0; i < n; i++)
                if (generador.EnviarAleatorio(servidor) == ResultadoEnvio.Rechazado)
                    rechazados++;
            Controles.Mensaje(barra, "Rafaga de " + n + " trabajos enviada. Rechazados: " + rechazados + ".",
                              rechazados > 0 ? Controles.ColorAviso : Controles.ColorExito);
            Refrescar();
        }

        private void AlternarAutomatico()
        {
            if (reloj.Enabled)
            {
                reloj.Stop();
                btnAuto.Text = "Iniciar automatico";
                Controles.Mensaje(barra, "Simulacion automatica detenida en t = " + servidor.Tick + ".", Controles.ColorInfo);
            }
            else
            {
                reloj.Interval = (int)numIntervalo.Value;
                reloj.Start();
                btnAuto.Text = "Detener";
                Controles.Mensaje(barra, "Simulacion automatica en curso (llegadas aleatorias " + ProbabilidadLlegadaPorTick + "% por tick).", Controles.ColorInfo);
            }
        }

        private void PasoAutomatico()
        {
            if (generador.Ocurre(ProbabilidadLlegadaPorTick))
                generador.EnviarAleatorio(servidor);

            if (chkRetiroAuto.Checked && servidor.Bandeja.IsFull())
            {
                int retiradas = VaciarBandeja();
                Registrar("Operador retiro " + retiradas + " hojas de la bandeja");
            }

            servidor.AvanzarTick();
            Refrescar();
        }

        private void RetirarHoja()
        {
            Hoja hoja;
            if (servidor.RetirarHoja(out hoja))
                Controles.Mensaje(barra, "Hoja retirada (Pop): " + hoja, Controles.ColorExito);
            else
                Controles.Mensaje(barra, "La bandeja esta vacia.", Controles.ColorAviso);
            Refrescar();
        }

        private void RetirarTodas()
        {
            int n = VaciarBandeja();
            Controles.Mensaje(barra, n == 0 ? "La bandeja esta vacia." : "Se retiraron " + n + " hojas (de arriba hacia abajo, LIFO).",
                              n == 0 ? Controles.ColorAviso : Controles.ColorExito);
            Refrescar();
        }

        private int VaciarBandeja()
        {
            int contador = 0;
            Hoja hoja;
            while (servidor.RetirarHoja(out hoja))
                contador++;
            return contador;
        }

        private void Cancelar()
        {
            TrabajoImpresion cancelado;
            if (servidor.CancelarTrabajoActual(out cancelado))
                Controles.Mensaje(barra, "Trabajo cancelado: " + cancelado, Controles.ColorAviso);
            else
                Controles.Mensaje(barra, "No hay ningun trabajo en impresion.", Controles.ColorAviso);
            Refrescar();
        }

        /// <summary>Receptor de eventos del servidor: los agrega a la bitácora.</summary>
        private void Registrar(string mensaje)
        {
            if (txtBitacora == null)
                return;
            if (txtBitacora.TextLength > MaximoBitacora)
                txtBitacora.Text = txtBitacora.Text.Substring(txtBitacora.TextLength / 2);
            txtBitacora.AppendText("[t=" + servidor.Tick.ToString("D3") + "] " + mensaje + Environment.NewLine);
        }

        // ================================================================ refresco

        private void Refrescar()
        {
            // estado de la impresora
            switch (servidor.Estado)
            {
                case EstadoImpresora.Inactiva:
                    lblEstado.ForeColor = Color.Gray;
                    lblEstado.Text = "t = " + servidor.Tick + "   Impresora INACTIVA";
                    break;
                case EstadoImpresora.Imprimiendo:
                    lblEstado.ForeColor = Controles.ColorExito;
                    lblEstado.Text = "t = " + servidor.Tick + "   Imprimiendo (" + ServidorImpresion.PaginasPorTick + " pag/tick)";
                    break;
                default:
                    lblEstado.ForeColor = Controles.ColorError;
                    lblEstado.Text = "t = " + servidor.Tick + "   PAUSA: bandeja de salida llena";
                    break;
            }

            TrabajoImpresion actual = servidor.TrabajoActual;
            if (actual == null)
            {
                lblActual.Text = "En impresion: (nada)";
                barraProgreso.Value = 0;
            }
            else
            {
                lblActual.Text = "En impresion: " + actual;
                barraProgreso.Maximum = actual.Paginas;
                barraProgreso.Value = actual.PaginasImpresas;
            }
            panelSpooler.Invalidate();

            // cola de espera
            ColaSimple<TrabajoImpresion> espera = servidor.Espera;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(espera.DescribirIndices());
            for (int i = 0; i < espera.Cantidad; i++)
                sb.AppendLine((i == 0 ? "front-> " : "        ") + "[celda " + (espera.Front + i) + "] " + espera.ElementoEn(i));
            if (espera.IsEmpty())
                sb.AppendLine("(vacia)");
            txtEspera.Text = sb.ToString();

            // bandeja (pila): la cima se muestra arriba
            Pila<Hoja> bandeja = servidor.Bandeja;
            sb = new StringBuilder();
            sb.AppendLine(bandeja.DescribirIndices());
            for (int i = 0; i < bandeja.Cantidad; i++)
                sb.AppendLine((i == 0 ? "top -> " : "       ") + bandeja.ElementoDesdeCima(i));
            if (bandeja.IsEmpty())
                sb.AppendLine("(vacia)");
            txtBandeja.Text = sb.ToString();
            btnRetirarHoja.Enabled = btnRetirarTodas.Enabled = !bandeja.IsEmpty();
            btnCancelar.Enabled = actual != null;

            lblEstadisticas.Text =
                "Tiempo simulado:  " + servidor.Tick + " ticks" + Environment.NewLine +
                "Terminados:       " + servidor.Completados + Environment.NewLine +
                "Cancelados:       " + servidor.Cancelados + Environment.NewLine +
                "Rechazados:       " + servidor.Rechazados + Environment.NewLine +
                "Paginas impresas: " + servidor.PaginasImpresas + Environment.NewLine +
                "Pendientes:       " + (servidor.Spooler.Cantidad + servidor.Espera.Cantidad + (actual == null ? 0 : 1));
        }

        /// <summary>Dibuja las celdas físicas del arreglo del spooler con los punteros front y rear.</summary>
        private void DibujarSpooler(object sender, PaintEventArgs e)
        {
            ColaCircular<TrabajoImpresion> cola = servidor.Spooler;
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            int n = cola.Capacidad;
            int margen = 10;
            int ancho = (panelSpooler.Width - margen * (n + 1)) / n;
            int alto = 45;

            // marca qué celdas físicas están ocupadas recorriendo las posiciones lógicas
            TrabajoImpresion[] celdas = new TrabajoImpresion[n];
            for (int p = 0; p < cola.Cantidad; p++)
                celdas[cola.IndiceFisico(p)] = cola.ElementoEn(p);

            using (Font fuente = new Font("Consolas", 9F, FontStyle.Bold))
            using (Font chica = new Font("Segoe UI", 8F))
            using (Pen borde = new Pen(Color.FromArgb(70, 80, 100), 1.5F))
            using (Brush ocupada = new SolidBrush(Color.FromArgb(200, 225, 255)))
            using (Brush libre = new SolidBrush(Color.FromArgb(245, 245, 245)))
            using (StringFormat centro = new StringFormat())
            {
                centro.Alignment = StringAlignment.Center;
                centro.LineAlignment = StringAlignment.Center;

                for (int i = 0; i < n; i++)
                {
                    Rectangle r = new Rectangle(margen + i * (ancho + margen), 5, ancho, alto);
                    g.FillRectangle(celdas[i] != null ? ocupada : libre, r);
                    g.DrawRectangle(borde, r);

                    string texto = celdas[i] == null
                        ? "libre"
                        : "J" + celdas[i].Id.ToString("D3") + Environment.NewLine + celdas[i].Paginas + " pag";
                    g.DrawString(texto, celdas[i] == null ? chica : fuente, Brushes.Black, r, centro);

                    string marca = "[" + i + "]";
                    if (!cola.IsEmpty() && i == cola.Front) marca += " F";
                    if (!cola.IsEmpty() && i == cola.Rear) marca += " R";
                    Rectangle rm = new Rectangle(r.X, r.Bottom + 3, r.Width, 18);
                    g.DrawString(marca, chica, marca.Length > 3 ? Brushes.DarkRed : Brushes.Gray, rm, centro);
                }
            }
        }
    }
}
