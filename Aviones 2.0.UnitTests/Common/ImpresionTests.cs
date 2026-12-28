using Aviones_2._0.Common;

namespace Aviones_2._0.UnitTests.Common
{
    [TestClass]
    public class ImpresionTests
    {
        [TestMethod]
        [DataRow(100, 32, true, 32)]   // no entran todos: hoja llena
        [DataRow(10, 32, true, 10)]    // entran, con los totales debajo
        [DataRow(29, 32, true, 29)]    // justo entran los totales
        [DataRow(30, 32, true, 28)]    // no entran los totales: dos renglones los acompañan en la otra hoja
        [DataRow(32, 32, true, 30)]
        [DataRow(32, 32, false, 32)]   // sin totales, la hoja se llena
        [DataRow(2, 32, true, 2)]
        public void RenglonesEnLaHoja_LosTotalesNoQuedanSolos(int quedan, int entran, bool conPie, int esperado)
        {
            Assert.AreEqual(esperado, ImpresionGrilla.RenglonesEnLaHoja(quedan, entran, conPie));
        }
    }
}
