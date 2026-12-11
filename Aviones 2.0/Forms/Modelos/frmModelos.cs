using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Aviones_2._0.Common;
using Aviones_2._0.Data;
using Aviones_2._0.Data.Repositorios;

namespace Aviones_2._0.Forms.Modelos
{
    /// <summary>Lista de modelos (aviones) con la foto y los materiales del seleccionado.</summary>
    public partial class frmModelos : Form
    {
        private readonly ModeloRepositorio modelos = new ModeloRepositorio();
        private List<Modelo> todos = new List<Modelo>();
        private bool cargando;

        public frmModelos()
        {
            InitializeComponent();
            Estilo.Total(labValorTotal);
            Estilo.Total(labTotal);
            labTotal.Anchor = AnchorStyles.Right;
            Estilo.Grilla(dgvModelos);
            Estilo.Grilla(dgvMateriales);
            dgvModelos.BackgroundColor = BackColor;
            dgvMateriales.BackgroundColor = BackColor;
            Estilo.Botones(botNuevo, botModificar, botEliminar, botImprimir, botImprimirMateriales);
            Estilo.BotonSecundario(botSalir);
            Estilo.SalirAbajoALaDerecha(this, botSalir);
            FondoDeSeccion.Habilitar(this, "modelos");
            OrdenGrilla.Habilitar(dgvModelos, dgvMateriales);
            // Los materiales del modelo terminan en su último renglón: sin renglones vacíos
            ListaPrincipal.HastaElUltimoRenglon(dgvMateriales);
            // Doble clic en cualquier parte del lugar de la foto (no sólo sobre la imagen) la agranda
            tlpDetalle.MouseDoubleClick += (s, e) => { if (e.Y < tlpDetalle.RowStyles[0].Height) picFoto_DoubleClick(s, e); };
            splPrincipal.Panel1.SizeChanged += (s, e) => AcomodarLista();
        }

        /// <summary>Ancho del listado cuando el detalle está a su lado; centrado conserva ese ancho.</summary>
        private int anchoLista;

