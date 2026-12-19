using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Aviones_2._0.Common;
using Aviones_2._0.Data;
using Aviones_2._0.Data.Repositorios;
using Aviones_2._0.Forms.Comun;
using Aviones_2._0.Forms.Compras;

namespace Aviones_2._0.Forms.Materiales
{
    /// <summary>
    /// Lista de todos los materiales con su stock, filtros, y el detalle del seleccionado:
    /// foto, lotes y en qué modelos se usa.
    /// </summary>
    public partial class frmMateriales : Form
    {
        private readonly MaterialRepositorio materiales = new MaterialRepositorio();
        private readonly LoteRepositorio lotes = new LoteRepositorio();
        private readonly FamiliaRepositorio familias = new FamiliaRepositorio();
        private readonly TipoUnidadRepositorio tipos = new TipoUnidadRepositorio();

        /// <summary>Evita recargar mientras se llenan los controles por código.</summary>
        private bool cargando;

        /// <summary>El alta de un material, abierta al costado del listado mientras se carga; null si no hay.</summary>
        private frmMaterialEditor alta;

        /// <summary>Ancho del listado cuando el detalle está a su lado; centrado conserva ese ancho.</summary>
        private int anchoLista;

        public frmMateriales()
        {
            InitializeComponent();
            Estilo.Grilla(dgvMateriales);
            Estilo.Grilla(dgvLotes);
            Estilo.Grilla(dgvUsos);
            Estilo.Total(labValor);
            Estilo.Botones(botNuevo, botModificar, botEliminar, botInforme, botImprimir,
                botAgregarLote, botModificarLote, botEliminarLote);
            Estilo.BotonSecundario(botSalir);
            Estilo.SalirAbajoALaDerecha(this, botSalir);
            FondoDeSeccion.Habilitar(this, "materiales");
            dgvLotes.SelectionChanged += (s, e) => ActualizarBotonesLote();
            // Ubicación más ancha: ahí va "Modelo" y el nombre del avión
            colLoteUbicacion.FillWeight = 400F;
            colLoteFabricante.MinimumWidth = 65;
            colLoteValor.MinimumWidth = 52;
            foreach (var c in new[] { colLoteCantidad, colLoteNuevo, colLoteUsado })
            {
                c.Width = 40;
            }
            // Lo que está en un modelo, en cursiva y sin fecha de ingreso (no es un ingreso)
            var cursiva = new Font(dgvLotes.Font, FontStyle.Italic);
            dgvLotes.Disposed += (s, e) => cursiva.Dispose();
            dgvLotes.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && dgvLotes.Rows[e.RowIndex].DataBoundItem is Lote l && l.EnModelo != null)
                {
                    e.CellStyle.Font = cursiva;
                    if (dgvLotes.Columns[e.ColumnIndex] == colLoteFecha)
                    {
                        e.Value = "";
                        e.FormattingApplied = true;
                    }
                }
            };
            OrdenGrilla.Habilitar(dgvMateriales, dgvLotes, dgvUsos);

