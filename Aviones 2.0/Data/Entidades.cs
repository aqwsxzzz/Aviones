using System;
using System.Collections.Generic;
using System.Linq;

namespace Aviones_2._0.Data
{
    public class Familia
    {
        public int IdFamilia { get; set; }
        public string Nombre { get; set; }
        public override string ToString() => Nombre;
    }

    /// <summary>Un elemento de una lista simple de nombres (fabricantes, ubicaciones).</summary>
    public class ElementoLista
    {
        public int Id { get; set; }
        public string Nombre { get; set; }
        public override string ToString() => Nombre;
    }

    public class TipoUnidad
    {
        public int IdTipoUnidad { get; set; }
        public string Nombre { get; set; }
        public override string ToString() => Nombre;
    }

    public class EstadoModelo
    {
        public int IdEstadoModelo { get; set; }
        public string Nombre { get; set; }
        public override string ToString() => Nombre;
    }

    /// <summary>De qué stock de un lote sale o a cuál vuelve el material.</summary>
    public static class EstadosMaterial
    {
        public const string Nuevo = "N";
        public const string Usado = "U";

        public static string Nombre(string estado) => estado == Usado ? "Usado" : "Nuevo";
    }

    /// <summary>
    /// Qué pasa con material que sale de un modelo: cuánto vuelve al stock como nuevo (sólo si salió
    /// del nuevo), cuánto como usado (se recicla); el resto se descarta (roto o consumido).
    /// </summary>
    public struct Devolucion
    {
        public decimal Nuevo { get; }
        public decimal Usado { get; }
        public decimal Total => Nuevo + Usado;

        public Devolucion(decimal nuevo, decimal usado)
        {
            Nuevo = nuevo;
            Usado = usado;
        }

        public static Devolucion Nada => new Devolucion(0m, 0m);
        public static Devolucion ComoNuevo(decimal cantidad) => new Devolucion(cantidad, 0m);
        public static Devolucion ComoUsado(decimal cantidad) => new Devolucion(0m, cantidad);
    }

    /// <summary>Qué es un material (catálogo). El stock está en sus lotes.</summary>
    public class Material
    {
        public int IdMaterial { get; set; }
        public int IdFamilia { get; set; }
        public string Grupo { get; set; }
        public string Caracteristica { get; set; }
        public string Color { get; set; }
        public string Medidas { get; set; }
        public string Codigo { get; set; }
        public int IdTipoUnidad { get; set; }

        /// <summary>Con esto o menos disponible es stock crítico. null: se usa el mínimo general.</summary>
        public decimal? StockMinimo { get; set; }

        /// <summary>Se vuelve a comprar. Lo que no se repone nunca aparece en el stock crítico.</summary>
        public bool SeRepone { get; set; } = true;

        /// <summary>Comentario libre; se muestra al elegir el material.</summary>
        public string Nota { get; set; }

        /// <summary>Número (nombre del archivo) de la foto; cada foto tiene el suyo, sin repetir.</summary>
        public string FotoNumero { get; set; }
    }

    /// <summary>Un renglón de la vista vMaterialesStock: el material con el stock de todos sus lotes.</summary>
    public class MaterialStock
    {
        public int IdMaterial { get; set; }
        public int IdFamilia { get; set; }
        public string Familia { get; set; }
        public string Grupo { get; set; }
        public string Caracteristica { get; set; }
        public string Color { get; set; }
        public string Medidas { get; set; }
        public string Codigo { get; set; }
        public int IdTipoUnidad { get; set; }
        public string TipoUnidad { get; set; }
        public decimal? StockMinimo { get; set; }
        public bool SeRepone { get; set; } = true;
        public string Nota { get; set; }

        /// <summary>Suma de los pedidos de compra pendientes.</summary>
        public decimal PedidoPendiente { get; set; }

