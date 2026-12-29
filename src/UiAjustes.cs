// A aba Ajustes.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Pulso
{
    public sealed class PaginaAjustes : IPagina
    {
        readonly IPulso app;
        readonly Grid raiz = new Grid { Margin = new Thickness(56, 12, 56, 12) };
        readonly TextBlock cpu = Ui.Texto("", 14, Ui.Branco, FontWeights.SemiBold), gpu = Ui.Texto("", 14, Ui.Branco, FontWeights.SemiBold), fps = Ui.Texto("", 14, Ui.Branco, FontWeights.SemiBold);
        readonly Button liberar, procurar;
        readonly TextBlock versao = Ui.Texto("", 13, Ui.Fraco, FontWeights.Medium);
        System.Windows.Controls.Primitives.ToggleButton avisa, auto_;
        bool pediu;

        public FrameworkElement Raiz { get { return raiz; } }

        public PaginaAjustes(IPulso app)
        {
            this.app = app;
            var cfg = app.Cfg;
            raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            raiz.ColumnDefinitions.Add(new ColumnDefinition());

            var chaves = new StackPanel();
            Linha(chaves, "Abrir com o Windows", "junto do relógio", app.AbreComWindows, v => app.AbreComWindows = v);
            Linha(chaves, "Guardar cada partida", "o resumo vai para Medições", cfg.MedirSozinho, v => { cfg.MedirSozinho = v; app.Mudou(); });
            Linha(chaves, "Painel só durante o jogo", "em tela cheia ou sem borda", cfg.SoNoJogo, v => { cfg.SoNoJogo = v; app.Mudou(); });
            Linha(chaves, "Ocultar das gravações", "o painel não sai no vídeo", cfg.SumirDaGravacao, v => { cfg.SumirDaGravacao = v; app.Mudou(); });
            var versoes = new StackPanel();
            avisa = Linha(versoes, "Avisar quando sair versão nova", "pergunta ao GitHub ao abrir", cfg.AvisaVersao, v => { cfg.AvisaVersao = v; if (!v && auto_ != null) auto_.IsChecked = false; cfg.Guarda(); });
            auto_ = Linha(versoes, "Atualizar sozinho", "baixa em silêncio e troca sem jogo aberto", cfg.AtualizaSozinho, v => { cfg.AtualizaSozinho = v; if (v) avisa.IsChecked = true; cfg.Guarda(); });
            procurar = Ui.Botao("Procurar agora", () =>
            {
                if (CartaoNovo.Ha) { app.Atualizar(); CartaoNovo.Dispensado = false; }
                else { pediu = true; app.ProcurarVersao(); }
                Atualiza();
            });
            versao.VerticalAlignment = VerticalAlignment.Center; versao.Margin = new Thickness(14, 0, 0, 0); versao.TextWrapping = TextWrapping.Wrap;
            var pedir = new DockPanel { Margin = new Thickness(0, 24, 0, 0) };
            DockPanel.SetDock(procurar, Dock.Left); pedir.Children.Add(procurar); pedir.Children.Add(versao);
            versoes.Children.Add(pedir);
            var coluna = Ui.Coluna(Ui.Cartao(chaves, 22, 28), Ui.Em(Ui.Cartao(versoes, 22, 28), 0, 16));
            var esquerda = Ui.Rola(coluna);
            raiz.Children.Add(esquerda);

            var lado = new StackPanel();
            var atalhos = new StackPanel();
            atalhos.Children.Add(Ui.Texto("Atalhos", 18, Ui.Branco, FontWeights.Bold));
            CampoDeTecla(atalhos, "Mostrar ou esconder o painel", false);
            CampoDeTecla(atalhos, "Começar ou terminar medição", true);
            recado.Margin = new Thickness(0, 12, 0, 0); recado.TextWrapping = TextWrapping.Wrap; recado.Visibility = Visibility.Collapsed;
            atalhos.Children.Add(recado);
            lado.Children.Add(Ui.Cartao(atalhos, 22, 22));

            var estado = new StackPanel();
            estado.Children.Add(Ui.Texto("Leituras", 18, Ui.Branco, FontWeights.Bold));
            Estado(estado, "FPS", fps); Estado(estado, "Processador", cpu); Estado(estado, "Vídeo", gpu);
            liberar = Ui.Botao("Liberar FPS", app.LiberaFps);
            liberar.HorizontalAlignment = HorizontalAlignment.Left; liberar.Margin = new Thickness(0, 14, 0, 0);
            estado.Children.Add(liberar);
            lado.Children.Add(Ui.Em(Ui.Cartao(estado, 22, 22), 0, 16));

            var sobre = Ui.Texto("Pulso " + typeof(PaginaAjustes).Assembly.GetName().Version.ToString(3) + "  ·  Criado por LebrowInc", 13, Ui.Fraco, FontWeights.Medium);
            lado.Children.Add(Ui.Em(sobre, 4, 18));
            var rolagem = Ui.Rola(lado);
            rolagem.Margin = new Thickness(20, 0, 0, 0);
            Grid.SetColumn(rolagem, 1);
            raiz.Children.Add(rolagem);
            Atualiza();
        }

        static System.Windows.Controls.Primitives.ToggleButton Linha(Panel onde, string nome, string explica, bool ligada, Action<bool> mudou)
        {
            var linha = new DockPanel { Margin = new Thickness(0, onde.Children.Count == 0 ? 0 : 26, 0, 0) };
            var chave = Ui.Chave(nome, ligada, mudou, 64);
            DockPanel.SetDock(chave, Dock.Right);
            linha.Children.Add(chave);
            linha.Children.Add(Ui.Coluna(Ui.Texto(nome, 19, Ui.Branco, FontWeights.SemiBold), Ui.Texto(explica, 13, Ui.Fraco, FontWeights.Medium)));
            onde.Children.Add(linha);
            return chave;
        }

        readonly TextBlock recado = Ui.Texto("", 13, Ui.Ambar, FontWeights.Medium);

        // Clicar no botão e apertar a tecla nova. Esc, ou clicar fora, deixa como estava.
        void CampoDeTecla(Panel onde, string nome, bool medir)
        {
            var linha = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            bool escolhendo = false;
            Func<string> atual = () => (medir ? app.Cfg.TeclaMedir : app.Cfg.TeclaPainel).ToString();
            Button botao = null;
            Action termina = () =>
            {
                if (!escolhendo) return;
                escolhendo = false;
                botao.Content = atual();
                recado.Visibility = Visibility.Collapsed;
                app.PausaTeclas(false);
            };
            botao = Ui.Botao(atual(), () =>
            {
                escolhendo = true;
                app.PausaTeclas(true);
                botao.Content = "Aperte a tecla…";
                recado.Text = "Esc cancela"; recado.Visibility = Visibility.Visible;
                botao.Focus();
            });
            botao.MinWidth = 150;
            System.Windows.Automation.AutomationProperties.SetName(botao, "Tecla: " + nome);
            botao.PreviewKeyDown += (s, e) =>
            {
                if (!escolhendo) return;
                e.Handled = true;
                var k = e.Key == Key.System ? e.SystemKey : e.Key;
                if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin) return;
                if (k == Key.Escape || k == Key.Tab) { termina(); return; }
                string nao = app.TrocaTecla(medir, new Tecla((int)Keyboard.Modifiers, KeyInterop.VirtualKeyFromKey(k)));
                if (nao == null) termina();
                else { app.PausaTeclas(true); recado.Text = nao + ". Aperte outra, ou Esc."; }
            };
            botao.LostKeyboardFocus += (s, e) => termina();
            botao.Unloaded += (s, e) => termina();
            DockPanel.SetDock(botao, Dock.Right);
            linha.Children.Add(botao);
            var texto = Ui.Texto(nome, 14, Ui.Branco, FontWeights.Medium);
            texto.TextWrapping = TextWrapping.Wrap; texto.VerticalAlignment = VerticalAlignment.Center; texto.Margin = new Thickness(0, 0, 12, 0);
            linha.Children.Add(texto);
            onde.Children.Add(linha);
        }

        static void Estado(Panel onde, string nome, TextBlock valor)
        {
            var linha = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var n = Ui.Texto(nome, 14, Ui.Fraco, FontWeights.Medium); n.Width = 108;
            DockPanel.SetDock(n, Dock.Left);
            linha.Children.Add(n); linha.Children.Add(valor);
            onde.Children.Add(linha);
        }

        public void Atualiza()
        {
            var l = app.Agora;
            fps.Text = app.FpsLiberado ? "pelo Windows, sem entrar no jogo" : "sem permissão";
            cpu.Text = l.PeloHwinfo ? "Windows e HWiNFO" : float.IsNaN(l.CpuWatts) ? "uso e frequência" : "uso, frequência e consumo";
            gpu.Text = l.CaminhoGpu;
            liberar.Visibility = app.FpsLiberado ? Visibility.Collapsed : Visibility.Visible;

            var p = Novo.Agora;
            procurar.Content = CartaoNovo.Ha ? "Atualizar para " + Novo.Versao : "Procurar agora";
            procurar.IsEnabled = p != Novo.Passo.Procurando && p != Novo.Passo.Baixando;
            versao.Text = p == Novo.Passo.Procurando ? "Procurando…" : p == Novo.Passo.Baixando ? "Baixando…"
                : p == Novo.Passo.Falhou ? Novo.Erro : p == Novo.Passo.Pronto ? app.Espera ?? "Baixada e conferida."
                : p == Novo.Passo.Nada && pediu ? Novo.Erro ?? "Você já tem a versão mais nova." : "";
        }
    }
}
