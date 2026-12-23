using System.Linq;
using Aviones_2._0.Data;
using Aviones_2._0.Data.Repositorios;

namespace Aviones_2._0.UnitTests.Data
{
    [TestClass]
    public class MaterialYLoteTests : BaseDePrueba
    {
        private readonly MaterialRepositorio materiales = new MaterialRepositorio();
        private readonly LoteRepositorio lotes = new LoteRepositorio();

        [TestMethod]
        public void ListarStock_SumaTodosLosLotesConDecimales()
        {
            var (idMaterial, _) = CrearMaterialConLote(3.6m, valor: 12m);
            lotes.Crear(new Lote { IdMaterial = idMaterial, Cantidad = 0.66m, ValorUnitario = 13.5m });

            var fila = materiales.ListarStock().Single();

            Assert.AreEqual(2, fila.CantidadLotes);
            Assert.AreEqual(4.26m, fila.Cantidad);
            Assert.AreEqual(4.26m, fila.Disponible);
            Assert.AreEqual(3.6m * 12m + 0.66m * 13.5m, fila.ValorDisponible);
        }

        [TestMethod]
        public void ListarStock_MaterialSinLotesApareceConCero()
        {
            materiales.Crear(new Material { IdFamilia = IdFamilia, Grupo = "Cinta", IdTipoUnidad = IdMetros });

            var fila = materiales.ListarStock(new FiltroMateriales { SoloSinStock = true }).Single();

            Assert.AreEqual("Cinta", fila.Grupo);
            Assert.AreEqual(0m, fila.Disponible);
        }

        [TestMethod]
        public void ListarStock_FiltraPorFabricanteDelLoteYAceptaApostrofes()
        {
            CrearMaterialConLote(1m, fabricante: "D'Agostino");
            CrearMaterialConLote(1m, grupo: "Tela", fabricante: "Solarfilm");

            var encontrados = materiales.ListarStock(new FiltroMateriales { Texto = "d'agost" });

            Assert.AreEqual(1, encontrados.Count);
            Assert.AreEqual("Plástico", encontrados[0].Grupo);
        }

        [TestMethod]
        public void Valor_CuentaTodoLoCompradoAunqueEsteEnUnModelo()
        {
            var (idMaterial, idLote) = CrearMaterialConLote(5m, valor: 10m);
            new ModeloRepositorio().Crear(new Modelo { Nombre = "Cub", IdEstadoModelo = EstadoActivo }, new[] { new LoteAsignado(idLote, 2m) });

            var fila = materiales.ObtenerStock(idMaterial);
            Assert.AreEqual(50m, fila.Valor);
            Assert.AreEqual(30m, fila.ValorDisponible);
        }

        [TestMethod]
        public void Nota_SeGuardaSinEspaciosDeMasYVaciaEsNull()
        {
            var (idMaterial, _) = CrearMaterialConLote(1m);
            var m = materiales.Obtener(idMaterial);

            m.Nota = "  Pedir el de 9 g  ";
            materiales.Actualizar(m);
            Assert.AreEqual("Pedir el de 9 g", materiales.Obtener(idMaterial).Nota);
            Assert.AreEqual("Pedir el de 9 g", materiales.ObtenerStock(idMaterial).Nota);

            m.Nota = "   ";
            materiales.Actualizar(m);
            Assert.IsNull(materiales.Obtener(idMaterial).Nota);
        }

        [TestMethod]
        public void Lote_MuestraLosNombresDeSusListas()
        {
            var (_, idLote) = CrearMaterialConLote(1m, fabricante: "Hitec", ubicacion: "Estante");

            var lote = lotes.Obtener(idLote);
            Assert.AreEqual("Hitec", lote.Fabricante);
            Assert.AreEqual("Estante", lote.Ubicacion);

            lote.IdFabricante = null;
            lotes.Actualizar(lote);
            Assert.IsNull(lotes.Obtener(idLote).Fabricante);
            Assert.AreEqual("Estante", lote.Ubicacion);
        }