        public int CantidadLotes { get; set; }
        public decimal Cantidad { get; set; }
        public decimal DisponibleNuevo { get; set; }
        public decimal DisponibleUsado { get; set; }
        public decimal Disponible { get; set; }
        public decimal ValorDisponible { get; set; }

        /// <summary>Todo lo comprado x su valor unitario: esté guardado, usado o puesto en un modelo.</summary>
        public decimal Valor { get; set; }

        /// <summary>Precio promedio de lo comprado: Valor / Cantidad (así Valor unitario x Cantidad = Valor).</summary>
        public decimal ValorUnitario => Cantidad > 0 ? Valor / Cantidad : 0m;

        /// <summary>Fabricante de sus lotes; "Varios" si son distintos. Sólo se llena en el listado de Materiales.</summary>
        public string Fabricante { get; set; }

        /// <summary>Ubicación de sus lotes; "Varios" si son distintas. Sólo se llena en el listado de Materiales.</summary>
        public string Ubicacion { get; set; }

        /// <summary>Tiene foto cargada. Sólo se llena en el listado de Materiales.</summary>
        public bool TieneFoto { get; set; }

        /// <summary>Número (archivo) de la foto. Sólo se llena en el listado de Materiales.</summary>
        public string FotoNumero { get; set; }

        /// <summary>Para la lista: el número de la foto; "Sí" si tiene foto sin número cargado.</summary>
        public string Foto => !string.IsNullOrEmpty(FotoNumero) ? FotoNumero : TieneFoto ? "Sí" : "";

        public string Descripcion => string.Join(" ", new[] { Grupo, Caracteristica, Color, Medidas }
            .Where(t => !string.IsNullOrWhiteSpace(t)));
    }

    public class FiltroMateriales
    {
        public int? IdFamilia { get; set; }

        /// <summary>Busca en grupo, característica, color, medidas, código, fabricante y ubicación.</summary>
        public string Texto { get; set; }

        public bool SoloSinStock { get; set; }

        /// <summary>Sólo los que tienen un pedido de compra pendiente.</summary>
        public bool SoloAComprar { get; set; }
    }

    /// <summary>Un material visto desde Compras: su stock, el mínimo que le toca y el último precio pagado.</summary>
    public class StockCritico : MaterialStock
    {
        /// <summary>El mínimo que se usó: el del material, o el general si no tiene.</summary>
        public decimal MinimoAplicado { get; set; }

        /// <summary>Valor unitario del último lote ingresado; null si nunca se compró.</summary>
        public decimal? UltimoPrecio { get; set; }

        public bool TienePedido => PedidoPendiente > 0;

        /// <summary>Se repone y le queda su mínimo o menos.</summary>
        public bool EsCritico => SeRepone && Disponible <= MinimoAplicado;
    }

    /// <summary>
    /// Lo que llegó de un pedido, al pasarlo a stock: el lote que entra y, si se corrigieron,
    /// los datos del material (Familia, Grupo, Color…).
    /// </summary>
    public class Recepcion
    {
        public int IdPedido { get; set; }

        /// <summary>El material con los datos corregidos; null si no se tocó.</summary>
        public Material Material { get; set; }

        /// <summary>Lo que entra al stock. Con cantidad 0 no llegó nada y el pedido sigue pendiente.</summary>
        public Lote Lote { get; set; }

        /// <summary>Se eligió (o cambió) el vendedor al recibir: se guarda <see cref="IdVendedor"/> en el pedido.</summary>
        public bool CambiarVendedor { get; set; }

        /// <summary>A quién se le compró; null sin vendedor.</summary>
        public int? IdVendedor { get; set; }

        /// <summary>Se cargó, cambió o quitó la foto al recibir: se guarda <see cref="Foto"/> (null la quita).</summary>
        public bool CambiarFoto { get; set; }

        public byte[] Foto { get; set; }
    }

