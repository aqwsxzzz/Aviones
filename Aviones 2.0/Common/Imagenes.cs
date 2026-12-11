using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Aviones_2._0.Common
{
    public static class Imagenes
    {
        private const int LadoMaximo = 1200;

        /// <summary>Pide un archivo de imagen. Devuelve null si se cancela.</summary>
        public static byte[] Elegir(IWin32Window dueño, int ladoMaximo = LadoMaximo) => Elegir(dueño, out _, ladoMaximo);

        /// <param name="nombre">El nombre del archivo elegido, sin carpeta ni extensión (el número de la foto).</param>
        public static byte[] Elegir(IWin32Window dueño, out string nombre, int ladoMaximo = LadoMaximo)
        {
            nombre = null;
            using (var dialogo = new OpenFileDialog
            {
                Title = "Elegir foto",
                Filter = "Imágenes|*.jpg;*.jpeg;*.png;*.bmp;*.gif|Todos los archivos|*.*"
            })
            {
                if (dialogo.ShowDialog(dueño) != DialogResult.OK)
                {
                    return null;
                }
                try
                {
                    var bytes = LeerArchivo(dialogo.FileName, ladoMaximo);
                    nombre = Path.GetFileNameWithoutExtension(dialogo.FileName);
                    return bytes;
                }
                catch (Exception ex) when (ex is OutOfMemoryException || ex is ArgumentException || ex is IOException)
                {
                    Mensajes.Aviso(dueño, "No se pudo abrir la imagen:\n" + ex.Message, "Foto");
                    return null;
                }
            }
        }

        /// <summary>
        /// Lee la imagen y la achica si es muy grande, para no llenar la base.
        /// Si tiene transparencia se guarda como PNG, si no como JPEG.
        /// </summary>
        public static byte[] LeerArchivo(string ruta, int ladoMaximo = LadoMaximo)
        {
            using (var original = Image.FromFile(ruta))
            {
                double escala = Math.Min(1.0, (double)ladoMaximo / Math.Max(original.Width, original.Height));
                int ancho = Math.Max(1, (int)(original.Width * escala));
                int alto = Math.Max(1, (int)(original.Height * escala));
                bool transparente = Image.IsAlphaPixelFormat(original.PixelFormat);

                using (var copia = new Bitmap(ancho, alto, transparente ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb))
                using (var g = Graphics.FromImage(copia))
                using (var ms = new MemoryStream())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.Clear(transparente ? Color.Transparent : Color.White);
                    g.DrawImage(original, 0, 0, ancho, alto);
                    copia.Save(ms, transparente ? ImageFormat.Png : ImageFormat.Jpeg);
                    return ms.ToArray();
                }
            }
        }

        /// <summary>Convierte los bytes guardados en una imagen independiente del stream.</summary>
        public static Image DesdeBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return null;
            }
            try
            {
                using (var ms = new MemoryStream(bytes))
                using (var imagen = Image.FromStream(ms))
                {
                    return new Bitmap(imagen);
                }
            }
            catch (ArgumentException)
            {
                return null; // datos dañados: se muestra sin foto
            }
        }

        /// <summary>Reemplaza la imagen del PictureBox liberando la anterior.</summary>
        public static void Mostrar(PictureBox caja, Image imagen)
        {
            var anterior = caja.Image;
            caja.Image = imagen;
            anterior?.Dispose();
        }

        /// <summary>Reemplaza la imagen y ajusta la caja a su forma, sin pasar el tamaño máximo.</summary>
        public static void Mostrar(PictureBox caja, Image imagen, Size maximo)
        {
            Mostrar(caja, imagen);
            AjustarCaja(caja, maximo);
        }

        /// <summary>
        /// Achica la caja a la forma de la imagen (vertical, horizontal o cuadrada) dentro del máximo,
        /// así no quedan franjas en blanco a los costados. Sin imagen, la caja queda del tamaño máximo.
        /// </summary>
        public static void AjustarCaja(PictureBox caja, Size maximo)
        {
            var imagen = caja.Image;
            var borde = caja.Size - caja.ClientSize;
            int anchoMax = Math.Max(1, maximo.Width - borde.Width);
            int altoMax = Math.Max(1, maximo.Height - borde.Height);
            if (imagen == null || imagen.Width == 0 || imagen.Height == 0)
            {
                caja.Size = maximo;
                return;
            }
            double escala = Math.Min((double)anchoMax / imagen.Width, (double)altoMax / imagen.Height);
            caja.Size = new Size(
                Math.Max(1, (int)Math.Round(imagen.Width * escala)) + borde.Width,
                Math.Max(1, (int)Math.Round(imagen.Height * escala)) + borde.Height);
        }

        /// <summary>Muestra la imagen a pantalla completa; se cierra con un clic o Esc.</summary>
        public static void Ampliar(IWin32Window dueño, Image imagen, string titulo)
        {
            if (imagen == null)
            {
                return;
            }
            // Detrás de la foto, el color de la sección (las fotos sin fondo se ven como en la pantalla)
            var pantalla = (dueño == null ? null : Control.FromHandle(dueño.Handle))?.FindForm();
            Color fondo = pantalla != null && pantalla.BackColor.A == 255 ? pantalla.BackColor : Color.Black;
            using (var form = new Form
            {
                Text = titulo,
                WindowState = FormWindowState.Maximized,
                FormBorderStyle = FormBorderStyle.None,
                BackColor = fondo,
                KeyPreview = true,
                ShowInTaskbar = false
            })
            using (var caja = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = imagen })
            using (var achicar = new Button { Text = "ACHICAR", Size = new Size(160, 50) })
            {
                // Lo más grande que entra sin deformarse; abajo a la derecha, el botón para volver
                form.Controls.Add(caja);
                Estilo.BotonSecundario(achicar);
                achicar.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
                achicar.Click += (s, e) => form.Close();
                form.Controls.Add(achicar);
                achicar.BringToFront();
                form.Shown += (s, e) =>
                {
                    achicar.Location = new Point(form.ClientSize.Width - achicar.Width - 30, form.ClientSize.Height - achicar.Height - 30);
                    achicar.Focus();
                };
                caja.Click += (s, e) => form.Close();
                form.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) form.Close(); };
                form.ShowDialog(dueño);
                caja.Image = null; // la imagen es de quien llama
            }
        }
    }
}
