using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Aviones_2._0.Common;
using Aviones_2._0.Data;
using Aviones_2._0.Data.Repositorios;

namespace Aviones_2._0.Forms.Modelos
{
    /// <summary>
    /// Elige materiales con stock para un modelo: material, lote y cantidad.
    /// Queda abierto para agregar varios; cada uno se entrega con <c>agregar</c>.
    /// </summary>
    public partial class frmElegirLote : Form
    {
        /// <summary>
        /// Lo nuevo o lo usado de un material en una ubicación, igual que en la lista de lotes de Materiales:
        /// puede juntar varias compras. Lo disponible descuenta lo que ya se tomó en la edición sin guardar.
        /// </summary>
        public class LoteVista
        {
            /// <summary>Las compras, de la más vieja a la más nueva, con lo que queda de cada una.</summary>
            public List<(Lote Lote, decimal Disponible)> Compras { get; set; }
            public string Estado { get; set; }
            public string Condicion => EstadosMaterial.Nombre(Estado);
            public string Fabricante => Compras[0].Lote.Fabricante;
            public string Ubicacion => Compras[0].Lote.Ubicacion;
            public decimal Disponible => Compras.Sum(c => c.Disponible);
            public decimal ValorUnitario => Compras.Sum(c => c.Disponible * c.Lote.ValorUnitario) / Disponible;
        }

        private readonly MaterialRepositorio materiales = new MaterialRepositorio();
        private readonly LoteRepositorio lotes = new LoteRepositorio();
        private readonly Func<int, string, decimal> usoPendiente;
        private readonly Func<int, decimal> usoPendienteMaterial;
        private readonly Action<FilaMaterial> agregar;
        private List<MaterialStock> conStock = new List<MaterialStock>();
        private bool cargando;

        /// <param name="usoPendiente">Cuánto del stock nuevo o usado de un lote ya está tomado en la edición sin guardar.</param>
        /// <param name="usoPendienteMaterial">Lo mismo, sumado por material.</param>
        /// <param name="agregar">Recibe cada material elegido.</param>
        public frmElegirLote(Func<int, string, decimal> usoPendiente, Func<int, decimal> usoPendienteMaterial, Action<FilaMaterial> agregar)
        {
            InitializeComponent();
            Estilo.ColorDeLaSeccion(this);
            this.usoPendiente = usoPendiente;
            this.usoPendienteMaterial = usoPendienteMaterial;
            this.agregar = agregar;
            Estilo.Grilla(dgvMateriales);
            Estilo.Grilla(dgvLotes);
            dgvMateriales.BackgroundColor = BackColor;
            dgvLotes.BackgroundColor = BackColor;
            OrdenGrilla.Habilitar(dgvMateriales, dgvLotes);
            colLoteFecha.Visible = false;   // los lotes van por nuevo o usado y ubicación, no por fecha
            Estilo.Botones(botAgregar);
            Estilo.BotonSecundario(botListo);
        }

        private void frmElegirLote_Load(object sender, EventArgs e)
        {
            Mensajes.Intentar(this, () =>
            {
                var familias = new List<Familia> { new Familia { IdFamilia = 0, Nombre = "(Todas)" } };
                familias.AddRange(new FamiliaRepositorio().Listar());
                cargando = true;
                cboFamilia.DisplayMember = nameof(Familia.Nombre);
                cboFamilia.ValueMember = nameof(Familia.IdFamilia);
                cboFamilia.DataSource = familias;
                cargando = false;
                CargarMateriales();
            });
            ActiveControl = txtBuscar;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Mensajes.Intentar(this, CargarLotes);   // al mostrarse, la grilla elige sola el primer lote
        }

        private void CargarMateriales()
        {
            var filtro = new FiltroMateriales
            {
                IdFamilia = cboFamilia.SelectedValue is int id && id > 0 ? id : (int?)null,
                Texto = txtBuscar.Text
            };
            conStock = materiales.ListarStock(filtro).ToList();
            foreach (var m in conStock)
            {
                m.Disponible = Math.Max(0, m.Disponible - usoPendienteMaterial(m.IdMaterial));
            }
            conStock = conStock.Where(m => m.Disponible > 0).ToList();
            dgvMateriales.DataSource = OrdenGrilla.Aplicar(dgvMateriales, conStock);
            CargarLotes();
        }

        private MaterialStock MaterialSeleccionado() =>
            dgvMateriales.SelectedRows.Count > 0 ? dgvMateriales.SelectedRows[0].DataBoundItem as MaterialStock : null;

        private LoteVista LoteSeleccionado() =>
            dgvLotes.SelectedRows.Count > 0 ? dgvLotes.SelectedRows[0].DataBoundItem as LoteVista : null;

