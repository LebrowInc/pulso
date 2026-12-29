// pulso-teste.exe novo <Instalar-Pulso.exe>            procurar, baixar e conferir, contra um servidor desta máquina
// pulso-teste.exe troca <Instalar-Pulso.exe> <pasta> [quieto]   baixa e instala de verdade numa pasta de teste
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Pulso
{
    // O bastante de um servidor para fazer o papel da página de versões.
    sealed class Servidor : IDisposable
    {
        readonly TcpListener porta = new TcpListener(IPAddress.Loopback, 0);
        public string Ultima = "v9.9.9", Outro;             // Outro: para onde mandar, no lugar da nossa página
        public byte[] Instalador = new byte[0];
        public string Lista = "";
        public readonly List<string> Pedidos = new List<string>();

        public string Base { get { return "http://127.0.0.1:" + ((IPEndPoint)porta.LocalEndpoint).Port + "/releases"; } }

        public Servidor()
        {
            porta.Start();
            new Thread(() =>
            {
                while (true)
                {
                    TcpClient c;
                    try { c = porta.AcceptTcpClient(); }
                    catch (SocketException) { return; }
                    try { Responde(c); }
                    catch (IOException) { }
                    finally { c.Close(); }
                }
            }) { IsBackground = true }.Start();
        }

        public void Poe(byte[] arquivo, string nome)
        {
            Instalador = arquivo;
            using (var h = SHA256.Create()) Lista = BitConverter.ToString(h.ComputeHash(arquivo)).Replace("-", "").ToLowerInvariant() + "  " + nome + "\n";
        }

        void Responde(TcpClient c)
        {
            var s = c.GetStream();
            var cabeca = new StringBuilder(); int b;
            while ((b = s.ReadByte()) >= 0) { cabeca.Append((char)b); if (cabeca.ToString().EndsWith("\r\n\r\n")) break; }
            string[] primeira = cabeca.ToString().Split(' ');
            if (primeira.Length < 2) return;
            string onde = primeira[1];
            lock (Pedidos) Pedidos.Add(primeira[0] + " " + onde);
            string estado = "200 OK", mais = ""; byte[] corpo = new byte[0];
            if (onde == "/releases/latest") { estado = "302 Found"; mais = "Location: " + (Outro ?? Base + "/tag/" + Ultima) + "\r\n"; }
            else if (onde.EndsWith("/SHA256.txt")) corpo = Encoding.ASCII.GetBytes(Lista);
            else if (onde.EndsWith("/Instalar-Pulso.exe")) corpo = Instalador;
            else estado = "404 Not Found";
            var r = Encoding.ASCII.GetBytes("HTTP/1.1 " + estado + "\r\n" + mais + "Content-Length: " + corpo.Length + "\r\nConnection: close\r\n\r\n");
            s.Write(r, 0, r.Length);
            if (primeira[0] != "HEAD") s.Write(corpo, 0, corpo.Length);
            s.Flush();
        }

        public void Dispose() { porta.Stop(); }
    }

    static class Versoes
    {
        static void Espera()
        {
            for (int i = 0; i < 400 && (Novo.Agora == Novo.Passo.Procurando || Novo.Agora == Novo.Passo.Baixando); i++) Thread.Sleep(25);
        }

        static void Zera() { Novo.Finge(Novo.Passo.Nada, null); }

        public static void Faz(string instalador)
        {
            var pasta = Path.Combine(Path.GetTempPath(), "pulso-teste-versoes-" + Guid.NewGuid().ToString("N"));
            Novo.Pasta = pasta;
            using (var servidor = new Servidor())
            {
                Novo.Base = servidor.Base;

                Version v = null; try { v = Novo.Le(servidor.Base + "/tag/v1.2.3"); } catch (Exception) { }
                Teste.Confere("lê o número no endereço da versão", v != null && v.ToString() == "1.2.3");
                int recusados = 0;
                string[] ruins = { null, "", "https://exemplo.com/releases/tag/v9.9.9", servidor.Base + "/tag/v9.9", servidor.Base + "/tag/v9.9.9/x", servidor.Base + "/tag/v9.9.9-beta", servidor.Base + "/download/v9.9.9" };
                foreach (string r in ruins) try { Novo.Le(r); } catch (Exception) { recusados++; }
                Teste.Confere("recusa qualquer outro endereço", recusados == ruins.Length, recusados + " de " + ruins.Length);

                Zera(); Novo.Procurar(); Espera();
                Teste.Confere("acha a versão nova", Novo.Agora == Novo.Passo.Tem && Novo.Versao.ToString() == "9.9.9", Novo.Agora + " " + Novo.Versao);
                Teste.Confere("a pergunta é só um HEAD", servidor.Pedidos.Count == 1 && servidor.Pedidos[0] == "HEAD /releases/latest", string.Join(" | ", servidor.Pedidos.ToArray()));
                servidor.Ultima = "v" + Novo.Atual; Zera(); Novo.Procurar(); Espera();
                Teste.Confere("a mesma versão não é novidade", Novo.Agora == Novo.Passo.Nada && Novo.Erro == null);
                servidor.Ultima = "v0.0.1"; Zera(); Novo.Procurar(); Espera();
                Teste.Confere("versão antiga também não", Novo.Agora == Novo.Passo.Nada);
                servidor.Outro = "https://exemplo.com/tag/v9.9.9"; Zera(); Novo.Procurar(); Espera();
                Teste.Confere("desvio para outro lugar é ignorado", Novo.Agora == Novo.Passo.Nada && Novo.Erro != null);
                servidor.Outro = null; servidor.Ultima = "v9.9.9";

                var arquivo = File.ReadAllBytes(instalador);
                string baixado = Path.Combine(pasta, "Pulso-9.9.9.exe");
                servidor.Poe(arquivo, "Instalar-Pulso.exe");
                Zera(); Novo.Procurar(); Espera(); Novo.Baixar(); Espera();
                Teste.Confere("baixa e confere a soma", Novo.Agora == Novo.Passo.Pronto && File.Exists(baixado) && new FileInfo(baixado).Length == arquivo.Length, Novo.Agora + " " + Novo.Erro);

                // o arquivo trocado depois da conferência não é aberto
                File.WriteAllBytes(baixado, new byte[] { 1, 2, 3 });
                Teste.Confere("arquivo mexido depois de baixado não abre", !Novo.Instalar(false) && Novo.Agora == Novo.Passo.Falhou && !File.Exists(baixado));

                var estragado = (byte[])arquivo.Clone(); estragado[estragado.Length / 2] ^= 1;
                servidor.Instalador = estragado;
                Zera(); Novo.Procurar(); Espera(); Novo.Baixar(); Espera();
                Teste.Confere("soma diferente apaga o arquivo", Novo.Agora == Novo.Passo.Falhou && !File.Exists(baixado) && !File.Exists(baixado + ".parte"), Novo.Erro);
                servidor.Poe(arquivo, "outro.exe");
                Zera(); Novo.Procurar(); Espera(); Novo.Baixar(); Espera();
                Teste.Confere("versão publicada sem a soma não é baixada", Novo.Agora == Novo.Passo.Falhou && !File.Exists(baixado), Novo.Erro);

                Directory.CreateDirectory(pasta);
                File.WriteAllText(Path.Combine(pasta, "Pulso-0.0.1.exe"), "velho");
                File.WriteAllText(baixado, "novo");
                Novo.Limpar();
                Teste.Confere("limpa só os instaladores que já serviram", !File.Exists(Path.Combine(pasta, "Pulso-0.0.1.exe")) && File.Exists(baixado));
            }
            try { Directory.Delete(pasta, true); } catch (IOException) { }
        }

        // O caminho inteiro: procurar, baixar, abrir o instalador e sair. Quem chama confere a pasta depois.
        public static void Troca(string instalador, string destino, bool quieto)
        {
            Novo.Pasta = Path.Combine(destino, "baixados");
            using (var servidor = new Servidor())
            {
                Novo.Base = servidor.Base;
                servidor.Poe(File.ReadAllBytes(instalador), "Instalar-Pulso.exe");
                Novo.Procurar(); Espera(); Novo.Baixar(); Espera();
                Teste.Confere("baixou", Novo.Agora == Novo.Passo.Pronto, Novo.Erro);
                Teste.Confere("abriu o instalador", Novo.Instalar(!quieto, " --pasta \"" + Path.Combine(destino, "programa") + "\""));
            }
        }
    }
}