    public static class EstadosPedido
    {
        /// <summary>En la lista, todavía no se mandó al vendedor.</summary>
        public const string Pendiente = "P";
        /// <summary>Se cerró el pedido y se mandó al vendedor: falta que llegue.</summary>
        public const string Enviado = "E";
        public const string Comprado = "C";
        public const string Cancelado = "X";
    }

    /// <summary>Un pedido de compra: cuánto hay que comprar de un material.</summary>
    public class PedidoCompra
    {
        public int IdPedido { get; set; }
        public int IdMaterial { get; set; }
        public string Familia { get; set; }
        public string Grupo { get; set; }
        public string Caracteristica { get; set; }
        public string Color { get; set; }
        public string Medidas { get; set; }
        public string Codigo { get; set; }
        public string TipoUnidad { get; set; }
        public decimal Cantidad { get; set; }
        public DateTime FechaPedido { get; set; }
        public string Nota { get; set; }
        public int? IdVendedor { get; set; }

        /// <summary>A quién se le compra (sólo para mostrar; se guarda IdVendedor).</summary>
        public string Vendedor { get; set; }

        public string Estado { get; set; }

        /// <summary>Cuándo se cerró el pedido y se mandó al vendedor.</summary>
        public DateTime? FechaEnvio { get; set; }

        public bool Enviado => Estado == EstadosPedido.Enviado;

        /// <summary>Para la lista: "Por enviar" o "Enviado dd/MM".</summary>
        public string EstadoEnvio => Enviado ? $"Enviado {FechaEnvio:dd/MM}" : "Por enviar";

        public DateTime? FechaCierre { get; set; }
        public decimal? CantidadRecibida { get; set; }
        public int? IdLote { get; set; }

        /// <summary>Lo que hay disponible ahora del material (nuevo + usado).</summary>
        public decimal Disponible { get; set; }

        /// <summary>Precio del último lote ingresado, como referencia.</summary>
        public decimal? UltimoPrecio { get; set; }

        /// <summary>Precio que se espera pagar; sin dato, el último precio.</summary>
        public decimal? PrecioEstimado { get; set; }

        public decimal? Precio => PrecioEstimado ?? UltimoPrecio;

        public decimal? CostoEstimado => Precio * Cantidad;

        public string Material => string.Join(" ", new[] { Grupo, Caracteristica, Color, Medidas }
            .Where(t => !string.IsNullOrWhiteSpace(t)));
    }

    /// <summary>
    /// Un ingreso de stock de un material (antes "Acopio"). Lo que queda se lleva separado
    /// en nuevo y usado: lo reciclado de los modelos vuelve como usado.
    /// </summary>
    public class Lote
    {
        public int IdLote { get; set; }
        public int IdMaterial { get; set; }
        public int? IdFabricante { get; set; }
        public int? IdUbicacion { get; set; }

        /// <summary>Nombre del fabricante, sólo para mostrar (se guarda IdFabricante).</summary>
        public string Fabricante { get; set; }

        /// <summary>Nombre de la ubicación, sólo para mostrar (se guarda IdUbicacion).</summary>
        public string Ubicacion { get; set; }

        public decimal Cantidad { get; set; }

        /// <summary>Se compró usado: todo entra como usado.</summary>
        public bool CompradoUsado { get; set; }

        public decimal DisponibleNuevo { get; set; }
        public decimal DisponibleUsado { get; set; }
        public decimal Disponible => DisponibleNuevo + DisponibleUsado;

        /// <summary>Lo que salió del lote y no volvió (usado en modelos o descartado).</summary>
        public decimal Consumido => Cantidad - Disponible;

        public string Compra => CompradoUsado ? "Usado" : "Nuevo";

        /// <summary>No salió nada ni volvió nada: todo sigue como se compró (se puede cambiar si fue nuevo o usado).</summary>
        public bool Intacto => Consumido == 0 && (CompradoUsado ? DisponibleNuevo : DisponibleUsado) == 0;

