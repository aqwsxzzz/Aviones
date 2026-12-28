using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Aviones_2._0.Common;
using Aviones_2._0.Data;
using Aviones_2._0.Data.Repositorios;
using Aviones_2._0.Forms.Comun;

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
            botFondo = FondoDeSeccion.Habilitar(this, "modelos");
            OrdenGrilla.Habilitar(dgvModelos, dgvMateriales);
            // Los materiales del modelo terminan en su último renglón: sin renglones vacíos
            ListaPrincipal.HastaElUltimoRenglon(dgvMateriales);
            // Doble clic en cualquier parte del lugar de la foto (no sólo sobre la imagen) la agranda
            tlpDetalle.MouseDoubleClick += (s, e) => { if (e.Y < tlpDetalle.RowStyles[0].Height) picFoto_DoubleClick(s, e); };
            splPrincipal.Panel1.SizeChanged += (s, e) => AcomodarLista();

            // Los materiales del modelo se agregan, cambian y quitan desde acá, como los lotes en Materiales
            foreach (var b in new[] { botQuitarMaterial, botModificarMaterial, botAgregarMaterial })
            {
                b.Size = new Size(150, 34);
                b.Margin = new Padding(3, 3, 3, 3);
                flpDetalleBotones.Controls.Add(b);
            }
            botImprimirMateriales.Margin = new Padding(3, 3, 40, 3);
            Estilo.Botones(botAgregarMaterial, botModificarMaterial, botQuitarMaterial);
            botAgregarMaterial.Click += (s, e) => AgregarMateriales();
            botModificarMaterial.Click += (s, e) => CambiarCantidad();
            botQuitarMaterial.Click += (s, e) => QuitarMaterial();
            dgvMateriales.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) CambiarCantidad(); };
            dgvMateriales.SelectionChanged += (s, e) => ActualizarBotonesMaterial();
        }

        private readonly Button botAgregarMaterial = new Button { Text = "Agregar material" };
        private readonly Button botModificarMaterial = new Button { Text = "Modificar material" };
        private readonly Button botQuitarMaterial = new Button { Text = "Quitar material" };
        private readonly LoteRepositorio lotes = new LoteRepositorio();
        private readonly Button botFondo;

        /// <summary>
        /// Abre el alta o la modificación de un modelo. Mientras está abierta no se ven los botones y totales
        /// de abajo: son de esta pantalla, que no se puede usar, y asomaban alrededor de la ventana.
        /// </summary>
        private DialogResult AbrirEditor(frmModeloEditor editor)
        {
            var resultado = DialogResult.Cancel;
            Estilo.EsconderMientras(() => resultado = editor.ShowDialog(this), flpDetalleBotones, flpResumen, flpBotones, botSalir, botFondo);
            return resultado;
        }

        private MaterialDeModelo MaterialElegido() =>
            dgvMateriales.Visible && dgvMateriales.SelectedRows.Count > 0 ? dgvMateriales.SelectedRows[0].DataBoundItem as MaterialDeModelo : null;

        private void ActualizarBotonesMaterial()
        {
            botModificarMaterial.Enabled = botQuitarMaterial.Enabled = MaterialElegido() != null;
        }

        private static string Nombre(MaterialDeModelo x) =>
            string.Join(" ", new[] { x.Grupo, x.Caracteristica, x.Medidas }.Where(t => !string.IsNullOrWhiteSpace(t)));

        /// <summary>Elige lotes (uno o varios) y los asigna al modelo; se guarda al cerrar la ventana de elegir.</summary>
        private void AgregarMateriales()
        {
            var m = ModeloSeleccionado();
            if (m == null)
            {
                return;
            }
            var elegidos = new List<FilaMaterial>();
            decimal Pendiente(int idLote, string estado) => elegidos.Where(f => f.IdLote == idLote && f.Estado == estado).Sum(f => f.Cantidad);
            decimal PendienteMaterial(int idMaterial) => elegidos.Where(f => f.IdMaterial == idMaterial).Sum(f => f.Cantidad);
            void Agregar(FilaMaterial fila)
            {
                var igual = elegidos.FirstOrDefault(f => f.IdLote == fila.IdLote && f.Estado == fila.Estado);
                if (igual != null)
                {
                    igual.Cantidad += fila.Cantidad;
                }
                else
                {
                    elegidos.Add(fila);
                }
            }
            using (var picker = new frmElegirLote(Pendiente, PendienteMaterial, Agregar))
            {
                picker.ShowDialog(this);
            }
            if (elegidos.Count == 0)
            {
                return;
            }
            Dictionary<int, decimal> antes = null;
            Mensajes.Intentar(this, () => antes = Agotados.Antes(elegidos.Select(f => f.IdMaterial)));
            bool guardado = Mensajes.Intentar(this, () =>
            {
                var cambios = new CambiosDeMateriales();
                cambios.Agregados.AddRange(elegidos.Select(f => new LoteAsignado(f.IdLote, f.Cantidad, f.Estado)));
                modelos.Guardar(modelos.Obtener(m.IdModelo), cambios);
            });
            Recargar(m.IdModelo, guardado ? antes : null);
        }

        /// <summary>Cambia cuánto usa el modelo; si baja, pregunta qué pasa con lo que sale.</summary>
        private void CambiarCantidad()
        {
            var m = ModeloSeleccionado();
            var x = MaterialElegido();
            if (m == null || x == null)
            {
                return;
            }
            Lote lote = null;
            if (!Mensajes.Intentar(this, () => lote = lotes.Obtener(x.IdLote)) || lote == null)
            {
                return;
            }
            decimal maximo = x.Cantidad + (x.Estado == EstadosMaterial.Usado ? lote.DisponibleUsado : lote.DisponibleNuevo);
            var nueva = frmCantidad.Pedir(this, "Modificar material",
                $"¿Cuánto de \"{Nombre(x)}\" usa el modelo? ({x.TipoUnidad})", x.Cantidad, maximo);
            if (!nueva.HasValue || nueva.Value == x.Cantidad)
            {
                return;
            }
            var devolucion = Devolucion.Nada;
            if (nueva.Value < x.Cantidad)
            {
                var d = frmDestino.Pedir(this, Nombre(x), x.Cantidad - nueva.Value, x.TipoUnidad, x.Estado);
                if (!d.HasValue)
                {
                    return;
                }
                devolucion = d.Value;
            }
            Dictionary<int, decimal> antes = null;
            Mensajes.Intentar(this, () => antes = Agotados.Antes(new[] { x.IdMaterial }));
            bool guardado = Mensajes.Intentar(this, () => modelos.CambiarCantidad(x.IdMaterialModelo, nueva.Value, devolucion));
            Recargar(m.IdModelo, guardado ? antes : null);
        }

        /// <summary>Quita el material del modelo; pregunta cuánto vuelve al stock (nuevo o usado) y cuánto se descarta.</summary>
        private void QuitarMaterial()
        {
            var m = ModeloSeleccionado();
            var x = MaterialElegido();
            if (m == null || x == null)
            {
                return;
            }
            var devolucion = frmDestino.Pedir(this, Nombre(x), x.Cantidad, x.TipoUnidad, x.Estado);
            if (!devolucion.HasValue)
            {
                return;
            }
            Mensajes.Intentar(this, () => modelos.QuitarMaterial(x.IdMaterialModelo, devolucion.Value));
            Recargar(m.IdModelo, null);
        }

        private void Recargar(int idModelo, Dictionary<int, decimal> antes)
        {
            Mensajes.Intentar(this, () => CargarModelos(idModelo));
            if (antes != null)
            {
                Agotados.Revisar(this, antes);
            }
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
            Estilo.SalirORegresar(botSalir, m != null);
            botModificar.Enabled = m != null;
            botEliminar.Enabled = m != null;
            botImprimirMateriales.Enabled = m != null;
            botAgregarMaterial.Enabled = m != null;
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
                // Sin materiales no se muestra la lista vacía: sólo el título lo dice, y de los botones queda Agregar
                dgvMateriales.Visible = materiales.Count > 0;
                botModificarMaterial.Visible = botQuitarMaterial.Visible = botImprimirMateriales.Visible = materiales.Count > 0;
                string nombre = m.Nombre + (string.IsNullOrEmpty(m.Alias) ? "" : $" ({m.Alias})");
                labMateriales.Text = materiales.Count > 0 ? $"Materiales de {nombre}" : $"{nombre} no tiene materiales";
                labTotal.Text = $"Total: $ {Numeros.DineroRedondo(materiales.Sum(x => x.Subtotal))}";
                MostrarFoto(Imagenes.DesdeBytes(modelos.ObtenerFoto(m.IdModelo)));
            });
            ActualizarBotonesMaterial();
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
                if (AbrirEditor(editor) == DialogResult.OK)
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
                if (AbrirEditor(editor) == DialogResult.OK)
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

        private void botSalir_Click(object sender, EventArgs e) => SalirORegresar();

        /// <summary>Con un modelo elegido vuelve al listado, sin ninguno elegido; en el listado, sale de Modelos.</summary>
        private void SalirORegresar()
        {
            if (ModeloSeleccionado() == null)
            {
                Close();
                return;
            }
            cargando = true;
            dgvModelos.ClearSelection();
            dgvModelos.CurrentCell = null;
            cargando = false;
            MostrarDetalle();
        }

        private void frmModelos_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                SalirORegresar();
            }
        }
    }
}
