// A aba Medições: as partidas e medições guardadas, com o gráfico de cada uma.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulso
{
    public sealed class PaginaMedicoes : IPagina
    {
        readonly IPulso app;
        readonly Grid raiz = new Grid { Margin = new Thickness(56, 12, 56, 12) };
        readonly StackPanel lista = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        readonly ContentControl detalhe = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        string assinatura;
        string escolhido;

        public FrameworkElement Raiz { get { return raiz; } }

        public PaginaMedicoes(IPulso app)
        {
            this.app = app;
            raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(356) });
            raiz.ColumnDefinitions.Add(new ColumnDefinition());
            raiz.Children.Add(Ui.Rola(lista));
            detalhe.Margin = new Thickness(24, 0, 0, 0);
            Grid.SetColumn(detalhe, 1);
            raiz.Children.Add(detalhe);
            Atualiza();
        }

        static string Duracao(double s)
        {
            var t = TimeSpan.FromSeconds(double.IsNaN(s) ? 0 : s);
            return t.TotalHours >= 1 ? (int)t.TotalHours + " h " + t.Minutes + " min" : t.TotalMinutes >= 1 ? (int)t.TotalMinutes + " min" : t.Seconds + " s";
        }

        public void Atualiza()
        {
            var todos = app.Relatorios();
            string nova = todos.Count + (todos.Count > 0 ? todos[0].Arquivo : "");
            if (nova == assinatura) return;
            assinatura = nova;
            lista.Children.Clear();
            if (todos.Count == 0)
            {
                var vazio = Ui.Coluna(Ui.Titulo("Nada ainda", 40), Ui.Em(Ui.Texto(app.Cfg.TeclaMedir + " no jogo", 16, Ui.Fraco, FontWeights.Medium), 2, 10));
                vazio.VerticalAlignment = VerticalAlignment.Center; vazio.HorizontalAlignment = HorizontalAlignment.Center;
                detalhe.Content = vazio;
                Grid.SetColumn(detalhe, 0); Grid.SetColumnSpan(detalhe, 2); detalhe.Margin = new Thickness(0);
                return;
            }
            Grid.SetColumn(detalhe, 1); Grid.SetColumnSpan(detalhe, 1); detalhe.Margin = new Thickness(24, 0, 0, 0);
            if (!todos.Exists(r => r.Arquivo == escolhido)) escolhido = todos[0].Arquivo;
            foreach (var r in todos)
            {
                var atual = r;
                var texto = Ui.Coluna(Ui.Texto(r.Jogo, 16, Ui.Branco, FontWeights.SemiBold),
                    Ui.Texto(r.Quando.ToString("dd/MM  HH:mm") + "  ·  " + Duracao(r.DuracaoS) + (r.Manual ? "  ·  medição" : ""), 12.5, Ui.Fraco, FontWeights.Medium));
                var media = Ui.Texto(r.FpsMedio.ToString("0", Medidas.Br), 24, Ui.Branco, FontWeights.Bold);
                media.VerticalAlignment = VerticalAlignment.Center; media.Margin = new Thickness(12, 0, 0, 0);
                var linha = new DockPanel();
                DockPanel.SetDock(media, Dock.Right); linha.Children.Add(media); linha.Children.Add(texto);
                var b = new RadioButton { Style = Ui.Estilo("Linha"), GroupName = "medicoes", Content = linha, IsChecked = r.Arquivo == escolhido, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                System.Windows.Automation.AutomationProperties.SetName(b, r.Jogo + " " + r.Quando.ToString("dd/MM HH:mm"));
                b.Checked += (s, e) => { escolhido = atual.Arquivo; Mostra(atual); };
                lista.Children.Add(b);
                if (r.Arquivo == escolhido) Mostra(r);
            }
        }

        static FrameworkElement Numero(string valor, string nome)
        {
            return Ui.Em(Ui.Coluna(Ui.Texto(valor, 28, Ui.Branco, FontWeights.Bold), Ui.Texto(nome, 13, Ui.Fraco, FontWeights.Medium)), 0, 0, 27, 14);
        }

        void Mostra(Relatorio r)
        {
            var br = Medidas.Br;
            var painel = new DockPanel();

            var topo = new StackPanel();
            topo.Children.Add(Ui.Texto(r.Jogo + "  ·  " + r.Quando.ToString("dd 'de' MMMM, HH:mm", br) + "  ·  " + Duracao(r.DuracaoS), 14, Ui.Fraco, FontWeights.Medium));
            var grande = Ui.Fileira(Ui.Titulo(r.FpsMedio.ToString("0", br), 92));
            var rotulo = Ui.Texto("FPS médio", 18, Ui.Branco, FontWeights.SemiBold); rotulo.VerticalAlignment = VerticalAlignment.Bottom; rotulo.Margin = new Thickness(14, 0, 0, 19);
            grande.Children.Add(rotulo);
            topo.Children.Add(grande);
            var numeros = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            numeros.Children.Add(Numero(r.Baixo1.ToString("0", br), "1% baixo"));
            numeros.Children.Add(Numero(r.Baixo01.ToString("0", br), "0,1% baixo"));
            numeros.Children.Add(Numero(r.Engasgos.ToString("0", br), "engasgos"));
            if (!float.IsNaN(r.GpuTempMax)) numeros.Children.Add(Numero(r.GpuTempMax.ToString("0", br) + "°", "vídeo, máximo"));
            if (!float.IsNaN(r.GpuWatts)) numeros.Children.Add(Numero(r.GpuWatts.ToString("0", br) + " W", "chip de vídeo"));
            if (!float.IsNaN(r.CpuTempMax)) numeros.Children.Add(Numero(r.CpuTempMax.ToString("0", br) + "°", "processador, máximo"));
            else if (!float.IsNaN(r.CpuWatts)) numeros.Children.Add(Numero(r.CpuWatts.ToString("0", br) + " W", "processador"));
            else if (!float.IsNaN(r.CpuUso)) numeros.Children.Add(Numero(r.CpuUso.ToString("0", br) + "%", "processador"));
            topo.Children.Add(numeros);
            DockPanel.SetDock(topo, Dock.Top);
            painel.Children.Add(topo);

            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            botoes.Children.Add(Ui.Botao("Abrir pasta", app.AbrePasta));
            var apagar = new ContentControl { Focusable = false, Margin = new Thickness(10, 0, 0, 0) };
            apagar.Content = Ui.Botao("Apagar", () =>
            {
                // apagar sempre pergunta
                var sim = Ui.Botao("Mandar para a Lixeira", () => { app.Apaga(r); assinatura = null; Atualiza(); });
                sim.Background = Brushes.Firebrick;
                var nao = Ui.Botao("Manter", () => Mostra(r)); nao.Margin = new Thickness(10, 0, 0, 0);
                apagar.Content = Ui.Fileira(sim, nao);
            });
            botoes.Children.Add(apagar);
            DockPanel.SetDock(botoes, Dock.Bottom);
            painel.Children.Add(botoes);

            var grafico = new Quadro { Margin = new Thickness(0, 12, 0, 0) };
            grafico.Pinta = (dc, s) => Grafico(dc, s, r);
            painel.Children.Add(grafico);
            detalhe.Content = Ui.Cartao(painel, 22, 28);
        }

        // FPS ao longo da partida, com a linha da média.
        static void Grafico(DrawingContext dc, Size s, Relatorio r)
        {
            if (s.Width < 60 || s.Height < 40 || r.Serie.Length < 2) return;
            double maior = 0; foreach (float v in r.Serie) maior = Math.Max(maior, v);
            double teto = Math.Max(30, Math.Ceiling(maior * 1.12 / 30) * 30), esq = 36;
            var grade = new Pen(Ui.Borda, 1);
#pragma warning disable 618
            Func<string, FormattedText> t = txt => new FormattedText(txt, Medidas.Br, FlowDirection.LeftToRight, new Typeface(Letras.Texto, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), 11, Ui.Fraco);
#pragma warning restore 618
            for (int i = 0; i <= 3; i++)
            {
                double y = s.Height - 2 - (s.Height - 14) * i / 3;
                dc.DrawLine(grade, new Point(esq, y), new Point(s.Width, y));
                dc.DrawText(t((teto * i / 3).ToString("0")), new Point(0, y - 7));
            }
            var linha = new StreamGeometry(); var area = new StreamGeometry();
            using (var a = linha.Open())
            using (var b = area.Open())
            {
                int n = r.Serie.Length;
                b.BeginFigure(new Point(esq, s.Height - 2), true, true);
                for (int i = 0; i < n; i++)
                {
                    var p = new Point(esq + (s.Width - esq) * i / (n - 1), s.Height - 2 - (s.Height - 14) * r.Serie[i] / teto);
                    if (i == 0) a.BeginFigure(p, false, false); else a.LineTo(p, true, true);
                    b.LineTo(p, false, false);
                }
                b.LineTo(new Point(s.Width, s.Height - 2), false, false);
            }
            var tinta = new LinearGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
            dc.DrawGeometry(tinta, null, area);
            dc.DrawGeometry(null, new Pen(Ui.Branco, 1.8) { LineJoin = PenLineJoin.Round }, linha);
            double ym = s.Height - 2 - (s.Height - 14) * r.FpsMedio / teto;
            dc.DrawLine(new Pen(Ui.Ambar, 1) { DashStyle = new DashStyle(new double[] { 4, 4 }, 0) }, new Point(esq, ym), new Point(s.Width, ym));
        }
    }
}
