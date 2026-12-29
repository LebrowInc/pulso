// pulso-teste.exe            contas, sem tocar no computador
// pulso-teste.exe hardware   leituras de verdade, conferidas por um segundo caminho
// pulso-teste.exe fps        conta os quadros de uma janela animada e compara com o que ela desenhou
// pulso-teste.exe painel <pasta>   imagens do painel nos três estilos
// pulso-teste.exe vivo <pasta>     o programa de verdade sobre uma janela de teste em tela cheia
// pulso-teste.exe teclas           a troca das teclas de atalho
// pulso-teste.exe novo <instalador>                     procurar e baixar versão nova, num servidor desta máquina
// pulso-teste.exe troca <instalador> <pasta> [quieto]   a atualização inteira, instalando numa pasta de teste
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pulso
{
    static class Teste
    {
        static int certos, errados;
        public static void Confere(string o, bool ok, string detalhe = "")
        {
            if (ok) certos++; else errados++;
            Console.WriteLine((ok ? "  ok    " : "  ERRO  ") + o + (string.IsNullOrEmpty(detalhe) ? "" : "  [" + detalhe + "]"));
        }

        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string modo = args.Length > 0 ? args[0] : "contas";
            if (modo == "contas") Contas();
            else if (modo == "hardware") Hardware();
            else if (modo == "fps") Fps();
            else if (modo == "vivo") Vivo(args.Length > 1 ? args[1] : ".");
            else if (modo == "teclas") { new Application(); EsperaSoltar(); Paginas.Teclas(); Atalhos(); }
            else if (modo == "novo") Versoes.Faz(args[1]);
            else if (modo == "troca") Versoes.Troca(args[1], args[2], args.Length > 3);
            else if (modo == "paginas") { new Application(); Paginas.Faz(args.Length > 1 ? args[1] : "."); }
            else if (modo == "icone") { new Application(); Paginas.Icone(args[1]); Confere("ícone", File.Exists(args[1])); }
            else if (modo == "painel") Painel(args.Length > 1 ? args[1] : ".");
            Console.WriteLine(certos + " certos, " + errados + " errados");
            return errados == 0 ? 0 : 1;
        }

        static bool Perto(double a, double b, double folga) { return Math.Abs(a - b) <= folga; }

        static void Contas()
        {
            // o painel lista tudo que se mede: nada pode ficar de fora por esquecimento
            var naLista = new List<string>();
            foreach (var bloco in Desenho.Blocos) foreach (var linha in bloco) naLista.Add(linha[0]);
            var fora = Medidas.Todas.FindAll(x => !naLista.Contains(x.Id));
            Confere("toda medida tem lugar no painel", fora.Count == 0 && naLista.Count == Medidas.Todas.Count, naLista.Count + " linhas para " + Medidas.Todas.Count + " medidas");

            Tecla lidaT;
            Confere("o painel abre no F9", new Config().TeclaPainel.ToString() == "F9" && new Config().TeclaPainel.Recusa() == null);
            Confere("tecla escrita volta igual", Tecla.Le("Ctrl + Alt + Page Up", out lidaT) && lidaT.ToString() == "Ctrl + Alt + Page Up" && !Tecla.Le("Num +", out lidaT));
            Confere("letra sozinha não vira atalho", new Tecla(0, 'P').Recusa() != null && new Tecla(4, 'P').Recusa() != null && new Tecla(2, 'P').Recusa() == null);
            var escolhida = new Config { TeclaPainel = new Tecla(0, 0x2D) }; var lida = new Config(); lida.Le(escolhida.Texto());
            Confere("a tecla escolhida fica guardada", lida.TeclaPainel.ToString() == "Insert" && lida.TeclaMedir.ToString() == "Ctrl + Shift + F10");

            var escolhas = new Config { AtualizaSozinho = true, AvisaVersao = false, VersaoTentada = "9.9.9" }; var lidas = new Config(); lidas.Le(escolhas.Texto());
            Confere("as escolhas de versão ficam guardadas", lidas.AtualizaSozinho && !lidas.AvisaVersao && lidas.VersaoTentada == "9.9.9" && new Config().AvisaVersao && !new Config().AtualizaSozinho);
            Func<Novo.Passo, bool, bool, bool, bool, bool, bool, Novo.Fazer> decide = Novo.Decide;
            Confere("sem pedir, só avisa: não baixa sozinho", decide(Novo.Passo.Tem, false, true, false, false, false, false) == Novo.Fazer.Avisar && decide(Novo.Passo.Tem, false, true, false, false, true, false) == Novo.Fazer.Nada);
            Confere("com o aviso desligado, nada acontece", decide(Novo.Passo.Tem, false, false, true, false, false, false) == Novo.Fazer.Nada && decide(Novo.Passo.Pronto, false, false, true, false, false, false) == Novo.Fazer.Nada);
            Confere("sozinho: baixa e troca só com a janela fechada", decide(Novo.Passo.Tem, false, true, true, false, true, false) == Novo.Fazer.Baixar && decide(Novo.Passo.Pronto, false, true, true, false, false, false) == Novo.Fazer.TrocarQuieto && decide(Novo.Passo.Pronto, false, true, true, false, true, false) == Novo.Fazer.Nada);
            Confere("jogo ou medição seguram a troca, mesmo pedida", decide(Novo.Passo.Pronto, true, true, true, false, false, true) == Novo.Fazer.Nada && decide(Novo.Passo.Pronto, true, true, false, false, true, false) == Novo.Fazer.TrocarAVista);
            Confere("instalação que falhou não entra em roda", decide(Novo.Passo.Pronto, false, true, true, true, false, false) == Novo.Fazer.Nada && decide(Novo.Passo.Tem, false, true, true, true, false, false) == Novo.Fazer.Avisar);

            Brush cor; var a = CenaDeExemplo(); a.TelaHz = 180;
            Confere("placa no máximo é apontada como limite", Desenho.Aviso(a, out cor) == "Limite agora: placa de vídeo");
            a.Leituras.GpuUso = 60;
            Confere("placa com folga aponta processador ou jogo", Desenho.Aviso(a, out cor) == "Limite: processador ou jogo");
            a.Fps.Fps = 179;
            Confere("FPS igual à tela é o máximo da tela", Desenho.Aviso(a, out cor) == "No máximo da tela");
            a.Fps.Fps = 100; a.Leituras.GpuUso = float.NaN;
            Confere("sem uso da placa não se chuta o limite", Desenho.Aviso(a, out cor) == null);
            a.Leituras.CpuTemp = 93;
            Confere("processador quente passa na frente", Desenho.Aviso(a, out cor) == "Processador muito quente");

            var q = new Quadros();
            double t = 100;
            for (int i = 0; i < 1000; i++) { t += 1.0 / 144; q.Chegou(7, 1, Origem.Dxgi, t); }
            var r = q.Resumo(7, t, 30);
            Confere("144 quadros por segundo constantes", r.Tem && Perto(r.Fps, 144, 0.5) && Perto(r.TempoMs, 1000.0 / 144, 0.05), r.Fps.ToString("0.00"));
            Confere("1% baixo igual ao FPS quando não há engasgo", Perto(r.Baixo1, 144, 0.5), r.Baixo1.ToString("0.00"));

            // 990 quadros de 10 ms e 10 de 50 ms
            q = new Quadros(); t = 100;
            for (int i = 0; i < 1001; i++) { q.Chegou(7, 1, Origem.Dxgi, t); t += (i % 100 == 99) ? 0.050 : 0.010; }
            r = q.Resumo(7, t - 0.010, 30);
            Confere("1% baixo pega os quadros lentos", Perto(r.Baixo1, 20, 0.1), r.Baixo1.ToString("0.00"));

            q = new Quadros(); t = 100;
            for (int i = 0; i < 100; i++) { t += 0.01; q.Chegou(7, 1, Origem.Dxgi, t); }
            t += 5; q.Chegou(7, 1, Origem.Dxgi, t);
            for (int i = 0; i < 100; i++) { t += 0.01; q.Chegou(7, 1, Origem.Dxgi, t); }
            r = q.Resumo(7, t, 30);
            Confere("tela de carregamento não vira quadro lento", r.Baixo1 > 90, r.Baixo1.ToString("0.00"));

            q = new Quadros(); t = 100;
            for (int i = 0; i < 200; i++) { t += 0.01; q.Chegou(7, 1, Origem.Dxgi, t); q.Chegou(7, 0, Origem.Nucleo, t + 0.001); q.Chegou(7, 0, Origem.Nucleo, t + 0.002); }
            r = q.Resumo(7, t + 0.002, 30);
            Confere("aviso do programa vale mais que o do núcleo (sem contar dobrado)", Perto(r.Fps, 100, 1), r.Fps.ToString("0.00"));
            Confere("processo desconhecido não tem FPS", !q.Resumo(99, t, 30).Tem);
            Confere("parado há mais de um segundo mostra zero", q.Resumo(7, t + 1.5, 30).Fps == 0);

            q = new Quadros(); var chegaram = new List<double>();
            q.Quadro += (p, quando, ms) => chegaram.Add(ms);
            t = 100; q.Chegou(7, 1, Origem.Dxgi, t); q.Chegou(7, 1, Origem.Dxgi, t + 0.02); q.Chegou(7, 1, Origem.Dxgi, t + 0.01);
            Confere("medição recebe o quadro e ignora o fora de ordem", chegaram.Count == 1 && Perto(chegaram[0], 20, 0.001));

            var ms100 = new List<float>(); for (int i = 0; i < 995; i++) ms100.Add(10); for (int i = 0; i < 5; i++) ms100.Add(100);
            var rel = Medicao.Conta(ms100);
            Confere("relatório: FPS médio é quadros dividido pelo tempo", Perto(rel.FpsMedio, 1000.0 * 1000 / 10450, 0.01), rel.FpsMedio.ToString("0.00"));
            Confere("relatório: engasgos, pior quadro e 0,1% baixo", rel.Engasgos == 5 && Perto(rel.FpsMinimo, 10, 0.001) && Perto(rel.Baixo01, 10, 0.001));
            Confere("relatório vazio não quebra", Medicao.Conta(new List<float>()).Quadros == 0);

            var c = new Config { Estilo = Estilo.Faixa, Canto = 3, Tamanho = 1.25, Fundo = 0.5, SoNoJogo = false };
            c.Escondidas.Add("cpu.volts"); c.Define("rede.desce", true);
            var d = new Config(); d.Le(c.Texto());
            Confere("escolhas voltam iguais", d.Estilo == Estilo.Faixa && d.Canto == 3 && d.Tamanho == 1.25 && d.Fundo == 0.5 && !d.SoNoJogo && !d.Mostra("cpu.volts") && d.Mostra("cpu.uso") && d.Mostra("rede.desce") && !d.Mostra("rede.sobe"));
            var zt = new ZonaTermica();
            Confere("zona térmica parada não vira temperatura", float.IsNaN(zt.Aceita(27.8f)) && float.IsNaN(zt.Aceita(27.8f)) && float.IsNaN(zt.Aceita(16.9f)) && zt.Aceita(41f) == 41f);
            var novoCfg = new Config();
            Confere("disco e rede começam fora do painel do jogo", !novoCfg.Mostra("disco.uso") && !novoCfg.Mostra("rede.sobe") && novoCfg.Mostra("cpu.watts"));
            d.Le(new[] { "canto=9", "estilo=77", "tamanho=abc", "lixo" });
            Confere("arquivo estragado não muda nada", d.Canto == 3 && d.Estilo == Estilo.Faixa && d.Tamanho == 1.25);

            var l = new Leituras(); var tempos = new float[4];
            Hwinfo.Aplica(l, "CPU (Tctl/Tdie)", 1, 55, tempos); Hwinfo.Aplica(l, "CPU Package", 1, 40, tempos);
            Hwinfo.Aplica(l, "+12V", 2, 12.1f, tempos); Hwinfo.Aplica(l, "Trcd", 0, 18, tempos);
            Confere("leitura do HWiNFO vai para o lugar certo", l.CpuTemp == 55 && l.Fonte12V == 12.1f && tempos[1] == 18);

            var sem = new Leituras();
            Confere("sem leitura, nenhuma medida inventa número", Medidas.Todas.TrueForAll(m => m.Texto(sem) == null));
            sem.GpuTemp = 92;
            Confere("alerta de temperatura", Medidas.Por("gpu.temp").Alerta(sem) == Alerta.Critico && Medidas.Por("gpu.temp").Texto(sem) == "92°C");

            rel.Jogo = "PUBG"; rel.Quando = new DateTime(2026, 12, 28, 18, 30, 0); rel.Manual = true; rel.GpuTempMax = 72;
            var volta = Relatorio.Le(rel.Dados());
            Confere("relatório guardado volta igual", volta != null && volta.Jogo == "PUBG" && volta.Quando == rel.Quando && volta.Manual && Perto(volta.FpsMedio, rel.FpsMedio, 0.01) && volta.GpuTempMax == 72 && float.IsNaN(volta.CpuTempMax) && volta.Serie.Length == rel.Serie.Length && volta.Serie.Length > 0);
            Confere("arquivo qualquer não vira relatório", Relatorio.Le(new[] { "nada", "x=1" }) == null);
            Confere("nomes de jogo", Jogos.Nome("TslGame", "x") == "PUBG" && Jogos.Nome("FiveM_b2802_GTAProcess", null) == "FiveM" && Jogos.Nome("abc", "Meu Jogo®") == "Meu Jogo" && Jogos.Nome("abc", null) == "abc");
            Confere("navegador em tela cheia não é jogo", Jogos.NuncaEh("chrome") && Jogos.NuncaEh("Helium") && !Jogos.NuncaEh("TslGame"));
            var fx = new Faixas(); fx.Soma(new Leituras { GpuTemp = 60 }); fx.Soma(new Leituras { GpuTemp = 75 }); fx.Soma(new Leituras());
            Confere("menor e maior leitura", fx.Menor.GpuTemp == 60 && fx.Maior.GpuTemp == 75);

            var p0 = Overlay.Encosta(3, 0, 0, 1920, 1080, 200, 100, 10);
            Confere("canto inferior direito fica dentro da tela", p0.X == 1710 && p0.Y == 970);
        }

        static void Hardware()
        {
            using (var s = new Sensores())
            {
                Console.WriteLine("Placa: " + s.Placa + " (" + s.Caminho + ")");
                Thread.Sleep(1000);
                var l = s.Le(); Thread.Sleep(1000);
                var relogio = Stopwatch.StartNew(); l = s.Le(); relogio.Stop();
                foreach (var m in Medidas.Todas)
                    Console.WriteLine("  " + (m.Grupo + " " + m.Nome).PadRight(26) + (m.Texto(l) ?? "sem leitura").PadRight(20) + (m.Texto(l) == null ? "" : m.Fonte(l)));
                Console.WriteLine("  uma leitura completa leva " + relogio.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");

                float t, g;
                if (PlacaPeloWindows.Le(out t, out g))
                {
                    Confere("temperatura da placa: driver e Windows concordam", Perto(t, l.GpuTemp, 3), "driver " + l.GpuTemp + "  Windows " + t);
                    Console.WriteLine("  ventoinha: driver " + l.GpuFan + "  Windows " + g);
                }
                else Console.WriteLine("  o Windows não informa temperatura nesta placa");
                Confere("uso do processador entre 0 e 100", l.CpuUso >= 0 && l.CpuUso <= 100);
                Confere("memória em uso menor que o total", l.RamMb > 0 && l.RamMb < l.RamTotalMb);
                Confere("leitura rápida (menos de 100 ms)", relogio.Elapsed.TotalMilliseconds < 100);
            }
        }

        static void Fps()
        {
            var q = new Quadros();
            var escuta = new EscutaDeQuadros(q);
            if (!escuta.Liga()) { Confere("ligar a escuta", false, escuta.Erro); return; }
            int eu = Process.GetCurrentProcess().Id;
            double soma = 0; int n = 0;
            q.Quadro += (p, t, ms) => { if (p == eu) { soma += ms; n++; } };

            var app = new Application();
            var quadrado = new System.Windows.Shapes.Rectangle { Width = 20, Height = 20, Fill = Brushes.White };
            var tela = new System.Windows.Controls.Canvas { Background = Brushes.Black }; tela.Children.Add(quadrado);
            var janela = new Window { Width = 220, Height = 120, Content = tela, Title = "Teste de FPS do Pulso", ShowActivated = false, Left = 40, Top = 40 };
            int desenhados = 0; TimeSpan ultimo = TimeSpan.Zero; var relogio = new Stopwatch(); double x = 0;
            CompositionTarget.Rendering += (s, e) =>
            {
                var a = (RenderingEventArgs)e;
                if (a.RenderingTime == ultimo) return; ultimo = a.RenderingTime;
                x = (x + 3) % 180; System.Windows.Controls.Canvas.SetLeft(quadrado, x);
                if (relogio.IsRunning) desenhados++;
            };
            var descarga = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            int passo = 0; int antesN = 0; double antesSoma = 0, segundos = 0;
            descarga.Tick += (s, e) =>
            {
                escuta.Descarrega(); passo++;
                if (passo == 15) { relogio.Start(); antesN = n; antesSoma = soma; }
                if (passo == 65) { relogio.Stop(); segundos = relogio.Elapsed.TotalSeconds; app.Shutdown(); }
            };
            descarga.Start();
            app.Run(janela);
            Thread.Sleep(1200); escuta.Descarrega(); Thread.Sleep(300);

            var double_ = (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
            double medido = soma > antesSoma ? 1000.0 * (n - antesN) / (soma - antesSoma) : 0, desenhado = segundos > 0 ? desenhados / segundos : 0;
            Console.WriteLine("  avisos recebidos: " + escuta.Eventos);
            Confere("os quadros da janela chegaram", n > 100, n + " quadros");
            Confere("FPS medido bate com o desenhado (até 4%)", desenhado > 0 && Math.Abs(medido - desenhado) / desenhado < 0.04,
                "medido " + medido.ToString("0.0") + "  desenhado " + desenhado.ToString("0.0"));
            escuta.Dispose();
        }

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);

        // quem está digitando segura Shift ou Ctrl, e o teste leria outra combinação
        static void EsperaSoltar()
        {
            for (int i = 0; i < 300 && (GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0); i++) Thread.Sleep(50);
        }

        // o atalho de verdade no Windows: o F9 está livre neste computador e chega ao programa?
        static void Atalhos()
        {
            var janela = new Teclas(); int chegou = 0;
            janela.Apertou = id => chegou = id;
            var f9 = Tecla.PadraoPainel;
            bool livre = Janelas.RegisterHotKey(janela.Handle, 7, 0x4000u | (uint)f9.Mods, (uint)f9.Codigo);
            Confere("o F9 está livre para o Pulso", livre);
            if (!livre) return;
            Aperta((byte)f9.Codigo);
            for (int i = 0; i < 40 && chegou == 0; i++) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(10); }
            Confere("apertar F9 chega ao programa", chegou == 7);
            Janelas.UnregisterHotKey(janela.Handle, 7);
        }

        [DllImport("user32.dll")] static extern void keybd_event(byte tecla, byte varredura, uint bandeiras, IntPtr extra);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr j);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string classe, string titulo);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr j);
        static bool PainelNaTela() { var j = FindWindowW(null, "Pulso no jogo"); return j != IntPtr.Zero && IsWindowVisible(j); }

        static void Aperta(params byte[] teclas)
        {
            foreach (byte t in teclas) keybd_event(t, 0, 0, IntPtr.Zero);
            for (int i = teclas.Length - 1; i >= 0; i--) keybd_event(teclas[i], 0, 2, IntPtr.Zero);
        }

        static void Fotografa(string arquivo)
        {
            var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            using (var img = new System.Drawing.Bitmap(b.Width, b.Height))
            {
                using (var g = System.Drawing.Graphics.FromImage(img)) g.CopyFromScreen(b.Location, System.Drawing.Point.Empty, b.Size);
                using (var canto = img.Clone(new System.Drawing.Rectangle(0, 0, Math.Min(640, b.Width), Math.Min(520, b.Height)), img.PixelFormat)) canto.Save(arquivo, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // O programa de verdade sobre uma janela em tela cheia que faz o papel do jogo.
        static void Vivo(string pasta)
        {
            Directory.CreateDirectory(pasta);
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Pulso.exe");
            var antes = Directory.Exists(Medicao.PastaPadrao) ? new HashSet<string>(Directory.GetFiles(Medicao.PastaPadrao)) : new HashSet<string>();
            var pulso = Process.Start(exe, "--escondido");
            Thread.Sleep(2500);

            var app = new Application();
            var tela = new System.Windows.Controls.Canvas { Background = new LinearGradientBrush(Color.FromRgb(70, 96, 120), Color.FromRgb(20, 30, 22), 40) };
            var bola = new System.Windows.Shapes.Ellipse { Width = 90, Height = 90, Fill = Brushes.Orange };
            tela.Children.Add(bola); System.Windows.Controls.Canvas.SetTop(bola, 700);
            var janela = new Window { WindowStyle = WindowStyle.None, WindowState = WindowState.Maximized, ResizeMode = ResizeMode.NoResize, Content = tela, Title = "Jogo de teste" };
            double x = 0;
            CompositionTarget.Rendering += (s, e) => { x = (x + 4) % 1600; System.Windows.Controls.Canvas.SetLeft(bola, x); };
            janela.ContentRendered += (s, e) =>
            {
                keybd_event(0x12, 0, 0, IntPtr.Zero); keybd_event(0x12, 0, 2, IntPtr.Zero);
                SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(janela).Handle);
            };
            bool antesDoF9 = false, escondeu = false, voltou = false;
            int passo = 0; TimeSpan cpu0 = TimeSpan.Zero; var relogio = new Stopwatch(); double peso = 0, memoria = 0;
            var tique = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            tique.Tick += (s, e) =>
            {
                passo++;
                if (passo == 6) { pulso.Refresh(); cpu0 = pulso.TotalProcessorTime; relogio.Start(); Aperta(0x11, 0x10, 0x79); }
                if (passo == 18) { pulso.Refresh(); peso = (pulso.TotalProcessorTime - cpu0).TotalMilliseconds / relogio.Elapsed.TotalMilliseconds * 100 / Environment.ProcessorCount; memoria = pulso.PrivateMemorySize64 / 1048576.0; Fotografa(Path.Combine(pasta, "vivo.png")); }
                if (passo == 20) Aperta(0x11, 0x10, 0x79);
                if (passo == 22) { antesDoF9 = PainelNaTela(); Aperta(0x78); }
                if (passo == 24) { escondeu = !PainelNaTela(); Aperta(0x78); }
                if (passo == 27) { voltou = PainelNaTela(); app.Shutdown(); }
            };
            tique.Start();
            app.Run(janela);

            Confere("F9 esconde e mostra o painel", antesDoF9 && escondeu && voltou, "na tela " + antesDoF9 + ", escondeu " + escondeu + ", voltou " + voltou);
            Process.Start(exe, "--sair").WaitForExit(3000);
            Confere("o Pulso fecha quando pedem", pulso.WaitForExit(6000));
            var novos = new List<string>();
            if (Directory.Exists(Medicao.PastaPadrao)) foreach (string f in Directory.GetFiles(Medicao.PastaPadrao)) if (!antes.Contains(f)) novos.Add(f);
            Confere("a medição pelo atalho gerou resumo e quadros", novos.Count == 3, novos.Count + " arquivos");
            foreach (string f in novos)
            {
                if (f.EndsWith(".txt")) Console.WriteLine(File.ReadAllText(f));
                File.Delete(f); // medição de teste não fica na pasta da pessoa
            }
            Console.WriteLine("  Pulso em uso: " + peso.ToString("0.00") + "% do processador, " + memoria.ToString("0") + " MB de memória");
        }

        public static Cena CenaDeExemplo()
        {
            var c = new Cena();
            c.Leituras = new Leituras
            {
                Cpu = "Ryzen 5 5600G", Gpu = "Radeon RX 6600", CaminhoGpu = "driver AMD", FonteUsoGpu = "driver AMD",
                CpuUso = 42, CpuMhz = 4350, CpuTemp = 61, CpuWatts = 54, CpuVolts = 1.21f, CpuFan = 1320,
                GpuUso = 97, GpuMhz = 2589, GpuTemp = 72, GpuPonto = 88, GpuWatts = 98, GpuVolts = 1.05f, GpuFan = 1450,
                VramMb = 5300, VramTotalMb = 8192, RamMb = 9320, RamTotalMb = 16300, RamMhz = 3200, Tempos = "16-18-18-36", Fonte12V = 12.10f, DiscoUso = 7, DiscoLe = 18.4f, DiscoGrava = 3.2f, DiscoTemp = 41, RedeDesce = 12.6f, RedeSobe = 1.4f
            };
            c.Fps = new ResumoFps { Tem = true, Fps = 164, TempoMs = 6.1, Baixo1 = 121, Baixo01 = 96, Amostras = 3000 };
            var r = new Random(4);
            for (int i = 0; i < c.Tempos.Length; i++) c.Tempos[i] = 6.1 + (r.NextDouble() - 0.5) * 1.6 + (i == 61 || i == 139 ? 8 : 0);
            c.Quantos = c.Tempos.Length;
            return c;
        }

        public static void Salva(Visual v, int l, int a, double escala, string arquivo)
        {
            var b = new RenderTargetBitmap((int)(l * escala), (int)(a * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
            b.Render(v);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (var f = File.Create(arquivo)) e.Save(f);
        }

        static void Painel(string pasta)
        {
            new Application();
            Directory.CreateDirectory(pasta);
            var c = CenaDeExemplo();
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                // um fundo com claro e escuro, para julgar a leitura sobre cena de jogo
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(188, 196, 204), Color.FromRgb(44, 58, 40), 35), null, new Rect(0, 0, 760, 560));
                dc.PushTransform(new TranslateTransform(20, 20));
                Desenho.Pinta(dc, c, new Config()); dc.Pop();
                dc.PushTransform(new TranslateTransform(340, 20));
                Desenho.Pinta(dc, c, new Config { Estilo = Estilo.SoFps }); dc.Pop();
                c.MedindoS = 42;
                dc.PushTransform(new TranslateTransform(20, 505));
                Desenho.Pinta(dc, c, new Config { Estilo = Estilo.Faixa }); dc.Pop();
            }
            Salva(v, 760, 560, 1.5, Path.Combine(pasta, "painel.png"));

            // com tudo ligado, inclusive o que vem desligado de fábrica
            var tudo = new Config(); var faixa = new Config { Estilo = Estilo.Faixa };
            foreach (var m in Medidas.Todas) { tudo.Define(m.Id, true); faixa.Define(m.Id, true); }
            c.MedindoS = -1;
            var v2 = new DrawingVisual();
            using (var dc = v2.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(188, 196, 204), Color.FromRgb(44, 58, 40), 35), null, new Rect(0, 0, 900, 720));
                dc.PushTransform(new TranslateTransform(20, 20)); Desenho.Pinta(dc, c, tudo); dc.Pop();
                dc.PushTransform(new TranslateTransform(20, 670)); Desenho.Pinta(dc, c, faixa); dc.Pop();
            }
            Salva(v2, 900, 720, 1.5, Path.Combine(pasta, "painel-tudo.png"));

            // sem o HWiNFO; só alguns itens ligados; e fora do jogo, sem FPS
            var sem = CenaDeExemplo();
            sem.Leituras.CpuTemp = sem.Leituras.CpuVolts = sem.Leituras.CpuFan = sem.Leituras.Fonte12V = float.NaN; sem.Leituras.Tempos = null;
            var pouco = new Config(); foreach (var m in Medidas.Todas) pouco.Define(m.Id, m.Id == "gpu.temp" || m.Id == "cpu.uso"); pouco.Define("fps.grafico", false); pouco.Define("fps.baixos", false); pouco.Define("aviso", false);
            var parado = CenaDeExemplo(); parado.Fps = new ResumoFps(); parado.Quantos = 0; parado.MedindoS = -1;
            var v3 = new DrawingVisual();
            using (var dc = v3.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(188, 196, 204), Color.FromRgb(44, 58, 40), 35), null, new Rect(0, 0, 760, 560));
                dc.PushTransform(new TranslateTransform(20, 20)); Desenho.Pinta(dc, sem, new Config()); dc.Pop();
                dc.PushTransform(new TranslateTransform(270, 20)); Desenho.Pinta(dc, c, pouco); dc.Pop();
                dc.PushTransform(new TranslateTransform(520, 20)); Desenho.Pinta(dc, parado, new Config()); dc.Pop();
            }
            Salva(v3, 760, 560, 1.5, Path.Combine(pasta, "painel-faltando.png"));
            Confere("imagem do painel", File.Exists(Path.Combine(pasta, "painel.png")));
        }
    }
}
