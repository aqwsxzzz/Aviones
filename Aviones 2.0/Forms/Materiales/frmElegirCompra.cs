using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Aviones_2._0.Common;
using Aviones_2._0.Data;

namespace Aviones_2._0.Forms.Materiales
{
    /// <summary>
    /// Un renglón de la lista de lotes puede juntar varias compras (guardadas por separado, con su fecha y su valor):
    /// para modificar o eliminar hay que elegir cuál.
    /// </summary>
    public class frmElegirCompra : Form
    {
        private readonly DataGridView dgv = new DataGridView { Dock = DockStyle.Fill, Name = "dgvCompras" };

        private frmElegirCompra(RenglonLote renglon, string accion)
        {
            Text = "Elegir la compra";
            Font = new Font("Arial", 12F);
            BackColor = Estilo.Fondo;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(620, 340);
            Padding = new Padding(16);
            Estilo.ColorDeLaSeccion(this);

            var titulo = new Label
            {
                Dock = DockStyle.Top,
                Height = 50,
                Text = $"Este lote junta {renglon.Compras.Count} compras. ¿Cuál quiere {accion}?"
            };
            var elegir = new Button { Text = "ELEGIR", Size = new Size(140, 40), DialogResult = DialogResult.OK };
            var cancelar = new Button { Text = "CANCELAR", Size = new Size(140, 40), DialogResult = DialogResult.Cancel };
            var botones = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
            botones.Controls.Add(cancelar);
            botones.Controls.Add(elegir);
            Estilo.Botones(elegir);
            Estilo.BotonSecundario(cancelar);
            AcceptButton = elegir;
            CancelButton = cancelar;

            dgv.AutoGenerateColumns = false;
            dgv.Columns.Add(Columna(nameof(Lote.FechaIngreso), "Ingreso", "dd/MM/yyyy"));
            dgv.Columns.Add(Columna(nameof(Lote.Cantidad), "Comprado", "0.###"));
            dgv.Columns.Add(Columna(nameof(Lote.DisponibleNuevo), "Queda nuevo", "0.###"));
            dgv.Columns.Add(Columna(nameof(Lote.DisponibleUsado), "Queda usado", "0.###"));
            dgv.Columns.Add(Columna(nameof(Lote.ValorUnitario), "Valor unit.", "N2"));
            Estilo.Grilla(dgv);
            dgv.BackgroundColor = BackColor;
            dgv.DataSource = renglon.Compras.ToList();
            dgv.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) DialogResult = DialogResult.OK; };

            Controls.Add(dgv);
            Controls.Add(titulo);
            Controls.Add(botones);
        }

        private static DataGridViewTextBoxColumn Columna(string propiedad, string titulo, string formato)
        {
            var c = new DataGridViewTextBoxColumn { DataPropertyName = propiedad, HeaderText = titulo, Name = "col" + propiedad, ReadOnly = true };
            c.DefaultCellStyle.Format = formato;
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            return c;
        }

        /// <summary>La compra elegida; null si se cancela.</summary>
        public static Lote Pedir(IWin32Window dueño, RenglonLote renglon, string accion)
        {
            using (var form = new frmElegirCompra(renglon, accion))
            {
                return form.ShowDialog(dueño) == DialogResult.OK && form.dgv.SelectedRows.Count > 0
                    ? form.dgv.SelectedRows[0].DataBoundItem as Lote : null;
            }
        }
    }
}