        [TestMethod]
        public void ListaLote_RenombrarCambiaTodosLosLotesYNoSeBorraEnUso()
        {
            var fabricantes = ListaRepositorio.Fabricantes();
            var (_, uno) = CrearMaterialConLote(1m, fabricante: "Hitek");
            var (_, otro) = CrearMaterialConLote(1m, grupo: "Tela", fabricante: "Hitek");
            int id = lotes.Obtener(uno).IdFabricante!.Value;

            fabricantes.Renombrar(id, "  Hitec ");
            Assert.AreEqual("Hitec", lotes.Obtener(uno).Fabricante);
            Assert.AreEqual("Hitec", lotes.Obtener(otro).Fabricante);

            Assert.ThrowsExactly<ReglaNegocioException>(() => fabricantes.Eliminar(id));
            Assert.ThrowsExactly<ReglaNegocioException>(() => fabricantes.Crear("hitec"));
            Assert.ThrowsExactly<ReglaNegocioException>(() => fabricantes.Crear("  "));

            int libre = fabricantes.Crear("Futaba");
            fabricantes.Eliminar(libre);
            CollectionAssert.AreEqual(new[] { "Hitec" }, fabricantes.Listar().Select(f => f.Nombre).ToList());
        }

        [TestMethod]
        public void Eliminar_BorraLotesYUsosEnModelos()
        {
            var (idMaterial, idLote) = CrearMaterialConLote(5m);
            int idModelo = new ModeloRepositorio().Crear(
                new Modelo { Nombre = "Cub", IdEstadoModelo = EstadoActivo }, new[] { new LoteAsignado(idLote, 2m) });

            materiales.Eliminar(idMaterial);

            Assert.IsNull(materiales.Obtener(idMaterial));
            Assert.IsNull(lotes.Obtener(idLote));
            Assert.AreEqual(0, new ModeloRepositorio().ListarMateriales(idModelo).Count);
        }

        [TestMethod]
        public void ListarUsos_DiceEnQueModelosSeUsa()
        {
            var (idMaterial, idLote) = CrearMaterialConLote(5m);
            new ModeloRepositorio().Crear(new Modelo { Nombre = "Cub", Alias = "Cubby", IdEstadoModelo = EstadoActivo },
                new[] { new LoteAsignado(idLote, 1.5m) });

            var uso = materiales.ListarUsos(idMaterial).Single();

            Assert.AreEqual("Cub", uso.Modelo);
            Assert.AreEqual(1.5m, uso.Cantidad);
        }

        [TestMethod]
        public void BuscarIguales_IgnoraMayusculasYEspaciosPeroNoSeEncuentraASiMismo()
        {
            var (idMaterial, _) = CrearMaterialConLote(1m);   // Plástico / Monokote
            var parecido = new Material
            {
                IdFamilia = IdFamilia, Grupo = "  plástico ", Caracteristica = "MONOKOTE", IdTipoUnidad = IdMetros
            };

            Assert.AreEqual(idMaterial, materiales.BuscarIguales(parecido).Single().IdMaterial);

            parecido.IdMaterial = idMaterial;   // al modificarse no es repetido de sí mismo
            Assert.AreEqual(0, materiales.BuscarIguales(parecido).Count);
        }

        [TestMethod]
        public void BuscarIguales_DistintoColorOFamiliaNoEsRepetido()
        {
            CrearMaterialConLote(1m);
            int otraFamilia = new FamiliaRepositorio().Crear("Adhesivos");

            Assert.AreEqual(0, materiales.BuscarIguales(new Material
                { IdFamilia = IdFamilia, Grupo = "Plástico", Caracteristica = "Monokote", Color = "Rojo", IdTipoUnidad = IdMetros }).Count);
            Assert.AreEqual(0, materiales.BuscarIguales(new Material
                { IdFamilia = otraFamilia, Grupo = "Plástico", Caracteristica = "Monokote", IdTipoUnidad = IdMetros }).Count);
        }

        [TestMethod]
        public void Crear_GuardaTextoSinEspaciosDeMas()
        {
            int id = materiales.Crear(new Material
                { IdFamilia = IdFamilia, Grupo = "  Balsa ", Caracteristica = "Tabla   1/16", Color = "  ", IdTipoUnidad = IdMetros });

            var guardado = materiales.Obtener(id);
            Assert.AreEqual("Balsa", guardado.Grupo);
            Assert.AreEqual("Tabla 1/16", guardado.Caracteristica);
            Assert.IsNull(guardado.Color);
        }

        [TestMethod]
        public void Imagen_SeGuardaYSeBorra()
        {
            var (idMaterial, _) = CrearMaterialConLote(1m);
            var bytes = new byte[] { 1, 2, 3 };

            materiales.GuardarImagen(idMaterial, bytes);
            CollectionAssert.AreEqual(bytes, materiales.ObtenerImagen(idMaterial));

            materiales.GuardarImagen(idMaterial, null);
            Assert.IsNull(materiales.ObtenerImagen(idMaterial));
        }

