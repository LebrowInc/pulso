// O menor e o maior valor de cada leitura desde que o Pulso abriu. Usa as mesmas Leituras, para escrever do mesmo jeito.
using System;
using System.Reflection;

namespace Pulso
{
    public sealed class Faixas
    {
        static readonly FieldInfo[] campos = typeof(Leituras).GetFields();
        public readonly Leituras Menor = new Leituras(), Maior = new Leituras();

        public void Soma(Leituras l)
        {
            foreach (var c in campos)
            {
                if (c.FieldType != typeof(float)) { object v = c.GetValue(l); c.SetValue(Menor, v); c.SetValue(Maior, v); continue; }
                float x = (float)c.GetValue(l);
                if (float.IsNaN(x)) continue;
                float a = (float)c.GetValue(Menor), b = (float)c.GetValue(Maior);
                if (float.IsNaN(a) || x < a) c.SetValue(Menor, x);
                if (float.IsNaN(b) || x > b) c.SetValue(Maior, x);
            }
        }
    }
}
