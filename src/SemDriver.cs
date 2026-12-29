// O que o próprio Windows entrega sem driver nenhum e sem administrador: consumo do processador
// (medidor de energia), zona térmica quando ela é de verdade, disco e rede.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Pulso
{
    // A zona térmica de muitos computadores de mesa devolve um número parado, que não mede nada.
    // Só vale depois de ela ter variado e enquanto estiver numa faixa possível.
    public sealed class ZonaTermica
    {
        float primeira = float.NaN;
        bool variou;

        public float Aceita(float c)
        {
            if (float.IsNaN(c) || c < 25 || c > 110) return float.NaN;
            if (float.IsNaN(primeira)) primeira = c;
            else if (Math.Abs(c - primeira) >= 0.9f) variou = true;
            return variou ? c : float.NaN;
        }
    }

    sealed class SemDriver
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string nome, uint acesso, uint compartilha, IntPtr seguranca, uint modo, uint atributos, IntPtr molde);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint codigo, byte[] entra, int nEntra, byte[] sai, int nSai, out int lidos, IntPtr sobreposto);

        readonly Contadores contadores;
        readonly IntPtr energia, zonas, parado, le, grava, desce, sobe;
        readonly ZonaTermica zona = new ZonaTermica();
        float discoTemp = float.NaN;
        int vezes;

        public SemDriver(Contadores contadores)
        {
            this.contadores = contadores;
            energia = contadores.Novo(@"\Energy Meter(*)\Power");
            zonas = contadores.Novo(@"\Thermal Zone Information(*)\High Precision Temperature");
            parado = contadores.Novo(@"\PhysicalDisk(*)\% Idle Time");
            le = contadores.Novo(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
            grava = contadores.Novo(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
            desce = contadores.Novo(@"\Network Interface(*)\Bytes Received/sec");
            sobe = contadores.Novo(@"\Network Interface(*)\Bytes Sent/sec");
        }

        // Chamada depois da coleta dos contadores e depois do HWiNFO: só preenche o que ficou vazio.
        public void Completa(Leituras l)
        {
            if (float.IsNaN(l.CpuWatts))
            {
                double mw = 0;
                contadores.Varios(energia, (nome, v) => { if (nome.EndsWith("_PKG", StringComparison.OrdinalIgnoreCase)) mw += v; });
                if (mw > 0 && mw < 1000000) { l.CpuWatts = (float)(mw / 1000.0); l.FonteCpuWatts = "Windows"; }
            }

            double maior = 0;
            contadores.Varios(zonas, (nome, v) => maior = Math.Max(maior, v / 10.0 - 273.15));
            float t = zona.Aceita((float)maior);
            if (float.IsNaN(l.CpuTemp) && !float.IsNaN(t)) { l.CpuTemp = t; l.FonteCpuTemp = "zona térmica"; }

            double ocupado = -1; // o disco mais ocupado, como no Gerenciador de Tarefas
            contadores.Varios(parado, (nome, v) => { if (nome != "_Total") ocupado = Math.Max(ocupado, 100 - v); });
            if (ocupado >= 0) l.DiscoUso = (float)Math.Max(0, Math.Min(100, ocupado));
            float r = contadores.Um(le), g = contadores.Um(grava);
            if (!float.IsNaN(r)) l.DiscoLe = r / 1048576f;
            if (!float.IsNaN(g)) l.DiscoGrava = g / 1048576f;

            // a placa que mais trafega (somar contaria duas vezes o que passa por VPN)
            double d = -1, s = -1;
            contadores.Varios(desce, (nome, v) => d = Math.Max(d, v));
            contadores.Varios(sobe, (nome, v) => s = Math.Max(s, v));
            if (d >= 0) l.RedeDesce = (float)(d * 8 / 1000000.0);
            if (s >= 0) l.RedeSobe = (float)(s * 8 / 1000000.0);

            if (vezes++ % 10 == 0) discoTemp = TemperaturaDoDisco();
            l.DiscoTemp = discoTemp;
        }

        // O mais quente entre os discos que informam (Windows 10 em diante; abre sem pedir acesso).
        static float TemperaturaDoDisco()
        {
            float maior = float.NaN;
            var pergunta = new byte[12];
            BitConverter.GetBytes(52).CopyTo(pergunta, 0); // StorageDeviceTemperatureProperty
            var resposta = new byte[512];
            for (int n = 0; n < 8; n++)
            {
                using (var h = CreateFileW(@"\\.\PhysicalDrive" + n, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    int lidos;
                    if (h.IsInvalid || !DeviceIoControl(h, 0x2D1400, pergunta, pergunta.Length, resposta, resposta.Length, out lidos, IntPtr.Zero)) continue;
                    if (lidos < 28 || BitConverter.ToInt16(resposta, 12) < 1) continue;
                    short c = BitConverter.ToInt16(resposta, 26);
                    if (c > 0 && c < 120 && (float.IsNaN(maior) || c > maior)) maior = c;
                }
            }
            return maior;
        }
    }
}
