using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Campeonatos.TesteCarga;

// Números de uma etapa do teste (zerados a cada etapa)
internal sealed class Medidas
{
    public long Tentativas;      // pessoas que tentaram abrir uma tela
    public long Sucessos;        // telas que abriram e ficaram ao vivo
    public long Falhas;          // telas que não abriram
    public long Quedas;          // telas que estavam ao vivo e caíram sozinhas
    public long Lotes;           // atualizações de tela recebidas
    public long Bytes;           // bytes dessas atualizações
    public long Pontos;          // pontos marcados pelos juízes virtuais

    public readonly ConcurrentQueue<double> TempoPagina = new();   // abrir a página (ms)
    public readonly ConcurrentQueue<double> TempoCircuito = new(); // página pronta até ficar ao vivo (ms)
    public readonly ConcurrentQueue<double> TempoBanco = new();    // consulta do placar no banco (ms)
    public readonly ConcurrentQueue<double> TempoPonto = new();    // juiz marcar um ponto (ms)

    public readonly ConcurrentQueue<double> Ativos = new();
    public readonly ConcurrentQueue<double> CpuTotal = new();
    public readonly ConcurrentQueue<double> CpuSistema = new();
    public readonly ConcurrentQueue<double> CpuSql = new();
    public readonly ConcurrentQueue<double> CpuTunel = new();
    public readonly ConcurrentQueue<double> CpuTeste = new();
    public readonly ConcurrentQueue<double> RamSistema = new();
    public readonly ConcurrentQueue<double> RamSql = new();
    public readonly ConcurrentQueue<double> RamLivre = new();

    public readonly Stopwatch Relogio = Stopwatch.StartNew();

    public static double Pct(IEnumerable<double> valores, double p)
    {
        var a = valores.ToArray();
        if (a.Length == 0)
            return double.NaN;
        Array.Sort(a);
        var i = (int)Math.Ceiling(p / 100.0 * a.Length) - 1;
        return a[Math.Clamp(i, 0, a.Length - 1)];
    }

    public static double Media(IEnumerable<double> valores)
    {
        var a = valores.Where(v => !double.IsNaN(v)).ToArray();
        return a.Length == 0 ? double.NaN : a.Average();
    }

    public static double Maximo(IEnumerable<double> valores)
    {
        var a = valores.Where(v => !double.IsNaN(v)).ToArray();
        return a.Length == 0 ? double.NaN : a.Max();
    }
}

// Lê CPU e memória do PC e dos processos do sistema (só funciona rodando no mesmo PC)
internal sealed class MonitorSistema
{
    private readonly Dictionary<string, (TimeSpan Cpu, long Quando)> _anterior = new();
    private long _ociosoAnt, _kernelAnt, _usuarioAnt;
    private bool _primeiraLeitura = true;

    public record Amostra(double CpuTotal, double CpuSistema, double CpuSql, double CpuTunel, double CpuTeste,
                          double RamSistemaMB, double RamSqlMB, double RamLivreMB);

    public Amostra Ler()
    {
        var cpuTotal = LerCpuTotal();
        var (cpuSistema, ramSistema) = LerProcesso("Campeonatos.web");
        var (cpuSql, ramSql) = LerProcesso("sqlservr");
        var (cpuTunel, _) = LerProcesso("cloudflared");
        var (cpuTeste, _) = LerProcesso(Process.GetCurrentProcess().ProcessName);
        return new Amostra(cpuTotal, cpuSistema, cpuSql, cpuTunel, cpuTeste, ramSistema, ramSql, LerRamLivreMB());
    }

    private (double Cpu, double RamMB) LerProcesso(string nome)
    {
        try
        {
            var processos = Process.GetProcessesByName(nome);
            if (processos.Length == 0)
                return (double.NaN, double.NaN);

            var cpu = TimeSpan.Zero;
            long ram = 0;
            foreach (var p in processos)
            {
                using (p)
                {
                    cpu += p.TotalProcessorTime;
                    ram += p.WorkingSet64;
                }
            }

            var agora = Stopwatch.GetTimestamp();
            double porcento = double.NaN;
            if (_anterior.TryGetValue(nome, out var ant))
            {
                var parede = Stopwatch.GetElapsedTime(ant.Quando, agora).TotalMilliseconds;
                if (parede > 0)
                    porcento = (cpu - ant.Cpu).TotalMilliseconds / (parede * Environment.ProcessorCount) * 100;
            }
            _anterior[nome] = (cpu, agora);
            return (Math.Max(0, porcento), ram / 1024.0 / 1024.0);
        }
        catch
        {
            // Sem permissão para ler o processo (rode o teste como administrador)
            return (double.NaN, double.NaN);
        }
    }

    private double LerCpuTotal()
    {
        if (!OperatingSystem.IsWindows() || !GetSystemTimes(out var ocioso, out var kernel, out var usuario))
            return double.NaN;

        double resultado = double.NaN;
        if (!_primeiraLeitura)
        {
            var dOcioso = ocioso - _ociosoAnt;
            var dTotal = (kernel - _kernelAnt) + (usuario - _usuarioAnt); // kernel já inclui o ocioso
            if (dTotal > 0)
                resultado = (1.0 - (double)dOcioso / dTotal) * 100;
        }
        _primeiraLeitura = false;
        _ociosoAnt = ocioso;
        _kernelAnt = kernel;
        _usuarioAnt = usuario;
        return resultado;
    }

    private static double LerRamLivreMB()
    {
        if (!OperatingSystem.IsWindows())
            return double.NaN;
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref status) ? status.ullAvailPhys / 1024.0 / 1024.0 : double.NaN;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long ocioso, out long kernel, out long usuario);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
}
