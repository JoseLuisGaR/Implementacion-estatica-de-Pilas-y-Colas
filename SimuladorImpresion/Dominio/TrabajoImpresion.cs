namespace SimuladorImpresion.Dominio
{
    /// <summary>Trabajo enviado por un equipo de la red a la impresora compartida.</summary>
    public sealed class TrabajoImpresion
    {
        public int Id { get; private set; }
        public string Usuario { get; private set; }
        public string Documento { get; private set; }
        public int Paginas { get; private set; }
        public int PaginasImpresas { get; private set; }
        public int TickEnvio { get; private set; }

        public TrabajoImpresion(int id, string usuario, string documento, int paginas, int tickEnvio)
        {
            Id = id;
            Usuario = usuario;
            Documento = documento;
            Paginas = paginas;
            TickEnvio = tickEnvio;
        }

        public bool Terminado
        {
            get { return PaginasImpresas >= Paginas; }
        }

        public int PaginasRestantes
        {
            get { return Paginas - PaginasImpresas; }
        }

        /// <summary>Registra una página impresa y devuelve su número (1..Paginas).</summary>
        public int ImprimirPagina()
        {
            PaginasImpresas++;
            return PaginasImpresas;
        }

        public override string ToString()
        {
            return "J" + Id.ToString("D3") + " " + Usuario + " \"" + Documento + "\" " +
                   PaginasImpresas + "/" + Paginas + " pag";
        }
    }
}
