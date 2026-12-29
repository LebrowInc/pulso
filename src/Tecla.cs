// Uma tecla de atalho: os modificadores (Alt 1, Ctrl 2, Shift 4, como o Windows numera) e a tecla.
using System;
using System.Collections.Generic;

namespace Pulso
{
    public struct Tecla
    {
        public readonly int Mods, Codigo;
        public Tecla(int mods, int codigo) { Mods = mods & 7; Codigo = codigo; }

        public static readonly Tecla PadraoPainel = new Tecla(0, 0x78);       // F9
        public static readonly Tecla PadraoMedir = new Tecla(2 | 4, 0x79);    // Ctrl + Shift + F10

        static readonly Dictionary<int, string> nomes = new Dictionary<int, string>();
        static readonly HashSet<int> sozinhas = new HashSet<int>();          // as que valem sem Ctrl nem Alt

        static Tecla()
        {
            Action<int, string, bool> nova = (codigo, nome, so) => { nomes[codigo] = nome; if (so) sozinhas.Add(codigo); };
            for (int i = 1; i <= 24; i++) nova(0x6F + i, "F" + i, true);
            for (char c = 'A'; c <= 'Z'; c++) nova(c, c.ToString(), false);
            for (char c = '0'; c <= '9'; c++) nova(c, c.ToString(), false);
            for (int i = 0; i <= 9; i++) nova(0x60 + i, "Num " + i, false);
            nova(0x6A, "Num *", false); nova(0x6B, "Num +", false); nova(0x6D, "Num -", false); nova(0x6E, "Num ,", false); nova(0x6F, "Num /", false);
            nova(0x2D, "Insert", true); nova(0x2E, "Delete", false); nova(0x24, "Home", true); nova(0x23, "End", true);
            nova(0x21, "Page Up", true); nova(0x22, "Page Down", true); nova(0x13, "Pause", true); nova(0x91, "Scroll Lock", true);
        }

        // Por que essa combinação não serve; null quando serve.
        public string Recusa()
        {
            if (!nomes.ContainsKey(Codigo)) return "Essa tecla não serve de atalho";
            if (Mods == 1 && Codigo == 0x73) return "Alt + F4 fecha janelas";
            if ((Mods & 3) == 0 && !sozinhas.Contains(Codigo)) return "Letra ou número precisa de Ctrl ou Alt junto";
            return null;
        }

        public bool Igual(Tecla outra) { return Mods == outra.Mods && Codigo == outra.Codigo; }

        public override string ToString()
        {
            string nome; if (!nomes.TryGetValue(Codigo, out nome)) nome = "?";
            return ((Mods & 2) != 0 ? "Ctrl + " : "") + ((Mods & 1) != 0 ? "Alt + " : "") + ((Mods & 4) != 0 ? "Shift + " : "") + nome;
        }

        // Lê o que ToString escreveu. Falso para o que não serve.
        public static bool Le(string texto, out Tecla t)
        {
            t = PadraoPainel;
            int mods = 0, codigo = -1;
            foreach (string pedaco in texto.Split(new[] { " + " }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = pedaco.Trim();
                if (p == "Ctrl") mods |= 2;
                else if (p == "Alt") mods |= 1;
                else if (p == "Shift") mods |= 4;
                else foreach (var par in nomes) if (par.Value == p) { codigo = par.Key; break; }
            }
            var lida = new Tecla(mods, codigo);
            if (lida.Recusa() != null) return false;
            t = lida;
            return true;
        }
    }
}
