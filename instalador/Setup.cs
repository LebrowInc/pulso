// Instalador do Pulso. O mesmo código é o que instala (leva o programa dentro) e o que remove.
// Copia para a pasta da pessoa, sem pedir administrador.
//   Instalar-Pulso.exe [--quieto] [--pasta <pasta>]      "Remover Pulso.exe" --remover [--quieto]
// Chamado pelo próprio Pulso ao se atualizar: --atualizar --espera <processo> mostra o andamento e abre o programa de novo;
// --quieto --reabrir --espera <processo> troca em silêncio e volta para junto do relógio.
// Com --pasta (testes) só mexe nos arquivos: nada de atalho, registro ou início com o Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Win32;

namespace Pulso
{
    static class Instalador
    {
        const string ChaveRemover = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Pulso";
        const string ChaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Pulso");
        static bool noSistema = true;
        static int antigo;                      // o Pulso que pediu a atualização e está fechando

        static string Programa { get { return Path.Combine(pasta, "Pulso.exe"); } }
        static string Removedor { get { return Path.Combine(pasta, "Remover Pulso.exe"); } }
        static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Pulso.lnk"); } }
        static string Mesa { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Pulso.lnk"); } }
        static string Eu { get { return Assembly.GetExecutingAssembly().Location; } }
        static bool TenhoOPrograma { get { return Assembly.GetExecutingAssembly().GetManifestResourceInfo("Pulso.exe") != null; } }

        [STAThread]
        static int Main(string[] args)
        {
            var a = new List<string>(args);
            bool quieto = a.Contains("--quieto"), remover = a.Contains("--remover") || !TenhoOPrograma;
            int i = a.IndexOf("--pasta");
            if (i >= 0 && i + 1 < a.Count) { pasta = Path.GetFullPath(a[i + 1]); noSistema = false; }
            else if (remover && File.Exists(Path.Combine(Path.GetDirectoryName(Eu), "Pulso.exe"))) pasta = Path.GetDirectoryName(Eu);

            int f = a.IndexOf("--fotos");
            if (f >= 0 && f + 1 < a.Count) return Fotos(a[f + 1]);
            int w = a.IndexOf("--espera");
            if (w >= 0 && w + 1 < a.Count) int.TryParse(a[w + 1], out antigo);
            if (a.Contains("--atualizar") && !remover) return new Application().Run(TelaAtualizar(false));
            if (quieto)
            {
                bool reabrir = a.Contains("--reabrir"), ok = false;
                try { Espera(); if (remover) Remove(); else Instala(false, JaAbriaComOWindows()); ok = true; }
                catch (Exception e) { Anota(e); }
                // deu certo ou não, quem estava aberto volta
                if (reabrir) Abre("--escondido");
                return ok ? 0 : 1;
            }
            return new Application().Run(remover ? TelaRemover() : TelaInstalar());
        }

        static void Anota(Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "pulso-instalador.txt"), e.ToString()); }

