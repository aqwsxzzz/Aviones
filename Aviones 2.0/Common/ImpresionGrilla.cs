using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;

namespace Aviones_2._0.Common
{
    /// <summary>
    /// Imprime las columnas visibles de una grilla, con vista previa, repitiendo los títulos en cada página.
    /// Cada columna toma el ancho de su contenido (y de su título en un renglón); la hoja va vertical
    /// y sólo se pone apaisada si no entra. Al mandar a la impresora, vuelve a la pantalla que llamó.
    /// </summary>
    public class ImpresionGrilla
    {
        private readonly DataGridView grilla;
        private readonly string titulo;
        private readonly string pie;
        private readonly Font fuenteTitulo = new Font("Arial", 14F, FontStyle.Bold);
        private Font fuenteEncabezado = new Font("Arial", 8.5F, FontStyle.Bold);
        private Font fuente = new Font("Arial", 8.5F);
        /// <summary>Si el listado no entra en la hoja, la letra se achica hasta acá antes de cortar textos.</summary>
        private const float LetraMinima = 6F;
        private readonly HashSet<DataGridViewColumn> sinImprimir;
        private List<DataGridViewColumn> columnas;
        /// <summary>Ancho natural de cada columna, en centésimas de pulgada (la unidad de la impresión).</summary>
        private float[] naturales;
        private int filaActual;
        private int pagina;

        /// <summary>Espacio a cada lado del texto en una celda.</summary>
        private const float Relleno = 4f;

        private ImpresionGrilla(DataGridView grilla, string titulo, string pie, IEnumerable<DataGridViewColumn> sinImprimir)
        {
            this.grilla = grilla;
            this.titulo = titulo;
            this.pie = pie;
            this.sinImprimir = new HashSet<DataGridViewColumn>(sinImprimir ?? Enumerable.Empty<DataGridViewColumn>());
        }

        /// <summary>Muestra la vista previa. Devuelve si se mandó a la impresora.</summary>
        /// <param name="sinImprimir">Columnas de la pantalla que no van en el papel.</param>
        public static bool VistaPrevia(IWin32Window dueño, DataGridView grilla, string titulo, string pie = null, params DataGridViewColumn[] sinImprimir)
        {
            if (grilla.Rows.Count == 0)
            {
                Mensajes.Aviso(dueño, "No hay nada para imprimir.");
                return false;
            }
            var impresion = new ImpresionGrilla(grilla, titulo, pie, sinImprimir);
            bool impreso = false;
            using (var documento = new PrintDocument { DocumentName = titulo })
            using (var vista = new PrintPreviewDialog { Document = documento, WindowState = FormWindowState.Maximized })
            {
                impresion.Medir();
                documento.DefaultPageSettings.Landscape = impresion.AnchoNatural > AnchoUtil(documento.DefaultPageSettings, false);
                documento.BeginPrint += (s, e) => impresion.Empezar();
                documento.PrintPage += impresion.ImprimirPagina;
                documento.EndPrint += (s, e) =>
                {
                    // La vista previa también "imprime" para dibujarse; sólo la impresora cierra la ventana
                    if (e.PrintAction == PrintAction.PrintToPrinter && !e.Cancel)
                    {
                        impreso = true;
                        vista.BeginInvoke((Action)vista.Close);
                    }
                };
                vista.ShowDialog(dueño);
            }
            return impreso;
        }

        private float AnchoNatural => naturales.Sum();

        private static float AnchoUtil(PageSettings hoja, bool apaisada)
        {
            try
            {
                var tamaño = hoja.PaperSize;
                float ancho = apaisada ? tamaño.Height : tamaño.Width;
                return ancho - hoja.Margins.Left - hoja.Margins.Right;
            }
            catch (InvalidPrinterException)
            {
                return apaisada ? 900f : 650f;   // sin impresora: una hoja carta
            }
        }

        /// <summary>El ancho que necesita cada columna para su título (en un renglón) y su contenido más largo.</summary>
        private void Medir()
        {
            columnas = grilla.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && !sinImprimir.Contains(c)).OrderBy(c => c.DisplayIndex).ToList();
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
            {
                g.PageUnit = GraphicsUnit.Display;   // centésimas de pulgada, como la impresora
                Medir(g);
            }
        }

        private void Medir(Graphics g)
        {
            naturales = new float[columnas.Count];
            for (int i = 0; i < columnas.Count; i++)
            {
                float ancho = g.MeasureString(columnas[i].HeaderText.Trim(), fuenteEncabezado).Width;
                foreach (DataGridViewRow fila in grilla.Rows)
                {
                    string valor = fila.Cells[columnas[i].Index].FormattedValue?.ToString() ?? "";
                    ancho = Math.Max(ancho, g.MeasureString(valor, fuente).Width);
                }
                naturales[i] = (float)Math.Ceiling(ancho + 2 * Relleno + 4);
            }
        }

        private void Empezar()
        {
            filaActual = 0;
            pagina = 0;
        }

