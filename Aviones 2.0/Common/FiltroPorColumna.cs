using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Aviones_2._0.Common
{
    /// <summary>
    /// Un cuadro para filtrar debajo del título de cada columna, como en Excel: escribiendo en Color quedan
    /// los que tienen ese color; con varios cuadros escritos, tienen que cumplir todos (Familia = A y Grupo = B).
    /// Busca el texto en cualquier parte del dato, sin importar mayúsculas.
    /// </summary>
    public class FiltroPorColumna
    {
        private const int AltoCuadro = 24;
        private readonly DataGridView lista;
        private readonly int altoTitulo;
        private readonly Dictionary<DataGridViewColumn, TextBox> cuadros = new Dictionary<DataGridViewColumn, TextBox>();
        private bool sinElegidoAlEntrar;

        /// <summary>Se escribió o borró algo en algún cuadro.</summary>
        public event EventHandler Cambio;

        public FiltroPorColumna(DataGridView lista, IEnumerable<DataGridViewColumn> columnas)
        {
            this.lista = lista;
            // El encabezado crece para que entren el título (arriba) y el cuadro (abajo)
            altoTitulo = Math.Max(lista.ColumnHeadersHeight, 34);
            lista.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            lista.ColumnHeadersHeight = altoTitulo + AltoCuadro + 2;
            foreach (var columna in columnas)
            {
                var cuadro = new TextBox { Font = new Font("Arial", 9F), BorderStyle = BorderStyle.FixedSingle, BackColor = Estilo.Encabezado, Visible = false };
                cuadro.TextChanged += (s, e) => Cambio?.Invoke(this, EventArgs.Empty);
                // Entrar a escribir no elige ningún renglón: si no había uno elegido, sigue sin haberlo
                cuadro.Enter += (s, e) =>
                {
                    if (sinElegidoAlEntrar)
                    {
                        lista.BeginInvoke((Action)(() =>
                        {
                            lista.ClearSelection();
                            lista.CurrentCell = null;
                        }));
                    }
                };
                // Se mira antes del clic: al entrar a la lista, ella misma elige el primer renglón
                cuadro.MouseEnter += (s, e) => sinElegidoAlEntrar = lista.SelectedRows.Count == 0;
                cuadro.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Escape && cuadro.TextLength > 0)
                    {
                        cuadro.Clear();
                        e.Handled = e.SuppressKeyPress = true;
                    }
                };
                cuadros[columna] = cuadro;
                lista.Controls.Add(cuadro);
            }
            lista.CellPainting += PintarTitulo;
            lista.ColumnWidthChanged += (s, e) => Ubicar();
            lista.ColumnStateChanged += (s, e) => Ubicar();
            lista.ColumnDisplayIndexChanged += (s, e) => Ubicar();
            lista.Scroll += (s, e) => Ubicar();
            lista.SizeChanged += (s, e) => Ubicar();
            lista.HandleCreated += (s, e) => Ubicar();
        }

        /// <summary>Hay algo escrito en algún cuadro.</summary>
        public bool Activo => cuadros.Values.Any(c => c.TextLength > 0);

        /// <summary>Lo escrito en el cuadro de una columna.</summary>
        public string this[DataGridViewColumn columna]
        {
            get => cuadros[columna].Text;
            set => cuadros[columna].Text = value ?? "";
        }

        public void Limpiar()
        {
            foreach (var cuadro in cuadros.Values)
            {
                cuadro.Clear();
            }
        }

        /// <summary>Lo que cumple con todos los cuadros escritos, comparando con el dato como se ve en la lista.</summary>
        public List<T> Aplicar<T>(List<T> elementos)
        {
            var condiciones = cuadros
                .Where(c => c.Value.Text.Trim().Length > 0 && c.Key.Visible)
                .Select(c => (Columna: c.Key, Texto: c.Value.Text.Trim(), Propiedad: typeof(T).GetProperty(c.Key.DataPropertyName)))
                .Where(c => c.Propiedad != null)
                .ToList();
            if (condiciones.Count == 0)
            {
                return elementos;
            }
            return elementos.Where(e => condiciones.All(c =>
                Mostrado(c.Propiedad.GetValue(e), c.Columna).IndexOf(c.Texto, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
        }

        private static string Mostrado(object valor, DataGridViewColumn columna)
        {
            string formato = columna.DefaultCellStyle.Format;
            if (valor is IFormattable conFormato && !string.IsNullOrEmpty(formato))
            {
                return conFormato.ToString(formato, CultureInfo.CurrentCulture);
            }
            return valor?.ToString() ?? "";
        }

        private void Ubicar()
        {
            foreach (var par in cuadros)
            {
                var columna = par.Key;
                var cuadro = par.Value;
                var lugar = columna.Visible ? lista.GetColumnDisplayRectangle(columna.Index, false) : Rectangle.Empty;
                if (lugar.Width < 12)
                {
                    cuadro.Visible = false;
                    continue;
                }
                cuadro.Bounds = new Rectangle(lugar.X + 2, altoTitulo, lugar.Width - 4, AltoCuadro - 2);
                cuadro.Visible = true;
            }
        }

        /// <summary>El título va en la parte de arriba del encabezado; abajo queda el cuadro.</summary>
        private void PintarTitulo(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex != -1 || e.ColumnIndex < 0)
            {
                return;
            }
            e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            var columna = lista.Columns[e.ColumnIndex];
            var titulo = new Rectangle(e.CellBounds.X + 2, e.CellBounds.Y, e.CellBounds.Width - 4, altoTitulo);
            string texto = columna.HeaderText;
            if (columna.HeaderCell.SortGlyphDirection != SortOrder.None)
            {
                texto += columna.HeaderCell.SortGlyphDirection == SortOrder.Ascending ? " ▲" : " ▼";
            }
            TextRenderer.DrawText(e.Graphics, texto, e.CellStyle.Font, titulo, e.CellStyle.ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            e.Handled = true;
        }
    }
}