        [TestMethod]
        public void LoteActualizar_SubirCantidadSubeDisponible()
        {
            var (_, idLote) = CrearMaterialConLote(5m);
            new ModeloRepositorio().Crear(new Modelo { Nombre = "Cub", IdEstadoModelo = EstadoActivo }, new[] { new LoteAsignado(idLote, 2m) });

            var lote = lotes.Obtener(idLote);
            lote.Cantidad = 7m;
            lotes.Actualizar(lote);

            Assert.AreEqual(5m, DisponibleDe(idLote));
        }

        [TestMethod]
        public void LoteActualizar_NoPuedeBajarDeLoUsado()
        {
            var (_, idLote) = CrearMaterialConLote(5m);
            new ModeloRepositorio().Crear(new Modelo { Nombre = "Cub", IdEstadoModelo = EstadoActivo }, new[] { new LoteAsignado(idLote, 4m) });

            var lote = lotes.Obtener(idLote);
            lote.Cantidad = 3m;

            Assert.ThrowsExactly<ReglaNegocioException>(() => lotes.Actualizar(lote));
            Assert.AreEqual(1m, DisponibleDe(idLote));
        }

        [TestMethod]
        public void Lote_CompradoUsadoEntraTodoComoUsado()
        {
            var (idMaterial, _) = CrearMaterialConLote(1m);
            int idLote = lotes.Crear(new Lote { IdMaterial = idMaterial, Cantidad = 4m, CompradoUsado = true, ValorUnitario = 5m });

            var lote = lotes.Obtener(idLote);
            Assert.AreEqual(0m, lote.DisponibleNuevo);
            Assert.AreEqual(4m, lote.DisponibleUsado);
            var fila = materiales.ListarStock().Single();
            Assert.AreEqual(1m, fila.DisponibleNuevo);
            Assert.AreEqual(4m, fila.DisponibleUsado);
            Assert.AreEqual(5m, fila.Disponible);
        }

        [TestMethod]
        public void LoteActualizar_CompradoUsadoAjustaElStockUsado()
        {
            var (idMaterial, _) = CrearMaterialConLote(1m);
            int idLote = lotes.Crear(new Lote { IdMaterial = idMaterial, Cantidad = 4m, CompradoUsado = true });

            var lote = lotes.Obtener(idLote);
            lote.Cantidad = 6m;
            lotes.Actualizar(lote);

            Assert.AreEqual(6m, lotes.Obtener(idLote).DisponibleUsado);
            Assert.AreEqual(0m, lotes.Obtener(idLote).DisponibleNuevo);
        }

        [TestMethod]
        public void LoteActualizar_NuevoPasaAUsadoMientrasNoSalioNada()
        {
            var (_, idLote) = CrearMaterialConLote(4m);
            var lote = lotes.Obtener(idLote);
            lote.CompradoUsado = true;
            lotes.Actualizar(lote);
            Assert.AreEqual(4m, lotes.Obtener(idLote).DisponibleUsado);
            Assert.AreEqual(0m, lotes.Obtener(idLote).DisponibleNuevo);

            // Usado en un modelo ya no se puede cambiar
            new ModeloRepositorio().Crear(new Modelo { Nombre = "Cub", IdEstadoModelo = EstadoActivo },
                new[] { new LoteAsignado(idLote, 1m, EstadosMaterial.Usado) });
            lote = lotes.Obtener(idLote);
            Assert.IsFalse(lote.Intacto);
            lote.CompradoUsado = false;
            Assert.ThrowsExactly<ReglaNegocioException>(() => lotes.Actualizar(lote));
        }