        public decimal ValorUnitario { get; set; }
        public DateTime FechaIngreso { get; set; } = DateTime.Today;
    }

    /// <summary>
    /// Un renglón de la lista de lotes de un material. Las compras se guardan una por una, pero se muestran juntas:
    /// lo nuevo por ubicación, lo usado por ubicación y lo puesto en cada modelo (que siempre es usado).
    /// Fabricantes distintos van en renglones distintos.
    /// </summary>
    public class RenglonLote
    {
        public string Fabricante { get; private set; }
        public string Ubicacion { get; private set; }
        public decimal Nuevo { get; private set; }
        public decimal Usado { get; private set; }
        public decimal Cantidad => Nuevo + Usado;

        /// <summary>Promedio de las compras del renglón, según cuánto queda de cada una.</summary>
        public decimal ValorUnitario { get; private set; }

        /// <summary>El modelo donde está puesto; null si está guardado en una ubicación.</summary>
        public string EnModelo { get; private set; }

        /// <summary>Las compras que forman el renglón, de la más vieja a la más nueva.</summary>
        public List<Lote> Compras { get; private set; }

        public static List<RenglonLote> Agrupar(List<Lote> lotes, List<UsoDeMaterial> usos)
        {
            var partes = lotes.SelectMany(l => new[]
            {
                new { Lote = l, Usado = false, Cantidad = l.DisponibleNuevo },
                new { Lote = l, Usado = true, Cantidad = l.DisponibleUsado }
            })
            // De una compra sin nada disponible queda un renglón en cero, para poder corregirla o eliminarla
            .Where(p => p.Cantidad > 0 || (p.Lote.Disponible == 0 && p.Usado == p.Lote.CompradoUsado));

            var guardado = partes
                .GroupBy(p => new { p.Usado, p.Lote.IdFabricante, p.Lote.IdUbicacion })
                .OrderBy(g => g.Key.Usado)
                .Select(g => new RenglonLote
                {
                    Fabricante = g.First().Lote.Fabricante,
                    Ubicacion = g.First().Lote.Ubicacion,
                    Nuevo = g.Key.Usado ? 0 : g.Sum(p => p.Cantidad),
                    Usado = g.Key.Usado ? g.Sum(p => p.Cantidad) : 0,
                    ValorUnitario = Promedio(g.Select(p => (p.Cantidad, p.Lote.ValorUnitario)).ToList()),
                    Compras = g.Select(p => p.Lote).ToList()
                });

            var enModelos = usos
                .Join(lotes, u => u.IdLote, l => l.IdLote, (u, l) => new { Uso = u, Lote = l })
                .GroupBy(x => new { x.Uso.IdModelo, x.Uso.Modelo, x.Lote.IdFabricante })
                .OrderBy(g => g.Key.Modelo)
                .Select(g => new RenglonLote
                {
                    Fabricante = g.First().Lote.Fabricante,
                    Ubicacion = "Modelo " + g.Key.Modelo,
                    EnModelo = g.Key.Modelo,
                    Usado = g.Sum(x => x.Uso.Cantidad),
                    ValorUnitario = Promedio(g.Select(x => (x.Uso.Cantidad, x.Lote.ValorUnitario)).ToList()),
                    Compras = g.Select(x => x.Lote).Distinct().ToList()
                });

            return guardado.Concat(enModelos).ToList();
        }

        private static decimal Promedio(List<(decimal Cantidad, decimal Valor)> partes)
        {
            decimal total = partes.Sum(p => p.Cantidad);
            return total > 0 ? partes.Sum(p => p.Cantidad * p.Valor) / total : partes.Average(p => p.Valor);
        }
    }

    /// <summary>En qué modelo se usa un material y cuánto.</summary>
    public class UsoDeMaterial
    {
        public int IdModelo { get; set; }
        public string Modelo { get; set; }
        public string Alias { get; set; }
        public int IdLote { get; set; }
        public string Estado { get; set; }
        public string Condicion => EstadosMaterial.Nombre(Estado);
        public decimal Cantidad { get; set; }
    }

