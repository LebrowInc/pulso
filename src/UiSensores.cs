// A aba Sensores: cada número grande, com o menor, o maior e de onde veio.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Pulso
{
    public sealed class PaginaSensores : IPagina
    {
        sealed class Celula { public Medida M; public TextBlock Valor, Extremos, Fonte; }

        readonly IPulso app;
        readonly Grid raiz = new Grid { Margin = new Thickness(56, 12, 56, 12) };
        readonly List<Celula> celulas = new List<Celula>();
        readonly TextBlock nomeCpu = Ui.Texto("", 13, Ui.Fraco, FontWeights.Medium), nomeGpu = Ui.Texto("", 13, Ui.Fraco, FontWeights.Medium);

        public FrameworkElement Raiz { get { return raiz; } }

        public PaginaSensores(IPulso app)
        {
            this.app = app;
            for (int i = 0; i < 4; i++) raiz.ColumnDefinitions.Add(new ColumnDefinition());
            Coluna(0, "Processador", null, nomeCpu, new[] { "CPU" });
            Coluna(1, "Vídeo", null, nomeGpu, new[] { "GPU" });
            Coluna(2, "Memória e placa", "vídeo, RAM e fonte", null, new[] { "VRAM", "RAM", "PLACA" });
            Coluna(3, "Disco e rede", "armazenamento e internet", null, new[] { "DISCO", "REDE" });
            Atualiza();
        }

        void Coluna(int col, string titulo, string fixo, TextBlock sub, string[] grupos)
        {
            var p = new StackPanel();
            p.Children.Add(Ui.Texto(titulo, 20, Ui.Branco, FontWeights.Bold));
            var debaixo = sub ?? Ui.Texto(fixo, 13, Ui.Fraco, FontWeights.Medium);
            p.Children.Add(Ui.Em(debaixo, 0, 2, 0, 8));
            foreach (var m in Medidas.Todas)
            {
                if (Array.IndexOf(grupos, m.Grupo) < 0) continue;
                string rotulo = m.Grupo == "RAM" ? "RAM · " + m.Nome.Replace("Memória em uso", "em uso") : m.Grupo == "DISCO" ? "Disco · " + m.Nome.ToLower() : m.Nome;
                var nome = Ui.Texto(rotulo, 12.5, Ui.Fraco, FontWeights.Medium);
                var fonte = Ui.Texto("", 11, Ui.Apagado, FontWeights.Medium);
                var valor = Ui.Texto("", 22, Ui.Branco, FontWeights.Bold);
                var extremos = Ui.Texto("", 11, Ui.Apagado, FontWeights.Medium);
                // em cima: o que é e de onde veio; embaixo: o número e a faixa em que ele andou
                var cima = new DockPanel();
                fonte.Margin = new Thickness(6, 0, 0, 0); fonte.VerticalAlignment = VerticalAlignment.Bottom;
                DockPanel.SetDock(fonte, Dock.Right); cima.Children.Add(fonte); cima.Children.Add(nome);
                var baixo = new DockPanel();
                extremos.VerticalAlignment = VerticalAlignment.Bottom; extremos.Margin = new Thickness(6, 0, 0, 4);
                DockPanel.SetDock(extremos, Dock.Right); baixo.Children.Add(extremos); baixo.Children.Add(valor);
                var linha = new Border { BorderBrush = Ui.Borda, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 7, 0, 7), Child = Ui.Coluna(cima, baixo) };
                p.Children.Add(linha);
                celulas.Add(new Celula { M = m, Valor = valor, Extremos = extremos, Fonte = fonte });
            }
            var cartao = Ui.Cartao(Ui.Rola(p), 22, 18);
            cartao.Margin = new Thickness(col == 0 ? 0 : 7, 0, col == 3 ? 0 : 7, 0);
            Grid.SetColumn(cartao, col);
            raiz.Children.Add(cartao);
        }

        public void Atualiza()
        {
            var l = app.Agora;
            nomeCpu.Text = l.Cpu; nomeGpu.Text = l.Gpu;
            foreach (var c in celulas)
            {
                string v = c.M.Texto(l);
                if (v == null)
                {
                    c.Valor.Text = c.M.Grupo == "GPU" || c.M.Grupo == "VRAM" ? "a placa não informa" : c.M.Grupo == "DISCO" ? "o disco não informa" : c.M.Grupo == "REDE" ? "sem rede" : "abra o HWiNFO";
                    c.Valor.FontSize = 14; c.Valor.Foreground = Ui.Apagado; c.Extremos.Text = ""; c.Fonte.Text = "";
                    continue;
                }
                var alerta = c.M.Alerta(l);
                c.Valor.Text = Limpo(v); c.Valor.FontSize = 22;
                c.Valor.Foreground = alerta == Alerta.Critico ? Ui.Vermelho : alerta == Alerta.Atencao ? Ui.Ambar : Ui.Branco;
                c.Fonte.Text = c.M.Fonte(l).Replace("driver ", "");
                string a = c.M.Texto(app.Faixas.Menor), b = c.M.Texto(app.Faixas.Maior);
                // o que não varia (frequência da RAM, latências) não tem faixa
                c.Extremos.Text = a == null || a == b ? "" : Curto(Limpo(a)) + " – " + Curto(Limpo(b));
            }
        }

        // o nome em cima já diz o que o enfeite do painel diria
        static string Limpo(string s)
        {
            foreach (string e in new[] { " junção", "lê ", "grava ", "↓ ", "↑ " }) s = s.Replace(e, "");
            return s;
        }

        static string Curto(string s)
        {
            foreach (string u in new[] { " MHz", " rpm", " MB/s", " Mbps", " GB", " W", " V", "°C" }) if (s.EndsWith(u)) return s.Substring(0, s.Length - u.Length);
            return s;
        }
    }
}
