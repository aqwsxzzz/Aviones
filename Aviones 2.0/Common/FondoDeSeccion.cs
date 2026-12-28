using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace Aviones_2._0.Common
{
    /// <summary>
    /// El fondo de una sección (Materiales, Modelos, Compras): su color de siempre o una foto que elige
    /// cada uno, como en la pantalla principal. La foto cubre toda la pantalla sin deformarse; se guarda
    /// en esta computadora, una por sección. Las listas no pueden ser transparentes: lo que queda vacío
    /// debajo de sus renglones sigue del color de la sección.
    /// </summary>
    public class FondoDeSeccion
    {
        private readonly Form pantalla;
        private readonly string archivo;
        private Image foto;

        private FondoDeSeccion(Form pantalla, string seccion)
        {
            this.pantalla = pantalla;
            archivo = Path.Combine(Path.GetDirectoryName(Instalacion.Rutas.Datos), $"fondo_{seccion}.jpg");
        }

        /// <summary>
        /// Agrega el botón "Cambiar fondo..." abajo a la izquierda (como en la pantalla principal) y pone la foto
        /// si había una elegida.
        /// </summary>
        /// <param name="enFila">Si abajo a la izquierda ya hay una fila de botones, el botón va primero en ella.</param>
        public static Button Habilitar(Form pantalla, string seccion, FlowLayoutPanel enFila = null)
        {
            var fondo = new FondoDeSeccion(pantalla, seccion);
            var boton = new Button
            {
                Text = "Cambiar fondo...",
                Font = new Font("Arial", 9F),
                BackColor = SystemColors.Control,
                UseVisualStyleBackColor = true,
                TabStop = false
            };
            boton.Click += (s, e) => fondo.Cambiar();
            if (enFila != null)
            {
                boton.Size = new Size(130, 40);
                boton.Margin = new Padding(0, 0, 14, 0);
                enFila.Controls.Add(boton);
                enFila.Controls.SetChildIndex(boton, 0);
            }
            else
            {
                boton.Bounds = new Rectangle(16, Estilo.LugarSalir.Bottom - 30, 130, 30);
                pantalla.Controls.Add(boton);
                boton.BringToFront();
            }

            // Lo de adentro deja ver el fondo; las listas, cuadros y botones conservan su color
            Transparentar(pantalla, pantalla.BackColor);
            // Sin parpadeo al dibujar la foto detrás de todo
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(pantalla, true);
            pantalla.Resize += (s, e) => fondo.Pintar();
            pantalla.HandleCreated += (s, e) => fondo.DibujarDeUnaVez();
            pantalla.Disposed += (s, e) => { pantalla.BackgroundImage?.Dispose(); fondo.foto?.Dispose(); };
            fondo.Cargar();
            return boton;
        }

        private static void Transparentar(Control padre, Color seccion)
        {
            foreach (Control c in padre.Controls)
            {
                if (c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel || c is GroupBox || c is Label || c is CheckBox || c is RadioButton
                    || c is SplitContainer || c is SplitterPanel)
                {
                    // Los recuadros de totales tienen su propio color: se respeta
                    if (c.BackColor == seccion || c.BackColor == padre.BackColor || c.BackColor == SystemColors.Control || c.BackColor == Color.Transparent)
                    {
                        try
                        {
                            c.BackColor = Color.Transparent;
                        }
                        catch (ArgumentException)
                        {
                            // Hay controles que no admiten transparencia: quedan con el color de la sección
                        }
                    }
                }
                Transparentar(c, seccion);
            }
        }

        private void Cargar()
        {
            var anterior = foto;
            foto = null;
            try
            {
                if (File.Exists(archivo))
                {
                    foto = Imagenes.DesdeBytes(File.ReadAllBytes(archivo));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            anterior?.Dispose();
            Pintar();
        }

        /// <summary>La foto, agrandada hasta cubrir la pantalla y recortada en los bordes, centrada; sin foto, el color.</summary>
        private void Pintar()
        {
            var area = pantalla.ClientSize;
            var anterior = pantalla.BackgroundImage;
            if (foto == null || area.Width == 0 || area.Height == 0)
            {
                pantalla.BackgroundImage = null;
            }
            else
            {
                var lienzo = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(lienzo))
                {
                    float escala = Math.Max((float)area.Width / foto.Width, (float)area.Height / foto.Height);
                    float ancho = foto.Width * escala, alto = foto.Height * escala;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(foto, (area.Width - ancho) / 2, (area.Height - alto) / 2, ancho, alto);
                }
                pantalla.BackgroundImageLayout = ImageLayout.None;
                pantalla.BackgroundImage = lienzo;
            }
            anterior?.Dispose();
            DibujarDeUnaVez();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr ventana, int indice);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr ventana, int indice, int valor);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_COMPOSITED = 0x02000000;

        /// <summary>
        /// Con foto de fondo, cada parte transparente vuelve a dibujar la foto detrás de ella y al cambiar los datos
        /// se ve parpadear. Así Windows arma toda la pantalla aparte y la muestra entera, ya terminada.
        /// Con el color liso no hace falta.
        /// </summary>
        private void DibujarDeUnaVez()
        {
            if (!pantalla.IsHandleCreated)
            {
                return;
            }
            int estilo = GetWindowLong(pantalla.Handle, GWL_EXSTYLE);
            int nuevo = foto != null ? estilo | WS_EX_COMPOSITED : estilo & ~WS_EX_COMPOSITED;
            if (nuevo != estilo)
            {
                SetWindowLong(pantalla.Handle, GWL_EXSTYLE, nuevo);
                pantalla.Invalidate(true);
            }
        }

        private void Cambiar()
        {
            if (foto != null)
            {
                int respuesta = Mensajes.Elegir(pantalla, "¿Elegir otra foto de fondo, o dejar el color de la sección?", "Fondo",
                    "OTRA FOTO", "COLOR DE LA SECCIÓN", "CANCELAR");
                if (respuesta == 2)
                {
                    return;
                }
                if (respuesta == 1)
                {
                    Mensajes.Intentar(pantalla, () => File.Delete(archivo));
                    Cargar();
                    return;
                }
            }
            byte[] nueva = Imagenes.Elegir(pantalla, 2560);
            if (nueva != null && Mensajes.Intentar(pantalla, () =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(archivo));
                    File.WriteAllBytes(archivo, nueva);
                }))
            {
                Cargar();
            }
        }
    }
}
