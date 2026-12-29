// A aba Painel: o que aparece no jogo, com a prévia desenhada pelo mesmo código do painel de verdade.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Pulso
{
    public sealed class PaginaPainel : IPagina
    {
        readonly IPulso app;
        readonly Grid raiz = new Grid { Margin = new Thickness(56, 12, 56, 12) };
        readonly Quadro previa = new Quadro();
        readonly Cena cena = new Cena();
        readonly List<KeyValuePair<Medida, TextBlock>> valores = new List<KeyValuePair<Medida, TextBlock>>();

        public FrameworkElement Raiz { get { return raiz; } }

        public PaginaPainel(IPulso app)
        {
            this.app = app;
            var cfg = app.Cfg;
            raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(356) });
            raiz.ColumnDefinitions.Add(new ColumnDefinition());

            // o que entra no painel
            var lista = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            Grupo(lista, "FPS");
            Item(lista, "fps", "FPS", null);
            Item(lista, "fps.grafico", "Gráfico de quadros", null);
            Item(lista, "fps.baixos", "1% e 0,1% baixos", null);
            Item(lista, "aviso", "O que está limitando o FPS", null);
            string grupo = "";
            foreach (var m in Medidas.Todas)
            {
                if (m.Grupo != grupo) { grupo = m.Grupo; Grupo(lista, grupo == "PLACA" ? "Placa-mãe" : grupo == "CPU" ? "Processador" : grupo == "GPU" ? "Vídeo" : grupo == "VRAM" ? "Memória de vídeo" : grupo == "DISCO" ? "Disco" : grupo == "REDE" ? "Rede" : grupo); }
                Item(lista, m.Id, m.Nome, m);
            }
            var itens = Ui.Cartao(Ui.Rola(lista), 22, 20);
            raiz.Children.Add(itens);

            var direita = new DockPanel { Margin = new Thickness(36, 0, 0, 0) };
            Grid.SetColumn(direita, 1);

            var controles = new WrapPanel();
            Action<string, FrameworkElement> campo = (nome, e) => controles.Children.Add(Ui.Em(Ui.Coluna(Ui.Texto(nome, 13, Ui.Fraco, FontWeights.Medium), Ui.Em(e, 0, 7)), 0, 0, 30, 14));
            campo("Estilo", Ui.Pilulas("estilo", new[] { "Lista", "Faixa", "Só FPS" }, (int)cfg.Estilo, n => Muda(() => cfg.Estilo = (Estilo)n)));
            double[] tamanhos = { 0.85, 1.0, 1.25, 1.5 };
            campo("Tamanho", Ui.Pilulas("tamanho", new[] { "85%", "100%", "125%", "150%" }, Array.FindIndex(tamanhos, t => Math.Abs(t - cfg.Tamanho) < 0.01), n => Muda(() => cfg.Tamanho = tamanhos[n])));
            var fundo = new Slider { Style = Ui.Estilo("Controle"), Minimum = 0, Maximum = 1, Value = cfg.Fundo, Width = 150, SmallChange = 0.05, LargeChange = 0.1, Height = 40 };
            System.Windows.Automation.AutomationProperties.SetName(fundo, "Opacidade do fundo");
            fundo.ValueChanged += (s, e) => Muda(() => cfg.Fundo = e.NewValue);
            campo("Fundo", fundo);
            DockPanel.SetDock(controles, Dock.Bottom);
            direita.Children.Add(controles);

            // a "tela" com o painel no canto escolhido
            var monitor = new Grid { ClipToBounds = true };
            monitor.Children.Add(new Border { CornerRadius = new CornerRadius(18), Background = new LinearGradientBrush(Color.FromRgb(86, 100, 114), Color.FromRgb(24, 30, 22), 62) });
            previa.Pinta = Desenha;
            monitor.Children.Add(previa);
            string[] cantos = { "Canto superior esquerdo", "Canto superior direito", "Canto inferior esquerdo", "Canto inferior direito" };
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                // cada quarto da tela é o botão do seu canto
                var alvo = new RadioButton { Style = Ui.Estilo("Canto"), GroupName = "canto", IsChecked = cfg.Canto == i,
                    HorizontalAlignment = (i % 2 == 0) ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment = i < 2 ? VerticalAlignment.Top : VerticalAlignment.Bottom };
                System.Windows.Automation.AutomationProperties.SetName(alvo, cantos[i]);
                alvo.Checked += (s, e) => Muda(() => cfg.Canto = n);
                monitor.Children.Add(alvo);
            }
            monitor.SizeChanged += (s, e) =>
            {
                foreach (var f in monitor.Children) { var r = f as RadioButton; if (r != null) { r.Width = monitor.ActualWidth / 2; r.Height = monitor.ActualHeight / 2; } }
            };
            var moldura = new Border { BorderBrush = Ui.Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Child = monitor, Margin = new Thickness(0, 0, 0, 20) };
            direita.Children.Add(moldura);
            raiz.Children.Add(direita);
            Atualiza();
        }

        void Muda(Action a) { a(); app.Mudou(); previa.InvalidateVisual(); }

        static void Grupo(Panel onde, string nome)
        {
            onde.Children.Add(Ui.Em(Ui.Texto(nome, 13, Ui.Fraco, FontWeights.Bold), 0, onde.Children.Count == 0 ? 0 : 16, 0, 6));
        }

        void Item(Panel onde, string id, string nome, Medida m)
        {
            var linha = new DockPanel { Height = 32 };
            var chave = Ui.Chave((m == null ? "" : m.Grupo + " ") + nome, app.Cfg.Mostra(id), v => Muda(() => app.Cfg.Define(id, v)), 40);
            DockPanel.SetDock(chave, Dock.Right);
            linha.Children.Add(chave);
            if (m != null)
            {
                var v = Ui.Texto("", 13, Ui.Apagado, FontWeights.Medium);
                v.VerticalAlignment = VerticalAlignment.Center; v.Margin = new Thickness(8, 0, 12, 0);
                DockPanel.SetDock(v, Dock.Right);
                linha.Children.Add(v);
                valores.Add(new KeyValuePair<Medida, TextBlock>(m, v));
            }
            var t = Ui.Texto(nome, 14.5, Ui.Branco, FontWeights.Medium); t.VerticalAlignment = VerticalAlignment.Center;
            linha.Children.Add(t);
            onde.Children.Add(linha);
        }

        void Desenha(DrawingContext dc, Size tela)
        {
            Size s = Desenho.Pinta(null, cena, app.Cfg);
            // Um pouco maior que a proporção real, para dar para ler.
            double k = 0.78 * app.Cfg.Tamanho;
            k = Math.Min(k, Math.Min((tela.Width - 28) / s.Width, (tela.Height - 28) / s.Height));
            if (k <= 0) return;
            double l = s.Width * k, a = s.Height * k, m = 14;
            double x = app.Cfg.Canto % 2 == 1 ? tela.Width - m - l : m, y = app.Cfg.Canto >= 2 ? tela.Height - m - a : m;
            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new ScaleTransform(k, k));
            Desenho.Pinta(dc, cena, app.Cfg);
            dc.Pop(); dc.Pop();
        }

        public void Atualiza()
        {
            cena.Leituras = app.Agora;
            cena.Exemplo = true;
            // Sem jogo aberto, a prévia mostra um FPS de exemplo para dar para ver o desenho.
            if (cena.Quantos == 0)
            {
                var r = new Random(4);
                for (int i = 0; i < cena.Tempos.Length; i++) cena.Tempos[i] = 6.9 + (r.NextDouble() - 0.5) * 1.5 + (i == 118 ? 8 : 0);
                cena.Quantos = cena.Tempos.Length;
                cena.Fps = new ResumoFps { Tem = true, Fps = 144, TempoMs = 6.9, Baixo1 = 112, Baixo01 = 87 };
            }
            foreach (var p in valores)
            {
                string v = p.Key.Texto(app.Agora);
                p.Value.Text = v ?? "sem leitura";
                p.Value.Opacity = v == null ? 0.6 : 1;
            }
            previa.InvalidateVisual();
        }
    }
}
