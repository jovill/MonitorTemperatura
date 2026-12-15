using System;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace MonitorTemperatura
{
    /// <summary>Cores e regras de nível (normal / atenção / alta).</summary>
    public static class Cores
    {
        public static readonly Color Ok = Color.FromArgb(46, 160, 67);
        public static readonly Color Atencao = Color.FromArgb(230, 140, 0);
        public static readonly Color Alta = Color.FromArgb(210, 40, 40);
        public static readonly Color SemDado = Color.Gray;
        public static readonly Color SerieCpu = Color.FromArgb(31, 119, 180);
        public static readonly Color SerieGpu = Color.FromArgb(118, 185, 0);
        public static readonly Color FundoCartao = Color.FromArgb(247, 248, 250);

        /// <summary>0 = normal, 1 = atenção (até 15 °C abaixo do limite), 2 = alta (no limite ou acima).</summary>
        public static int Nivel(double temperatura, int limite)
        {
            if (temperatura >= limite) return 2;
            if (temperatura >= limite - 15) return 1;
            return 0;
        }

        public static Color DoNivel(int nivel)
        {
            switch (nivel)
            {
                case 2: return Alta;
                case 1: return Atencao;
                default: return Ok;
            }
        }

        // Tons de azul/roxo para processadores e de verde/laranja para placas de vídeo
        private static readonly Color[] PaletaCpu =
        {
            SerieCpu, Color.FromArgb(148, 103, 189), Color.FromArgb(23, 190, 207), Color.FromArgb(140, 86, 75)
        };
        private static readonly Color[] PaletaGpu =
        {
            SerieGpu, Color.FromArgb(255, 127, 14), Color.FromArgb(188, 189, 34), Color.FromArgb(227, 119, 194)
        };

        public static Color DaSerie(TipoDispositivo tipo)
        {
            return tipo == TipoDispositivo.GPU ? SerieGpu : SerieCpu;
        }

        // Placa-mãe em verde-azulado; discos em tons de cinza/marrom
        private static readonly Color[] PaletaPlacaMae =
        {
            Color.FromArgb(0, 150, 136), Color.FromArgb(0, 121, 107)
        };
        private static readonly Color[] PaletaDisco =
        {
            Color.FromArgb(121, 85, 72), Color.FromArgb(96, 125, 139), Color.FromArgb(158, 158, 158),
            Color.FromArgb(141, 110, 99), Color.FromArgb(84, 110, 122), Color.FromArgb(117, 117, 117)
        };

        /// <summary>Cor do dispositivo nº "ordem" (1, 2, 3...) do tipo.</summary>
        public static Color DaSerie(TipoDispositivo tipo, int ordem)
        {
            Color[] paleta;
            switch (tipo)
            {
                case TipoDispositivo.GPU: paleta = PaletaGpu; break;
                case TipoDispositivo.PlacaMae: paleta = PaletaPlacaMae; break;
                case TipoDispositivo.Disco: paleta = PaletaDisco; break;
                default: paleta = PaletaCpu; break;
            }
            return paleta[Math.Max(0, ordem - 1) % paleta.Length];
        }
    }

    /// <summary>
    /// Desenha o ícone de 16x16 da bandeja com o número da temperatura.
    /// Cada ícone gerado com GetHicon precisa ser liberado com DestroyIcon.
    /// </summary>
    public sealed class GeradorIcone : IDisposable
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private IntPtr _handleAnterior = IntPtr.Zero;

        public Icon Gerar(double temperatura, Color fundo)
        {
            string texto = ((int)Math.Round(temperatura)).ToString();
            using (var bmp = new Bitmap(16, 16))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (var fonte = new Font("Arial", texto.Length >= 3 ? 7f : 10f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var formato = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.Clear(fundo);
                    g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
                    g.DrawString(texto, fonte, Brushes.White, new RectangleF(0, 0, 16, 16), formato);
                }

                IntPtr handle = bmp.GetHicon();
                Icon icone = Icon.FromHandle(handle);
                LiberarAnterior();
                _handleAnterior = handle;
                return icone;
            }
        }

        private void LiberarAnterior()
        {
            if (_handleAnterior != IntPtr.Zero)
            {
                DestroyIcon(_handleAnterior);
                _handleAnterior = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            LiberarAnterior();
        }
    }
}
