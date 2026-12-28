using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace InstaladorCadMep
{
    internal static class Program
    {
        /// <summary>
        /// Sin argumentos abre el asistente del instalador.
        /// /silencioso [/versiones:2023,2024,2025,2026,2027] [/familias:"carpeta;carpeta"]  instala sin ventana (código 0 = correcto).
        /// /desinstalar [/silencioso] [/borrardatos]                 quita el complemento (y, con /borrardatos, sus informes y ajustes).
        /// /destino:"carpeta"                                        solo para pruebas: instala ahí en lugar de en Revit.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            var op = Opciones.Leer(args);
            if (op.Silencioso) return SinVentana(op);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new VentanaInstalador(op));
            return 0;
        }

        private static int SinVentana(Opciones op)
        {
            var log = new StringBuilder();
            void Log(string s) => log.AppendLine(s);
            var inst = new Instalador(op, Log);
            string error;
            if (op.Desinstalar) error = inst.Desinstalar();
            else
            {
                var versiones = op.Versiones.Count > 0
                    ? VersionRevit.Todas.Where(v => op.Versiones.Contains(v.Anio)).ToList()
                    : VersionRevit.Todas.Where(v => v.Detectada).ToList();
                if (versiones.Count == 0)
                    error = "No se encuentra Revit 2023, 2024, 2025, 2026 ni 2027 en este equipo.\n" +
                            "Cómo corregirlo: instale una de esas versiones o indique /versiones:2023,2024,2025,2026,2027.";
                else error = inst.Instalar(versiones);
            }
            if (error != null) Log("ERROR: " + error);
            else Log(op.Desinstalar ? "DESINSTALADO correctamente." : "INSTALADO correctamente.");

            // Informe para quien lo ejecute sin ventana (despliegues, pruebas).
            try
            {
                string carpeta = !string.IsNullOrWhiteSpace(op.Destino)
                    ? op.Destino
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TraceBIM");
                Directory.CreateDirectory(carpeta);
                File.WriteAllText(Path.Combine(carpeta, "instalacion.txt"), log.ToString(), new UTF8Encoding(true));
            }
            catch { }
            return error == null ? 0 : 1;
        }
    }

    /// <summary>Novedades que se enseñan al terminar de instalar. Se actualizan con cada versión que se reparte.</summary>
    internal static class Novedades
    {
        public const string Fecha = "17-12-2026";
        public static readonly string[] Lista =
        {
            "Saneamiento: más tes creadas (ramales a 45° y colectores que llegan de frente).",
            "Luminarias propias de TraceBIM cuando no hay familia: ya no salen cajas.",
            "Rejillas a medida; las dibujadas encima del conducto van debajo.",
            "Conductos con tes: se elige, o se crea, un tipo que hace tes.",
            "Ventiladores sin familia: los conductos llegan a su cara, sin trozos sueltos.",
            "Se leen los rótulos «125 mmø», los conductos de Ø80 y las bandejas estrechas.",
            "Informes más cortos: las líneas repetidas se agrupan «(×N)».",
            "Instalador e iconos nuevos; la cinta, en el idioma de Revit.",
        };
    }

    /// <summary>Asistente del instalador: Bienvenida → Versiones → Familias → Instalando → Terminado.</summary>
    internal sealed class VentanaInstalador : Form
    {
        // Colores de TraceBIM.
        // Paleta del logotipo (carpeta Logo): azul marino, crema, azul grisáceo y ámbar.
        private static readonly Color Oscuro = Color.FromArgb(0x10, 0x23, 0x3F);
        private static readonly Color Crema = Color.FromArgb(0xF5, 0xF2, 0xE9);
        private static readonly Color AzulGris = Color.FromArgb(0x8F, 0xAA, 0xC7);
        private static readonly Color Acento = Color.FromArgb(0xFF, 0xB4, 0x50);
        private static readonly Color AcentoTexto = Color.FromArgb(0xB8, 0x6E, 0x0E);
        private static readonly Color AcentoSuave = Color.FromArgb(0xEC, 0xF1, 0xF7);
        private static readonly Color PendientePaso = Color.FromArgb(0x34, 0x49, 0x6B);
        /// <summary>Logotipo «TraceBIM» (docs/marca/TraceBIM-logo.png, incrustado), recortado a su dibujo.</summary>
        private static readonly Image Logotipo = CargarLogotipo();

        private static Image CargarLogotipo()
        {
            try
            {
                using (var s = typeof(VentanaInstalador).Assembly.GetManifestResourceStream("logo.png"))
                using (var original = Image.FromStream(s))
                {
                    var recorte = new Rectangle(180, 135, 1370, 230);
                    var b = new Bitmap(recorte.Width, recorte.Height);
                    using (var g = Graphics.FromImage(b))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(original, new Rectangle(0, 0, recorte.Width, recorte.Height), recorte, GraphicsUnit.Pixel);
                    }
                    return b;
                }
            }
            catch { return null; }
        }
        private static readonly Color Gris = Color.FromArgb(0x6B, 0x72, 0x80);
        private static readonly Color Aviso = Color.FromArgb(0xB4, 0x23, 0x18);

        private static readonly string[] NombresPasos = { "Inicio", "Versiones", "Familias", "Instalar", "Listo" };

        private readonly Opciones _op;
        private readonly Panel _cabecera = new Panel();
        private readonly Panel _contenido = new Panel();
        private readonly Panel _pie = new Panel();
        private readonly Button _atras = new Button();
        private readonly Button _siguiente = new Button();
        private readonly Button _cancelar = new Button();
        private readonly Button _desinstalarEnlace = new Button();
        private readonly Label _subtitulo = new Label();
        private readonly List<(VersionRevit Version, CheckBox Casilla, Label Estado)> _casillas = new List<(VersionRevit, CheckBox, Label)>();
        private readonly ListBox _carpetas = new ListBox();
        private readonly Label _avisoRevit = new Label();
        private readonly ProgressBar _progreso = new ProgressBar();
        private readonly Label _estado = new Label();
        private readonly TextBox _registro = new TextBox();
        private readonly Timer _vigilaRevit = new Timer { Interval = 1500 };
        private int _paso;
        private readonly float _k;

        /// <summary>Medida de diseño (96 ppp) a píxeles de esta pantalla.</summary>
        private int E(int v) => (int)Math.Round(v * _k);
        private bool _desinstalando;
        private List<VersionRevit> _instaladas = new List<VersionRevit>();

        public VentanaInstalador(Opciones op)
        {
            _op = op;
            Text = "TraceBIM " + Instalador.Version + " · Instalador";
            Font = new Font("Segoe UI", 9.5f);
            // Diseñada a 96 ppp y escalada a mano con los ppp de la pantalla (125 %, 150 %…): una ventana hecha en código no
            // la escala Windows de forma fiable.
            AutoScaleMode = AutoScaleMode.None;
            using (var g = CreateGraphics()) _k = Math.Max(1f, g.DpiX / 96f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(E(660), E(500));
            BackColor = Color.White;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _cabecera.Dock = DockStyle.Top;
            _cabecera.Height = E(96);
            _cabecera.Paint += PintarCabecera;
            _cabecera.Resize += (s, e) => _cabecera.Invalidate();

            _pie.Dock = DockStyle.Bottom;
            _pie.Height = E(58);
            _pie.Paint += (s, e) => e.Graphics.DrawLine(new Pen(Color.FromArgb(0xE5, 0xE7, 0xEB)), 0, 0, _pie.Width, 0);
            Boton(_cancelar, "Cancelar", 550, false);
            Boton(_siguiente, "Siguiente  ›", 440, true);
            Boton(_atras, "‹  Atrás", 330, false);
            _desinstalarEnlace.Text = "Desinstalar TraceBIM…";
            _desinstalarEnlace.FlatStyle = FlatStyle.Flat;
            _desinstalarEnlace.FlatAppearance.BorderSize = 0;
            _desinstalarEnlace.ForeColor = Gris;
            _desinstalarEnlace.Location = new Point(E(16), E(14));
            _desinstalarEnlace.Size = new Size(E(170), E(30));
            _desinstalarEnlace.Cursor = Cursors.Hand;
            _desinstalarEnlace.Click += (s, e) => MostrarDesinstalar();
            _pie.Controls.AddRange(new Control[] { _atras, _siguiente, _cancelar, _desinstalarEnlace });
            _atras.Click += (s, e) => Ir(_paso - 1);
            _siguiente.Click += (s, e) => Siguiente();
            _cancelar.Click += (s, e) => Close();
            CancelButton = _cancelar;
            AcceptButton = _siguiente;

            _contenido.Dock = DockStyle.Fill;
            _contenido.Padding = new Padding(0);
            Controls.Add(_contenido);
            Controls.Add(_pie);
            Controls.Add(_cabecera);

            _vigilaRevit.Tick += (s, e) => ActualizarAvisoRevit();
            FormClosed += (s, e) => _vigilaRevit.Dispose();

            if (op.Desinstalar) Shown += (s, e) => MostrarDesinstalar();
            else Ir(0);
        }

        // ---------- Aspecto ----------

        private void Boton(Button b, string texto, int x, bool principal)
        {
            b.Text = texto;
            b.Location = new Point(E(x), E(13));
            b.Size = new Size(E(100), E(32));
            b.FlatStyle = FlatStyle.Flat;
            b.Cursor = Cursors.Hand;
            if (principal)
            {
                b.BackColor = Acento;
                b.ForeColor = Oscuro;
                b.FlatAppearance.BorderSize = 0;
                b.Font = new Font(Font, FontStyle.Bold);
            }
            else
            {
                b.BackColor = Color.White;
                b.FlatAppearance.BorderColor = Color.FromArgb(0xD1, 0xD5, 0xDB);
            }
        }

        private void PintarCabecera(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            float k = g.DpiX / 96f;
            g.ScaleTransform(k, k);
            int ancho = (int)(_cabecera.Width / k);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var zona = new Rectangle(0, 0, ancho + 1, (int)(_cabecera.Height / k) + 1);
            using (var fondo = new SolidBrush(Oscuro))
                g.FillRectangle(fondo, zona);

            // Logotipo de TraceBIM (capas crema, azul grisáceo y ámbar + «Trace» en crema y «BIM» en ámbar).
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (Logotipo != null) g.DrawImage(Logotipo, new Rectangle(20, 16, 274, 46));
            else
                using (var titulo = new Font("Segoe UI Semibold", 26.7f, GraphicsUnit.Pixel))
                using (var crema = new SolidBrush(Crema))
                    g.DrawString("TraceBIM", titulo, crema, 20, 16);
            using (var sub = new Font("Segoe UI", 12.7f, GraphicsUnit.Pixel))
            using (var gris = new SolidBrush(AzulGris))
                g.DrawString(_desinstalando ? "Desinstalar" : "Del CAD a Revit · versión " + Instalador.Version, sub, gris, 86, 66);

            if (_desinstalando) return;
            // Pasos: círculos con su nombre a la derecha.
            using (var pasoFuente = new Font("Segoe UI", 10.7f, GraphicsUnit.Pixel))
                for (int i = 0; i < NombresPasos.Length; i++)
                {
                    int x = ancho - 24 - NombresPasos.Length * 64 + i * 64, y = 30;
                    bool hecho = i < _paso, actual = i == _paso;
                    using (var b = new SolidBrush(actual ? Acento : hecho ? AzulGris : PendientePaso))
                        g.FillEllipse(b, x + 18, y, 16, 16);
                    if (i < NombresPasos.Length - 1)
                        using (var l = new Pen(i < _paso ? AzulGris : PendientePaso, 2f)) g.DrawLine(l, x + 36, y + 8, x + 80, y + 8);
                    var tam = g.MeasureString(NombresPasos[i], pasoFuente);
                    using (var t = new SolidBrush(actual ? Crema : AzulGris))
                        g.DrawString(NombresPasos[i], pasoFuente, t, x + 26 - tam.Width / 2, y + 22);
                }
        }

        private static GraphicsPath Redondeado(Rectangle r, int radio)
        {
            var p = new GraphicsPath();
            int d = radio * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private Label Titulo(string texto, int y) =>
            new Label { Text = texto, Font = new Font("Segoe UI Semibold", 13f), ForeColor = Oscuro, AutoSize = true, Location = new Point(28, y) };

        private Label Parrafo(string texto, int y, int alto, Color? color = null) =>
            new Label { Text = texto, Location = new Point(28, y), Size = new Size(600, alto), ForeColor = color ?? Color.FromArgb(0x37, 0x41, 0x51) };

        // ---------- Navegación ----------

        private void Ir(int paso)
        {
            _paso = Math.Max(0, paso);
            _desinstalando = false;
            _contenido.Controls.Clear();
            _vigilaRevit.Stop();
            _atras.Visible = _paso is 1 or 2;
            _siguiente.Visible = true;
            _siguiente.Enabled = true;
            _siguiente.Text = "Siguiente  ›";
            _cancelar.Visible = true;
            _cancelar.Text = "Cancelar";
            _desinstalarEnlace.Visible = _paso == 0 && VersionRevit.Todas.Any(v => new Instalador(_op, null).EstaInstalado(v));
            switch (_paso)
            {
                case 0: PaginaBienvenida(); break;
                case 1: PaginaVersiones(); break;
                case 2: PaginaFamilias(); break;
                case 3: PaginaInstalando(); break;
                default: PaginaTerminado(); break;
            }
            EscalarPagina();
            _cabecera.Invalidate();
        }

        /// <summary>
        /// Las páginas se crean al vuelo con medidas de 96 ppp: Windows solo escala lo que había al abrir la ventana, así que
        /// con la pantalla al 125 % o 150 % el texto (en puntos) no cabía. Se escalan aquí con los ppp de la pantalla.
        /// </summary>
        private void EscalarPagina()
        {
            if (_k < 1.01f) return;
            foreach (Control c in _contenido.Controls) c.Scale(new SizeF(_k, _k));
        }

        private void Siguiente()
        {
            if (_paso == 4 || _desinstalando && _siguiente.Text.StartsWith("Cerrar")) { Close(); return; }
            if (_desinstalando) { HacerDesinstalar(); return; }
            if (_paso == 1)
            {
                var elegidas = Elegidas();
                if (elegidas.Count == 0)
                {
                    MessageBox.Show(this, "Marque al menos una versión de Revit.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var noDetectadas = elegidas.Where(v => !v.Detectada).Select(v => "Revit " + v.Anio).ToList();
                if (noDetectadas.Count > 0 &&
                    MessageBox.Show(this, string.Join(" y ", noDetectadas) + " no se encuentra en C:\\Program Files\\Autodesk.\n" +
                                          "¿Instalar igualmente? (Solo funcionará si Revit está instalado en otra carpeta.)",
                                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
            }
            Ir(_paso + 1);
        }

        private List<VersionRevit> Elegidas() => _casillas.Where(c => c.Casilla.Checked).Select(c => c.Version).ToList();

        // ---------- Páginas ----------

        private void PaginaBienvenida()
        {
            _contenido.Controls.Add(Titulo("Bienvenido a TraceBIM", 18));
            _contenido.Controls.Add(Parrafo("Añade a Revit la pestaña «TraceBIM»: pasa sus planos DWG/DXF a modelo con CAD-REV (tuberías, conductos, " +
                                            "bandejas, luminarias) e ISO-REV (isométricos), y trae Preparar proyecto, Etiquetado y Exportar.", 54, 56));
            int y = 118;
            foreach (string linea in new[]
            {
                "Se instala solo para su usuario: no hace falta ser administrador.",
                "No lleva contenido de Autodesk: usa lo que ya tiene su Revit.",
                "Quita las versiones antiguas (RevitAutomation, CAD MEP): una sola pestaña.",
                "Conserva lo aprendido y las familias que haya copiado.",
            })
            {
                _contenido.Controls.Add(new Label { Text = "✓", ForeColor = AcentoTexto, Font = new Font("Segoe UI Semibold", 11f), AutoSize = true, Location = new Point(30, y - 2) });
                _contenido.Controls.Add(Parrafo(linea, y, 22));
                _contenido.Controls[_contenido.Controls.Count - 1].Left = 54;
                y += 30;
            }
            _contenido.Controls.Add(Parrafo("Pulse «Siguiente» para elegir las versiones de Revit.", y + 14, 22, Gris));
        }

        private void PaginaVersiones()
        {
            _contenido.Controls.Add(Titulo("¿En qué versiones de Revit?", 18));
            _contenido.Controls.Add(Parrafo("Están marcadas las que hay en este equipo. Puede marcar otras si Revit está en otra carpeta.", 52, 40, Gris));
            bool primera = _casillas.Count == 0;
            var previas = _casillas.ToDictionary(c => c.Version.Anio, c => c.Casilla.Checked);
            _casillas.Clear();
            int i = 0;
            foreach (var v in VersionRevit.Todas)
            {
                int x = 28 + (i % 3) * 200, y = 98 + (i / 3) * 74;
                var tarjeta = new Panel { Location = new Point(x, y), Size = new Size(186, 62), BackColor = v.Detectada ? AcentoSuave : Color.FromArgb(0xF3, 0xF4, 0xF6) };
                var casilla = new CheckBox
                {
                    Text = "Revit " + v.Anio, Font = new Font("Segoe UI Semibold", 10.5f), AutoSize = true, Location = new Point(10, 8),
                    Checked = primera ? v.Detectada : previas.TryGetValue(v.Anio, out bool marcada) && marcada,
                    BackColor = Color.Transparent,
                };
                var estado = new Label
                {
                    Text = v.Detectada ? (new Instalador(_op, null).EstaInstalado(v) ? "instalado · se actualiza" : "encontrado") : "no encontrado",
                    ForeColor = v.Detectada ? Color.FromArgb(0x3D, 0x5A, 0x80) : Gris, AutoSize = true, Location = new Point(28, 36), BackColor = Color.Transparent,
                };
                tarjeta.Controls.Add(casilla);
                tarjeta.Controls.Add(estado);
                _contenido.Controls.Add(tarjeta);
                _casillas.Add((v, casilla, estado));
                i++;
            }
            _avisoRevit.Location = new Point(28, 252);
            _avisoRevit.Size = new Size(600, 44);
            _avisoRevit.ForeColor = Aviso;
            _contenido.Controls.Add(_avisoRevit);
            ActualizarAvisoRevit();
            _vigilaRevit.Start();
        }

        /// <summary>Revit abierto bloquea los archivos: se avisa y no se deja seguir hasta que se cierre (se comprueba solo).</summary>
        private void ActualizarAvisoRevit()
        {
            // En modo de prueba (/destino) no se toca Revit: no hace falta cerrarlo.
            var abiertos = !string.IsNullOrWhiteSpace(_op.Destino) ? new List<string>()
                : VersionRevit.Todas.Where(Instalador.RevitAbierto).Select(v => "Revit " + v.Anio).ToList();
            _avisoRevit.Text = abiertos.Count == 0 ? ""
                : "⚠  " + string.Join(", ", abiertos) + (abiertos.Count == 1 ? " está abierto" : " están abiertos") +
                  ". Guarde su trabajo y ciérrelo para poder instalar; este aviso desaparece solo al cerrarlo.";
            if (_paso == 1 || _paso == 2) _siguiente.Enabled = abiertos.Count == 0;
            if (_desinstalando) _siguiente.Enabled = abiertos.Count == 0;
        }

        private void PaginaFamilias()
        {
            _contenido.Controls.Add(Titulo("¿Tiene sus propias familias de Revit?", 18));
            _contenido.Controls.Add(Parrafo("Opcional. Si tiene carpetas con familias (.rfa) de luminarias, rejillas, válvulas o equipos, añádalas: " +
                                            "TraceBIM las usará cuando el proyecto no tenga la familia de un bloque del plano, en lugar de crear una sencilla. " +
                                            "Puede añadir más después en bibliotecas.txt.", 52, 74, Gris));
            _carpetas.Location = new Point(28, 132);
            _carpetas.Size = new Size(480, 118);
            _carpetas.HorizontalScrollbar = true;
            if (_carpetas.Items.Count == 0 && !string.IsNullOrWhiteSpace(_op.Familias))
                foreach (var c in _op.Familias.Split(';').Where(c => c.Trim().Length > 0)) _carpetas.Items.Add(c.Trim());
            var anadir = new Button { Text = "Añadir…", Location = new Point(520, 132), Size = new Size(108, 32) };
            var quitar = new Button { Text = "Quitar", Location = new Point(520, 170), Size = new Size(108, 32) };
            anadir.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Carpeta con sus familias de Revit (.rfa)" })
                    if (d.ShowDialog(this) == DialogResult.OK && !_carpetas.Items.Contains(d.SelectedPath)) _carpetas.Items.Add(d.SelectedPath);
            };
            quitar.Click += (s, e) => { if (_carpetas.SelectedItem != null) _carpetas.Items.Remove(_carpetas.SelectedItem); };
            _contenido.Controls.AddRange(new Control[] { _carpetas, anadir, quitar });
            _contenido.Controls.Add(Parrafo("Si no tiene ninguna, pulse «Instalar»: no hace falta.", 262, 22, Gris));
            _avisoRevit.Location = new Point(28, 290);
            _contenido.Controls.Add(_avisoRevit);
            _siguiente.Text = "Instalar";
            ActualizarAvisoRevit();
            _vigilaRevit.Start();
        }

        private void PaginaInstalando()
        {
            _siguiente.Text = "Siguiente  ›";
            _contenido.Controls.Add(Titulo("Instalando TraceBIM…", 18));
            _estado.Location = new Point(28, 56);
            _estado.Size = new Size(600, 22);
            _estado.ForeColor = Gris;
            _estado.Text = "Preparando…";
            _progreso.Location = new Point(28, 84);
            _progreso.Size = new Size(600, 14);
            _progreso.Style = ProgressBarStyle.Marquee;
            _progreso.MarqueeAnimationSpeed = 25;
            _registro.Location = new Point(28, 112);
            _registro.Size = new Size(600, 190);
            _registro.Multiline = true;
            _registro.ReadOnly = true;
            _registro.ScrollBars = ScrollBars.Vertical;
            _registro.BackColor = Color.FromArgb(0xF9, 0xFA, 0xFB);
            _registro.BorderStyle = BorderStyle.FixedSingle;
            _registro.Font = new Font("Consolas", 8.5f);
            _registro.Clear();
            _contenido.Controls.AddRange(new Control[] { _estado, _progreso, _registro });
            _siguiente.Enabled = false;
            _cancelar.Enabled = false;
            _op.Familias = string.Join(";", _carpetas.Items.Cast<string>());
            var elegidas = Elegidas();
            Task.Run(() =>
            {
                string error;
                try { error = new Instalador(_op, s => BeginInvoke((Action)(() => Escribir(s)))).Instalar(elegidas); }
                catch (Exception ex) { error = "Error inesperado: " + ex.Message + "\nCómo corregirlo: cierre Revit, vuelva a ejecutar el instalador y, si se repite, envíe este mensaje al responsable."; }
                return error;
            }).ContinueWith(t => BeginInvoke((Action)(() => Terminado(t.Result, elegidas))));
        }

        private void Escribir(string s)
        {
            _registro.AppendText(s.Replace("\n", Environment.NewLine) + Environment.NewLine);
            var primera = s.Split('\n')[0];
            if (primera.Length > 0) _estado.Text = primera.Length > 90 ? primera.Substring(0, 90) + "…" : primera;
        }

        private void Terminado(string error, List<VersionRevit> elegidas)
        {
            _progreso.Style = ProgressBarStyle.Continuous;
            _progreso.Value = _progreso.Maximum;
            _cancelar.Enabled = true;
            if (error != null)
            {
                _estado.Text = "No se ha podido instalar.";
                _estado.ForeColor = Aviso;
                Escribir("ERROR: " + error);
                MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                _cancelar.Text = "Cerrar";
                _atras.Visible = true;
                _atras.Click -= VolverAVersiones;
                _atras.Click += VolverAVersiones;
                return;
            }
            _instaladas = elegidas;
            Ir(4);
        }

        private void VolverAVersiones(object sender, EventArgs e) { _atras.Click -= VolverAVersiones; Ir(1); }

        private void PaginaTerminado()
        {
            _atras.Visible = false;
            _cancelar.Visible = false;
            _siguiente.Text = "Cerrar";
            var check = new Label { Text = "✓", Font = new Font("Segoe UI Semibold", 18f), ForeColor = AcentoTexto, AutoSize = true, Location = new Point(26, 12) };
            var titulo = Titulo("TraceBIM está instalado", 18);
            titulo.Left = 60;
            _contenido.Controls.Add(check);
            _contenido.Controls.Add(titulo);
            string anios = string.Join(", ", _instaladas.Select(v => v.Anio));
            _contenido.Controls.Add(Parrafo("En Revit " + anios + ". Abra Revit: la primera vez preguntará si carga «TraceBIM»; elija «Cargar siempre» " +
                                            "y busque la pestaña «TraceBIM» en la cinta.", 54, 40));
            var marco = new Panel { Location = new Point(28, 100), Size = new Size(600, 176), BackColor = AcentoSuave };
            marco.Controls.Add(new Label { Text = "Novedades de esta versión (" + Novedades.Fecha + ")", Font = new Font("Segoe UI Semibold", 10f), ForeColor = Oscuro, AutoSize = true, Location = new Point(12, 8) });
            int y = 34;
            foreach (var n in Novedades.Lista)
            {
                marco.Controls.Add(new Label { Text = "•  " + n, Location = new Point(14, y), Size = new Size(580, 19), ForeColor = Color.FromArgb(0x37, 0x41, 0x51), Font = new Font("Segoe UI", 8.75f) });
                y += 19;
            }
            _contenido.Controls.Add(marco);
            var guia = new Button { Text = "Abrir la guía", Location = new Point(28, 282), Size = new Size(130, 32), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            guia.FlatAppearance.BorderColor = AzulGris;
            var carpeta = new Button { Text = "Abrir la carpeta", Location = new Point(166, 282), Size = new Size(130, 32), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            carpeta.FlatAppearance.BorderColor = Color.FromArgb(0xD1, 0xD5, 0xDB);
            var inst = new Instalador(_op, null);
            string dir = _instaladas.Count > 0 ? inst.CarpetaInstalada(_instaladas[_instaladas.Count - 1]) : null;
            guia.Click += (s, e) => Abrir(dir == null ? null : Path.Combine(dir, "Guia_CadMepRevit.txt"));
            carpeta.Click += (s, e) => Abrir(dir);
            _contenido.Controls.AddRange(new Control[] { guia, carpeta });
        }

        private void Abrir(string ruta)
        {
            try
            {
                if (ruta != null && (File.Exists(ruta) || Directory.Exists(ruta))) Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
                else MessageBox.Show(this, "No se encuentra: " + ruta, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, "No se pudo abrir: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }

        // ---------- Desinstalar ----------

        private CheckBox _borrarDatos;

        private void MostrarDesinstalar()
        {
            _desinstalando = true;
            _contenido.Controls.Clear();
            _atras.Visible = !_op.Desinstalar;
            _atras.Click -= VolverABienvenida;
            _atras.Click += VolverABienvenida;
            _desinstalarEnlace.Visible = false;
            _siguiente.Text = "Desinstalar";
            _siguiente.Visible = true;
            _cancelar.Text = "Cancelar";
            _contenido.Controls.Add(Titulo("Quitar TraceBIM de Revit", 18));
            _contenido.Controls.Add(Parrafo("Se quita de Revit 2023, 2024, 2025, 2026 y 2027 para su usuario. Sus proyectos de Revit no se modifican.", 56, 40));
            _borrarDatos = new CheckBox
            {
                Text = "Borrar también mis datos: informes, ajustes, reglas aprendidas y las familias que copié",
                AutoSize = true, Location = new Point(30, 104), Checked = _op.BorrarDatos,
            };
            var detalle = Parrafo("Sin marcar, se conservan para una próxima instalación:\n" +
                                  string.Join("\n", new Instalador(_op, null).CarpetasDeDatos.Select(c => "   " + c)), 132, 70, Gris);
            _avisoRevit.Location = new Point(28, 210);
            _registro.Location = new Point(28, 250);
            _registro.Size = new Size(600, 60);
            _registro.Multiline = true;
            _registro.ReadOnly = true;
            _registro.ScrollBars = ScrollBars.Vertical;
            _registro.Font = new Font("Consolas", 8.5f);
            _registro.Clear();
            _contenido.Controls.AddRange(new Control[] { _borrarDatos, detalle, _avisoRevit, _registro });
            EscalarPagina();
            _cabecera.Invalidate();
            ActualizarAvisoRevit();
            _vigilaRevit.Start();
        }

        private void VolverABienvenida(object sender, EventArgs e) { _atras.Click -= VolverABienvenida; Ir(0); }

        private void HacerDesinstalar()
        {
            _op.BorrarDatos = _borrarDatos != null && _borrarDatos.Checked;
            _vigilaRevit.Stop();
            string error;
            try { error = new Instalador(_op, s => _registro.AppendText(s.Replace("\n", Environment.NewLine) + Environment.NewLine)).Desinstalar(); }
            catch (Exception ex) { error = "Error inesperado: " + ex.Message + "\nCómo corregirlo: cierre Revit y vuelva a intentarlo."; }
            if (error != null)
            {
                _registro.AppendText("ERROR: " + error + Environment.NewLine);
                MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                _vigilaRevit.Start();
                return;
            }
            _registro.AppendText("TraceBIM se ha desinstalado." + Environment.NewLine);
            _atras.Visible = false;
            _cancelar.Visible = false;
            _siguiente.Text = "Cerrar";
            _siguiente.Enabled = true;
        }
    }
}
