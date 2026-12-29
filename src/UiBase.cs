// As peças com que as telas são montadas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Pulso
{
    // O que as telas precisam saber do programa. O programa de verdade e os testes respondem igual.
    public interface IPulso
    {
        Config Cfg { get; }
        Leituras Agora { get; }
        Faixas Faixas { get; }
        List<Relatorio> Relatorios();
        void Mudou();                       // guarda as escolhas e aplica no painel
        bool FpsLiberado { get; }
        void LiberaFps();
        bool AbreComWindows { get; set; }
        int TelaHz { get; }
        void PausaTeclas(bool pausa);
        string TrocaTecla(bool medir, Tecla nova);   // null quando deu certo; senão, o motivo
        void Apaga(Relatorio r);
        void Atualizar();                   // baixa a versão nova, troca e abre de novo
        void ProcurarVersao();
        string Espera { get; }              // por que a troca ainda não pode entrar; null quando pode
        void AbrePasta();
    }

    public interface IPagina
    {
        FrameworkElement Raiz { get; }
        void Atualiza();                    // chamada duas vezes por segundo enquanto a tela está visível
    }

    public static class Ui
    {
        public static readonly SolidColorBrush Branco = P(255, 255, 255, 255), Fraco = P(172, 255, 255, 255), Apagado = P(112, 255, 255, 255),
            Vidro = P(20, 255, 255, 255), Borda = P(34, 255, 255, 255), Ambar = P(255, 255, 181, 71), Vermelho = P(255, 255, 112, 112), Nada = P(0, 0, 0, 0);

        static SolidColorBrush P(byte a, byte r, byte g, byte b) { var p = new SolidColorBrush(Color.FromArgb(a, r, g, b)); p.Freeze(); return p; }

        static ResourceDictionary estilos;
        public static ResourceDictionary Estilos
        {
            get
            {
                if (estilos == null)
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Tema.xaml")) estilos = (ResourceDictionary)XamlReader.Load(s);
                return estilos;
            }
        }

        public static Style Estilo(string nome) { return (Style)Estilos[nome]; }

        public static TextBlock Texto(string s, double tam, Brush cor = null, FontWeight? peso = null)
        {
            return new TextBlock { Text = s, FontSize = tam, Foreground = cor ?? Branco, FontWeight = peso ?? FontWeights.Normal, FontFamily = Letras.Texto, TextTrimming = TextTrimming.CharacterEllipsis };
        }

        public static TextBlock Titulo(string s, double tam, Brush cor = null)
        {
            return new TextBlock { Text = s, FontSize = tam, Foreground = cor ?? Branco, FontWeight = FontWeights.Black, FontFamily = Letras.Titulo };
        }

        public static T Em<T>(T e, double esq = 0, double topo = 0, double dir = 0, double baixo = 0) where T : FrameworkElement
        {
            e.Margin = new Thickness(esq, topo, dir, baixo); return e;
        }

        public static StackPanel Coluna(params UIElement[] f) { var p = new StackPanel(); foreach (var e in f) p.Children.Add(e); return p; }
        public static StackPanel Fileira(params UIElement[] f) { var p = Coluna(f); p.Orientation = Orientation.Horizontal; return p; }

        // O vidro fosco: só no que flutua sobre o fundo, nunca um dentro do outro.
        public static Border Cartao(UIElement dentro, double raio = 22, double folga = 24)
        {
            return new Border { Background = Vidro, BorderBrush = Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(raio), Padding = new Thickness(folga), Child = dentro };
        }

        public static ToggleButton Chave(string nome, bool ligada, Action<bool> mudou, double largura = 56)
        {
            var c = new ToggleButton { Style = Estilo("Chave"), IsChecked = ligada, Width = largura, Height = largura * 48 / 92 };
            System.Windows.Automation.AutomationProperties.SetName(c, nome);
            c.Checked += (s, e) => mudou(true);
            c.Unchecked += (s, e) => mudou(false);
            return c;
        }

        public static Button Botao(string nome, Action ao)
        {
            var b = new Button { Style = Estilo("Botao"), Content = nome, FontFamily = Letras.Texto };
            b.Click += (s, e) => ao();
            return b;
        }

        // Uma fileira de opções em que só uma fica marcada.
        public static FrameworkElement Pilulas(string grupo, string[] nomes, int escolhida, Action<int> ao)
        {
            var f = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < nomes.Length; i++)
            {
                int n = i;
                var r = new RadioButton { Style = Estilo("Pilula"), Content = nomes[i], GroupName = grupo, IsChecked = i == escolhida, FontFamily = Letras.Texto };
                r.Checked += (s, e) => ao(n);
                f.Children.Add(r);
            }
            return new Border { Background = Vidro, CornerRadius = new CornerRadius(20), Padding = new Thickness(3), Child = f, HorizontalAlignment = HorizontalAlignment.Left };
        }

        public static ScrollViewer Rola(UIElement dentro)
        {
            return new ScrollViewer { Content = dentro, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        }

        // O traço do batimento: a marca do Pulso.
        public static System.Windows.Shapes.Path Marca(double largura, Brush cor)
        {
            double k = largura / 33.0;
            var p = new System.Windows.Shapes.Path { Stroke = cor, StrokeThickness = 3.6 * k, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = largura, Height = 30 * k };
            p.Data = new PathGeometry(new[] { new PathFigure(new Point(0, 15 * k), new[] { new PolyLineSegment(new[] {
                new Point(8 * k, 15 * k), new Point(13 * k, 3 * k), new Point(20 * k, 27 * k), new Point(25 * k, 15 * k), new Point(33 * k, 15 * k) }, true) }, false) });
            return p;
        }

        static BitmapSource arte, desfocada;
        public static void Esquece() { arte = null; desfocada = null; }
        public static BitmapSource Arte
        {
            get
            {
                if (arte != null) return arte;
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("inicio.jpg"))
                {
                    var b = new BitmapImage(); b.BeginInit(); b.StreamSource = s; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze();
                    return arte = b;
                }
            }
        }

        // A mesma arte fora de foco e escurecida, para o fundo das outras abas. Calculada uma vez só.
        public static BitmapSource Desfocada
        {
            get
            {
                if (desfocada != null) return desfocada;
                const int L = 465, A = 308;
                var img = new Image { Source = Arte, Width = L, Height = A, Stretch = Stretch.Fill, Effect = new BlurEffect { Radius = 34, KernelType = KernelType.Gaussian } };
                // sobra nas bordas para o desfoque não clarear os cantos
                var tela = new Canvas { Width = L, Height = A };
                img.Width = L + 80; img.Height = A + 80; Canvas.SetLeft(img, -40); Canvas.SetTop(img, -40);
                tela.Children.Add(img);
                tela.Children.Add(new Rectangle { Width = L, Height = A, Fill = new SolidColorBrush(Color.FromArgb(132, 14, 0, 3)) });
                tela.Measure(new Size(L, A)); tela.Arrange(new Rect(0, 0, L, A)); tela.UpdateLayout();
                var alvo = new RenderTargetBitmap(L, A, 96, 96, PixelFormats.Pbgra32);
                alvo.Render(tela); alvo.Freeze();
                return desfocada = alvo;
            }
        }
    }

    // Desenho livre dentro de uma tela (a prévia do painel e os gráficos).
    public sealed class Quadro : FrameworkElement
    {
        public Action<DrawingContext, Size> Pinta;
        protected override void OnRender(DrawingContext dc) { if (Pinta != null) Pinta(dc, RenderSize); }
    }
}