        // espera quem pediu a atualização sair, para o arquivo ficar livre
        static void Espera()
        {
            if (antigo == 0) return;
            try { using (var p = Process.GetProcessById(antigo)) p.WaitForExit(60000); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            antigo = 0;
        }

        static bool JaAbriaComOWindows()
        {
            if (!noSistema) return false;
            using (var k = Registry.CurrentUser.OpenSubKey(ChaveInicio)) return k != null && k.GetValue("Pulso") != null;
        }

        // numa pasta de teste não abre nada: falaria com o Pulso de verdade da pessoa
        static void Abre(string argumentos) { if (noSistema && File.Exists(Programa)) Process.Start(Programa, argumentos).Dispose(); }

        // ---------------- instalar e remover ----------------
        static void Fecha()
        {
            EventWaitHandle sinal;
            if (noSistema && EventWaitHandle.TryOpenExisting(Pulso.Programa.SinalDeSair, out sinal)) using (sinal) sinal.Set();
            for (int n = 0; n < 60 && Aberto(); n++) Thread.Sleep(100);
            if (Aberto()) throw new Exception("O Pulso não fechou. Feche pelo ícone perto do relógio e tente de novo.");
        }

        // Só conta o Pulso desta pasta: outro em outro lugar não impede.
        static bool Aberto()
        {
            bool aberto = false;
            foreach (var p in Process.GetProcessesByName("Pulso"))
            {
                try { aberto |= string.Equals(p.MainModule.FileName, Programa, StringComparison.OrdinalIgnoreCase); }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
                p.Dispose();
            }
            return aberto;
        }

        static void Poe(string recurso, string destino)
        {
            string novo = destino + ".novo";
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso))
            using (var d = File.Create(novo)) s.CopyTo(d);
            if (File.Exists(destino)) File.Replace(novo, destino, null);
            else File.Move(novo, destino);
        }

        static void Atalho(string onde)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t), l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { onde });
            Action<string, object> poe = (n, v) => l.GetType().InvokeMember(n, BindingFlags.SetProperty, null, l, new[] { v });
            poe("TargetPath", Programa); poe("WorkingDirectory", pasta); poe("Description", "FPS e temperatura por cima do jogo");
            l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }

        static void AbreComOWindows(bool sim)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(ChaveInicio))
                if (sim) k.SetValue("Pulso", "\"" + Programa + "\" --escondido");
                else k.DeleteValue("Pulso", false);
        }

        static void Instala(bool atalhoNaMesa, bool comWindows)
        {
            Fecha();
            Directory.CreateDirectory(pasta);
            Poe("Pulso.exe", Programa);
            Poe("remover", Removedor);
            if (!noSistema) return;
            Atalho(Menu);
            if (atalhoNaMesa) Atalho(Mesa);
            AbreComOWindows(comWindows);
            using (var k = Registry.CurrentUser.CreateSubKey(ChaveRemover))
            {
                k.SetValue("DisplayName", "Pulso");
                k.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                k.SetValue("Publisher", "LebrowInc");
                k.SetValue("DisplayIcon", Programa);
                k.SetValue("InstallLocation", pasta);
                k.SetValue("UninstallString", "\"" + Removedor + "\" --remover");
                k.SetValue("EstimatedSize", (int)((new FileInfo(Programa).Length + new FileInfo(Removedor).Length) / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        // Apaga só o que o instalador pôs. Medições e ajustes ficam.
        static void Remove()
        {
            Fecha();
            if (File.Exists(Programa)) File.Delete(Programa);
            if (noSistema)
            {
                File.Delete(Menu);
                File.Delete(Mesa);
                AbreComOWindows(false);
                Registry.CurrentUser.DeleteSubKeyTree(ChaveRemover, false);
            }
            if (string.Equals(Eu, Removedor, StringComparison.OrdinalIgnoreCase))
            {
                // um programa não apaga a si mesmo: o Windows faz isso logo depois de ele fechar
                string sys = Environment.SystemDirectory;
                Process.Start(new ProcessStartInfo(Path.Combine(sys, "cmd.exe"), "/d /c \"\"" + Path.Combine(sys, "ping.exe") + "\" -n 3 127.0.0.1 >nul & del \"" + Removedor + "\" & rmdir \"" + pasta + "\"\"")
                    { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = sys }).Dispose();
            }
            else
            {
                if (File.Exists(Removedor)) File.Delete(Removedor);
                if (Directory.Exists(pasta) && Directory.GetFileSystemEntries(pasta).Length == 0) Directory.Delete(pasta);
            }
        }

        // Contar quadros exige o grupo "Usuários de log de desempenho".
        static bool PrecisaLiberar()
        {
            var eu = WindowsIdentity.GetCurrent();
            var grupo = new SecurityIdentifier("S-1-5-32-559");
            if (new WindowsPrincipal(eu).IsInRole(WindowsBuiltInRole.Administrator)) return false;
            foreach (var g in eu.Groups) if (g.Value == grupo.Value) return false;
            return true;
        }

        static bool Libera()
        {
            try
            {
                string sid = WindowsIdentity.GetCurrent().User.Value;
                using (var p = Process.Start(new ProcessStartInfo(Programa, Permissao.Argumento + " " + sid) { Verb = "runas", UseShellExecute = true }))
                { p.WaitForExit(); return p.ExitCode == 0; }
            }
            catch (System.ComponentModel.Win32Exception) { return false; } // disse não ao pedido
        }

        // ---------------- telas ----------------
        sealed class Tela : Window
        {
            public readonly StackPanel Coluna = new StackPanel { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(52, 16, 0, 0) };
            public readonly Grid Tudo = new Grid();

            public Tela()
            {
                const double L = 900, A = 560;
                Title = "Pulso";
                double k = Math.Min(1, Math.Min(SystemParameters.WorkArea.Width * 0.96 / L, SystemParameters.WorkArea.Height * 0.96 / A));
                Width = L * k; Height = A * k;
                ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
                Background = new SolidColorBrush(Color.FromRgb(20, 0, 4));
                WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 60 * k, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });

                Tudo.Width = L; Tudo.Height = A;
                Tudo.Resources.MergedDictionaries.Add(Ui.Estilos);
                Tudo.Background = Background;
                // a arte vai para a direita, deixando o lado esquerdo para as escolhas
                var arte = new Image { Source = Ui.Arte, Stretch = Stretch.UniformToFill, Width = 1100, Height = 727, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-40, -90, -300, -90) };
                RenderOptions.SetBitmapScalingMode(arte, BitmapScalingMode.HighQuality);
                Tudo.Children.Add(arte);
                var veu = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
                veu.GradientStops.Add(new GradientStop(Color.FromArgb(250, 22, 0, 4), 0));
                veu.GradientStops.Add(new GradientStop(Color.FromArgb(225, 30, 0, 6), 0.46));
                veu.GradientStops.Add(new GradientStop(Color.FromArgb(0, 30, 0, 6), 0.72));
                Tudo.Children.Add(new System.Windows.Shapes.Rectangle { Fill = veu });
                Tudo.Children.Add(Coluna);

                var fechar = new Button { Style = Ui.Estilo("DaJanela"), Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L11,11 M11,0 L0,11"), Stroke = Brushes.White, StrokeThickness = 1.2 },
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 8, 0) };
                System.Windows.Automation.AutomationProperties.SetName(fechar, "Fechar");
                WindowChrome.SetIsHitTestVisibleInChrome(fechar, true);
                fechar.Click += (s, e) => Close();
                Tudo.Children.Add(fechar);
                var por = Ui.Texto("Criado por LebrowInc", 13, Ui.Fraco, FontWeights.Medium);
                por.HorizontalAlignment = HorizontalAlignment.Left; por.VerticalAlignment = VerticalAlignment.Bottom; por.Margin = new Thickness(52, 0, 0, 24);
                Tudo.Children.Add(por);
                if (k < 1) Tudo.LayoutTransform = new ScaleTransform(k, k);
                Content = Tudo;
                PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
            }

            public void Mostra(params UIElement[] f) { Coluna.Children.Clear(); foreach (var e in f) Coluna.Children.Add(e); }
        }

        static UIElement Marca() { return Ui.Fileira(Ui.Marca(50, Ui.Branco)); }

        static Button Principal(string nome, Action ao)
        {
            var b = Ui.Botao(nome, ao);
            b.Background = Brushes.White; b.Foreground = new SolidColorBrush(Color.FromRgb(42, 4, 9)); b.FontSize = 16; b.FontWeight = FontWeights.Bold; b.IsDefault = true;
            return b;
        }

        static TextBlock Frase(string s, double tam, Brush cor, double topo)
        {
            var t = Ui.Texto(s, tam, cor, FontWeights.Medium); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
            return Ui.Em(t, 0, topo);
        }

        static FrameworkElement Escolha(string nome, bool ligada, Action<bool> mudou)
        {
            var linha = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
            var chave = Ui.Chave(nome, ligada, mudou, 52);
            DockPanel.SetDock(chave, Dock.Right); linha.Children.Add(chave);
            var t = Ui.Texto(nome, 16, Ui.Branco, FontWeights.SemiBold); t.VerticalAlignment = VerticalAlignment.Center;
            linha.Children.Add(t);
            return linha;
        }

        static Tela TelaInstalar()
        {
            var w = new Tela();
            bool ja = File.Exists(Programa);
            bool mesa = !ja || File.Exists(Mesa), comWindows = true, liberar = PrecisaLiberar();
            if (ja) using (var k = Registry.CurrentUser.OpenSubKey(ChaveInicio)) comWindows = k != null && k.GetValue("Pulso") != null;
            string verbo = ja ? "Atualizar" : "Instalar";
            var aviso = Frase("", 13, Ui.Ambar, 12);
            var itens = new List<UIElement> { Marca(), Ui.Em(Ui.Titulo("Pulso", 56), 0, 16), Frase("FPS, temperatura e consumo por cima do jogo.", 17, Ui.Fraco, 6),
                Ui.Em(Escolha("Atalho na área de trabalho", mesa, v => mesa = v), 0, 30), Escolha("Abrir com o Windows", comWindows, v => comWindows = v) };
            if (liberar) itens.Add(Escolha("Liberar o FPS (pede administrador)", true, v => liberar = v));
            Button botao = null;
            botao = Principal(verbo, () =>
            {
                botao.Content = ja ? "Atualizando…" : "Instalando…"; w.Coluna.IsEnabled = false; aviso.Text = "";
                bool m = mesa, c = comWindows, l = liberar;
                Exception erro = null; bool liberou = true;
                var t = new Thread(() =>
                {
                    try { Instala(m, c); if (l) liberou = Libera(); }
                    catch (Exception e) { erro = e; }
                    w.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        w.Coluna.IsEnabled = true; botao.Content = verbo;
                        if (erro != null) aviso.Text = erro.Message;
                        else Pronto(w, ja, l, liberou);
                    }));
                });
                t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
            });
            itens.Add(Ui.Em(botao, 0, 30)); itens.Add(aviso);
            w.Mostra(itens.ToArray());
            return w;
        }

        static void Pronto(Tela w, bool atualizou, bool pediuLiberar, bool liberou)
        {
            var abrir = Principal("Abrir o Pulso", () => { Process.Start(Programa); w.Close(); });
            string frase = !pediuLiberar ? "Está no menu Iniciar."
                : liberou ? "Saia da sua conta do Windows e entre de novo para o FPS aparecer."
                : "O FPS ficou sem liberar. Dá para fazer depois, em Ajustes.";
            w.Mostra(Marca(), Ui.Em(Ui.Titulo(atualizou ? "Atualizado" : "Tudo pronto", 46), 0, 16), Frase(frase, 17, Ui.Fraco, 10), Ui.Em(abrir, 0, 34));
        }

        // O traço do batimento se desenhando enquanto a versão é trocada.
        static FrameworkElement Batendo(bool foto)
        {
            var marca = Ui.Marca(132, Ui.Branco);
            marca.HorizontalAlignment = HorizontalAlignment.Left;
            if (!foto)
            {
                marca.StrokeDashArray = new DoubleCollection { 20, 20 };
                marca.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new System.Windows.Media.Animation.DoubleAnimation(20, -20, TimeSpan.FromSeconds(1.7)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever });
            }
            return marca;
        }

        static Tela TelaAtualizar(bool foto)
        {
            var w = new Tela();
            var titulo = Ui.Titulo("Atualizando", 46); var texto = Frase("O Pulso abre sozinho.", 17, Ui.Fraco, 10);
            bool ocupado = false;
            Action roda = null;
            var de_novo = Principal("Tentar de novo", () => roda());
            var voltar = Ui.Botao("Voltar ao Pulso", () => { Abre(""); w.Close(); });
            de_novo.Visibility = voltar.Visibility = Visibility.Collapsed;
            roda = () =>
            {
                ocupado = true; titulo.Text = "Atualizando"; texto.Text = "O Pulso abre sozinho."; texto.Foreground = Ui.Fraco;
                de_novo.Visibility = voltar.Visibility = Visibility.Collapsed;
                Exception erro = null; var conta = Stopwatch.StartNew();
                var t = new Thread(() =>
                {
                    try
                    {
                        Espera(); Instala(false, JaAbriaComOWindows());
                        int falta = 1800 - (int)conta.ElapsedMilliseconds; if (falta > 0) Thread.Sleep(falta); // para não ser um pisca
                    }
                    catch (Exception e) { erro = e; }
                    w.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ocupado = false;
                        if (erro == null) { Abre(""); w.Close(); return; }
                        Anota(erro);
                        titulo.Text = "Não atualizou"; texto.Text = erro.Message; texto.Foreground = Ui.Ambar;
                        de_novo.Visibility = voltar.Visibility = Visibility.Visible;
                    }));
                });
                t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
            };
            w.Closing += (o, e) => { if (ocupado) e.Cancel = true; };
            if (!foto) w.ContentRendered += (o, e) => roda();
            w.Mostra(Batendo(foto), Ui.Em(titulo, 0, 26), texto, Ui.Em(de_novo, 0, 34), Ui.Em(voltar, 0, 10));
            return w;
        }

        static Tela TelaRemover()
        {
            var w = new Tela();
            var titulo = Ui.Titulo("Remover o Pulso?", 34); var texto = Frase("Suas medições ficam.", 17, Ui.Fraco, 10);
            bool feito = false; Button ir = null, nao = null;
            ir = Principal("Remover", () =>
            {
                if (feito) { w.Close(); return; }
                try { Remove(); feito = true; titulo.Text = "Removido"; ir.Content = "Fechar"; nao.Visibility = Visibility.Collapsed; }
                catch (Exception e) { texto.Text = e.Message; texto.Foreground = Ui.Ambar; }
            });
            nao = Ui.Botao("Manter", () => w.Close());
            w.Mostra(Marca(), Ui.Em(titulo, 0, 16), texto, Ui.Em(ir, 0, 34), Ui.Em(nao, 0, 10));
            return w;
        }

        // Fotos das telas, para conferir o desenho sem instalar nada.
        static int Fotos(string para)
        {
            Directory.CreateDirectory(para);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Func<Tela>[] telas = { TelaInstalar, () => { var w = TelaInstalar(); Pronto(w, false, false, true); return w; }, TelaRemover, () => TelaAtualizar(true) };
            string[] nomes = { "instalar", "pronto", "remover", "atualizando" };
            for (int i = 0; i < telas.Length; i++)
            {
                var w = telas[i]();
                w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.ShowActivated = false; w.ShowInTaskbar = false; w.Show();
                var ate = DateTime.Now.AddMilliseconds(600);
                while (DateTime.Now < ate) { w.Dispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.ContextIdle); Thread.Sleep(20); }
                var b = new RenderTargetBitmap(900, 560, 96, 96, PixelFormats.Pbgra32);
                w.Tudo.LayoutTransform = null; w.Tudo.Measure(new Size(900, 560)); w.Tudo.Arrange(new Rect(0, 0, 900, 560)); w.Tudo.UpdateLayout();
                b.Render(w.Tudo);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b));
                using (var s = File.Create(Path.Combine(para, nomes[i] + ".png"))) png.Save(s);
                w.Close();
            }
            app.Shutdown();
            return 0;
        }
    }
}
