// O programa em si: fica junto do relógio, mede, e mostra o painel quando há um jogo na frente.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Pulso")]
[assembly: AssemblyProduct("Pulso")]
[assembly: AssemblyCompany("LebrowInc")]
[assembly: AssemblyCopyright("Criado por LebrowInc")]
[assembly: AssemblyVersion("0.4.0.0")]
[assembly: AssemblyFileVersion("0.4.0.0")]

namespace Pulso
{
    static class Janelas
    {
        [StructLayout(LayoutKind.Sequential)] public struct Ret { public int Esq, Topo, Dir, Baixo; }
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr j, out int pid);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr j, out Ret r);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int estado);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr j, int id, uint mods, uint tecla);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr j, int id);
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr menor, IntPtr maior);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr j, System.Text.StringBuilder s, int max);
        public static string Titulo(IntPtr j) { var s = new System.Text.StringBuilder(200); GetWindowTextW(j, s, s.Capacity); return s.ToString(); }
    }

    sealed class Teclas : NativeWindow
    {
        public Action<int> Apertou;
        public Teclas() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && Apertou != null) Apertou(m.WParam.ToInt32());
            base.WndProc(ref m);
        }
    }

    sealed class Programa : IPulso
    {
        readonly Config cfg = Config.Abre();
        readonly Quadros quadros = new Quadros();
        readonly EscutaDeQuadros escuta;
        readonly Overlay overlay = new Overlay();
        readonly Teclas teclas = new Teclas();
        readonly NotifyIcon bandeja = new NotifyIcon();
        readonly System.Windows.Forms.Timer ritmo = new System.Windows.Forms.Timer { Interval = 100 };
        readonly Thread sensores;
        volatile Leituras leituras = new Leituras();
        volatile bool sair;
        readonly Cena cena = new Cena();
        string telaDoHz;
        volatile Medicao medicao, partida;
        readonly Faixas faixas = new Faixas();
        Janela janela;
        // um instante depois de fechar, devolve a memória das telas ao Windows
        readonly System.Windows.Forms.Timer janela_fechada = new System.Windows.Forms.Timer { Interval = 1500 };
        List<Relatorio> relatorios;
        readonly EventWaitHandle pediramParaAbrir = new EventWaitHandle(false, EventResetMode.AutoReset, SinalDeAbrir);
        public const string SinalDeAbrir = "LebrowInc.Pulso.Abrir";
        Stopwatch cronometro;
        int passo, alvoPid, avisadoPid;
        bool querTrocar;                        // a pessoa clicou em Atualizar
        double procurouEm = -1e9;
        Version avisada;
        public string Espera { get; private set; }

        public const string SinalDeSair = "LebrowInc.Pulso.Sair";
        readonly EventWaitHandle pediramParaSair = new EventWaitHandle(false, EventResetMode.AutoReset, SinalDeSair);

        static double Agora { get { return (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency; } }

        public Programa(bool escondido)
        {
            escuta = new EscutaDeQuadros(quadros);
            bool fps = escuta.Liga();
            quadros.Quadro += (pid, t, ms) =>
            {
                var m = medicao; if (m != null && pid == m.Pid) m.Quadro(ms);
                var p = partida; if (p != null && pid == p.Pid) p.Quadro(ms);
            };

            sensores = new Thread(LeSensores) { IsBackground = true, Name = "sensores" };
            sensores.Start();

            overlay.SumirDaGravacao(cfg.SumirDaGravacao);
            teclas.Apertou = id => { if (id == 1) Alterna(); else Medir(); };
            bool teclasLivres = PegaTeclas();

            bandeja.Icon = Desenha();
            bandeja.Text = "Pulso";
            bandeja.ContextMenuStrip = new ContextMenuStrip();
            bandeja.ContextMenuStrip.Opening += (s, e) => { MontaMenu(); e.Cancel = false; };
            MontaMenu();
            bandeja.DoubleClick += (s, e) => Abre();
            bandeja.BalloonTipClicked += (s, e) => { if (Novo.Agora == Novo.Passo.Tem) Abre(); };
            ThreadPool.QueueUserWorkItem(_ => Novo.Limpar());
            janela_fechada.Tick += (s, e) =>
            {
                janela_fechada.Stop();
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                using (var eu = Process.GetCurrentProcess()) Janelas.SetProcessWorkingSetSize(eu.Handle, (IntPtr)(-1), (IntPtr)(-1));
            };
            bandeja.Visible = true;

            if (!fps) Avisa("Sem permissão para medir o FPS", escuta.Erro == "sem-permissao" ? "Clique no ícone do Pulso e escolha Liberar FPS." : escuta.Erro);
            else if (!teclasLivres) Avisa("Atalho ocupado por outro programa", "Escolha outra tecla em Ajustes.");

            if (!escondido) Abre();

            ritmo.Tick += (s, e) => Tique();
            ritmo.Start();
        }

        void LeSensores()
        {
            using (var s = new Sensores())
            {
                while (!sair)
                {
                    try
                    {
                        var l = s.Le(); leituras = l; faixas.Soma(l);
                        var m = medicao; if (m != null) m.Amostra(l);
                        var p = partida; if (p != null) p.Amostra(l);
                    }
                    catch (Exception e) { Registro.Anota("sensores: " + e.Message); }
                    Thread.Sleep(500);
                }
            }
        }

        static string NomeDoProcesso(int pid)
        {
            try { using (var p = Process.GetProcessById(pid)) return p.ProcessName; }
            catch (ArgumentException) { return "?"; }
            catch (InvalidOperationException) { return "?"; }
        }

        // Perguntar o nome a cada décimo de segundo custa caro; o da janela da frente quase nunca muda.
        int pidDoNome = -1; string nomeGuardado = "";
        string NomeGuardado(int pid) { if (pid != pidDoNome) { pidDoNome = pid; nomeGuardado = NomeDoProcesso(pid); } return nomeGuardado; }

        void Tique()
        {
            if (pediramParaSair.WaitOne(0)) { Sai(); return; }
            if (pediramParaAbrir.WaitOne(0)) Abre();
            passo++;
            // dois segundos depois de abrir, pergunta uma vez se saiu versão nova
            if (passo == 20) Pergunta();
            if (passo % 10 == 5) { VersaoNova(); if (sair) return; }
            if (passo % 2 == 0) escuta.Descarrega();
            double agora = Agora;
            if (passo % 100 == 0) quadros.Limpa(agora);
            // Fechou o jogo sem terminar a medição: salva assim mesmo.
            if (passo % 20 == 0)
            {
                if (medicao != null && NomeDoProcesso(medicao.Pid) == "?") Medir();
                if (partida != null && NomeDoProcesso(partida.Pid) == "?") FechaPartida();
            }

            IntPtr frente = Janelas.GetForegroundWindow();
            int pid; Janelas.GetWindowThreadProcessId(frente, out pid);
            var tela = Screen.FromHandle(frente); // vale também para o segundo monitor
            Janelas.Ret r; Janelas.GetWindowRect(frente, out r);
            bool cheia = r.Esq <= tela.Bounds.Left && r.Topo <= tela.Bounds.Top && r.Dir >= tela.Bounds.Right && r.Baixo >= tela.Bounds.Bottom;
            var resumo = quadros.Resumo(pid, agora, 30);
            bool jogo = cheia && resumo.Tem && resumo.Fps >= 20 && !Jogos.NuncaEh(NomeGuardado(pid));
            if (jogo)
            {
                alvoPid = pid;
                if (cfg.MedirSozinho && (partida == null || partida.Pid != pid))
                {
                    FechaPartida();
                    partida = new Medicao(pid, Jogos.Nome(NomeGuardado(pid), Janelas.Titulo(frente)), false);
                }
            }

            // Em tela cheia exclusiva nenhuma janela aparece por cima; avisa uma vez por jogo.
            int estado;
            if (jogo && cfg.Visivel && pid != avisadoPid && Janelas.SHQueryUserNotificationState(out estado) == 0 && estado == 3)
            {
                avisadoPid = pid;
                Avisa("Jogo em tela cheia exclusiva", "Para ver o painel, escolha Janela sem borda nos ajustes do jogo. A medição funciona igual.");
            }

            bool mostrar = cfg.Visivel && (!cfg.SoNoJogo || jogo || (medicao != null && pid == medicao.Pid));
            if (!mostrar) { overlay.Esconde(); return; }

            cena.Leituras = leituras;
            if (tela.DeviceName != telaDoHz || passo % 100 == 0) { telaDoHz = tela.DeviceName; cena.TelaHz = Overlay.HzDe(telaDoHz); }
            cena.Fps = resumo;
            cena.Quantos = quadros.Ultimos(pid, agora, cena.Tempos);
            cena.MedindoS = medicao == null ? -1 : cronometro.Elapsed.TotalSeconds;

            double escala = cfg.Tamanho * tela.Bounds.Height / 1080.0;
            // O gráfico anda a 5 por segundo; sem ele bastam os números, 3 vezes por segundo.
            bool comGrafico = cfg.Estilo == Estilo.Painel && cfg.Mostra("fps.grafico");
            if ((comGrafico && passo % 2 == 0) || passo % 3 == 0 || !overlay.Visivel) overlay.Mostra(cena, cfg, tela.Bounds, Math.Max(0.6, escala));
            if (passo % 10 == 0) overlay.NaFrente();
        }

        // ---------------- versão nova ----------------
        void Pergunta()
        {
            if (!cfg.AvisaVersao || !Novo.Instalado) return;
            procurouEm = Agora;
            Novo.Procurar();
        }

        public void ProcurarVersao() { procurouEm = Agora; Novo.Procurar(); }

        // um jogo aberto ou uma medição seguram a troca
        string PorQueEsperar()
        {
            if (medicao != null) return "Entra quando a medição terminar.";
            if (partida != null || (alvoPid != 0 && NomeDoProcesso(alvoPid) != "?")) return "Entra quando o jogo fechar.";
            return null;
        }

        public void Atualizar()
        {
            querTrocar = true;
            if (Novo.Agora == Novo.Passo.Tem || Novo.Agora == Novo.Passo.Falhou) Novo.Baixar();
        }

        void VersaoNova()
        {
            var p = Novo.Agora;
            if (p == Novo.Passo.Nada || p == Novo.Passo.Procurando) return;
            Espera = PorQueEsperar();
            if (p == Novo.Passo.Falhou) { querTrocar = false; return; }
            if (p == Novo.Passo.Tem) querTrocar = false; // cancelou o download
            switch (Novo.Decide(p, querTrocar, cfg.AvisaVersao, cfg.AtualizaSozinho, Novo.Versao.ToString() == cfg.VersaoTentada || Novo.Desistiu, janela != null, Espera != null))
            {
                case Novo.Fazer.Baixar: Novo.Baixar(); break;
                case Novo.Fazer.Avisar:
                    if (!Novo.Versao.Equals(avisada)) { avisada = Novo.Versao; Avisa("Pulso " + Novo.Versao + " disponível", "Clique para atualizar."); }
                    break;
                case Novo.Fazer.TrocarAVista: if (Novo.Instalar(true)) Sai(); else querTrocar = false; break;
                case Novo.Fazer.TrocarQuieto:
                    // guarda antes de tentar: se a instalação falhar, o Pulso de antes volta e não entra em roda
                    cfg.VersaoTentada = Novo.Versao.ToString(); cfg.Guarda();
                    if (Novo.Instalar(false)) Sai();
                    break;
            }
        }

        void Alterna() { cfg.Visivel = !cfg.Visivel; cfg.Guarda(); if (!cfg.Visivel) overlay.Esconde(); }

        void Medir()
        {
            if (medicao == null)
            {
                int pid = alvoPid;
                if (pid == 0 || !quadros.Resumo(pid, Agora, 5).Tem) { Avisa("Nenhum jogo para medir", "Abra o jogo e aperte " + cfg.TeclaMedir + " dentro dele."); return; }
                cronometro = Stopwatch.StartNew();
                medicao = new Medicao(pid, partida != null && partida.Pid == pid ? partida.Jogo : Jogos.Nome(NomeDoProcesso(pid), null));
                System.Media.SystemSounds.Asterisk.Play();
                return;
            }
            var m = medicao; medicao = null;
            try
            {
                var rel = m.Guarda(Medicao.PastaPadrao);
                relatorios = null;
                if (rel == null) Avisa("Medição vazia", "Nenhum quadro chegou enquanto media.");
                else Avisa("Medição salva: " + rel.FpsMedio.ToString("0", Medidas.Br) + " FPS em média",
                    "1% baixo " + rel.Baixo1.ToString("0", Medidas.Br) + " · 0,1% baixo " + rel.Baixo01.ToString("0", Medidas.Br));
            }
            catch (System.IO.IOException e) { Avisa("Não consegui salvar a medição", e.Message); }
            catch (UnauthorizedAccessException e) { Avisa("Não consegui salvar a medição", e.Message); }
        }

        // Partida curta é só alguém abrindo e fechando o jogo: não vale guardar.
        void FechaPartida()
        {
            var p = partida; partida = null;
            if (p == null || !cfg.MedirSozinho) return;
            try { if (p.Termina().DuracaoS >= 60) { p.Guarda(Medicao.PastaPadrao); relatorios = null; } }
            catch (System.IO.IOException e) { Registro.Anota("partida: " + e.Message); }
            catch (UnauthorizedAccessException e) { Registro.Anota("partida: " + e.Message); }
        }

        void Abre()
        {
            relatorios = null;
            if (Agora - procurouEm > 6 * 3600 && passo > 20) Pergunta();
            if (janela == null)
            {
                janela = new Janela(this);
                janela.Closed += (s, e) =>
                {
                    janela = null;
                    PausaTeclas(false); // fechou no meio da escolha de uma tecla
                    Ui.Esquece();
                    janela_fechada.Stop(); janela_fechada.Start();
                };
            }
            janela.Aparece();
        }

        // o que a janela pergunta
        public Config Cfg { get { return cfg; } }
        Leituras IPulso.Agora { get { return leituras; } }
        public Faixas Faixas { get { return faixas; } }
        public List<Relatorio> Relatorios() { return relatorios ?? (relatorios = Relatorio.Todos(Medicao.PastaPadrao)); }
        public bool FpsLiberado { get { return escuta.Ligada; } }
        public void LiberaFps() { Permissao.Pede(); }
        public int TelaHz { get { return Janela.Hz(); } }

        // 0x4000: segurar a tecla não repete
        bool Registra(int id, Tecla t) { return Janelas.RegisterHotKey(teclas.Handle, id, 0x4000u | (uint)t.Mods, (uint)t.Codigo); }
        void SoltaTeclas() { Janelas.UnregisterHotKey(teclas.Handle, 1); Janelas.UnregisterHotKey(teclas.Handle, 2); }
        bool PegaTeclas() { bool painel = Registra(1, cfg.TeclaPainel), medir = Registra(2, cfg.TeclaMedir); return painel && medir; }

        // Enquanto a pessoa escolhe uma tecla, os atalhos saem do caminho para a janela receber o toque.
        public void PausaTeclas(bool pausa) { SoltaTeclas(); if (!pausa && !sair) PegaTeclas(); }

        public string TrocaTecla(bool medir, Tecla nova)
        {
            string nao = nova.Recusa();
            if (nao != null) return nao;
            if (nova.Igual(medir ? cfg.TeclaPainel : cfg.TeclaMedir)) return "Essa tecla já é do outro atalho";
            SoltaTeclas();
            if (!Registra(medir ? 2 : 1, nova)) return "Outro programa já usa " + nova;
            if (medir) cfg.TeclaMedir = nova; else cfg.TeclaPainel = nova;
            cfg.Guarda();
            SoltaTeclas();
            return null;
        }

        public void Mudou()
        {
            cfg.Guarda();
            overlay.SumirDaGravacao(cfg.SumirDaGravacao);
            overlay.Esconde(); // volta no próximo tique, já do jeito novo
            if (!cfg.MedirSozinho) partida = null;
        }

        const string ChaveDeInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public bool AbreComWindows
        {
            get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ChaveDeInicio)) return k != null && k.GetValue("Pulso") != null; }
            set
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ChaveDeInicio))
                {
                    if (value) k.SetValue("Pulso", "\"" + Application.ExecutablePath + "\" --escondido");
                    else k.DeleteValue("Pulso", false);
                }
            }
        }

        public void Apaga(Relatorio r)
        {
            string basico = r.Arquivo.Substring(0, r.Arquivo.Length - ".pulso".Length);
            foreach (string fim in new[] { ".pulso", ".txt", ".csv" })
            {
                if (!System.IO.File.Exists(basico + fim)) continue;
                try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(basico + fim, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
                catch (System.IO.IOException e) { Registro.Anota("apagar: " + e.Message); }
                catch (OperationCanceledException) { }
            }
            relatorios = null;
        }

        public void AbrePasta()
        {
            System.IO.Directory.CreateDirectory(Medicao.PastaPadrao);
            Process.Start("explorer.exe", "\"" + Medicao.PastaPadrao + "\"");
        }

        void Avisa(string titulo, string texto) { bandeja.ShowBalloonTip(4000, titulo, texto, ToolTipIcon.None); }

        static ToolStripMenuItem Item(string nome, bool marcado, Action ao)
        {
            var i = new ToolStripMenuItem(nome) { Checked = marcado };
            i.Click += (s, e) => ao();
            return i;
        }

        void Muda(Action a) { a(); cfg.Guarda(); overlay.Esconde(); }

        void MontaMenu()
        {
            var m = bandeja.ContextMenuStrip.Items;
            m.Clear();
            m.Add(Item("Abrir o Pulso", false, Abre));
            if (Novo.Versao != null && (Novo.Agora == Novo.Passo.Tem || Novo.Agora == Novo.Passo.Pronto || Novo.Agora == Novo.Passo.Falhou))
                m.Add(Item("Atualizar para " + Novo.Versao, false, () => { Atualizar(); Abre(); }));
            m.Add(new ToolStripSeparator());
            var mostrar = Item("Mostrar painel", cfg.Visivel, Alterna); mostrar.ShortcutKeyDisplayString = cfg.TeclaPainel.ToString(); m.Add(mostrar);
            var medir = Item(medicao == null ? "Começar medição" : "Terminar medição", false, Medir); medir.ShortcutKeyDisplayString = cfg.TeclaMedir.ToString(); m.Add(medir);
            m.Add(new ToolStripSeparator());

            var estilo = new ToolStripMenuItem("Estilo");
            estilo.DropDownItems.Add(Item("Lista", cfg.Estilo == Estilo.Painel, () => Muda(() => cfg.Estilo = Estilo.Painel)));
            estilo.DropDownItems.Add(Item("Faixa", cfg.Estilo == Estilo.Faixa, () => Muda(() => cfg.Estilo = Estilo.Faixa)));
            estilo.DropDownItems.Add(Item("Só FPS", cfg.Estilo == Estilo.SoFps, () => Muda(() => cfg.Estilo = Estilo.SoFps)));
            m.Add(estilo);

            var canto = new ToolStripMenuItem("Canto");
            string[] cantos = { "Superior esquerdo", "Superior direito", "Inferior esquerdo", "Inferior direito" };
            for (int i = 0; i < 4; i++) { int n = i; canto.DropDownItems.Add(Item(cantos[i], cfg.Canto == i, () => Muda(() => cfg.Canto = n))); }
            m.Add(canto);

            var tam = new ToolStripMenuItem("Tamanho");
            foreach (double v in new[] { 0.85, 1.0, 1.25, 1.5 }) { double n = v; tam.DropDownItems.Add(Item((n * 100).ToString("0") + "%", Math.Abs(cfg.Tamanho - n) < 0.01, () => Muda(() => cfg.Tamanho = n))); }
            m.Add(tam);

            var itens = new ToolStripMenuItem("Itens");
            itens.DropDownItems.Add(Alterna_("fps", "FPS"));
            itens.DropDownItems.Add(Alterna_("fps.grafico", "Gráfico de quadros"));
            itens.DropDownItems.Add(Alterna_("fps.baixos", "1% e 0,1% baixos"));
            string grupo = "";
            var l = leituras;
            foreach (var md in Medidas.Todas)
            {
                if (md.Grupo != grupo) { grupo = md.Grupo; itens.DropDownItems.Add(new ToolStripSeparator()); }
                var item = Alterna_(md.Id, md.Grupo + " · " + md.Nome);
                string v = md.Texto(l);
                item.ShortcutKeyDisplayString = v == null ? "sem leitura" : v + "  (" + md.Fonte(l) + ")";
                if (v == null) item.Enabled = false;
                itens.DropDownItems.Add(item);
            }
            m.Add(itens);

            m.Add(new ToolStripSeparator());
            m.Add(Item("Só durante o jogo", cfg.SoNoJogo, () => Muda(() => cfg.SoNoJogo = !cfg.SoNoJogo)));
            m.Add(Item("Ocultar das gravações", cfg.SumirDaGravacao, () => { Muda(() => cfg.SumirDaGravacao = !cfg.SumirDaGravacao); overlay.SumirDaGravacao(cfg.SumirDaGravacao); if (overlay.ForaDaGravacaoFalhou) Avisa("O Windows não permitiu", "O painel continua aparecendo nas gravações."); }));
            m.Add(Item("Abrir medições", false, AbrePasta));
            if (!escuta.Ligada) m.Add(Item("Liberar FPS…", false, Permissao.Pede));
            m.Add(new ToolStripSeparator());
            m.Add(Item("Sair", false, Sai));
        }

        ToolStripMenuItem Alterna_(string id, string nome)
        {
            return Item(nome, cfg.Mostra(id), () => Muda(() => cfg.Define(id, !cfg.Mostra(id))));
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        // O ícone junto do relógio: um traço de batimento.
        static Icon Desenha()
        {
            using (var b = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var fundo = new SolidBrush(Color.FromArgb(255, 12, 14, 20))) g.FillEllipse(fundo, 0, 0, 31, 31);
                    using (var p = new Pen(Color.FromArgb(255, 124, 231, 255), 2.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLines(p, new[] { new PointF(4, 17), new PointF(10, 17), new PointF(14, 7), new PointF(19, 25), new PointF(22, 17), new PointF(28, 17) });
                }
                IntPtr h = b.GetHicon();
                var ic = (Icon)Icon.FromHandle(h).Clone();
                DestroyIcon(h);
                return ic;
            }
        }

        void Sai()
        {
            if (medicao != null) Medir();
            FechaPartida();
            if (janela != null) janela.Close();
            sair = true;
            ritmo.Stop();
            SoltaTeclas();
            bandeja.Visible = false;
            escuta.Dispose();
            overlay.Dispose();
            sensores.Join(1500);
            System.Windows.Application.Current.Shutdown();
        }
    }

    static class Registro
    {
        public static void Anota(string s)
        {
            try
            {
                string p = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"LebrowInc\Pulso");
                System.IO.Directory.CreateDirectory(p);
                string f = System.IO.Path.Combine(p, "registro.txt");
                if (System.IO.File.Exists(f) && new System.IO.FileInfo(f).Length > 200000) System.IO.File.Delete(f);
                System.IO.File.AppendAllText(f, DateTime.Now.ToString("s") + " " + s + "\r\n");
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    static class Principal
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == Permissao.Argumento) return Permissao.Aplica(args.Length > 1 ? args[1] : null);
            if (args.Length > 0 && args[0] == "--sair")
            {
                EventWaitHandle sinal;
                if (EventWaitHandle.TryOpenExisting(Programa.SinalDeSair, out sinal)) using (sinal) sinal.Set();
                return 0;
            }
            bool escondido = args.Length > 0 && args[0] == "--escondido";
            bool unico;
            using (var um = new Mutex(true, "LebrowInc.Pulso", out unico))
            {
                if (!unico)
                {
                    // já está aberto: pede para mostrar a janela
                    EventWaitHandle abrir;
                    if (!escondido && EventWaitHandle.TryOpenExisting(Programa.SinalDeAbrir, out abrir)) using (abrir) abrir.Set();
                    return 0;
                }
                Application.EnableVisualStyles();
                var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (s, e) => { Registro.Anota("tela: " + e.Exception); e.Handled = true; };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Registro.Anota("caiu: " + e.ExceptionObject);
                Application.ThreadException += (s, e) => Registro.Anota(e.Exception.ToString());
                var programa = new Programa(escondido);
                app.Run();
                GC.KeepAlive(programa);
                GC.KeepAlive(um);
                return 0;
            }
        }
    }
}