        private void CargarLotes()
        {
            var m = MaterialSeleccionado();
            if (m == null)
            {
                dgvLotes.DataSource = null;
                labLotes.Text = "Lotes con stock";
                return;
            }
            var vistas = lotes.ListarPorMaterial(m.IdMaterial, soloConStock: true)
                .SelectMany(l => new[]
                {
                    new { Lote = l, Estado = EstadosMaterial.Nuevo, Disponible = l.DisponibleNuevo - usoPendiente(l.IdLote, EstadosMaterial.Nuevo) },
                    new { Lote = l, Estado = EstadosMaterial.Usado, Disponible = l.DisponibleUsado - usoPendiente(l.IdLote, EstadosMaterial.Usado) }
                })
                .Where(p => p.Disponible > 0)
                .GroupBy(p => new { p.Estado, p.Lote.IdFabricante, p.Lote.IdUbicacion })
                .OrderBy(g => g.Key.Estado == EstadosMaterial.Usado)
                .Select(g => new LoteVista { Estado = g.Key.Estado, Compras = g.Select(p => (p.Lote, p.Disponible)).ToList() })
                .ToList();
            dgvLotes.DataSource = OrdenGrilla.Aplicar(dgvLotes, vistas);
            if (vistas.Count > 1)
            {
                // Con más de un lote no se elige ninguno solo: decide quien carga
                dgvLotes.ClearSelection();
                dgvLotes.CurrentCell = null;
            }
            labLotes.Text = vistas.Count == 1
                ? $"Stock de {Descripcion(m)}"
                : $"Stock de {Descripcion(m)} ({vistas.Count} opciones): elija de cuál se usa";
        }

        private static string Descripcion(MaterialStock m) =>
            string.Join(" ", new[] { m.Grupo, m.Caracteristica, m.Color, m.Medidas }.Where(s => !string.IsNullOrWhiteSpace(s)));

        private void dgvMateriales_SelectionChanged(object sender, EventArgs e)
        {
            if (!cargando)
            {
                Mensajes.Intentar(this, CargarLotes);
            }
        }

        private void Filtro_Changed(object sender, EventArgs e)
        {
            if (!cargando)
            {
                Mensajes.Intentar(this, CargarMateriales);
            }
        }

        private void txtBuscar_TextChanged(object sender, EventArgs e)
        {
            timBuscar.Stop();
            timBuscar.Start();
        }

        private void timBuscar_Tick(object sender, EventArgs e)
        {
            timBuscar.Stop();
            Filtro_Changed(sender, e);
        }

        private void txtCantidad_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                botAgregar_Click(sender, e);
            }
        }

        private void botAgregar_Click(object sender, EventArgs e)
        {
            var m = MaterialSeleccionado();
            var vista = LoteSeleccionado();
            if (m == null || vista == null)
            {
                Mensajes.Aviso(this, m == null ? "Elija un material." : "Hay más de un lote: elija en la lista de abajo de cuál se descuenta.");
                return;
            }
            if (!Numeros.TryLeer(txtCantidad.Text, out decimal cantidad) || cantidad <= 0)
            {
                Mensajes.Aviso(this, "Escriba la cantidad a usar (mayor que cero).");
                txtCantidad.Focus();
                return;
            }
            if (cantidad > vista.Disponible)
            {
                Mensajes.Aviso(this, $"La cantidad supera lo disponible {vista.Condicion.ToLower()} en ese lote ({Numeros.Cantidad(vista.Disponible)}).");
                txtCantidad.Focus();
                return;
            }

            // Si el lote junta varias compras, se descuenta primero de la más vieja
            decimal falta = cantidad;
            foreach (var compra in vista.Compras)
            {
                decimal toma = Math.Min(falta, compra.Disponible);
                if (toma <= 0)
                {
                    break;
                }
                falta -= toma;
                agregar(new FilaMaterial
                {
                    IdLote = compra.Lote.IdLote,
                    Estado = vista.Estado,
                    IdMaterial = m.IdMaterial,
                    Familia = m.Familia,
                    Material = Descripcion(m),
                    Fabricante = vista.Fabricante,
                    Unidad = m.TipoUnidad,
                    Cantidad = toma,
                    ValorUnitario = compra.Lote.ValorUnitario
                });
            }

            labEstado.Text = $"Agregado: {Numeros.Cantidad(cantidad)} {m.TipoUnidad} de {Descripcion(m)} ({vista.Condicion.ToLower()})";
            txtCantidad.Clear();

            int idMaterial = m.IdMaterial;
            Mensajes.Intentar(this, () =>
            {
                cargando = true;
                CargarMateriales();
                cargando = false;
                var fila = dgvMateriales.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(r => ((MaterialStock)r.DataBoundItem).IdMaterial == idMaterial);
                if (fila != null)
                {
                    dgvMateriales.CurrentCell = fila.Cells[colGrupo.Index];
                }
                CargarLotes();
            });
            txtBuscar.Focus();
            txtBuscar.SelectAll();
        }
    }
}
