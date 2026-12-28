namespace TraceBIM.Addin.Commands.Etiquetado;

/// <summary>Una fila de la ventana: categoría, cuántos hay en la vista y en la selección, y las etiquetas que se pueden usar.</summary>
internal sealed class FilaEtiquetado
{
    public FilaEtiquetado(string categoria, int enVista, int enSeleccion, IReadOnlyList<string> etiquetas)
    { Categoria = categoria; EnVista = enVista; EnSeleccion = enSeleccion; Etiquetas = etiquetas; }
    public string Categoria { get; }
    public int EnVista { get; }
    public int EnSeleccion { get; }
    public IReadOnlyList<string> Etiquetas { get; }
}

/// <summary>
/// Ventana de Etiquetado: qué categorías, con qué etiqueta cada una, si solo lo seleccionado o toda la vista, longitud mínima
/// de los tramos y distancia máxima de la directriz. Filas y columnas que se ajustan al texto y a la escala de Windows.
/// </summary>
internal sealed class EtiquetadoForm : Form
{
    private const string SinEtiqueta = "(no hay etiquetas cargadas)";
    private readonly DataGridView _tabla = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        EditMode = DataGridViewEditMode.EditOnEnter, BackgroundColor = SystemColors.Window,
        // Filas y cabeceras crecen con la letra (escala de Windows): el texto no se corta.
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
    };
    private readonly RadioButton _seleccion = new() { AutoSize = true };
    private readonly RadioButton _vista = new() { AutoSize = true, Text = "Toda la vista (lo visible)" };
    private readonly NumericUpDown _minimo = new() { DecimalPlaces = 0, Minimum = 0, Maximum = 500, Width = 70 };
    private readonly NumericUpDown _maximo = new() { DecimalPlaces = 0, Minimum = 5, Maximum = 100, Width = 70 };
    private readonly List<FilaEtiquetado> _filas;

    public EtiquetadoForm(List<FilaEtiquetado> filas, int seleccionados, EtiquetadoAjustes ajustes, float tamañoLetra = 9f)
    {
        _filas = filas;
        Text = "Etiquetado";
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        Font = new Font("Segoe UI", tamañoLetra);
        float k = Math.Max(1f, Font.Height / 15f);
        ClientSize = new Size((int)(660 * k), (int)(560 * k));
        MinimumSize = new Size((int)(600 * k), (int)(480 * k));
        Padding = new Padding(10);

        var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        void Fila(Control c, SizeType tipo = SizeType.AutoSize, float alto = 0)
        {
            raiz.RowStyles.Add(new RowStyle(tipo, alto));
            raiz.Controls.Add(c, 0, raiz.RowCount++);
        }
        Label Titulo(string t) => new() { Text = t, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 10, 3, 3) };

        Fila(Titulo("Qué etiquetar"));
        var marcar = new DataGridViewCheckBoxColumn { HeaderText = "", Width = 30, AutoSizeMode = DataGridViewAutoSizeColumnMode.None };
        var categoria = new DataGridViewTextBoxColumn { HeaderText = "Categoría", ReadOnly = true, FillWeight = 35 };
        var cuantos = new DataGridViewTextBoxColumn { HeaderText = "En la vista", ReadOnly = true, FillWeight = 15 };
        var etiqueta = new DataGridViewComboBoxColumn { HeaderText = "Etiqueta (la misma para todos)", FillWeight = 60, FlatStyle = FlatStyle.Flat };
        _tabla.Columns.AddRange(marcar, categoria, cuantos, etiqueta);
        foreach (var f in filas)
        {
            int i = _tabla.Rows.Add();
            var row = _tabla.Rows[i];
            var combo = (DataGridViewComboBoxCell)row.Cells[3];
            var opciones = f.Etiquetas.Count > 0 ? f.Etiquetas : new[] { SinEtiqueta };
            foreach (var o in opciones) combo.Items.Add(o);
            combo.Value = ajustes.Etiquetas.TryGetValue(f.Categoria, out var e) && opciones.Contains(e) ? e : opciones[0];
            row.Cells[0].Value = f.Etiquetas.Count > 0 && ajustes.Marcadas.Contains(f.Categoria);
            row.Cells[1].Value = f.Categoria;
            row.Cells[2].Value = f.EnVista.ToString();
            if (f.Etiquetas.Count == 0) { row.ReadOnly = true; row.DefaultCellStyle.ForeColor = SystemColors.GrayText; }
        }
        Fila(_tabla, SizeType.Percent, 100);

        Fila(Titulo("Dónde"));
        _seleccion.Text = $"Solo lo seleccionado ({seleccionados} elemento(s))";
        _seleccion.Enabled = seleccionados > 0;
        _seleccion.Checked = seleccionados > 0;
        _vista.Checked = seleccionados == 0;
        var donde = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        donde.Controls.AddRange(new Control[] { _seleccion, _vista });
        Fila(donde);

        Fila(Titulo("Opciones"));
        var opcionesTabla = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2 };
        opcionesTabla.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        opcionesTabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _minimo.Value = (decimal)Math.Min(500, Math.Max(0, ajustes.LongitudMinimaCm));
        _maximo.Value = (decimal)Math.Min(100, Math.Max(5, ajustes.DistanciaMaximaMm));
        opcionesTabla.Controls.Add(new Label { Text = "No etiquetar tramos más cortos de (cm reales):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        opcionesTabla.Controls.Add(_minimo, 1, 0);
        opcionesTabla.Controls.Add(new Label { Text = "Separación máxima de la etiqueta (mm en el plano):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        opcionesTabla.Controls.Add(_maximo, 1, 1);
        Fila(opcionesTabla);
        Fila(new Label
        {
            AutoSize = true, MaximumSize = new Size((int)(620 * k), 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 3),
            Text = "Ninguna etiqueta pisa otra etiqueta, textos, cotas ni lo modelado. Si junto a su elemento no cabe, se aparta con directriz; " +
                   "si no cabe en la separación máxima, no se pone y se dice en el informe. Lo que ya tiene etiqueta no se vuelve a etiquetar."
        });

        var botones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(3, 12, 3, 3) };
        var cancelar = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        var etiquetar = new Button { Text = "Etiquetar", AutoSize = true };
        botones.Controls.AddRange(new Control[] { cancelar, etiquetar });
        Fila(botones);
        AcceptButton = etiquetar;
        CancelButton = cancelar;
        Controls.Add(raiz);
        etiquetar.Click += (_, _) => Aceptar();
    }

    /// <summary>Categorías marcadas y la etiqueta elegida para cada una.</summary>
    public Dictionary<string, string> Elegidas
    {
        get
        {
            _tabla.EndEdit();
            var r = new Dictionary<string, string>();
            foreach (DataGridViewRow row in _tabla.Rows)
                if (row.Cells[0].Value is true && row.Cells[1].Value is string c && row.Cells[3].Value is string e && e != SinEtiqueta) r[c] = e;
            return r;
        }
    }

    /// <summary>Etiqueta elegida en cada fila, marcada o no (para recordarla).</summary>
    public Dictionary<string, string> EtiquetasDeTodas
    {
        get
        {
            var r = new Dictionary<string, string>();
            foreach (DataGridViewRow row in _tabla.Rows)
                if (row.Cells[1].Value is string c && row.Cells[3].Value is string e && e != SinEtiqueta) r[c] = e;
            return r;
        }
    }

    public bool SoloSeleccion => _seleccion.Checked;
    public double LongitudMinimaCm => (double)_minimo.Value;
    public double DistanciaMaximaMm => (double)_maximo.Value;

    private void Aceptar()
    {
        if (Elegidas.Count == 0)
        {
            MessageBox.Show(this, "No hay ninguna categoría marcada con una etiqueta. Marque al menos una.", "Etiquetado",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