            // El recuadro Valor termina donde termina el listado
            dgvMateriales.SizeChanged += (s, e) => AlinearValor();
            dgvMateriales.LocationChanged += (s, e) => AlinearValor();
            labResumen.SizeChanged += (s, e) => AlinearValor();
            flpResumen.LocationChanged += (s, e) => AlinearValor();
            // La foto más grande y los lotes más abajo (casi nunca son más de 3 o 4)
            tlpDetalle.RowStyles[0].Height = 310F;
            // Doble clic en cualquier parte del lugar de la foto (no sólo sobre la imagen) la agranda
            tlpDetalle.MouseDoubleClick += (s, e) => { if (e.Y < tlpDetalle.RowStyles[0].Height) picFoto_DoubleClick(s, e); };
            // Los botones de los lotes, contra el borde derecho de la lista de lotes
            flpBotonesLote.Dock = DockStyle.None;
            flpBotonesLote.Anchor = AnchorStyles.Right;
            // La columna Valor no necesita tanto lugar
            colValorDisponible.FillWeight = 45F;
            colValorDisponible.MinimumWidth = 60;
            colValorDisponible.HeaderText = "Valor total";
            // Con Fabricante y Ubicación agregados, las columnas de números ceden lugar a las de texto
            foreach (var numero in new[] { colCantidad, colDispNuevo, colDispUsado, colDisponible })
            {
                numero.FillWeight = 40F;
            }
            colUnidad.FillWeight = 55F;
            int despues = colDisponible.Index + 1;
            dgvMateriales.Columns.Insert(despues, colFabricanteLotes);
            dgvMateriales.Columns.Insert(despues + 1, colUbicacionLotes);
            dgvMateriales.Columns.Insert(despues + 2, colValorUnitario);
            // Sin Nuevo ni Usado; en su lugar, si tiene foto (doble clic la muestra grande)
            colDispNuevo.Visible = false;
            colDispUsado.Visible = false;
            colFotoLista.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            dgvMateriales.Columns.Insert(colCantidad.Index + 1, colFotoLista);
            // Un cuadro para filtrar debajo de cada título (Color = X, Familia = A y Grupo = B...)
            filtroColumnas = new FiltroPorColumna(dgvMateriales, dgvMateriales.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList());
            filtroColumnas.Cambio += (s, e) => { if (!cargando) { timBuscar.Stop(); timBuscar.Start(); } };
            // La lista de familias, con letra grande como los demás listados
            cboFamilia.Font = new Font("Arial", 12F);
            labValor.SizeChanged += (s, e) => AlinearValor();
            splPrincipal.Panel1.SizeChanged += (s, e) => AcomodarLista();
        }

        private void frmMateriales_Load(object sender, EventArgs e)
        {
            splPrincipal.SplitterDistance = Math.Max(400, (int)(splPrincipal.Width * 0.72));
            anchoLista = splPrincipal.SplitterDistance;
            Mensajes.Intentar(this, () =>
            {
                CargarFamilias();
                CargarMateriales();
            });
        }

        #region Carga

        private void CargarFamilias()
        {
            int actual = cboFamilia.SelectedValue is int id ? id : 0;
            var lista = new List<Familia> { new Familia { IdFamilia = 0, Nombre = "(Todas)" } };
            lista.AddRange(familias.Listar());

            cargando = true;
            try
            {
                cboFamilia.DisplayMember = nameof(Familia.Nombre);
                cboFamilia.ValueMember = nameof(Familia.IdFamilia);
                cboFamilia.DataSource = lista;
                cboFamilia.SelectedValue = lista.Any(f => f.IdFamilia == actual) ? actual : 0;
            }
            finally
            {
                cargando = false;
            }
        }

        private FiltroMateriales FiltroActual() => new FiltroMateriales
        {
            IdFamilia = cboFamilia.SelectedValue is int id && id > 0 ? id : (int?)null,
            Texto = txtBuscar.Text,
            SoloSinStock = chkSinStock.Checked,
            SoloAComprar = chkAComprar.Checked
        };

        /// <summary>Recarga la lista manteniendo (o eligiendo) el material seleccionado.</summary>
        private void CargarMateriales(int? seleccionar = null)
        {
            int? idSeleccionado = seleccionar ?? MaterialSeleccionado()?.IdMaterial;
            var lista = filtroColumnas.Aplicar(materiales.ListarStock(FiltroActual()));

            cargando = true;
            try
            {
                dgvMateriales.DataSource = OrdenGrilla.Aplicar(dgvMateriales, lista);
                dgvMateriales.ClearSelection();
                var fila = dgvMateriales.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(r => ((MaterialStock)r.DataBoundItem).IdMaterial == idSeleccionado);
                // Sin uno a recordar no se elige ninguno: cada uno decide cuál abrir
                dgvMateriales.CurrentCell = null;
                if (fila != null)
                {
                    dgvMateriales.CurrentCell = fila.Cells[colGrupo.Index];
                    fila.Selected = true;
                }
            }
            finally
            {
                cargando = false;
            }

            int sinStock = lista.Count(m => m.Disponible == 0);
            decimal valor = lista.Sum(m => m.Valor);
            decimal usado = lista.Sum(m => m.DisponibleUsado);
            var partes = new List<string> { $"{lista.Count} materiales", $"{sinStock} sin stock" };
            if (usado > 0) partes.Add($"{lista.Count(m => m.DisponibleUsado > 0)} con stock usado");
            if (lista.Any(m => !m.SeRepone)) partes.Add($"{lista.Count(m => !m.SeRepone)} no se reponen (en cursiva)");
            labResumen.Text = string.Join("   ·   ", partes);
            labValor.Text = $"Valor: $ {Numeros.DineroRedondo(valor)}";

            MostrarDetalle();
        }

        private MaterialStock MaterialSeleccionado() =>
            dgvMateriales.SelectedRows.Count > 0 ? dgvMateriales.SelectedRows[0].DataBoundItem as MaterialStock : null;

        /// <summary>El lote elegido; los renglones de lo que está en un modelo no cuentan (se cambian desde Modelos).</summary>
        private Lote LoteSeleccionado() =>
            dgvLotes.SelectedRows.Count > 0 && dgvLotes.SelectedRows[0].DataBoundItem is Lote l && l.EnModelo == null ? l : null;

        /// <summary>
        /// Lo que está puesto en cada modelo, como un renglón más de la lista de lotes: Ubicación "Modelo X",
        /// usado, con lo que tiene puesto. Se toman los datos del lote de donde salió.
        /// </summary>
        private static List<Lote> EnModelos(List<Lote> listaLotes, List<UsoDeMaterial> usos) =>
            usos.GroupBy(u => new { u.IdModelo, u.Modelo, u.IdLote })
                .Select(g =>
                {
                    var origen = listaLotes.FirstOrDefault(l => l.IdLote == g.Key.IdLote);
                    decimal cantidad = g.Sum(u => u.Cantidad);
                    return new Lote
                    {
                        IdLote = g.Key.IdLote,
                        EnModelo = g.Key.Modelo,
                        Fabricante = origen?.Fabricante,
                        Ubicacion = "Modelo " + g.Key.Modelo,
                        CompradoUsado = true,
                        Cantidad = cantidad,
                        DisponibleUsado = cantidad,
                        ValorUnitario = origen?.ValorUnitario ?? 0,
                        FechaIngreso = origen?.FechaIngreso ?? DateTime.Today
                    };
                })
                .OrderBy(l => l.EnModelo)
                .ToList();

        private void MostrarDetalle()
        {
            var m = MaterialSeleccionado();
            bool hay = m != null;
            botModificar.Enabled = hay;
            botEliminar.Enabled = hay;
            botAgregarLote.Enabled = hay;
            // Sin material elegido no se muestra el detalle (foto, lotes, modelos): aparece al elegir uno.
            // Con el alta abierta, en ese lugar está la ventana del alta.
            tlpDetalle.Visible = hay && alta == null;

            // La nota del material, en un recuadro debajo de la foto
            labNota.Text = m?.Nota;
            labNota.Visible = !string.IsNullOrEmpty(m?.Nota);

            if (!hay)
            {
                dgvLotes.DataSource = null;
                dgvUsos.DataSource = null;
                MostrarFoto(null);
                labLotes.Text = "Lotes (ingresos)";
                labUsos.Text = "Usado en modelos";
            }
            else
            {
                Mensajes.Intentar(this, () =>
                {
                    var listaLotes = lotes.ListarPorMaterial(m.IdMaterial);
                    labLotes.Text = $"Lotes de {Descripcion(m)} ({listaLotes.Count})";
                    // Después de los lotes, lo que está puesto en cada modelo (en cursiva)
                    var usos = materiales.ListarUsos(m.IdMaterial);
                    dgvLotes.DataSource = OrdenGrilla.Aplicar(dgvLotes, listaLotes).Concat(EnModelos(listaLotes, usos)).ToList();
                    // Lo que está en modelos ya se ve en la lista de lotes: la lista aparte no hace falta
                    labUsos.Visible = dgvUsos.Visible = false;

                    MostrarFoto(Imagenes.DesdeBytes(materiales.ObtenerImagen(m.IdMaterial)));
                });
            }

            ActualizarBotonesLote();
            AcomodarLista();
        }

        /// <summary>
        /// Sin nada elegido (y sin el alta abierta) el listado va centrado en la pantalla, con su ancho de siempre;
        /// al elegir un material vuelve a la izquierda, con el detalle al lado.
        /// </summary>
        private void AcomodarLista()
        {
            if (anchoLista == 0)
            {
                return;
            }
            bool centrada = MaterialSeleccionado() == null && alta == null;
            // Con el alta abierta al costado, el listado se angosta para terminar antes de la ventana
            int ancho = anchoLista;
            if (alta != null && alta.Visible)
            {
                int hastaElAlta = PointToClient(new Point(alta.Left, 0)).X - splPrincipal.Left - 16;
                ancho = Math.Max(400, Math.Min(anchoLista, hastaElAlta));
            }
            if (!centrada && splPrincipal.SplitterDistance != ancho)
            {
                splPrincipal.SplitterDistance = ancho;
            }
            ListaPrincipal.Acomodar(splPrincipal, dgvMateriales, anchoLista, centrada, flpFiltros, flpResumen);
            AlinearValor();
        }

        /// <summary>El recuadro Valor, a la derecha, terminando donde termina el listado.</summary>
        private void AlinearValor()
        {
            if (!IsHandleCreated || !labValor.IsHandleCreated)
            {
                return;
            }
            int finLista = PointToClient(dgvMateriales.PointToScreen(new Point(dgvMateriales.Width, 0))).X;
            int finResumen = PointToClient(labResumen.PointToScreen(new Point(labResumen.Width, 0))).X + labResumen.Margin.Right;
            int izquierda = Math.Max(16, finLista - finResumen - labValor.Width - labValor.Margin.Right);
            if (labValor.Margin.Left != izquierda)
            {
                labValor.Margin = new Padding(izquierda, labValor.Margin.Top, labValor.Margin.Right, labValor.Margin.Bottom);
            }
        }

        private void ActualizarBotonesLote()
        {
            bool hayLote = LoteSeleccionado() != null;
            botModificarLote.Enabled = hayLote;
            botEliminarLote.Enabled = hayLote;
        }

        private static string Descripcion(MaterialStock m) =>
            string.Join(" ", new[] { m.Grupo, m.Caracteristica, m.Medidas }.Where(s => !string.IsNullOrWhiteSpace(s)));

        #endregion

        #region Filtros

        private void Filtro_Changed(object sender, EventArgs e)
        {
            if (!cargando)
            {
                Mensajes.Intentar(this, () => CargarMateriales());
            }
        }

        private void txtBuscar_TextChanged(object sender, EventArgs e)
        {
            // Espera a que se deje de escribir para no consultar en cada tecla
            timBuscar.Stop();
            timBuscar.Start();
        }

        private void timBuscar_Tick(object sender, EventArgs e)
        {
            timBuscar.Stop();
            Filtro_Changed(sender, e);
        }

        private void botLimpiarFiltros_Click(object sender, EventArgs e)
        {
            LimpiarFiltros();
            Mensajes.Intentar(this, () => CargarMateriales());
        }

        private void LimpiarFiltros()
        {
            cargando = true;
            try
            {
                cboFamilia.SelectedValue = 0;
                txtBuscar.Clear();
                chkSinStock.Checked = false;
                chkAComprar.Checked = false;
                filtroColumnas.Limpiar();
                timBuscar.Stop();
            }
            finally
            {
                cargando = false;
            }
        }

        #endregion

        #region Grilla

        private void dgvMateriales_SelectionChanged(object sender, EventArgs e)
        {
            if (!cargando)
            {
                MostrarDetalle();
            }
        }

        private void dgvMateriales_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !(dgvMateriales.Rows[e.RowIndex].DataBoundItem is MaterialStock m))
            {
                return;
            }
            if (m.Disponible == 0)
            {
                e.CellStyle.ForeColor = Estilo.SinStock;
            }
            if (!m.SeRepone)
            {
                e.CellStyle.Font = Cursiva(e.CellStyle.Font);
            }
            // En la madera, Color y Medidas son medidas: a la derecha se comparan mejor
            if ((e.ColumnIndex == colColor.Index || e.ColumnIndex == colMedidas.Index)
                && (m.Familia ?? "").Trim().StartsWith("Madera", StringComparison.CurrentCultureIgnoreCase))
            {
                e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }

        // Sólo en este listado: de qué fabricante es y dónde está, y el valor unitario junto al total
        private readonly DataGridViewTextBoxColumn colFabricanteLotes = ColumnaExtra(nameof(MaterialStock.Fabricante), "Fabricante", 75);
        private readonly DataGridViewTextBoxColumn colUbicacionLotes = ColumnaExtra(nameof(MaterialStock.Ubicacion), "Ubicación", 75);
        private readonly DataGridViewTextBoxColumn colValorUnitario = ColumnaExtra(nameof(MaterialStock.ValorUnitario), "Valor", 45, "N2");
        private readonly DataGridViewTextBoxColumn colFotoLista = ColumnaExtra(nameof(MaterialStock.Foto), "Foto", 35);
        private FiltroPorColumna filtroColumnas;

        private static DataGridViewTextBoxColumn ColumnaExtra(string propiedad, string titulo, float peso, string formato = null)
        {
            var c = new DataGridViewTextBoxColumn
            {
                DataPropertyName = propiedad, HeaderText = titulo, FillWeight = peso, MinimumWidth = 55, Name = "col" + propiedad + "Lista"
            };
            if (formato != null)
            {
                c.DefaultCellStyle.Format = formato;
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            return c;
        }

        private readonly Dictionary<Font, Font> cursivas = new Dictionary<Font, Font>();

        /// <summary>La misma letra en cursiva, creada una sola vez.</summary>
        private Font Cursiva(Font letra)
        {
            if (!cursivas.TryGetValue(letra, out var cursiva))
            {
                cursivas[letra] = cursiva = new Font(letra, letra.Style | FontStyle.Italic);
            }
            return cursiva;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Al mostrarse, la grilla elige sola la primera fila: se deja sin ninguno elegido
            cargando = true;
            dgvMateriales.ClearSelection();
            dgvMateriales.CurrentCell = null;
            cargando = false;
            MostrarDetalle();
        }

        private void dgvMateriales_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }
            // Con el alta abierta, el doble clic copia ese dato al material nuevo
            if (alta != null)
            {
                if (e.ColumnIndex >= 0 && dgvMateriales.Rows[e.RowIndex].DataBoundItem is MaterialStock m)
                {
                    alta.Copiar(m, dgvMateriales.Columns[e.ColumnIndex].DataPropertyName);
                }
                return;
            }
            // Doble clic en la columna Foto: la foto a pantalla completa
            if (e.ColumnIndex == colFotoLista.Index && dgvMateriales.Rows[e.RowIndex].DataBoundItem is MaterialStock conFoto)
            {
                if (conFoto.TieneFoto)
                {
                    Image foto = null;
                    Mensajes.Intentar(this, () => foto = Imagenes.DesdeBytes(materiales.ObtenerImagen(conFoto.IdMaterial)));
                    using (foto)
                    {
                        Imagenes.Ampliar(this, foto, Descripcion(conFoto));
                    }
                }
                return;
            }
            botModificar_Click(sender, e);
        }

        private void dgvMateriales_KeyDown(object sender, KeyEventArgs e)
        {
            if (alta != null)
            {
                // Con el alta abierta, Enter copia el dato de la casilla elegida (como el doble clic)
                var celda = dgvMateriales.CurrentCell;
                if (e.KeyCode == Keys.Enter && celda != null && celda.OwningRow.DataBoundItem is MaterialStock m)
                {
                    e.Handled = true;
                    alta.Copiar(m, celda.OwningColumn.DataPropertyName);
                }
                return;
            }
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

        private void tlpDetalle_SizeChanged(object sender, EventArgs e)
        {
            AjustarFoto();
            // La nota corta los renglones al ancho del panel
            labNota.MaximumSize = new Size(Math.Max(100, tlpDetalle.ClientSize.Width - labNota.Margin.Horizontal), 0);
        }

        private void picFoto_DoubleClick(object sender, EventArgs e)
        {
            var m = MaterialSeleccionado();
            if (m != null)
            {
                Imagenes.Ampliar(this, picFoto.Image, Descripcion(m));
            }
        }

        #endregion

        #region Materiales

        private void botNuevo_Click(object sender, EventArgs e)
        {
            // Un material nuevo: el listado queda sin ninguno elegido (y sin foto) mientras se carga
            cargando = true;
            dgvMateriales.ClearSelection();
            dgvMateriales.CurrentCell = null;
            cargando = false;
            MostrarDetalle();

            if (alta != null)
            {
                alta.Activate();
                return;
            }

            // El alta se abre al costado, sin tapar el listado: elegida la familia, el listado muestra sólo esa,
            // y con doble clic en una casilla se copia ese dato al alta (muchos se repiten de un material a otro).
            int? familia = cboFamilia.SelectedValue is int id && id > 0 ? id : (int?)null;
            familiaAntesDelAlta = cboFamilia.SelectedValue as int?;
            // Sin el renglón blanco del título ni la X: se cierra con CANCELAR (o Esc)
            alta = new frmMaterialEditor(null, familia) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None };
            alta.FamiliaElegida += FiltrarFamilia;
            alta.Load += (s, a) =>
            {
                // A la derecha, arrancando a la altura del listado
                var area = Screen.FromControl(this).WorkingArea;
                int arriba = dgvMateriales.PointToScreen(Point.Empty).Y;
                // Del mismo largo que el listado
                alta.MinimumSize = new Size(0, Math.Min(dgvMateriales.Height, area.Height - 24));
                alta.Location = new Point(area.Right - alta.Width - 12, Math.Max(area.Top, Math.Min(arriba, area.Bottom - alta.Height)));
                // Un azul más oscuro que el de la pantalla, para que se distinga del listado
                Estilo.CambiarFondo(alta, Color.FromArgb((int)(BackColor.R * 0.82), (int)(BackColor.G * 0.86), (int)(BackColor.B * 0.92)));
            };
            alta.FormClosed += (s, a) => AltaCerrada();
            flpBotones.Enabled = false;
            botSalir.Visible = false;   // mientras se carga el material nuevo, SALIR no se muestra
            // Mientras se pasan datos al alta, tocar el listado no lo pinta de azul
            dgvMateriales.DefaultCellStyle.SelectionBackColor = dgvMateriales.DefaultCellStyle.BackColor;
            dgvMateriales.DefaultCellStyle.SelectionForeColor = Color.Black;
            MostrarDetalle();
            alta.Show(this);
            AcomodarLista();   // ya ubicada la ventana, el listado se angosta hasta ella
        }

        /// <summary>El filtro de familia que había antes de abrir el alta, para volver a él si se cancela.</summary>
        private int? familiaAntesDelAlta;

        private void FiltrarFamilia(int idFamilia)
        {
            if (!(cboFamilia.SelectedValue is int actual) || actual != idFamilia)
            {
                cboFamilia.SelectedValue = idFamilia;   // recarga el listado con esa familia
            }
        }

        private void AltaCerrada()
        {
            // Guardado: tiene Id (el resultado de una ventana que no bloquea no queda al cerrarla)
            int idNuevo = alta.IdMaterial;
            alta.Dispose();
            alta = null;
            flpBotones.Enabled = true;
            botSalir.Visible = true;
            Estilo.ColoresDeSeleccion(dgvMateriales);
            Mensajes.Intentar(this, () =>
            {
                CargarFamilias();
                // Guardado, vuelve al listado general; cancelado, a como estaba. En los dos casos sin nada
                // elegido (el listado queda centrado) y con el total del listado que se ve.
                if (idNuevo > 0)
                {
                    LimpiarFiltros();
                }
                else
                {
                    cargando = true;
                    cboFamilia.SelectedValue = familiaAntesDelAlta ?? 0;
                    cargando = false;
                }
                CargarMateriales();
                cargando = true;
                dgvMateriales.ClearSelection();
                dgvMateriales.CurrentCell = null;
                cargando = false;
                splPrincipal.SplitterDistance = anchoLista;
                MostrarDetalle();
            });
            Activate();
        }

        private void botModificar_Click(object sender, EventArgs e)
        {
            var m = MaterialSeleccionado();
            if (m == null)
            {
                return;
            }
            using (var editor = new frmMaterialEditor(m.IdMaterial, null))
            {
                editor.ShowDialog(this);
                Mensajes.Intentar(this, () =>
                {
                    CargarFamilias();
                    CargarMateriales(m.IdMaterial);
                });
            }
        }

        private void botEliminar_Click(object sender, EventArgs e)
        {
            var m = MaterialSeleccionado();
            if (m == null)
            {
                return;
            }

            List<UsoDeMaterial> usos = null;
            if (!Mensajes.Intentar(this, () => usos = materiales.ListarUsos(m.IdMaterial)))
            {
                return;
            }

            string pregunta = usos.Count == 0
                ? $"¿Eliminar \"{Descripcion(m)}\" y sus {m.CantidadLotes} lotes?"
                : $"\"{Descripcion(m)}\" se usa en: {string.Join(", ", usos.Select(u => u.Modelo).Distinct())}.\n\n"
                  + "Si lo elimina también se quita de esos modelos. ¿Eliminar igual?";

            if (Mensajes.Confirmar(this, pregunta, "Eliminar material"))
            {
                Mensajes.Intentar(this, () =>
                {
                    materiales.Eliminar(m.IdMaterial);
                    CargarMateriales();
                });
            }
        }


        #endregion

        #region Lotes

        private void botAgregarLote_Click(object sender, EventArgs e)
        {
            var m = MaterialSeleccionado();
            if (m == null)
            {
                return;
            }
            using (var editor = new frmLoteEditor(m.IdMaterial, Descripcion(m), null))
            {
                if (editor.ShowDialog(this) == DialogResult.OK)
                {
                    Mensajes.Intentar(this, () => CargarMateriales(m.IdMaterial));
                }
            }
        }

        private void botModificarLote_Click(object sender, EventArgs e)
        {
            var m = MaterialSeleccionado();
            var lote = LoteSeleccionado();
            if (m == null || lote == null)
            {
                return;
            }
            var antes = new Dictionary<int, decimal> { [m.IdMaterial] = m.Disponible };
            using (var editor = new frmLoteEditor(m.IdMaterial, Descripcion(m), lote))
            {
                if (editor.ShowDialog(this) == DialogResult.OK)
                {
                    Mensajes.Intentar(this, () => CargarMateriales(m.IdMaterial));
                    if (Agotados.Revisar(this, antes))
                    {
                        Mensajes.Intentar(this, () => CargarMateriales());
                    }
                }
            }
        }

        private void dgvLotes_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && dgvLotes.Rows[e.RowIndex].DataBoundItem is Lote l && l.EnModelo != null)
            {
                Mensajes.Aviso(this, $"Esto está puesto en el modelo {l.EnModelo}.\nSe cambia o se quita desde MODELOS.", "En un modelo");
                return;
            }
            if (e.RowIndex >= 0)
            {
                botModificarLote_Click(sender, e);
            }
        }

        private void botEliminarLote_Click(object sender, EventArgs e)
        {
            var m = MaterialSeleccionado();
            var lote = LoteSeleccionado();
            if (m == null || lote == null)
            {
                return;
            }
            string pregunta = $"¿Eliminar el lote de {Numeros.Cantidad(lote.Cantidad)} " +
                              $"({lote.Fabricante}, {lote.Ubicacion}) de \"{Descripcion(m)}\"?";
            if (Mensajes.Confirmar(this, pregunta, "Eliminar lote"))
            {
                var antes = new Dictionary<int, decimal> { [m.IdMaterial] = m.Disponible };
                bool eliminado = Mensajes.Intentar(this, () =>
                {
                    lotes.Eliminar(lote.IdLote);
                    CargarMateriales(m.IdMaterial);
                });
                if (eliminado && Agotados.Revisar(this, antes))
                {
                    Mensajes.Intentar(this, () => CargarMateriales());
                }
            }
        }

        #endregion

        #region Informe e impresión

        private void botInforme_Click(object sender, EventArgs e)
        {
            List<MaterialStock> todos = null;
            if (Mensajes.Intentar(this, () => todos = materiales.ListarStock()))
            {
                using (var informe = new frmInformeValor(todos))
                {
                    informe.ShowDialog(this);
                }
            }
        }

        private void botImprimir_Click(object sender, EventArgs e)
        {
            string titulo = "Materiales";
            if (cboFamilia.SelectedValue is int id && id > 0)
            {
                titulo += " - " + cboFamilia.Text;
            }
            if (!string.IsNullOrWhiteSpace(txtBuscar.Text))
            {
                titulo += $" - \"{txtBuscar.Text.Trim()}\"";
            }
            // Lo agregado al listado de la pantalla no va en la impresión, que sigue como estaba
            ImpresionGrilla.VistaPrevia(this, dgvMateriales, titulo, $"{labResumen.Text}   ·   {labValor.Text}",
                colFabricanteLotes, colUbicacionLotes, colValorUnitario, colFotoLista);
        }

        #endregion

        private void botSalir_Click(object sender, EventArgs e) => Close();

        private void frmMateriales_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                // Con el alta abierta, Esc la cierra a ella; si no, se sale de Materiales
                if (alta != null) alta.Close();
                else Close();
            }
        }
    }
}
