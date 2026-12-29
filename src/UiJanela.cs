// A janela: fundo, marca, abas e a aba escolhida. O desenho tem 1240×820 e encolhe ou cresce inteiro,
// por isso nada fica para fora em tela pequena.
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Pulso
{
    public sealed class Casca
    {
        public const double Largura = 1240, Altura = 820;
        public static readonly string[] Abas = { "Início", "Painel", "Medições", "Sensores", "Ajustes" };

        readonly IPulso app;
        public readonly Grid Raiz = new Grid();
        readonly Grid desenho = new Grid();
        readonly Image nitida, borrada;
        readonly Border pe;
        readonly ContentControl meio = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        readonly RadioButton[] abas = new RadioButton[5];
        readonly ScaleTransform escala = new ScaleTransform(1, 1);
        readonly CartaoNovo novo;
        readonly Button seta;                   // há versão nova: aparece quando o cartão não está à vista
        public IPagina Pagina;
        public int Aba = -1;
        public Action Minimizar, Maximizar, Fechar;

        public Casca(IPulso app)
        {
            this.app = app;
            Raiz.Resources.MergedDictionaries.Add(Ui.Estilos);
            Raiz.Background = new SolidColorBrush(Color.FromRgb(20, 0, 4));
            Raiz.ClipToBounds = true;
            nitida = new Image { Source = Ui.Arte, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            borrada = new Image { Source = Ui.Desfocada, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0 };
            RenderOptions.SetBitmapScalingMode(nitida, BitmapScalingMode.HighQuality);
            Raiz.Children.Add(nitida); Raiz.Children.Add(borrada);

            // um escurecimento no pé, para o menu nunca brigar com a arte
            var sombra = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            sombra.GradientStops.Add(new GradientStop(Color.FromArgb(0, 30, 0, 4), 0));
            sombra.GradientStops.Add(new GradientStop(Color.FromArgb(250, 30, 0, 4), 1));
            pe = new Border { Background = sombra, Height = 210, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            Raiz.Children.Add(pe);

            desenho.LayoutTransform = escala;
            desenho.RowDefinitions.Add(new RowDefinition { Height = new GridLength(120) });
            desenho.RowDefinitions.Add(new RowDefinition());
            desenho.RowDefinitions.Add(new RowDefinition { Height = new GridLength(100) });

            var marca = Ui.Fileira(Ui.Marca(33, Ui.Branco), Ui.Em(Ui.Texto("Pulso", 26, Ui.Branco, FontWeights.Bold), 11));
            marca.HorizontalAlignment = HorizontalAlignment.Left; marca.VerticalAlignment = VerticalAlignment.Top; marca.Margin = new Thickness(56, 46, 0, 0);
            desenho.Children.Add(marca);

            seta = DaJanela("Versão nova", "M5.5,0 V9 M1.5,5.5 L5.5,9.5 L9.5,5.5 M0,12 H11", () => { CartaoNovo.Dispensado = false; Vai(0); Atualiza(); });
            ((System.Windows.Shapes.Path)seta.Content).Stroke = new SolidColorBrush(Color.FromRgb(255, 92, 110));
            ((System.Windows.Shapes.Path)seta.Content).StrokeThickness = 1.8;
            var janela = Ui.Fileira(seta, DaJanela("Minimizar", "M0,6 H11", () => { if (Minimizar != null) Minimizar(); }),
                DaJanela("Maximizar", "M0.5,0.5 H10.5 V10.5 H0.5 Z", () => { if (Maximizar != null) Maximizar(); }),
                DaJanela("Fechar", "M0,0 L11,11 M11,0 L0,11", () => { if (Fechar != null) Fechar(); }));
            janela.HorizontalAlignment = HorizontalAlignment.Right; janela.VerticalAlignment = VerticalAlignment.Top; janela.Margin = new Thickness(0, 8, 8, 0);
            desenho.Children.Add(janela);

            Grid.SetRow(meio, 1); desenho.Children.Add(meio);

            var menu = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(56, 8, 0, 0) };
            for (int i = 0; i < Abas.Length; i++)
            {
                int n = i;
                abas[i] = new RadioButton { Style = Ui.Estilo("Aba"), Content = Abas[i], GroupName = "abas", FontFamily = Letras.Texto };
                abas[i].Checked += (s, e) => Vai(n);
                WindowChrome.SetIsHitTestVisibleInChrome(abas[i], true);
                menu.Children.Add(abas[i]);
            }
            Grid.SetRow(menu, 2); desenho.Children.Add(menu);

            novo = new CartaoNovo(app) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 62, 44, 0) };
            Grid.SetRowSpan(novo, 2); desenho.Children.Add(novo);
            Raiz.Children.Add(desenho);
            Raiz.SizeChanged += (s, e) => Ajusta(e.NewSize);
            Vai(0);
        }

        static Button DaJanela(string nome, string traco, Action ao)
        {
            var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(traco), Stroke = Ui.Branco, StrokeThickness = 1.2 };
            var b = new Button { Style = Ui.Estilo("DaJanela"), Content = p };
            System.Windows.Automation.AutomationProperties.SetName(b, nome);
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            b.Click += (s, e) => ao();
            return b;
        }

        // O desenho ocupa a janela inteira na mesma escala na largura e na altura.
        public void Ajusta(Size s)
        {
            double k = Math.Min(s.Width / Largura, s.Height / Altura);
            if (k <= 0) return;
            escala.ScaleX = escala.ScaleY = k;
            desenho.Width = s.Width / k; desenho.Height = s.Height / k;
            pe.Height = 210 * k;
        }

        public void Vai(int n)
        {
            if (n == Aba) return;
            Aba = n;
            abas[n].IsChecked = true;
            Pagina = n == 0 ? new PaginaInicio(app) : n == 1 ? (IPagina)new PaginaPainel(app) : n == 2 ? new PaginaMedicoes(app) : n == 3 ? (IPagina)new PaginaSensores(app) : new PaginaAjustes(app);
            meio.Content = Pagina.Raiz;
            var suave = new CubicEase { EasingMode = EasingMode.EaseOut };
            borrada.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(n == 0 ? 0 : 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = suave });
            var sobe = new TranslateTransform(0, 10);
            Pagina.Raiz.RenderTransform = sobe;
            sobe.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = suave });
            Pagina.Raiz.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            Versao();
        }

        void Versao()
        {
            if (novo == null) return;
            novo.Atualiza();
            if (Aba != 0) novo.Visibility = Visibility.Collapsed;
            seta.Visibility = CartaoNovo.Ha && novo.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public void Atualiza() { if (Pagina != null) Pagina.Atualiza(); Versao(); }
    }

    public sealed class Janela : Window
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr j);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr j, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int o);

        public static int Hz()
        {
            IntPtr dc = GetDC(IntPtr.Zero); int hz = GetDeviceCaps(dc, 116); ReleaseDC(IntPtr.Zero, dc);
            return hz > 1 ? hz : 0;
        }

        static bool animacoesAcertadas;
        public readonly Casca Casca;
        readonly DispatcherTimer ritmo = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };

        public Janela(IPulso app)
        {
            // o que se move acompanha o monitor, não os 60 por segundo de fábrica
            if (!animacoesAcertadas)
            {
                animacoesAcertadas = true;
                Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(Math.Max(60, Hz())));
            }
            Title = "Pulso";
            var area = SystemParameters.WorkArea;
            double k = Math.Min(1, Math.Min(area.Width * 0.94 / Casca.Largura, area.Height * 0.94 / Casca.Altura));
            Width = Casca.Largura * k; Height = Casca.Altura * k;
            MinWidth = Math.Min(620, Width); MinHeight = Math.Min(410, Height);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(20, 0, 4));
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 70, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });

            Casca = new Casca(app);
            Content = Casca.Raiz;
            Casca.Minimizar = () => WindowState = WindowState.Minimized;
            Casca.Maximizar = () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            Casca.Fechar = Close;
            // maximizada, a janela passa um pouco da tela: compensa
            StateChanged += (s, e) => Casca.Raiz.Margin = WindowState == WindowState.Maximized ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 4) : new Thickness(0);

            ritmo.Tick += (s, e) => { if (WindowState != WindowState.Minimized) Casca.Atualiza(); };
            IsVisibleChanged += (s, e) => { if (IsVisible) { Casca.Atualiza(); ritmo.Start(); } else ritmo.Stop(); };
            // fechar desmonta a janela inteira (o Pulso continua junto do relógio e fica leve)
            Closed += (s, e) => { ritmo.Stop(); Content = null; };
        }

        public void Aparece()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }
    }
}
