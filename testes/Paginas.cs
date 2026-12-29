// pulso-teste.exe paginas <pasta>   cada aba, em vários tamanhos, com dados de exemplo; procura botão fora da tela
// pulso-teste.exe icone <arquivo>   o ícone do programa
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Pulso
{
    sealed class PulsoDeExemplo : IPulso
    {
        readonly Config cfg = new Config();
        readonly Faixas faixas = new Faixas();
        readonly Leituras agora;
        public List<Relatorio> Lista = new List<Relatorio>();
        public bool Fps = true;

        public PulsoDeExemplo()
        {
            agora = Teste.CenaDeExemplo().Leituras;
            agora.PeloHwinfo = true;
            var frio = Teste.CenaDeExemplo().Leituras; frio.CpuUso = 3; frio.DiscoLe = 0; frio.RedeDesce = 0.1f; frio.CpuTemp = 44; frio.GpuTemp = 58; frio.GpuUso = 2; frio.GpuWatts = 19;
            faixas.Soma(frio); faixas.Soma(agora);
            string[] jogos = { "PUBG", "FiveM", "Counter-Strike 2", "VALORANT", "Um jogo de nome bem comprido para testar o corte", "PUBG", "GTA V", "FiveM", "PUBG" };
            for (int i = 0; i < jogos.Length; i++)
            {
                var r = new Random(i + 2); var serie = new float[240];
                for (int k = 0; k < serie.Length; k++) serie[k] = (float)(150 + 30 * Math.Sin(k / 17.0) + r.Next(-14, 14) - (k == 90 ? 70 : 0));
                Lista.Add(new Relatorio { Jogo = jogos[i], Arquivo = "x" + i, Quando = DateTime.Now.AddHours(-i * 9), Manual = i == 1, DuracaoS = 2460 - i * 100, Quadros = 300000,
                    FpsMedio = 164 - i * 7, Baixo1 = 121 - i * 5, Baixo01 = 96 - i * 4, FpsMinimo = 40, Engasgos = 3 + i, CpuUso = 44, CpuTempMax = i % 2 == 0 ? 68 : float.NaN, GpuTempMax = 72, GpuWatts = 97, Serie = serie });
            }
        }

        public Config Cfg { get { return cfg; } }
        public Leituras Agora { get { return agora; } }
        public Faixas Faixas { get { return faixas; } }
        public List<Relatorio> Relatorios() { return Lista; }
        public void Mudou() { }
        public bool FpsLiberado { get { return Fps; } }
        public void LiberaFps() { }
        public bool AbreComWindows { get; set; }
        public int TelaHz { get { return 180; } }
        public void Apaga(Relatorio r) { Lista.Remove(r); }
        public void AbrePasta() { }
        public bool PediuAtualizar, PediuProcurar;
        public void Atualizar() { PediuAtualizar = true; }
        public void ProcurarVersao() { PediuProcurar = true; }
        public string Espera { get; set; }
        public bool TeclasPausadas;
        public void PausaTeclas(bool pausa) { TeclasPausadas = pausa; }
        public string TrocaTecla(bool medir, Tecla nova)
        {
            string nao = nova.Recusa(); if (nao != null) return nao;
            if (medir) cfg.TeclaMedir = nova; else cfg.TeclaPainel = nova;
            return null;
        }
    }

    static class Paginas
    {
        static void Assenta()
        {
            var f = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => f.Continue = false));
            Dispatcher.PushFrame(f);
        }

        // Percorre a tela atrás de controles que passem da borda sem estar numa área com rolagem.
        static void Procura(DependencyObject de, FrameworkElement raiz, List<string> fora, ref int vistos)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(de); i++)
            {
                var f = VisualTreeHelper.GetChild(de, i);
                if (f is ScrollViewer) { Confere((FrameworkElement)f, raiz, fora, "área com rolagem"); vistos++; continue; }
                if (f is ButtonBase || f is Slider)
                {
                    vistos++;
                    Confere((FrameworkElement)f, raiz, fora, System.Windows.Automation.AutomationProperties.GetName(f) + " " + ((f as ContentControl) == null ? "" : Convert.ToString(((ContentControl)f).Content)));
                    continue;
                }
                Procura(f, raiz, fora, ref vistos);
            }
        }

        static void Confere(FrameworkElement e, FrameworkElement raiz, List<string> fora, string nome)
        {
            if (!e.IsVisible && e.ActualWidth == 0) return;
            var r = e.TransformToAncestor(raiz).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
            if (r.Left < -1 || r.Top < -1 || r.Right > raiz.ActualWidth + 1 || r.Bottom > raiz.ActualHeight + 1) fora.Add(nome.Trim() + " " + r);
        }

        static T Acha<T>(DependencyObject de, Func<T, bool> serve) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(de); i++)
            {
                var f = VisualTreeHelper.GetChild(de, i);
                var t = f as T; if (t != null && serve(t)) return t;
                var dentro = Acha(f, serve); if (dentro != null) return dentro;
            }
            return null;
        }

        // o botão de trocar a tecla: clicar, apertar, recusar letra sozinha, cancelar
        public static void Teclas()
        {
            var app = new PulsoDeExemplo();
            var pagina = new PaginaAjustes(app);
            var fonte = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("teste") { Width = 1240, Height = 700, WindowStyle = unchecked((int)0x80000000) });
            fonte.RootVisual = pagina.Raiz;
            pagina.Raiz.Measure(new Size(1240, 700)); pagina.Raiz.Arrange(new Rect(0, 0, 1240, 700)); Assenta();
            var botao = Acha<Button>(pagina.Raiz, b => System.Windows.Automation.AutomationProperties.GetName(b) == "Tecla: Mostrar ou esconder o painel");
            Teste.Confere("os Ajustes têm o botão da tecla", botao != null && (string)botao.Content == "F9");
            if (botao == null) return;
            Action clica = () => { botao.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Assenta(); };
            Action<System.Windows.Input.Key> aperta = k => { botao.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, fonte, 0, k) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent }); Assenta(); };

            clica();
            Teste.Confere("ao clicar, espera a tecla e solta os atalhos", (string)botao.Content == "Aperte a tecla…" && app.TeclasPausadas);
            aperta(System.Windows.Input.Key.F8);
            Teste.Confere("a tecla apertada passa a valer", (string)botao.Content == "F8" && app.Cfg.TeclaPainel.ToString() == "F8" && !app.TeclasPausadas, (string)botao.Content);
            clica(); aperta(System.Windows.Input.Key.P);
            Teste.Confere("letra sozinha é recusada e continua esperando", (string)botao.Content == "Aperte a tecla…" && app.Cfg.TeclaPainel.ToString() == "F8");
            aperta(System.Windows.Input.Key.Escape);
            Teste.Confere("Esc deixa como estava", (string)botao.Content == "F8" && !app.TeclasPausadas);
            fonte.Dispose();
        }

        static Button Botao(DependencyObject onde, Func<string, bool> nome)
        {
            return Acha<Button>(onde, b => b.IsVisible && (b.Content as string != null && nome((string)b.Content) || nome(System.Windows.Automation.AutomationProperties.GetName(b))));
        }

        // o cartão de versão nova: aparece, sai da frente, volta pela seta e chama a atualização
        static void Versao(string pasta)
        {
            var app = new PulsoDeExemplo();
            var casca = new Casca(app);
            var fonte = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("teste") { Width = 1240, Height = 820, WindowStyle = unchecked((int)0x80000000) });
            fonte.RootVisual = casca.Raiz;
            Action assenta = () =>
            {
                casca.Raiz.Measure(new Size(1240, 820)); casca.Raiz.Arrange(new Rect(0, 0, 1240, 820)); casca.Ajusta(new Size(1240, 820));
                casca.Atualiza();
                var ate = DateTime.Now.AddMilliseconds(400); while (DateTime.Now < ate) Assenta();
                casca.Raiz.UpdateLayout();
            };
            Action<string> foto = nome => Teste.Salva(casca.Raiz, 1240, 820, 1.0, Path.Combine(pasta, "versao-" + nome + ".png"));
            Action<Button> clica = b => { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); assenta(); };
            Func<CartaoNovo> cartao = () => Acha<CartaoNovo>(casca.Raiz, c => c.IsVisible);
            Func<bool> seta = () => Botao(casca.Raiz, n => n == "Versão nova") != null;
            var v = new Version(9, 9, 9);

            assenta();
            Teste.Confere("sem versão nova não há cartão nem seta", cartao() == null && !seta());
            Novo.Finge(Novo.Passo.Tem, v); assenta(); foto("nova");
            Teste.Confere("a versão nova aparece no cartão", cartao() != null && !seta());
            if (cartao() == null) return;
            clica(Botao(cartao(), n => n == "Agora não"));
            Teste.Confere("Agora não recolhe para a seta", cartao() == null && seta()); foto("recolhido");
            clica(Botao(casca.Raiz, n => n == "Versão nova"));
            Teste.Confere("a seta traz o cartão de volta", cartao() != null && !seta());
            clica(Botao(cartao(), n => n == "Atualizar"));
            Teste.Confere("Atualizar chama a atualização", app.PediuAtualizar);
            Novo.Finge(Novo.Passo.Baixando, v, null, 1600000, 4300000); assenta(); foto("baixando");
            Teste.Confere("baixando dá para cancelar", Botao(cartao(), n => n == "Cancelar") != null);
            Novo.Finge(Novo.Passo.Falhou, v, "A internet falhou no meio."); assenta(); foto("falhou");
            Teste.Confere("falhou dá para tentar de novo", Botao(cartao(), n => n == "Tentar de novo") != null);
            app.Espera = "Entra quando o jogo fechar."; Novo.Finge(Novo.Passo.Pronto, v); assenta(); foto("esperando");
            Teste.Confere("com jogo aberto não oferece reiniciar", Botao(cartao(), n => n == "Atualizar agora") == null);
            casca.Vai(4); assenta(); foto("ajustes");
            Teste.Confere("fora do Início fica só a seta", cartao() == null && seta());
            Novo.Finge(Novo.Passo.Tem, v); assenta();
            Teste.Confere("os Ajustes oferecem a versão nova", Botao(casca.Raiz, n => n == "Atualizar para 9.9.9") != null);
            Novo.Finge(Novo.Passo.Nada, null); assenta();
            app.PediuProcurar = false; clica(Botao(casca.Raiz, n => n == "Procurar agora"));
            Teste.Confere("Procurar agora pergunta", app.PediuProcurar);
            fonte.Dispose();
        }

        public static void Faz(string pasta)
        {
            Directory.CreateDirectory(pasta);
            var app = new PulsoDeExemplo();
            int[][] tamanhos = { new[] { 1240, 820 }, new[] { 1920, 1040 }, new[] { 2560, 1400 }, new[] { 1366, 728 }, new[] { 1280, 680 }, new[] { 1093, 574 }, new[] { 910, 472 }, new[] { 800, 560 }, new[] { 640, 420 } };
            var casca = new Casca(app);
            var fonte = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("teste") { Width = 100, Height = 100, WindowStyle = unchecked((int)0x80000000) });
            fonte.RootVisual = casca.Raiz;

            var ruins = new List<string>(); int vistos = 0;
            for (int aba = 0; aba < Casca.Abas.Length; aba++)
            {
                casca.Vai(aba);
                foreach (var t in tamanhos)
                {
                    casca.Raiz.Width = t[0]; casca.Raiz.Height = t[1];
                    casca.Raiz.Measure(new Size(t[0], t[1])); casca.Raiz.Arrange(new Rect(0, 0, t[0], t[1])); casca.Ajusta(new Size(t[0], t[1]));
                    Assenta(); casca.Atualiza(); casca.Raiz.UpdateLayout(); Assenta();
                    var fora = new List<string>();
                    Procura(casca.Raiz, casca.Raiz, fora, ref vistos);
                    foreach (string s in fora) ruins.Add(Casca.Abas[aba] + " " + t[0] + "x" + t[1] + ": " + s);
                }
                // foto no tamanho do desenho e numa tela pequena, depois de a entrada terminar
                foreach (var t in new[] { new[] { 1240, 820 }, new[] { 910, 472 } })
                {
                    casca.Raiz.Width = t[0]; casca.Raiz.Height = t[1];
                    casca.Raiz.Measure(new Size(t[0], t[1])); casca.Raiz.Arrange(new Rect(0, 0, t[0], t[1])); casca.Ajusta(new Size(t[0], t[1]));
                    var ate = DateTime.Now.AddMilliseconds(450); while (DateTime.Now < ate) Assenta();
                    casca.Raiz.UpdateLayout();
                    Teste.Salva(casca.Raiz, t[0], t[1], t[0] == 1240 ? 1.25 : 1.0, Path.Combine(pasta, aba + 1 + "-" + (t[0] == 1240 ? "" : "pequena-") + Sem(Casca.Abas[aba]) + ".png"));
                }
            }
            // estados sem dados
            app.Lista.Clear();
            var vazia = new Casca(app);
            fonte.RootVisual = vazia.Raiz;
            foreach (int aba in new[] { 0, 2 })
            {
                vazia.Vai(aba);
                vazia.Raiz.Measure(new Size(1240, 820)); vazia.Raiz.Arrange(new Rect(0, 0, 1240, 820)); vazia.Ajusta(new Size(1240, 820));
                var ate = DateTime.Now.AddMilliseconds(450); while (DateTime.Now < ate) Assenta();
                Teste.Salva(vazia.Raiz, 1240, 820, 1.0, Path.Combine(pasta, "vazia-" + Sem(Casca.Abas[aba]) + ".png"));
            }
            fonte.Dispose();
            Versao(pasta);
            foreach (string s in ruins) Console.WriteLine("    " + s);
            Teste.Confere("nenhum controle fora da tela em nove tamanhos (" + vistos + " conferências)", ruins.Count == 0 && vistos > 200, ruins.Count + " fora");
        }

        static string Sem(string s) { return s.ToLowerInvariant().Replace("í", "i").Replace("ç", "c").Replace("õ", "o"); }

        public static void Icone(string arquivo)
        {
            int[] tamanhos = { 16, 20, 24, 32, 48, 64, 128, 256 };
            var pngs = new List<byte[]>();
            foreach (int n in tamanhos)
            {
                var v = new DrawingVisual();
                using (var dc = v.RenderOpen())
                {
                    var fundo = new LinearGradientBrush(Color.FromRgb(214, 30, 48), Color.FromRgb(96, 4, 16), 65);
                    dc.DrawRoundedRectangle(fundo, null, new Rect(0, 0, n, n), n * 0.23, n * 0.23);
                    double k = n * 0.72 / 33.0, x = (n - 33 * k) / 2, y = n / 2.0 - 15 * k;
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(x, y + 15 * k), false, false);
                        c.PolyLineTo(new[] { new Point(x + 8 * k, y + 15 * k), new Point(x + 13 * k, y + 3 * k), new Point(x + 20 * k, y + 27 * k), new Point(x + 25 * k, y + 15 * k), new Point(x + 33 * k, y + 15 * k) }, true, true);
                    }
                    dc.DrawGeometry(null, new Pen(Brushes.White, Math.Max(1.6, 3.8 * k)) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                }
                var alvo = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); alvo.Render(v);
                var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(alvo));
                using (var m = new MemoryStream()) { e.Save(m); pngs.Add(m.ToArray()); }
            }
            using (var w = new BinaryWriter(File.Create(arquivo)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)tamanhos.Length);
                int onde = 6 + 16 * tamanhos.Length;
                for (int i = 0; i < tamanhos.Length; i++)
                {
                    w.Write((byte)(tamanhos[i] % 256)); w.Write((byte)(tamanhos[i] % 256)); w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32); w.Write(pngs[i].Length); w.Write(onde); onde += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }
    }
}
