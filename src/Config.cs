// As escolhas da pessoa, num arquivo de texto simples em %APPDATA%\LebrowInc\Pulso.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Pulso
{
    public enum Estilo { Painel, Faixa, SoFps }

    public sealed class Config
    {
        public bool Visivel = true;
        public bool SoNoJogo = true;
        public bool SumirDaGravacao = false;
        public bool MedirSozinho = true;    // guarda o resumo de cada partida sem a pessoa pedir
        public Estilo Estilo = Estilo.Painel;
        public Tecla TeclaPainel = Tecla.PadraoPainel, TeclaMedir = Tecla.PadraoMedir;
        public bool AvisaVersao = true;      // avisar quando sair versão nova
        public bool AtualizaSozinho = false;
        public string VersaoTentada = "";    // a última que se tentou instalar em silêncio: não insiste
        public int Canto = 0;               // 0 cima-esquerda, 1 cima-direita, 2 baixo-esquerda, 3 baixo-direita
        public double Tamanho = 1.0;
        public double Fundo = 0.60;         // quanto o fundo do painel é opaco
        public readonly HashSet<string> Escondidas = new HashSet<string>();

        public readonly HashSet<string> Ligadas = new HashSet<string>(); // as opcionais que a pessoa ligou

        static bool Opcional(string id) { var m = Medidas.Por(id); return m != null && m.Opcional; }
        public bool Mostra(string id) { return Opcional(id) ? Ligadas.Contains(id) : !Escondidas.Contains(id); }
        public void Define(string id, bool mostrar)
        {
            if (Opcional(id)) { if (mostrar) Ligadas.Add(id); else Ligadas.Remove(id); }
            else if (mostrar) Escondidas.Remove(id);
            else Escondidas.Add(id);
        }

        static string Pasta { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"LebrowInc\Pulso"); } }
        static string Arquivo { get { return Path.Combine(Pasta, "config.txt"); } }

        public static Config Abre()
        {
            var c = new Config();
            try { if (File.Exists(Arquivo)) c.Le(File.ReadAllLines(Arquivo)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return c;
        }

        public void Le(IEnumerable<string> linhas)
        {
            foreach (string linha in linhas)
            {
                int i = linha.IndexOf('='); if (i < 1) continue;
                string k = linha.Substring(0, i).Trim(), v = linha.Substring(i + 1).Trim();
                bool b; int n; double d; Estilo e; Tecla t;
                if (k == "visivel" && bool.TryParse(v, out b)) Visivel = b;
                else if (k == "so-no-jogo" && bool.TryParse(v, out b)) SoNoJogo = b;
                else if (k == "sumir-da-gravacao" && bool.TryParse(v, out b)) SumirDaGravacao = b;
                else if (k == "medir-sozinho" && bool.TryParse(v, out b)) MedirSozinho = b;
                else if (k == "estilo" && Enum.TryParse(v, out e) && Enum.IsDefined(typeof(Estilo), e)) Estilo = e;
                else if (k == "avisa-versao" && bool.TryParse(v, out b)) AvisaVersao = b;
                else if (k == "atualiza-sozinho" && bool.TryParse(v, out b)) AtualizaSozinho = b;
                else if (k == "versao-tentada") VersaoTentada = v;
                else if (k == "tecla-painel" && Tecla.Le(v, out t)) TeclaPainel = t;
                else if (k == "tecla-medir" && Tecla.Le(v, out t)) TeclaMedir = t;
                else if (k == "canto" && int.TryParse(v, out n) && n >= 0 && n <= 3) Canto = n;
                else if (k == "tamanho" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) Tamanho = Math.Max(0.6, Math.Min(2.5, d));
                else if (k == "fundo" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) Fundo = Math.Max(0, Math.Min(1, d));
                else if (k == "ligadas") { Ligadas.Clear(); foreach (string s in v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) Ligadas.Add(s.Trim()); }
                else if (k == "escondidas") { Escondidas.Clear(); foreach (string s in v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) Escondidas.Add(s.Trim()); }
            }
        }

        public string[] Texto()
        {
            var i = CultureInfo.InvariantCulture;
            return new[] {
                "visivel=" + Visivel, "so-no-jogo=" + SoNoJogo, "sumir-da-gravacao=" + SumirDaGravacao, "medir-sozinho=" + MedirSozinho,
                "avisa-versao=" + AvisaVersao, "atualiza-sozinho=" + AtualizaSozinho, "versao-tentada=" + VersaoTentada,
                "estilo=" + Estilo, "tecla-painel=" + TeclaPainel, "tecla-medir=" + TeclaMedir, "canto=" + Canto, "tamanho=" + Tamanho.ToString(i), "fundo=" + Fundo.ToString(i),
                "escondidas=" + string.Join(",", new List<string>(Escondidas).ToArray()),
                "ligadas=" + string.Join(",", new List<string>(Ligadas).ToArray())
            };
        }

        public void Guarda()
        {
            try { Directory.CreateDirectory(Pasta); File.WriteAllLines(Arquivo, Texto()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
