// Shy Boost - leitura de desempenho em tempo real (CPU, RAM, GPU, disco, temperaturas e processos)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace OtimizadorJogos
{
    public class ProcInfo { public int Pid; public string Nome; public double Cpu; public long RamMB; }

    public static class Metrics
    {
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength; public uint dwMemoryLoad; public ulong ullTotalPhys; public ulong ullAvailPhys;
            public ulong ullTotalPageFile; public ulong ullAvailPageFile; public ulong ullTotalVirtual; public ulong ullAvailVirtual; public ulong ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

        public const int Points = 60;
        public static double Cpu, Ram, Gpu = -1, Disk = -1, CpuTemp = -1, GpuTemp = -1;
        public static long RamUsedMB, RamTotalMB, VramUsedMB, VramTotalMB;
        public static string GpuName = "";
        static readonly double[] hCpu = new double[Points], hRam = new double[Points], hGpu = new double[Points], hDisk = new double[Points];
        static readonly object lk = new object();
        static Timer timer;
        static long lIdle, lKernel, lUser;
        static int tick;
        static string smi;

        public static void Start()
        {
            if (timer != null) return;
            foreach (var p in new[] { Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"),
                                      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe") })
                if (File.Exists(p)) { smi = p; break; }
            timer = new Timer(_ => Sample(), null, 0, 1500);
        }

        public static double[] History(string which)
        {
            lock (lk)
            {
                var src = which == "cpu" ? hCpu : which == "ram" ? hRam : which == "gpu" ? hGpu : hDisk;
                return (double[])src.Clone();
            }
        }

        static void Push(double[] h, double v)
        {
            Array.Copy(h, 1, h, 0, h.Length - 1);
            h[h.Length - 1] = v;
        }

        static void Sample()
        {
            try
            {
                tick++;
                // CPU
                long idle, kernel, user;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    long di = idle - lIdle, dk = kernel - lKernel, du = user - lUser;
                    if (lKernel != 0 && dk + du > 0) Cpu = Math.Max(0, Math.Min(100, 100.0 * (dk + du - di) / (dk + du)));
                    lIdle = idle; lKernel = kernel; lUser = user;
                }
                // RAM
                var m = new MEMORYSTATUSEX(); m.dwLength = (uint)Marshal.SizeOf(m);
                if (GlobalMemoryStatusEx(ref m))
                {
                    Ram = m.dwMemoryLoad;
                    RamTotalMB = (long)(m.ullTotalPhys / 1048576);
                    RamUsedMB = (long)((m.ullTotalPhys - m.ullAvailPhys) / 1048576);
                }
                // GPU (NVIDIA pelo nvidia-smi; outras pelo contador do Windows)
                if (smi != null) ReadSmi();
                else if (tick % 2 == 1) ReadGpuWmi();
                // Disco
                if (tick % 2 == 1)
                {
                    var d = Util.Wmi("SELECT PercentDiskTime FROM Win32_PerfFormattedData_PerfDisk_PhysicalDisk WHERE Name='_Total'");
                    if (d.Count > 0) Disk = Math.Min(100, Util.L(d[0], "PercentDiskTime"));
                }
                // Temperatura do processador (nem todo notebook informa)
                if (tick % 5 == 1) ReadCpuTemp();

                lock (lk)
                {
                    Push(hCpu, Cpu); Push(hRam, Ram); Push(hGpu, Math.Max(0, Gpu)); Push(hDisk, Math.Max(0, Disk));
                }
            }
            catch { }
        }

        static void ReadSmi()
        {
            try
            {
                string o = Sys.RunOut(smi, "--query-gpu=utilization.gpu,temperature.gpu,memory.used,memory.total,name --format=csv,noheader,nounits", 4000);
                var line = o.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (line == null) return;
                var p = line.Split(',').Select(x => x.Trim()).ToArray();
                double v;
                if (p.Length >= 5)
                {
                    if (double.TryParse(p[0], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) Gpu = v;
                    if (double.TryParse(p[1], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) GpuTemp = v;
                    if (double.TryParse(p[2], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) VramUsedMB = (long)v;
                    if (double.TryParse(p[3], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) VramTotalMB = (long)v;
                    GpuName = p[4];
                }
            }
            catch { }
        }

        static void ReadGpuWmi()
        {
            try
            {
                var l = Util.Wmi("SELECT Name, UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine");
                if (l.Count == 0) return;
                double sum = l.Where(o => Util.S(o, "Name").Contains("engtype_3D")).Sum(o => (double)Util.L(o, "UtilizationPercentage"));
                Gpu = Math.Min(100, sum);
            }
            catch { }
        }

        static void ReadCpuTemp()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
                {
                    double best = -1;
                    foreach (ManagementObject o in s.Get())
                    {
                        double c = Convert.ToDouble(o["CurrentTemperature"]) / 10.0 - 273.15;
                        if (c > 15 && c < 115 && c > best) best = c;
                    }
                    CpuTemp = best;
                }
            }
            catch { CpuTemp = -1; }
        }

        // ---------- processos (uso de CPU calculado entre uma leitura e outra)
        static Dictionary<int, TimeSpan> lastCpu = new Dictionary<int, TimeSpan>();
        static DateTime lastAt = DateTime.MinValue;

        public static List<ProcInfo> Processes()
        {
            var now = DateTime.UtcNow;
            double secs = lastAt == DateTime.MinValue ? 0 : (now - lastAt).TotalSeconds;
            var cur = new Dictionary<int, TimeSpan>();
            var list = new List<ProcInfo>();
            int cores = Environment.ProcessorCount;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == 0 || p.Id == 4) continue;
                    var t = p.TotalProcessorTime;
                    cur[p.Id] = t;
                    double cpu = 0;
                    TimeSpan prev;
                    if (secs > 0 && lastCpu.TryGetValue(p.Id, out prev)) cpu = Math.Max(0, (t - prev).TotalSeconds / secs / cores * 100);
                    list.Add(new ProcInfo { Pid = p.Id, Nome = p.ProcessName, Cpu = cpu, RamMB = p.WorkingSet64 / 1048576 });
                }
                catch { }
                finally { p.Dispose(); }
            }
            lastCpu = cur; lastAt = now;
            return list;
        }
    }
}
