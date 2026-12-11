using System;
using System.Linq;
using System.Windows.Forms;
using Aviones_2._0.Common;
using Aviones_2._0.Data;
using Aviones_2._0.Data.Repositorios;

namespace Aviones_2._0.Forms.Materiales
{
    /// <summary>
    /// Alta o corrección de un lote (un ingreso de stock de un material).
    /// Lo que llega de un pedido de compra se pasa a stock desde Compras.
    /// </summary>
    public partial class frmLoteEditor : Form
    {
        private readonly LoteRepositorio lotes = new LoteRepositorio();
        private readonly int idMaterial;
        private readonly Lote lote;

        /// <param name="lote">null para un lote nuevo.</param>
        public frmLoteEditor(int idMaterial, string descripcionMaterial, Lote lote)
        {
            InitializeComponent();
            Estilo.ColorDeLaSeccion(this);
            selFabricante.Configurar(ListaRepositorio.Fabricantes(), "Fabricantes");
            selUbicacion.Configurar(ListaRepositorio.Ubicaciones(), "Ubicaciones");
            this.idMaterial = idMaterial;
            this.lote = lote;
            labMaterial.Text = descripcionMaterial;
            Estilo.Botones(botGuardar);
            Estilo.BotonSecundario(botCancelar);
            Estilo.EnterAvanza(this);
        }

        private void frmLoteEditor_Load(object sender, EventArgs e)
        {
            Mensajes.Intentar(this, () =>
            {
                selFabricante.Cargar(lote?.IdFabricante);
                selUbicacion.Cargar(lote?.IdUbicacion);
            });

            if (lote == null)
            {
                Text = "Nuevo ingreso";
                dtpFecha.Value = DateTime.Today;
                labUso.Text = "Todo lo ingresado queda disponible, como nuevo o como usado según se compró.";
                // Un material ya cargado se compra al mismo fabricante (si fuera otro, es otro material):
                // el fabricante queda fijo y la ubicación, la de la última vez
                Mensajes.Intentar(this, () =>
                {
                    var anteriores = lotes.ListarPorMaterial(idMaterial);
                    var fabricantes = anteriores.Select(l => l.IdFabricante).Distinct().ToList();
                    if (fabricantes.Count == 1 && fabricantes[0].HasValue)
                    {
                        selFabricante.Valor = fabricantes[0];
                        selFabricante.Enabled = false;
                        ActiveControl = selUbicacion;
                    }
                    if (anteriores.Count > 0)
                    {
                        selUbicacion.Valor = anteriores.Last().IdUbicacion;
                    }
                });
                if (!selFabricante.Enabled)
                {
                    return;
                }
            }
            else
            {
                Text = "Modificar lote";
                txtCantidad.Text = Numeros.Cantidad(lote.Cantidad);
                txtValor.Text = Numeros.Dinero(lote.ValorUnitario);
                dtpFecha.Value = lote.FechaIngreso;
                radCompraUsado.Checked = lote.CompradoUsado;
                radCompraNuevo.Checked = !lote.CompradoUsado;
                // Si se cargó como nuevo y era usado (o al revés), se corrige mientras no haya salido nada del lote
                flpCompra.Enabled = lote.Intacto;
                labUso.Text = $"Quedan {Numeros.Cantidad(lote.DisponibleNuevo)} nuevos y {Numeros.Cantidad(lote.DisponibleUsado)} usados"
                    + (lote.Consumido > 0 ? $"; salieron {Numeros.Cantidad(lote.Consumido)} (en modelos o descartados)." : ".")
                    + "\nSi cambia la cantidad, lo disponible " + (lote.CompradoUsado ? "usado" : "nuevo")
                    + " cambia en la misma diferencia.";
            }
            ActiveControl = selFabricante;
        }

        private void botGuardar_Click(object sender, EventArgs e)
        {
            if (!Numeros.TryLeer(txtCantidad.Text, out decimal cantidad) || cantidad <= 0)
            {
                Mensajes.Aviso(this, "La cantidad tiene que ser un número mayor que cero.");
                txtCantidad.Focus();
                return;
            }
            if (!Numeros.TryLeerOpcional(txtValor.Text, out decimal? valor) || valor < 0)
            {
                Mensajes.Aviso(this, "El valor unitario tiene que ser un número.");
                txtValor.Focus();
                return;
            }

            var datos = new Lote
            {
                IdLote = lote?.IdLote ?? 0,
                IdMaterial = idMaterial,
                IdFabricante = selFabricante.Valor,
                IdUbicacion = selUbicacion.Valor,
                Cantidad = cantidad,
                CompradoUsado = radCompraUsado.Checked,
                ValorUnitario = valor ?? 0m,
                FechaIngreso = dtpFecha.Value.Date
            };

            bool guardado = Mensajes.Intentar(this, () =>
            {
                if (lote == null) lotes.Crear(datos);
                else lotes.Actualizar(datos);
            });
            if (guardado)
            {
                DialogResult = DialogResult.OK;
            }
        }
    }
}
