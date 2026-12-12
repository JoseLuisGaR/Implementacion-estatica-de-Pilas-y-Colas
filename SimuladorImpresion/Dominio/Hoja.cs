namespace SimuladorImpresion.Dominio
{
    /// <summary>
    /// Hoja física que sale de la impresora y cae en la bandeja de salida.
    /// Es un struct (tipo valor): la pila guarda cada hoja directamente en su arreglo.
    /// </summary>
    public struct Hoja
    {
        public int IdTrabajo { get; private set; }
        public string Documento { get; private set; }
        public int Pagina { get; private set; }
        public int TotalPaginas { get; private set; }
        public int Tick { get; private set; }

        public Hoja(int idTrabajo, string documento, int pagina, int totalPaginas, int tick) : this()
        {
            IdTrabajo = idTrabajo;
            Documento = documento;
            Pagina = pagina;
            TotalPaginas = totalPaginas;
            Tick = tick;
        }

        public override string ToString()
        {
            return "J" + IdTrabajo.ToString("D3") + " \"" + Documento + "\" pag " + Pagina + "/" + TotalPaginas + " (t=" + Tick + ")";
        }
    }
}