        private void ImprimirPagina(object sender, PrintPageEventArgs e)
        {
            pagina++;
            var area = e.MarginBounds;
            var g = e.Graphics;
            float y = area.Top;
            if (pagina == 1)
            {
                Medir(g);   // la impresora mide la letra distinto que la pantalla: se mide con la suya
                // Si no entra, antes que cortar palabras se achica la letra
                while (AnchoNatural > area.Width && fuente.Size > LetraMinima)
                {
                    float tamaño = Math.Max(LetraMinima, fuente.Size - 0.25F);
                    fuente = new Font(fuente.FontFamily, tamaño);
                    fuenteEncabezado = new Font(fuenteEncabezado.FontFamily, tamaño, FontStyle.Bold);
                    Medir(g);
                }
            }

            // Del ancho de su contenido; si no entra ni apaisado, se achican todas por igual
            float escala = Math.Min(1f, area.Width / AnchoNatural);
            float[] anchos = naturales.Select(a => a * escala).ToArray();

            // El listado va centrado en la hoja; el título y la fecha, alineados con sus bordes
            float anchoListado = anchos.Sum();
            float izquierda = area.Left + (area.Width - anchoListado) / 2;
            string fecha = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            float anchoFecha = g.MeasureString(fecha, fuente).Width;
            g.DrawString(titulo, fuenteTitulo, Brushes.Black, izquierda, y);
            if (g.MeasureString(titulo, fuenteTitulo).Width + 12 + anchoFecha <= anchoListado)
            {
                g.DrawString(fecha, fuente, Brushes.Black, izquierda + anchoListado - anchoFecha, y + 4);
                y += fuenteTitulo.GetHeight(g) + 8;
            }
            else
            {
                // En un listado angosto no entran los dos en un renglón: la fecha va debajo del título
                y += fuenteTitulo.GetHeight(g) + 2;
                g.DrawString(fecha, fuente, Brushes.Black, izquierda, y);
                y += fuente.GetHeight(g) + 8;
            }

            bool titulosEnDosRenglones = escala < 1f;
            float altoEncabezado = fuenteEncabezado.GetHeight(g) * (titulosEnDosRenglones ? 2 : 1) + 8;
            float altoFila = fuente.GetHeight(g) + 6;

            using (var formato = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center })
            using (var lapiz = new Pen(Color.Gray, 0.5f))
            {
                if (!titulosEnDosRenglones)
                {
                    formato.FormatFlags |= StringFormatFlags.NoWrap;
                }
                float x = izquierda;
                for (int i = 0; i < columnas.Count; i++)
                {
                    var celda = new RectangleF(x, y, anchos[i], altoEncabezado);
                    g.FillRectangle(Brushes.Gainsboro, celda);
                    g.DrawRectangle(lapiz, celda.X, celda.Y, celda.Width, celda.Height);
                    formato.Alignment = EsNumerica(columnas[i]) ? StringAlignment.Far : StringAlignment.Near;
                    g.DrawString(columnas[i].HeaderText.Trim(), fuenteEncabezado, Brushes.Black, Achicar(celda), formato);
                    x += anchos[i];
                }
                y += altoEncabezado;

                formato.FormatFlags |= StringFormatFlags.NoWrap;
                int hasta = filaActual + RenglonesEnLaHoja(grilla.Rows.Count - filaActual, (int)((area.Bottom - y) / altoFila), pie != null);
                while (filaActual < hasta)
                {
                    var fila = grilla.Rows[filaActual];
                    x = izquierda;
                    for (int i = 0; i < columnas.Count; i++)
                    {
                        var celda = new RectangleF(x, y, anchos[i], altoFila);
                        g.DrawRectangle(lapiz, celda.X, celda.Y, celda.Width, celda.Height);
                        var valor = fila.Cells[columnas[i].Index].FormattedValue?.ToString() ?? "";
                        formato.Alignment = EsNumerica(columnas[i]) ? StringAlignment.Far : StringAlignment.Near;
                        g.DrawString(valor, fuente, Brushes.Black, Achicar(celda), formato);
                        x += anchos[i];
                    }
                    y += altoFila;
                    filaActual++;
                }
            }

            e.HasMorePages = filaActual < grilla.Rows.Count;
            if (pie != null && !e.HasMorePages)
            {
                // Los totales, una sola vez: dos renglones después del último
                float xPie = Math.Max(area.Left, Math.Min(izquierda, area.Right - g.MeasureString(pie, fuente).Width));
                g.DrawString(pie, fuente, Brushes.Black, xPie, y + SeparacionPie * altoFila);
            }
            g.DrawString("Página " + pagina, fuente, Brushes.Black, izquierda, area.Bottom + 6);
        }

        /// <summary>Renglones vacíos entre el listado y los totales.</summary>
        private const int SeparacionPie = 2;

        /// <summary>
        /// Cuántos renglones van en esta hoja. Si entran todos los que quedan pero no los totales debajo,
        /// los dos últimos pasan a la hoja siguiente, para que los totales no salgan solos.
        /// </summary>
        public static int RenglonesEnLaHoja(int quedan, int entran, bool conPie)
        {
            entran = Math.Max(1, entran);
            if (quedan > entran)
            {
                return entran;
            }
            return conPie && quedan + SeparacionPie + 1 > entran && quedan > 2 ? quedan - 2 : quedan;
        }

        private static RectangleF Achicar(RectangleF r) => new RectangleF(r.X + Relleno, r.Y, r.Width - 2 * Relleno, r.Height);

        private static bool EsNumerica(DataGridViewColumn c) =>
            c.DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight;
    }
}