        [TestMethod]
        public void ListarStock_SinLaSolicitudDeCompraYConFabricanteOVarios()
        {
            var (idMaterial, _) = CrearMaterialConLote(2m, fabricante: "Top Flite");
            lotes.Crear(new Lote
            {
                IdMaterial = idMaterial, Cantidad = 1m,
                IdFabricante = IdDe(ListaRepositorio.Fabricantes(), "Hitec"), IdUbicacion = IdDe(ListaRepositorio.Ubicaciones(), "Bolsa Macro")
            });
            int solicitud = materiales.Crear(new Material { IdFamilia = IdFamilia, Grupo = "Pedido", IdTipoUnidad = IdMetros });
            new CompraRepositorio().CrearPedido(solicitud, 3m, null);

            var lista = materiales.ListarStock();
            Assert.AreEqual(idMaterial, lista.Single().IdMaterial);   // la solicitud no aparece
            Assert.AreEqual("Varios", lista.Single().Fabricante);
            Assert.AreEqual("Bolsa Macro", lista.Single().Ubicacion);

            var ultimos = materiales.UltimosDeLaFamilia(IdFamilia);
            Assert.AreEqual(IdDe(ListaRepositorio.Fabricantes(), "Hitec"), ultimos.IdFabricante);
        }

        [TestMethod]
        public void NumeroDeFoto_SeGuardaSeVeEnElListadoYSeDetectaRepetido()
        {
            var (idMaterial, _) = CrearMaterialConLote(1m);
            var m = materiales.Obtener(idMaterial);
            m.FotoNumero = " 1043 ";
            materiales.Actualizar(m);

            Assert.AreEqual("1043", materiales.Obtener(idMaterial).FotoNumero);
            Assert.AreEqual("1043", materiales.ListarStock().Single().Foto);
            Assert.IsNull(materiales.ConNumeroDeFoto("1043", idMaterial));          // el suyo no cuenta
            Assert.AreEqual(idMaterial, materiales.ConNumeroDeFoto("1043", 0).IdMaterial);
        }

        [TestMethod]
        public void Renglones_NuevoYUsadoPorUbicacionYUnoPorModelo()
        {
            var lista = new System.Collections.Generic.List<Lote>
            {
                new Lote { IdLote = 1, IdUbicacion = 1, Ubicacion = "Piso", Cantidad = 4, DisponibleNuevo = 1, DisponibleUsado = 1, ValorUnitario = 2 },
                new Lote { IdLote = 2, IdUbicacion = 1, Ubicacion = "Piso", Cantidad = 3, DisponibleNuevo = 3, ValorUnitario = 6 },
                new Lote { IdLote = 3, IdUbicacion = 2, Ubicacion = "Caja", Cantidad = 1, ValorUnitario = 9 }
            };
            var usos = new System.Collections.Generic.List<UsoDeMaterial>
            {
                new UsoDeMaterial { IdModelo = 7, Modelo = "Aubriot", IdLote = 1, Estado = "N", Cantidad = 2 },
                new UsoDeMaterial { IdModelo = 7, Modelo = "Aubriot", IdLote = 3, Estado = "N", Cantidad = 1 }
            };

            var r = RenglonLote.Agrupar(lista, usos);

            Assert.AreEqual(4, r.Count);
            Assert.AreEqual(("Piso", 4m, 0m, 5m, 2), (r[0].Ubicacion, r[0].Nuevo, r[0].Usado, r[0].ValorUnitario, r[0].Compras.Count));
            // La compra terminada queda en cero, para poder corregirla
            Assert.AreEqual(("Caja", 0m, 0m), (r[1].Ubicacion, r[1].Nuevo, r[1].Usado));
            Assert.AreEqual(("Piso", 0m, 1m), (r[2].Ubicacion, r[2].Nuevo, r[2].Usado));
            Assert.AreEqual(("Modelo Aubriot", 0m, 3m, "Aubriot"), (r[3].Ubicacion, r[3].Nuevo, r[3].Usado, r[3].EnModelo));
        }

        [TestMethod]
        public void LoteEliminar_UsadoEnModeloNoSePuede()
        {
            var (_, idLote) = CrearMaterialConLote(5m);
            new ModeloRepositorio().Crear(new Modelo { Nombre = "Cub", IdEstadoModelo = EstadoActivo }, new[] { new LoteAsignado(idLote, 1m) });

            Assert.ThrowsExactly<ReglaNegocioException>(() => lotes.Eliminar(idLote));
        }

        [TestMethod]
        public void Familia_ConMaterialesNoSePuedeEliminarYNoSeRepite()
        {
            CrearMaterialConLote(1m);
            var familias = new FamiliaRepositorio();

            Assert.ThrowsExactly<ReglaNegocioException>(() => familias.Eliminar(IdFamilia));
            Assert.ThrowsExactly<ReglaNegocioException>(() => familias.Crear(" Revestimientos "));
        }
    }
}