        /// <summary>
        /// Sin modelo elegido, los filtros y el listado van centrados en la pantalla;
        /// al elegir uno vuelven a su lugar, con el detalle al lado.
        /// </summary>
        private void AcomodarLista()
        {
            if (anchoLista > 0)
            {
                ListaPrincipal.Acomodar(splPrincipal, dgvModelos, anchoLista, ModeloSeleccionado() == null, flpFiltros);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Al mostrarse, la grilla elige sola la primera fila: se deja sin ninguno elegido
            cargando = true;
            dgvModelos.ClearSelection();
            dgvModelos.CurrentCell = null;
            cargando = false;
            MostrarDetalle();
        }

        private void frmModelos_Load(object sender, EventArgs e)
        {
            splPrincipal.SplitterDistance = Math.Max(400, (int)(splPrincipal.Width * 0.45));
            anchoLista = splPrincipal.SplitterDistance;
            Mensajes.Intentar(this, () =>
            {
                var estados = new List<EstadoModelo> { new EstadoModelo { IdEstadoModelo = 0, Nombre = "(Todas)" } };
                estados.AddRange(new EstadoModeloRepositorio().Listar());
                cargando = true;
                cboEstado.DisplayMember = nameof(EstadoModelo.Nombre);
                cboEstado.ValueMember = nameof(EstadoModelo.IdEstadoModelo);
                cboEstado.DataSource = estados;
                cargando = false;
                CargarModelos();
            });
        }

        /// <summary>Lee los modelos de la base y aplica los filtros.</summary>
        private void CargarModelos(int? seleccionar = null)
        {
            int? idSeleccionado = seleccionar ?? ModeloSeleccionado()?.IdModelo;
            todos = modelos.Listar();
            MostrarFiltrados(idSeleccionado);
        }

        private void MostrarFiltrados(int? idSeleccionado)
        {
            int idEstado = cboEstado.SelectedValue is int id ? id : 0;
            string texto = txtBuscar.Text.Trim();
            var lista = todos
                .Where(m => idEstado == 0 || m.IdEstadoModelo == idEstado)
                .Where(m => texto.Length == 0
                            || (m.Nombre ?? "").IndexOf(texto, StringComparison.CurrentCultureIgnoreCase) >= 0
                            || (m.Alias ?? "").IndexOf(texto, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .ToList();

            cargando = true;
            try
            {
                dgvModelos.DataSource = OrdenGrilla.Aplicar(dgvModelos, lista);
                dgvModelos.ClearSelection();
                // Sólo se vuelve a elegir el que estaba elegido; al entrar no hay ninguno y cada uno decide cuál abrir
                dgvModelos.CurrentCell = null;
                var fila = dgvModelos.Rows.Cast<DataGridViewRow>()
                               .FirstOrDefault(r => ((Modelo)r.DataBoundItem).IdModelo == idSeleccionado);
                if (fila != null)
                {
                    dgvModelos.CurrentCell = fila.Cells[colNombre.Index];
                    fila.Selected = true;
                }
            }
            finally
            {
                cargando = false;
            }

            labResumen.Text = $"{lista.Count} modelos";
            labValorTotal.Text = $"Valor total de materiales: $ {Numeros.DineroRedondo(lista.Sum(m => m.ValorMateriales))}";
            MostrarDetalle();
        }

        private Modelo ModeloSeleccionado() =>
            dgvModelos.SelectedRows.Count > 0 ? dgvModelos.SelectedRows[0].DataBoundItem as Modelo : null;

        private void MostrarDetalle()
        {
            var m = ModeloSeleccionado();
            botModificar.Enabled = m != null;
            botEliminar.Enabled = m != null;
            botImprimirMateriales.Enabled = m != null;
            // Sin modelo elegido no se muestra el detalle (foto, materiales, total): aparece al elegir uno
            tlpDetalle.Visible = m != null;
            AcomodarLista();

            if (m == null)
            {
                dgvMateriales.DataSource = null;
                MostrarFoto(null);
                labMateriales.Text = "Materiales";
                labTotal.Text = "Total: $ 0";
                return;
            }

            Mensajes.Intentar(this, () =>
            {
                var materiales = modelos.ListarMateriales(m.IdModelo);
                dgvMateriales.DataSource = OrdenGrilla.Aplicar(dgvMateriales, materiales);
                labMateriales.Text = $"Materiales de {m.Nombre}" + (string.IsNullOrEmpty(m.Alias) ? "" : $" ({m.Alias})");
                labTotal.Text = $"Total: $ {Numeros.DineroRedondo(materiales.Sum(x => x.Subtotal))}";
                MostrarFoto(Imagenes.DesdeBytes(modelos.ObtenerFoto(m.IdModelo)));
            });
        }

        private void Filtro_Changed(object sender, EventArgs e)
        {
            if (!cargando)
            {
                MostrarFiltrados(ModeloSeleccionado()?.IdModelo);
            }
        }

        private void dgvModelos_SelectionChanged(object sender, EventArgs e)
        {
            if (!cargando)
            {
                MostrarDetalle();
            }
        }

        private void dgvModelos_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                botModificar_Click(sender, e);
            }
        }

        private void dgvModelos_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                botModificar_Click(sender, e);
            }
            else if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                botEliminar_Click(sender, e);
            }
        }

        private void MostrarFoto(Image foto)
        {
            Imagenes.Mostrar(picFoto, foto);
            AjustarFoto();
        }

        /// <summary>La foto toma la forma de la imagen dentro de su lugar; sin foto lo ocupa entero con "Sin imagen".</summary>
        private void AjustarFoto()
        {
            Imagenes.AjustarCaja(picFoto, new Size(
                tlpDetalle.ClientSize.Width - picFoto.Margin.Horizontal,
                (int)tlpDetalle.RowStyles[0].Height - picFoto.Margin.Vertical));
        }

        private void tlpDetalle_SizeChanged(object sender, EventArgs e) => AjustarFoto();

        private void picFoto_DoubleClick(object sender, EventArgs e)
        {
            var m = ModeloSeleccionado();
            if (m != null)
            {
                Imagenes.Ampliar(this, picFoto.Image, m.Nombre);
            }
        }

        private void botNuevo_Click(object sender, EventArgs e)
        {
            using (var editor = new frmModeloEditor(null))
            {
                if (editor.ShowDialog(this) == DialogResult.OK)
                {
                    Mensajes.Intentar(this, () => CargarModelos(editor.IdModelo));
                }
            }
        }

        private void botModificar_Click(object sender, EventArgs e)
        {
            var m = ModeloSeleccionado();
            if (m == null)
            {
                return;
            }
            using (var editor = new frmModeloEditor(m.IdModelo))
            {
                if (editor.ShowDialog(this) == DialogResult.OK)
                {
                    Mensajes.Intentar(this, () => CargarModelos(m.IdModelo));
                }
            }
        }

        private void botEliminar_Click(object sender, EventArgs e)
        {
            var m = ModeloSeleccionado();
            if (m == null)
            {
                return;
            }

            if (m.CantidadMateriales == 0)
            {
                if (Mensajes.Confirmar(this, $"¿Eliminar el modelo \"{m.Nombre}\"?", "Eliminar modelo"))
                {
                    Mensajes.Intentar(this, () =>
                    {
                        modelos.Eliminar(m.IdModelo, devolverAlStock: false);
                        CargarModelos();
                    });
                }
                return;
            }

            // Con materiales: se elige cuáles se reciclan y vuelven al stock
            using (var dialogo = new frmEliminarModelo(m))
            {
                if (dialogo.ShowDialog(this) == DialogResult.OK)
                {
                    Mensajes.Intentar(this, () => CargarModelos());
                }
            }
        }

        private void botImprimir_Click(object sender, EventArgs e)
        {
            ImpresionGrilla.VistaPrevia(this, dgvModelos, "Modelos", $"{labResumen.Text}   ·   {labValorTotal.Text}");
        }

        private void botImprimirMateriales_Click(object sender, EventArgs e)
        {
            var m = ModeloSeleccionado();
            if (m != null)
            {
                ImpresionGrilla.VistaPrevia(this, dgvMateriales, labMateriales.Text, labTotal.Text);
            }
        }

        private void botSalir_Click(object sender, EventArgs e) => Close();

        private void frmModelos_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
        }
    }
}