    public class Modelo
    {
        public int IdModelo { get; set; }
        public string Nombre { get; set; }
        public string Alias { get; set; }
        public int IdEstadoModelo { get; set; }

        /// <summary>Nombre del estado; sólo se llena al leer.</summary>
        public string Estado { get; set; }

        public DateTime? Desde { get; set; }

        /// <summary>Cuántos renglones de material tiene; sólo al leer.</summary>
        public int CantidadMateriales { get; set; }

        /// <summary>Valor de sus materiales (cantidad × precio del lote); sólo al leer.</summary>
        public decimal ValorMateriales { get; set; }
    }

    public class CambioDeCantidad
    {
        public int IdMaterialModelo { get; set; }
        public decimal Cantidad { get; set; }

        /// <summary>Si la cantidad baja, cuánto de lo que se quita vuelve como nuevo y como usado.</summary>
        public Devolucion DevolucionSiBaja { get; set; }
    }

    public class MaterialQuitado
    {
        public int IdMaterialModelo { get; set; }
        public Devolucion Devolucion { get; set; }
    }

    /// <summary>Al eliminar un modelo: cuánto de uno de sus materiales vuelve al stock como nuevo y como usado.</summary>
    public class MaterialADevolver
    {
        public int IdMaterialModelo { get; set; }
        public Devolucion Devolucion { get; set; }

        public MaterialADevolver() { }
        public MaterialADevolver(int idMaterialModelo, Devolucion devolucion)
        {
            IdMaterialModelo = idMaterialModelo;
            Devolucion = devolucion;
        }
    }

    /// <summary>Cambios de materiales de un modelo que se guardan juntos.</summary>
    public class CambiosDeMateriales
    {
        public List<LoteAsignado> Agregados { get; } = new List<LoteAsignado>();
        public List<CambioDeCantidad> Cantidades { get; } = new List<CambioDeCantidad>();
        public List<MaterialQuitado> Quitados { get; } = new List<MaterialQuitado>();

        public bool HayCambios => Agregados.Count > 0 || Cantidades.Count > 0 || Quitados.Count > 0;
    }

    /// <summary>Lo que se pide al armar un modelo: cuánto de qué lote y de qué stock (nuevo o usado).</summary>
    public class LoteAsignado
    {
        public int IdLote { get; set; }
        public string Estado { get; set; } = EstadosMaterial.Nuevo;
        public decimal Cantidad { get; set; }

        public LoteAsignado() { }
        public LoteAsignado(int idLote, decimal cantidad, string estado = EstadosMaterial.Nuevo)
        {
            IdLote = idLote;
            Cantidad = cantidad;
            Estado = estado;
        }
    }

    /// <summary>Un material usado en un modelo, con los datos para mostrarlo.</summary>
    public class MaterialDeModelo
    {
        public int IdMaterialModelo { get; set; }
        public int IdModelo { get; set; }
        public int IdLote { get; set; }
        public string Estado { get; set; }
        public string Condicion => EstadosMaterial.Nombre(Estado);

        /// <summary>Lo que está puesto en un modelo es usado, haya salido del stock nuevo o del usado.</summary>
        public string CondicionEnModelo => EstadosMaterial.Nombre(EstadosMaterial.Usado);
        public int IdMaterial { get; set; }
        public string Familia { get; set; }
        public string Grupo { get; set; }
        public string Caracteristica { get; set; }
        public string Color { get; set; }
        public string Medidas { get; set; }
        public string Codigo { get; set; }
        public string Fabricante { get; set; }
        public string TipoUnidad { get; set; }
        public decimal Cantidad { get; set; }
        public decimal ValorUnitario { get; set; }
        public decimal Subtotal => Cantidad * ValorUnitario;
    }
}
