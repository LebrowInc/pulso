// Versão nova: pergunta ao GitHub qual é a última, baixa o instalador, confere e abre. É o mesmo jeito do Klipa.
// Só baixa com um clique ou se a pessoa ligou Atualizar sozinho.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace Pulso
{
    public static class Novo
    {
        public enum Passo { Nada, Procurando, Tem, Baixando, Pronto, Falhou }

        // De onde as versões vêm. Só os testes trocam, por um servidor desta máquina.
        public static string Base = "https://github.com/LebrowInc/pulso/releases";
        public static string Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"LebrowInc\Pulso\Atualizar");
        public static Version Atual = Tres(Assembly.GetExecutingAssembly().GetName().Version);
        const long Teto = 200000000;
        const string Nome_ = "Instalar-Pulso.exe";

        static volatile Passo agora;
        static volatile bool para;
        static string soma;

        public static Passo Agora { get { return agora; } }
        public static Version Versao;                 // a versão nova, quando há uma
        public static string Erro;
        public static long Veio, Todo;                // do download
        public static bool Desistiu;                  // a pessoa cancelou: não recomeça sozinho

        static Version Tres(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        static string Arquivo { get { return Path.Combine(Pasta, "Pulso-" + Versao + ".exe"); } }

        // Este é o programa instalado? Uma cópia solta não procura sozinha.
        public static bool Instalado
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Pulso");
                return string.Equals(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), d, StringComparison.OrdinalIgnoreCase);
            }
        }

        // a página que conta o que mudou
        public static string Pagina { get { return Base + (Versao == null ? "" : "/tag/v" + Versao); } }

        sealed class Ruim : Exception { public Ruim(string s) : base(s) { } }
        sealed class Parado : Exception { }

        static void Fio(Action a) { new Thread(() => a()) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); }

        static HttpWebRequest Pede(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var q = (HttpWebRequest)WebRequest.Create(url);
            q.UserAgent = "Pulso"; q.Timeout = q.ReadWriteTimeout = 15000;
            return q;
        }

        // ---------------- a pergunta ----------------
        // O endereço da última versão responde só com o nome dela.
        public static void Procurar()
        {
            if (agora == Passo.Procurando || agora == Passo.Baixando || agora == Passo.Pronto) return;
            Erro = null; agora = Passo.Procurando;
            Fio(() =>
            {
                var p = Passo.Nada;
                try
                {
                    var q = Pede(Base + "/latest"); q.Method = "HEAD"; q.AllowAutoRedirect = false;
                    Version v;
                    using (var r = q.GetResponse()) v = Le(r.Headers["Location"]);
                    if (v > Atual) { Versao = v; p = Passo.Tem; }
                }
                catch (Exception e) { Registro.Anota("procurar versão nova: " + e.Message); Erro = "Não deu para procurar agora. Veja se há internet."; }
                agora = p;
            });
        }

        // Só vale o endereço da nossa página, com três números. Qualquer outra coisa é recusada.
        public static Version Le(string para_)
        {
            var m = Regex.Match(para_ ?? "", "^" + Regex.Escape(Base) + @"/tag/v([0-9]{1,4})\.([0-9]{1,4})\.([0-9]{1,4})\z");
            if (!m.Success) throw new Ruim("resposta inesperada");
            return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
        }

        // ---------------- o arquivo ----------------
        public static void Baixar()
        {
            if (Versao == null || (agora != Passo.Tem && agora != Passo.Falhou)) return;
            para = false; Desistiu = false; Erro = null; Veio = Todo = 0; agora = Passo.Baixando;
            Fio(() =>
            {
                var p = Passo.Pronto;
                try { Pega(); }
                catch (Parado) { p = Passo.Tem; }
                catch (Exception e)
                {
                    Registro.Anota("baixar versão nova: " + e.Message);
                    p = Passo.Falhou;
                    Erro = e is Ruim ? e.Message : e is WebException || e.InnerException is System.Net.Sockets.SocketException ? "A internet falhou no meio."
                        : e is IOException || e is UnauthorizedAccessException ? "Não deu para gravar no disco." : "Não deu para baixar.";
                }
                if (p != Passo.Pronto) Apaga(Arquivo + ".parte");
                agora = p;
            });
        }

        public static void Cancelar() { para = true; Desistiu = true; }

        static void Apaga(string f)
        {
            try { File.Delete(f); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // o GitHub manda para outro endereço dele: nunca por uma ligação sem proteção
        static WebResponse Abre(string url)
        {
            var r = Pede(url).GetResponse();
            if (Base.StartsWith("https:") && r.ResponseUri.Scheme != "https") { r.Close(); throw new Ruim("O endereço do arquivo não é seguro."); }
            return r;
        }

        static string Hex(byte[] b) { var s = new System.Text.StringBuilder(64); foreach (byte x in b) s.Append(x.ToString("x2")); return s.ToString(); }
        static string Soma(string f) { using (var h = SHA256.Create()) using (var s = File.OpenRead(f)) return Hex(h.ComputeHash(s)); }

        static void Pega()
        {
            string dir = Base + "/download/v" + Versao + "/", lista;
            using (var r = Abre(dir + "SHA256.txt"))
            using (var s = new StreamReader(r.GetResponseStream()))
            {
                var b = new char[4096]; int n = s.ReadBlock(b, 0, b.Length); lista = new string(b, 0, n);
            }
            var m = Regex.Match(lista, @"^([0-9a-f]{64})  " + Regex.Escape(Nome_) + @"\r?$", RegexOptions.Multiline);
            if (!m.Success) throw new Ruim("A versão nova ainda não está completa. Tente mais tarde.");
            soma = m.Groups[1].Value;

            Directory.CreateDirectory(Pasta);
            string ja = Arquivo, parte = ja + ".parte";
            if (File.Exists(ja)) { if (Soma(ja) == soma) return; File.Delete(ja); }
            using (var r = Abre(dir + Nome_))
            {
                long tudo = r.ContentLength;
                if (tudo <= 0 || tudo > Teto) throw new Ruim("O arquivo da versão nova não é o esperado.");
                Todo = tudo;
                using (var s = r.GetResponseStream())
                using (var f = File.Create(parte))
                {
                    var b = new byte[1 << 16]; int n;
                    while ((n = s.Read(b, 0, b.Length)) > 0)
                    {
                        if (para) throw new Parado();
                        if (Veio + n > tudo) throw new Ruim("O arquivo da versão nova não é o esperado.");
                        f.Write(b, 0, n); Veio += n;
                    }
                }
                if (Veio != tudo) throw new WebException("veio menos do que o prometido");
            }
            if (para) throw new Parado();
            if (Soma(parte) != soma) { File.Delete(parte); throw new Ruim("O arquivo chegou estragado e foi apagado."); }
            File.Move(parte, ja);
        }

        // ---------------- a troca ----------------
        // Abre o instalador, que espera este programa fechar. Quem chama fecha logo em seguida.
        // aVista: mostra o andamento e abre a janela de novo. Senão troca em silêncio e volta para junto do relógio.
        public static bool Instalar(bool aVista, string mais = "")
        {
            if (agora != Passo.Pronto) return false;
            try
            {
                // o arquivo fica preso contra troca entre a conferência e a abertura
                using (var f = new FileStream(Arquivo, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    using (var h = SHA256.Create()) if (soma == null || Hex(h.ComputeHash(f)) != soma) throw new Ruim("o instalador mudou depois de baixado");
                    int eu; using (var p = Process.GetCurrentProcess()) eu = p.Id;
                    Process.Start(new ProcessStartInfo(Arquivo, (aVista ? "--atualizar" : "--quieto --reabrir") + " --espera " + eu + mais)
                        { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory }).Dispose();
                }
                return true;
            }
            catch (Exception e)
            {
                Registro.Anota("instalar versão nova: " + e.Message);
                Apaga(Arquivo);
                Erro = "Não deu para abrir o instalador."; agora = Passo.Falhou;
                return false;
            }
        }

        // apaga os instaladores que já serviram
        public static void Limpar()
        {
            try
            {
                if (!Directory.Exists(Pasta)) return;
                foreach (string f in Directory.GetFiles(Pasta, "Pulso-*"))
                {
                    var m = Regex.Match(Path.GetFileName(f), @"^Pulso-([0-9.]+)\.exe\z"); Version v;
                    if (m.Success && Version.TryParse(m.Groups[1].Value, out v) && v > Atual) continue;
                    Apaga(f);
                }
                if (Directory.GetFileSystemEntries(Pasta).Length == 0) Directory.Delete(Pasta);
            }
            catch (IOException e) { Registro.Anota("limpar instaladores: " + e.Message); }
            catch (UnauthorizedAccessException e) { Registro.Anota("limpar instaladores: " + e.Message); }
        }

        public enum Fazer { Nada, Baixar, Avisar, TrocarAVista, TrocarQuieto }

        // O que o programa faz agora com o que sabe. "ocupado": há jogo aberto ou medição, e nada pode reiniciar.
        public static Fazer Decide(Passo p, bool pediu, bool avisa, bool sozinho, bool jaTentou, bool janelaAberta, bool ocupado)
        {
            bool auto = avisa && sozinho && !jaTentou;
            if (p == Passo.Tem) return auto ? Fazer.Baixar : avisa && !janelaAberta && !ocupado ? Fazer.Avisar : Fazer.Nada;
            if (p != Passo.Pronto || ocupado) return Fazer.Nada;
            return pediu ? Fazer.TrocarAVista : auto && !janelaAberta ? Fazer.TrocarQuieto : Fazer.Nada;
        }

        // só os testes usam: volta ao começo, ou finge um estado para fotografar as telas
        public static void Finge(Passo p, Version v, string erro = null, long veio = 0, long todo = 0) { Versao = v; Erro = erro; Veio = veio; Todo = todo; soma = null; agora = p; }
    }
}
