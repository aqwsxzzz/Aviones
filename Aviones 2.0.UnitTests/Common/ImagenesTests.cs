using System.Drawing;
using Aviones_2._0.Common;

namespace Aviones_2._0.UnitTests.Common
{
    [TestClass]
    public class ImagenesTests
    {
        private static Bitmap Foto(Color fondo, Color objeto)
        {
            var b = new Bitmap(60, 40);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(fondo);
                g.FillRectangle(new SolidBrush(objeto), 15, 10, 30, 20);
                // Dentro del objeto, un punto del color del fondo: no está conectado al borde y se conserva
                g.FillRectangle(new SolidBrush(fondo), 28, 18, 4, 4);
            }
            return b;
        }

        [TestMethod]
        public void SinFondo_ElFondoLisoQuedaTransparenteYElObjetoNo()
        {
            var resultado = (Bitmap)Imagenes.SinFondo(Foto(Color.FromArgb(254, 226, 189), Color.DarkBlue));

            Assert.AreEqual(0, resultado.GetPixel(2, 2).A);
            Assert.AreEqual(0, resultado.GetPixel(57, 37).A);
            Assert.AreEqual(255, resultado.GetPixel(20, 15).A);
            Assert.AreEqual(255, resultado.GetPixel(29, 19).A);   // el punto de adentro
        }

        [TestMethod]
        public void SinFondo_SinFondoLisoNoCambia()
        {
            var foto = Foto(Color.White, Color.DarkBlue);
            foto.SetPixel(0, 0, Color.Red);   // una esquina distinta: no es un fondo liso

            Assert.AreSame(foto, Imagenes.SinFondo(foto));
        }
    }
}
