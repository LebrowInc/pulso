// O cartão de versão nova, no canto da tela inicial.
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shell;

namespace Pulso
{
    public sealed class CartaoNovo : Grid
    {
        public static bool Dispensado;          // "Agora não": fica fora da frente até o programa abrir de novo

        readonly IPulso app;
        readonly TextBlock titulo = Ui.Titulo("", 24), texto = Ui.Texto("", 14, Ui.Fraco, FontWeights.Medium);
        readonly Border trilho = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Ui.Vidro, Margin = new Thickness(0, 14, 0, 0) };
        readonly Border cheio = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left };
        readonly DockPanel sozinho = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
        readonly StackPanel botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        readonly DockPanel pe = new DockPanel { Margin = new Thickness(0, 18, 0, 0) };
        readonly Button mudou;
        string desenhado = "";

        // há uma versão nova para contar?
        public static bool Ha { get { var p = Novo.Agora; return Novo.Versao != null && p != Novo.Passo.Nada && p != Novo.Passo.Procurando; } }

        public CartaoNovo(IPulso app)
        {
            this.app = app;
            Width = 376;
            var brilho = new DropShadowEffect { Color = Color.FromRgb(255, 92, 110), ShadowDepth = 0, BlurRadius = 42, Opacity = 0.55 };
            var halo = new Border { CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(Color.FromRgb(36, 5, 11)), Effect = brilho };
            Children.Add(halo);
            if (SystemParameters.ClientAreaAnimation)
                brilho.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(0.25, 0.8, TimeSpan.FromSeconds(1.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });

            var tudo = new StackPanel();
            tudo.Children.Add(titulo);
            texto.TextWrapping = TextWrapping.Wrap; texto.TextTrimming = TextTrimming.None; texto.Margin = new Thickness(0, 4, 0, 0);
            tudo.Children.Add(texto);
            trilho.Child = cheio;
            tudo.Children.Add(trilho);

            var chave = Ui.Chave("Atualizar sozinho", app.Cfg.AtualizaSozinho, v => { app.Cfg.AtualizaSozinho = v; if (v) app.Cfg.AvisaVersao = true; app.Cfg.Guarda(); }, 46);
            DockPanel.SetDock(chave, Dock.Right); sozinho.Children.Add(chave);
            var n = Ui.Texto("Atualizar sozinho", 14, Ui.Branco, FontWeights.SemiBold); n.VerticalAlignment = VerticalAlignment.Center;
            sozinho.Children.Add(n);
            tudo.Children.Add(sozinho);

            mudou = Ui.Botao("O que mudou", () => Process.Start(Novo.Pagina));
            mudou.Background = Ui.Nada; mudou.Foreground = Ui.Fraco; mudou.Padding = new Thickness(0, 9, 0, 9);
            DockPanel.SetDock(mudou, Dock.Left);
            pe.Children.Add(mudou); pe.Children.Add(botoes);
            tudo.Children.Add(pe);

            Children.Add(new Border { CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(Color.FromRgb(36, 5, 11)), BorderBrush = Ui.Borda, BorderThickness = new Thickness(1), Padding = new Thickness(22, 20, 22, 20), Child = tudo });
            WindowChrome.SetIsHitTestVisibleInChrome(this, true);
            SizeChanged += (s, e) => Enche();
        }

        Button Quieto(string nome, Action ao)
        {
            var b = Ui.Botao(nome, () => { ao(); Atualiza(); });
            b.Background = Ui.Nada; b.Padding = new Thickness(14, 9, 14, 9);
            return b;
        }

        Button Forte(string nome, Action ao)
        {
            var b = Ui.Botao(nome, () => { ao(); Atualiza(); });
            b.Background = Brushes.White; b.Foreground = new SolidColorBrush(Color.FromRgb(42, 4, 9)); b.FontWeight = FontWeights.Bold; b.Margin = new Thickness(6, 0, 0, 0);
            return b;
        }

        void Enche() { cheio.Width = Novo.Todo > 0 ? Math.Max(6, trilho.ActualWidth * Novo.Veio / Novo.Todo) : 6; }

        static string Mb(long b) { return (b / 1048576.0).ToString("0.0", Medidas.Br) + " MB"; }

        public void Atualiza()
        {
            var p = Novo.Agora;
            Visibility = Ha && !Dispensado ? Visibility.Visible : Visibility.Collapsed;
            if (Visibility != Visibility.Visible) return;

            string espera = app.Espera;
            trilho.Visibility = p == Novo.Passo.Baixando ? Visibility.Visible : Visibility.Collapsed;
            sozinho.Visibility = mudou.Visibility = p == Novo.Passo.Tem ? Visibility.Visible : Visibility.Collapsed;
            titulo.Text = p == Novo.Passo.Baixando ? "Baixando" : p == Novo.Passo.Falhou ? "Não atualizou" : "Pulso " + Novo.Versao;
            texto.Foreground = p == Novo.Passo.Falhou ? Ui.Ambar : Ui.Fraco;
            texto.Text = p == Novo.Passo.Tem ? "Saiu uma versão nova. Seus ajustes e medições ficam."
                : p == Novo.Passo.Baixando ? (Novo.Todo > 0 ? Mb(Novo.Veio) + " de " + Mb(Novo.Todo) : "Preparando")
                : p == Novo.Passo.Falhou ? Novo.Erro
                : espera ?? (app.Cfg.AtualizaSozinho ? "Baixada. Entra quando você fechar esta janela." : "Baixada e conferida.");
            Enche();

            // os botões só mudam quando o estado muda: recriá-los a cada meio segundo perderia o clique
            string estado = p + (espera != null ? " esperando" : "");
            if (estado == desenhado) return;
            desenhado = estado;
            botoes.Children.Clear();
            if (p == Novo.Passo.Tem) { botoes.Children.Add(Quieto("Agora não", () => Dispensado = true)); botoes.Children.Add(Forte("Atualizar", app.Atualizar)); }
            else if (p == Novo.Passo.Baixando) botoes.Children.Add(Quieto("Cancelar", Novo.Cancelar));
            else if (p == Novo.Passo.Falhou) { botoes.Children.Add(Quieto("Depois", () => Dispensado = true)); botoes.Children.Add(Forte("Tentar de novo", app.Atualizar)); }
            else { botoes.Children.Add(Quieto("Depois", () => Dispensado = true)); if (espera == null) botoes.Children.Add(Forte("Atualizar agora", app.Atualizar)); }
        }
    }
}
