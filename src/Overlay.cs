// Uma janela transparente, sempre na frente, que o mouse atravessa. Não toca no jogo.
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pulso
{
    public sealed class Overlay : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] public struct Ponto { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct Tamanho { public int L, A; }
        [StructLayout(LayoutKind.Sequential)] struct Mistura { public byte Op, Bandeiras, Opacidade, Formato; }
        [StructLayout(LayoutKind.Sequential)] struct Cabecalho { public int Tam, L, A; public short Planos, Bits; public int Compressao, TamImagem, X, Y, Cores, Importantes; }

        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr j, IntPtr dcTela, ref Ponto pos, ref Tamanho tam, IntPtr dcMem, ref Ponto origem, int chave, ref Mistura m, int modo);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr j);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr j, IntPtr dc);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr j, int modo);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr j, IntPtr depois, int x, int y, int l, int a, uint modo);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr j, uint modo);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Cabecalho c, uint uso, out IntPtr bits, IntPtr secao, uint desloc);

        IntPtr memoria, bitmap, bits, antigo;
        int largura, altura;
        RenderTargetBitmap alvo;
        public bool Visivel { get; private set; }
        public bool ForaDaGravacaoFalhou;

        public Overlay()
        {
            var p = new CreateParams
            {
                Caption = "Pulso no jogo",
                Style = unchecked((int)0x80000000), // WS_POPUP
                // em camadas, atravessável, na frente, fora do Alt+Tab, sem roubar o foco
                ExStyle = 0x00080000 | 0x00000020 | 0x00000008 | 0x00000080 | 0x08000000,
                Width = 1, Height = 1
            };
            CreateHandle(p);
        }

        public void SumirDaGravacao(bool sim)
        {
            ForaDaGravacaoFalhou = !SetWindowDisplayAffinity(Handle, sim ? 0x11u : 0u) && sim;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDCW(string driver, string dispositivo, string saida, IntPtr modo);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int o);

        // Atualização do monitor em que o jogo está. Zero quando o Windows não diz.
        public static int HzDe(string dispositivo)
        {
            IntPtr dc = CreateDCW(dispositivo, null, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return 0;
            int hz = GetDeviceCaps(dc, 116); DeleteDC(dc);
            return hz > 1 ? hz : 0;
        }

        // Onde encostar o painel dentro da área do monitor.
        public static Ponto Encosta(int canto, int esq, int topo, int dir, int baixo, int l, int a, int margem)
        {
            var p = new Ponto();
            p.X = (canto == 1 || canto == 3) ? dir - margem - l : esq + margem;
            p.Y = (canto >= 2) ? baixo - margem - a : topo + margem;
            return p;
        }

        // escala: pixels por ponto do desenho.
        public void Mostra(Cena cena, Config cfg, System.Drawing.Rectangle monitor, double escala)
        {
            Size s = Desenho.Pinta(null, cena, cfg);
            // com muita coisa ligada em tela pequena, encolhe em vez de passar da borda
            escala = Math.Min(escala, Math.Min(monitor.Width / (s.Width + 28), monitor.Height / (s.Height + 28)));
            int l = Math.Max(1, (int)Math.Ceiling(s.Width * escala)), a = Math.Max(1, (int)Math.Ceiling(s.Height * escala));
            if (l != largura || a != altura || alvo == null || Math.Abs(alvo.DpiX - 96 * escala) > 0.01) Prepara(l, a, escala);

            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) Desenho.Pinta(dc, cena, cfg);
            alvo.Clear();
            alvo.Render(v);
            alvo.CopyPixels(new Int32Rect(0, 0, l, a), bits, l * 4 * a, l * 4);

            var onde = Encosta(cfg.Canto, monitor.Left, monitor.Top, monitor.Right, monitor.Bottom, l, a, (int)(14 * escala));
            var tam = new Tamanho { L = l, A = a };
            var origem = new Ponto();
            var mistura = new Mistura { Op = 0, Opacidade = 255, Formato = 1 };
            IntPtr tela = GetDC(IntPtr.Zero);
            UpdateLayeredWindow(Handle, tela, ref onde, ref tam, memoria, ref origem, 0, ref mistura, 2);
            ReleaseDC(IntPtr.Zero, tela);
            if (!Visivel) { ShowWindow(Handle, 8); Visivel = true; NaFrente(); } // mostrar sem ativar
        }

        public void Esconde() { if (Visivel) { ShowWindow(Handle, 0); Visivel = false; } }

        // Alguns jogos se colocam na frente; repõe o painel sem mexer no foco.
        public void NaFrente() { SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }

        void Prepara(int l, int a, double escala)
        {
            Solta();
            var c = new Cabecalho { Tam = 40, L = l, A = -a, Planos = 1, Bits = 32 };
            IntPtr tela = GetDC(IntPtr.Zero);
            memoria = CreateCompatibleDC(tela);
            bitmap = CreateDIBSection(tela, ref c, 0, out bits, IntPtr.Zero, 0);
            ReleaseDC(IntPtr.Zero, tela);
            antigo = SelectObject(memoria, bitmap);
            largura = l; altura = a;
            alvo = new RenderTargetBitmap(l, a, 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        }

        void Solta()
        {
            if (memoria != IntPtr.Zero) { SelectObject(memoria, antigo); DeleteDC(memoria); memoria = IntPtr.Zero; }
            if (bitmap != IntPtr.Zero) { DeleteObject(bitmap); bitmap = IntPtr.Zero; }
        }

        public void Dispose() { Solta(); if (Handle != IntPtr.Zero) DestroyHandle(); }
    }
}
