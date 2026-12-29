// A tela inicial: a última partida em grande, a chave do painel e o que o PC faz agora.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Pulso
{
    public sealed class PaginaInicio : IPagina
    {
        readonly IPulso app;
        TextBlock atalho;
        readonly Grid raiz = new Grid();
        readonly TextBlock numero = Ui.Titulo("", 150), fps = Ui.Titulo("FPS", 34), legenda = Ui.Texto("", 20, Ui.Fraco, FontWeights.Medium);
        readonly StackPanel topo = new StackPanel { Orientation = Orientation.Horizontal, Height = 172 };
        readonly StackPanel extras = new StackPanel { Orientation = Orientation.Horizontal, Height = 52 };
        readonly TextBlock[] agora = new TextBlock[4];
        readonly ToggleButton chave;
        string mostrada = "?";

        public FrameworkElement Raiz { get { return raiz; } }

        public PaginaInicio(IPulso app)
        {
            this.app = app;
            var herói = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(56, 32, 0, 0) };

            numero.Margin = new Thickness(-8, 0, 0, 0);
            fps.VerticalAlignment = VerticalAlignment.Bottom; fps.Margin = new Thickness(14, 0, 0, 20);
            topo.Children.Add(numero); topo.Children.Add(fps);
            herói.Children.Add(topo);
            herói.Children.Add(Ui.Em(legenda, 0, 2, 0, 0));
            herói.Children.Add(Ui.Em(extras, 0, 18, 0, 0));

            atalho = Ui.Texto(app.Cfg.TeclaPainel.ToString(), 13, Ui.Fraco, FontWeights.Medium);
            chave = Ui.Chave("Painel no jogo", app.Cfg.Visivel, v => { app.Cfg.Visivel = v; app.Mudou(); }, 92);
            var nome = Ui.Coluna(Ui.Texto("Painel no jogo", 19, Ui.Branco, FontWeights.SemiBold), atalho);
            nome.VerticalAlignment = VerticalAlignment.Center;
            var interruptor = Ui.Fileira(chave, Ui.Em(nome, 18));
            herói.Children.Add(Ui.Em(interruptor, 2, 34, 0, 0));
            raiz.Children.Add(herói);

            // o que o computador está fazendo agora
            var pe = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 56, -76) };
            string[] nomes = { "Processador", "Vídeo", "Memória, GB", "Tela, Hz" };
            for (int i = 0; i < 4; i++)
            {
                agora[i] = Ui.Texto("", 30, Ui.Branco, FontWeights.Bold);
                agora[i].HorizontalAlignment = HorizontalAlignment.Right;
                var r = Ui.Texto(nomes[i], 13, Ui.Fraco, FontWeights.Medium); r.HorizontalAlignment = HorizontalAlignment.Right;
                pe.Children.Add(Ui.Em(Ui.Coluna(agora[i], r), 38));
            }
            raiz.Children.Add(pe);
            Atualiza();
        }

        static string Quando(DateTime d)
        {
            int dias = (DateTime.Today - d.Date).Days;
            return dias == 0 ? "hoje" : dias == 1 ? "ontem" : d.ToString("dd/MM");
        }

        void Extra(string valor, string nome)
        {
            extras.Children.Add(Ui.Em(Ui.Coluna(Ui.Texto(valor, 25, Ui.Branco, FontWeights.Bold), Ui.Texto(nome, 13, Ui.Fraco, FontWeights.Medium)), 0, 0, 34));
        }

        public void Atualiza()
        {
            chave.IsChecked = app.Cfg.Visivel;
            atalho.Text = app.Cfg.TeclaPainel.ToString();
            var l = app.Agora;
            var br = Medidas.Br;
            agora[0].Text = float.IsNaN(l.CpuUso) ? "–" : l.CpuUso.ToString("0", br) + "%";
            agora[1].Text = float.IsNaN(l.GpuTemp) ? "–" : l.GpuTemp.ToString("0", br) + "°";
            agora[2].Text = float.IsNaN(l.RamMb) ? "–" : (l.RamMb / 1024f).ToString("0.0", br);
            agora[3].Text = app.TelaHz > 0 ? app.TelaHz.ToString() : "–";

            var lista = app.Relatorios();
            var r = lista.Count > 0 ? lista[0] : null;
            string chaveDoRelatorio = r == null ? "" : r.Arquivo + r.Quando.Ticks;
            if (chaveDoRelatorio == mostrada && app.FpsLiberado) return;
            mostrada = chaveDoRelatorio;

            extras.Children.Clear();
            if (r == null)
            {
                numero.Text = app.FpsLiberado ? "Pronto" : "Sem FPS";
                numero.FontSize = 96; fps.Visibility = Visibility.Collapsed; topo.Height = 112;
                legenda.Text = app.FpsLiberado ? "abra um jogo" : "libere em Ajustes";
                return;
            }
            numero.FontSize = 150; fps.Visibility = Visibility.Visible; topo.Height = 172;
            numero.Text = r.FpsMedio.ToString("0", br);
            legenda.Text = "média em " + r.Jogo + ", " + Quando(r.Quando);
            Extra(r.Baixo1.ToString("0", br), "1% baixo");
            Extra(r.Baixo01.ToString("0", br), "0,1% baixo");
            if (!float.IsNaN(r.GpuTempMax)) Extra(r.GpuTempMax.ToString("0", br) + "°", "vídeo, máximo");
            if (!float.IsNaN(r.CpuTempMax)) Extra(r.CpuTempMax.ToString("0", br) + "°", "processador, máximo");
        }
    }
}
