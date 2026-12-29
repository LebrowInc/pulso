// O catálogo do que o Pulso mede: nome, como escrever, de onde veio e quando acender o alerta.
// O painel no jogo, a tela e os relatórios leem daqui, para nunca discordarem.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Pulso
{
    public enum Alerta { Nenhum, Atencao, Critico }

    public sealed class Medida
    {
        public string Id, Grupo, Nome;
        public Func<Leituras, string> Texto;      // null quando o computador não informa
        public Func<Leituras, string> Fonte;
        public Func<Leituras, Alerta> Alerta;
        public bool Opcional;                     // só vai para o painel do jogo se a pessoa ligar
    }

    public static class Medidas
    {
        public static readonly CultureInfo Br = new CultureInfo("pt-BR");
        public static readonly string[] Grupos = { "CPU", "GPU", "VRAM", "RAM", "DISCO", "REDE", "PLACA" };
        public static readonly List<Medida> Todas = new List<Medida>();

        static bool Tem(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }
        static string F(float v, string formato, string depois) { return Tem(v) ? v.ToString(formato, Br) + depois : null; }
        static Alerta Faixa(float v, float atencao, float critico)
        {
            if (!Tem(v)) return Pulso.Alerta.Nenhum;
            return v >= critico ? Pulso.Alerta.Critico : v >= atencao ? Pulso.Alerta.Atencao : Pulso.Alerta.Nenhum;
        }

        static void Nova(string id, string grupo, string nome, Func<Leituras, string> texto, Func<Leituras, string> fonte, Func<Leituras, Alerta> alerta)
        {
            Todas.Add(new Medida { Id = id, Grupo = grupo, Nome = nome, Texto = texto, Fonte = fonte, Alerta = alerta ?? (l => Pulso.Alerta.Nenhum) });
        }

        // uma casa enquanto é pequeno, nenhuma quando é grande
        static string Vel(float v, string antes, string unidade) { return Tem(v) ? antes + v.ToString(v < 10 ? "0.0" : "0", Br) + " " + unidade : null; }

        static void Extra(string id, string grupo, string nome, Func<Leituras, string> texto, Func<Leituras, Alerta> alerta)
        {
            Nova(id, grupo, nome, texto, l => "Windows", alerta);
            Todas[Todas.Count - 1].Opcional = true;
        }

        static Medidas()
        {
            Func<Leituras, string> win = l => "Windows";
            Func<Leituras, string> sensor = l => "HWiNFO";
            Func<Leituras, string> gpu = l => l.CaminhoGpu;

            Nova("cpu.uso", "CPU", "Uso", l => F(l.CpuUso, "0", "%"), win, null);
            Nova("cpu.clock", "CPU", "Frequência", l => F(l.CpuMhz, "0", " MHz"), win, null);
            Nova("cpu.temp", "CPU", "Temperatura", l => F(l.CpuTemp, "0", "°C"), l => l.FonteCpuTemp, l => Faixa(l.CpuTemp, 80, 90));
            Nova("cpu.watts", "CPU", "Consumo", l => F(l.CpuWatts, "0", " W"), l => l.FonteCpuWatts, null);
            Nova("cpu.volts", "CPU", "Tensão", l => F(l.CpuVolts, "0.00", " V"), sensor, null);
            Nova("cpu.fan", "CPU", "Ventoinha", l => F(l.CpuFan, "0", " rpm"), sensor, null);

            Nova("gpu.uso", "GPU", "Uso", l => F(l.GpuUso, "0", "%"), l => l.FonteUsoGpu, null);
            Nova("gpu.clock", "GPU", "Frequência", l => F(l.GpuMhz, "0", " MHz"), gpu, null);
            Nova("gpu.temp", "GPU", "Temperatura", l => F(l.GpuTemp, "0", "°C"), gpu, l => Faixa(l.GpuTemp, 80, 90));
            Nova("gpu.watts", "GPU", "Consumo do chip", l => F(l.GpuWatts, "0", " W"), gpu, null);
            Nova("gpu.volts", "GPU", "Tensão", l => F(l.GpuVolts, "0.00", " V"), gpu, null);
            Nova("gpu.fan", "GPU", "Ventoinha", l => F(l.GpuFan, "0", " rpm"), gpu, null);
            Nova("gpu.ponto", "GPU", "Junção (ponto mais quente)", l => F(l.GpuPonto, "0", "°C junção"), gpu, l => Faixa(l.GpuPonto, 95, 105));

            Nova("vram.uso", "VRAM", "Memória de vídeo", l => Tem(l.VramMb) ? (l.VramMb / 1024f).ToString("0.0", Br) + " GB" : null,
                win, l => Tem(l.VramTotalMb) ? Faixa(l.VramMb / l.VramTotalMb, 0.90f, 0.97f) : Pulso.Alerta.Nenhum);

            Nova("ram.uso", "RAM", "Memória em uso", l => Tem(l.RamMb) ? (l.RamMb / 1024f).ToString("0.0", Br) + " GB" : null,
                win, l => Faixa(l.RamMb / l.RamTotalMb, 0.85f, 0.95f));
            Nova("ram.clock", "RAM", "Frequência", l => F(l.RamMhz, "0", " MHz"), l => l.PeloHwinfo ? "HWiNFO" : "Windows", null);
            Nova("ram.tempos", "RAM", "Latências", l => l.Tempos, sensor, null);

            Extra("disco.uso", "DISCO", "Uso", l => F(l.DiscoUso, "0", "%"), null);
            Extra("disco.le", "DISCO", "Leitura", l => Vel(l.DiscoLe, "lê ", "MB/s"), null);
            Extra("disco.grava", "DISCO", "Gravação", l => Vel(l.DiscoGrava, "grava ", "MB/s"), null);
            Extra("disco.temp", "DISCO", "Temperatura", l => F(l.DiscoTemp, "0", "°C"), l => Faixa(l.DiscoTemp, 70, 80));
            Extra("rede.desce", "REDE", "Download", l => Vel(l.RedeDesce, "↓ ", "Mbps"), null);
            Extra("rede.sobe", "REDE", "Upload", l => Vel(l.RedeSobe, "↑ ", "Mbps"), null);

            Nova("placa.12v", "PLACA", "Fonte 12 V", l => F(l.Fonte12V, "0.00", " V"), sensor,
                l => Tem(l.Fonte12V) && (l.Fonte12V < 11.4f || l.Fonte12V > 12.6f) ? Pulso.Alerta.Critico : Pulso.Alerta.Nenhum);
        }

        public static Medida Por(string id) { return Todas.Find(m => m.Id == id); }
    }
}
