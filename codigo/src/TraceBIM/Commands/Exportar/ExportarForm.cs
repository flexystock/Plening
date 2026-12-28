namespace TraceBIM.Addin.Commands.Exportar;

/// <summary>Una lámina, conjunto o vista de la lista de Exportar.</summary>
internal sealed class ExportItem
{
    public ExportItem(string tipo, string texto, IReadOnlyList<long> ids, string? nombre = null) { Tipo = tipo; Texto = texto; Ids = ids; Nombre = nombre ?? texto; }
    /// <summary>«Lámina», «Conjunto» o «Vista».</summary>
    public string Tipo { get; }
    /// <summary>Lo que se ve en la lista.</summary>
    public string Texto { get; }
    /// <summary>Nombre limpio (el del conjunto, para el PDF combinado).</summary>
    public string Nombre { get; }
    /// <summary>Lámina o vista: su Id. Conjunto: los Id de sus láminas y vistas.</summary>
    public IReadOnlyList<long> Ids { get; }
    public bool Marcado { get; set; }
    public override string ToString() => Texto;
}

/// <summary>
/// Ventana de Exportar: qué (láminas, conjuntos, vistas, con buscador), a qué formatos, con qué configuración DWG/DXF y DGN
/// y a qué carpeta. Todo va en filas y columnas que se ajustan al texto y a la escala de Windows, para que nada se monte
/// encima de nada. Comprueba al aceptar que hay algo elegido, algún formato y una carpeta donde se puede escribir.
/// </summary>
internal sealed class ExportarForm : Form
{
    private readonly List<ExportItem> _items;
    private readonly ComboBox _mostrar = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly TextBox _buscar = new() { Dock = DockStyle.Fill };
    private readonly CheckedListBox _lista = new() { CheckOnClick = true, IntegralHeight = false, Dock = DockStyle.Fill };
    private readonly Label _cuenta = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 6, 3, 3) };
    private readonly Dictionary<ExportFormat, CheckBox> _formatos = new();
    private readonly ComboBox _dwg = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _dgn = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox _carpeta = new() { Dock = DockStyle.Fill };
    private bool _rellenando;

    public ExportarForm(List<ExportItem> items, IReadOnlyList<string> opcionesDwg, IReadOnlyList<string> opcionesDgn, ExportarAjustes ajustes,
                        float tamañoLetra = 9f)
    {
        _items = items;
        Text = "Exportar";
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        Font = new Font("Segoe UI", tamañoLetra);
        // El tamaño de la ventana sigue al de la letra (que crece con la escala de Windows): a 150 % no se corta nada.
        float k = Math.Max(1f, Font.Height / 15f);
        ClientSize = new Size((int)(640 * k), (int)(640 * k));
        MinimumSize = new Size((int)(580 * k), (int)(560 * k));
        Padding = new Padding(10);

        var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 0 };
        void Fila(Control c, SizeType tipo = SizeType.AutoSize, float alto = 0)
        {
            raiz.RowStyles.Add(new RowStyle(tipo, alto));
            raiz.Controls.Add(c, 0, raiz.RowCount++);
        }
        Label Titulo(string t) => new() { Text = t, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 10, 3, 3) };

        // Qué exportar
        Fila(Titulo("Qué exportar"));
        var filtro = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        filtro.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        filtro.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _mostrar.Items.AddRange(new object[] { "Láminas", "Conjuntos de láminas", "Vistas" });
        filtro.Controls.Add(_mostrar, 0, 0);
        filtro.Controls.Add(_buscar, 1, 0);
        SetCue(_buscar, "Buscar…");
        Fila(filtro);
        Fila(_lista, SizeType.Percent, 100);
        var marcar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        var todas = new Button { Text = "Marcar todas", AutoSize = true };
        var ninguna = new Button { Text = "Ninguna", AutoSize = true };
        marcar.Controls.AddRange(new Control[] { todas, ninguna, _cuenta });
        Fila(marcar);

        // Formatos
        Fila(Titulo("Formatos"));
        var formatos = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        foreach (var (f, t) in new[] { (ExportFormat.PdfPorLamina, "PDF, uno por lámina"), (ExportFormat.PdfCombinado, "PDF combinado"),
                                       (ExportFormat.Dwg, "DWG"), (ExportFormat.Dxf, "DXF"), (ExportFormat.Dgn, "DGN") })
        {
            var c = new CheckBox { Text = t, AutoSize = true, Checked = ajustes.Formatos.Contains(f.ToString()), Margin = new Padding(3, 3, 18, 3) };
            _formatos[f] = c;
            formatos.Controls.Add(c);
        }
        Fila(formatos);
        var config = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        config.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        config.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        config.Controls.Add(new Label { Text = "Configuración DWG/DXF:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        config.Controls.Add(_dwg, 1, 0);
        config.Controls.Add(new Label { Text = "Configuración DGN:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        config.Controls.Add(_dgn, 1, 1);
        Fila(config);
        Rellenar(_dwg, opcionesDwg, ajustes.ConfiguracionDwg);
        Rellenar(_dgn, opcionesDgn, ajustes.ConfiguracionDgn);

        // Carpeta
        Fila(Titulo("Carpeta"));
        var carpeta = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        carpeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        carpeta.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _carpeta.Text = ajustes.Carpeta;
        var examinar = new Button { Text = "Examinar…", AutoSize = true };
        carpeta.Controls.Add(_carpeta, 0, 0);
        carpeta.Controls.Add(examinar, 1, 0);
        Fila(carpeta);

        // Botones
        var botones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(3, 12, 3, 3) };
        var cancelar = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        var exportar = new Button { Text = "Exportar", AutoSize = true };
        botones.Controls.AddRange(new Control[] { cancelar, exportar });
        Fila(botones);
        AcceptButton = exportar;
        CancelButton = cancelar;
        Controls.Add(raiz);

        _mostrar.SelectedIndexChanged += (_, _) => Rellenar();
        _buscar.TextChanged += (_, _) => Rellenar();
        _lista.ItemCheck += (_, e) =>
        {
            if (_rellenando) return;
            ((ExportItem)_lista.Items[e.Index]).Marcado = e.NewValue == CheckState.Checked;
            BeginInvoke(new Action(Contar));
        };
        todas.Click += (_, _) => MarcarVisibles(true);
        ninguna.Click += (_, _) => MarcarVisibles(false);
        examinar.Click += (_, _) => Examinar();
        exportar.Click += (_, _) => Aceptar();
        _mostrar.SelectedIndex = 0;
    }

    /// <summary>Lo marcado, en el orden de la lista (láminas por número, luego vistas).</summary>
    public List<ExportItem> Marcados => _items.Where(i => i.Marcado).ToList();
    public HashSet<ExportFormat> Formatos => new(_formatos.Where(p => p.Value.Checked).Select(p => p.Key));
    public string ConfiguracionDwg => (string)_dwg.SelectedItem!;
    public string ConfiguracionDgn => (string)_dgn.SelectedItem!;
    public string Carpeta => _carpeta.Text.Trim();

    private static void Rellenar(ComboBox combo, IReadOnlyList<string> opciones, string recordada)
    {
        foreach (var o in opciones) combo.Items.Add(o);
        combo.SelectedItem = combo.Items.Contains(recordada) ? recordada : opciones[0];
    }

    private string TipoVisible => _mostrar.SelectedIndex switch { 1 => "Conjunto", 2 => "Vista", _ => "Lámina" };

    private void Rellenar()
    {
        _rellenando = true;
        _lista.BeginUpdate();
        _lista.Items.Clear();
        string filtro = _buscar.Text.Trim();
        foreach (var i in _items.Where(i => i.Tipo == TipoVisible &&
                                            (filtro.Length == 0 || i.Texto.IndexOf(filtro, StringComparison.CurrentCultureIgnoreCase) >= 0)))
            _lista.Items.Add(i, i.Marcado);
        _lista.EndUpdate();
        _rellenando = false;
        Contar();
    }

    private void MarcarVisibles(bool marcar)
    {
        _rellenando = true;
        for (int k = 0; k < _lista.Items.Count; k++)
        {
            ((ExportItem)_lista.Items[k]).Marcado = marcar;
            _lista.SetItemChecked(k, marcar);
        }
        _rellenando = false;
        Contar();
    }

    private void Contar()
    {
        int laminas = _items.Count(i => i.Tipo == "Lámina" && i.Marcado), conjuntos = _items.Count(i => i.Tipo == "Conjunto" && i.Marcado),
            vistas = _items.Count(i => i.Tipo == "Vista" && i.Marcado);
        _cuenta.Text = $"Marcado: {laminas} lámina(s), {conjuntos} conjunto(s), {vistas} vista(s)";
    }

    private void Examinar()
    {
        using var d = new FolderBrowserDialog { Description = "Carpeta donde guardar los archivos exportados", ShowNewFolderButton = true };
        if (Directory.Exists(Carpeta)) d.SelectedPath = Carpeta;
        if (d.ShowDialog(this) == DialogResult.OK) _carpeta.Text = d.SelectedPath;
    }

    private void Aceptar()
    {
        string? problema = Marcados.Count == 0 ? "No hay nada marcado: marque láminas, conjuntos o vistas."
            : Formatos.Count == 0 ? "No hay ningún formato marcado: marque al menos uno (PDF, DWG, DXF o DGN)."
            : Carpeta.Length == 0 ? "Falta la carpeta: pulse «Examinar…» y elija dónde guardar los archivos."
            : PuedeEscribir(Carpeta) ? null
            : $"No se puede escribir en «{Carpeta}» (no existe o no hay permiso). Elija otra carpeta.";
        if (problema != null)
        {
            MessageBox.Show(this, problema, "Exportar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }

    private static bool PuedeEscribir(string carpeta)
    {
        try
        {
            Directory.CreateDirectory(carpeta);
            string prueba = Path.Combine(carpeta, $".exportar_{Guid.NewGuid():N}.tmp");
            File.WriteAllText(prueba, "");
            File.Delete(prueba);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    /// <summary>Texto gris de ayuda dentro del cuadro de búsqueda (EM_SETCUEBANNER).</summary>
    private static void SetCue(TextBox box, string text) => box.HandleCreated += (_, _) => SendMessage(box.Handle, 0x1501, (IntPtr)1, text);
}
