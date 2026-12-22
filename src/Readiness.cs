using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace MouseModes
{
    public enum ReadinessKind { Monitor, Power, Network, Programs, Driver }

    /// <summary>
    /// Um item da checagem antes de jogar. Ok como no WindowsCheck: true = em ordem, false = pode atrapalhar agora,
    /// null = só uma dica (Wi-Fi, driver antigo), que não vira alerta porque nem todo mundo pode mudar.
    /// </summary>
    public class ReadinessItem : WindowsCheck
    {
        public ReadinessKind Kind;
        /// <summary>O item em poucas palavras, para a linha da tela inicial ("na bateria", "Wi-Fi").</summary>
        public string Short;
    }

    /// <summary>O driver de uma placa de vídeo presente no PC.</summary>
    public class GpuDriver
    {
        public string Name;
        /// <summary>"PCI\VEN_10DE&amp;DEV_2684&amp;...": diz o fabricante.</summary>
        public string HardwareId;
        public DateTime Date;
    }

    /// <summary>Um programa usando muito processador agora (soma dos processos dele).</summary>
    public class HeavyProgram
    {
        public string Name;
        /// <summary>% do processador inteiro, como no Gerenciador de Tarefas.</summary>
        public double Percent;
    }

    /// <summary>O que foi lido do Windows. null num campo = não lido (desligado, sem acesso ou com um jogo aberto).</summary>
    public class ReadinessFacts
    {
        public List<MonitorStatus> Monitors;
        public bool OnBattery;
        /// <summary>0 a 100; -1 = sem bateria.</summary>
        public int BatteryPercent = -1;
        /// <summary>true = Wi-Fi, false = cabo, null = não deu para saber.</summary>
        public bool? Wifi;
        public List<HeavyProgram> Heavy;
        public List<GpuDriver> Drivers;
        public DateTime Now;
    }

    /// <summary>
    /// Checagem antes de jogar: o que pode atrapalhar agora (monitor, energia, rede, programas pesados, driver de vídeo).
    /// Só lê o Windows, sem administrador e sem mandar nada pela rede.
    /// </summary>
    public static class Readiness
    {
        /// <summary>Um programa conta como pesado a partir disto do processador inteiro.</summary>
        internal const double HeavyPercent = 5.0;
        internal const int MaxHeavy = 3;
        /// <summary>Quanto tempo os programas são observados: menos que isso, um pico de um instante pareceria uso constante.</summary>
        internal const int SampleMs = 2000;
        internal const int OldDriverMonths = 12;

        // ---------------- Regras (sem ler o Windows) ----------------

        public static List<ReadinessItem> Evaluate(ReadinessFacts facts)
        {
            var items = new List<ReadinessItem>();
            Add(items, Monitor(facts.Monitors));
            Add(items, Power(facts.OnBattery, facts.BatteryPercent));
            Add(items, Network(facts.Wifi));
            Add(items, Programs(facts.Heavy));
            Add(items, Driver(facts.Drivers, facts.Now));
            return items;
        }

        private static void Add(List<ReadinessItem> items, ReadinessItem item)
        {
            if (item != null) items.Add(item);
        }

        private static ReadinessItem Monitor(List<MonitorStatus> monitors)
        {
            if (monitors == null || monitors.Count == 0) return null;
            var low = monitors.FindAll(m => m.BelowMax);
            var item = new ReadinessItem { Kind = ReadinessKind.Monitor, Name = L.T("Monitor", "Monitor"), Ok = low.Count == 0 };
            if (low.Count == 0)
            {
                var rates = new List<string>();
                foreach (MonitorStatus m in monitors)
                    if (!rates.Contains(m.CurrentHz + " Hz")) rates.Add(m.CurrentHz + " Hz");
                item.State = L.T("Na taxa máxima", "At its max");
                item.Short = string.Join(" / ", rates.ToArray());
                item.Advice = string.Join("  ·  ", monitors.ConvertAll(m => m.Label + ": " + m.CurrentHz + " Hz").ToArray());
                return item;
            }
            item.State = low.Count == 1 ? low[0].CurrentHz + " Hz" : L.T("Abaixo do máximo", "Below max");
            item.Short = low.Count == 1 ? L.T("monitor em ", "monitor at ") + low[0].CurrentHz + " Hz"
                                        : low.Count + L.T(" monitores abaixo do máximo", " monitors below max");
            item.Advice = string.Join("  ·  ", low.ConvertAll(m => m.Label + L.T(" aceita ", " supports ") + m.MaxHz + " Hz").ToArray()) +
                          L.T(": mais fluido e com menos delay.", ": smoother, with less delay.");
            return item;
        }

        private static ReadinessItem Power(bool onBattery, int percent)
        {
            var item = new ReadinessItem { Kind = ReadinessKind.Power, Name = L.T("Energia", "Power"), Ok = !onBattery };
            if (!onBattery)
            {
                item.State = L.T("Na tomada", "Plugged in");
                item.Short = L.T("na tomada", "plugged in");
                item.Advice = L.T("Sem o freio da bateria.", "No battery limits.");
                return item;
            }
            item.State = L.T("Na bateria", "On battery") + (percent >= 0 ? " (" + percent + "%)" : "");
            item.Short = L.T("na bateria", "on battery");
            item.Advice = L.T("Ligue na tomada: na bateria o Windows e a placa de vídeo seguram o desempenho.",
                              "Plug it in: on battery, Windows and the graphics card hold performance back.");
            item.SettingsUri = "ms-settings:powersleep";
            return item;
        }

        private static ReadinessItem Network(bool? wifi)
        {
            if (wifi == null) return null;
            var item = new ReadinessItem { Kind = ReadinessKind.Network, Name = L.T("Rede", "Network"), State = wifi.Value ? "Wi-Fi" : L.T("Cabo", "Cable") };
            item.Ok = wifi.Value ? (bool?)null : true;
            item.Short = wifi.Value ? "Wi-Fi" : L.T("rede no cabo", "wired network");
            item.Advice = wifi.Value
                ? L.T("Com cabo o ping costuma ser mais estável. Sem cabo, fique perto do roteador e use a rede de 5 GHz.",
                      "A cable usually keeps the ping steadier. Without one, stay near the router and use the 5 GHz network.")
                : L.T("É o que deixa o ping mais estável.", "The steadiest option for ping.");
            if (wifi.Value) item.SettingsUri = "ms-settings:network-status";
            return item;
        }

        private static ReadinessItem Programs(List<HeavyProgram> heavy)
        {
            if (heavy == null) return null;
            var item = new ReadinessItem { Kind = ReadinessKind.Programs, Name = L.T("Programas abertos", "Open programs"), Ok = heavy.Count == 0 };
            if (heavy.Count == 0)
            {
                item.State = L.T("Nada pesando", "Nothing heavy");
                item.Short = L.T("nada pesando", "nothing heavy");
                item.Advice = L.T("Nenhum programa usando muito o processador agora.", "No program is using much of the CPU right now.");
                return item;
            }
            item.State = heavy.Count == 1 ? L.T("1 pesando", "1 heavy") : heavy.Count + L.T(" pesando", " heavy");
            item.Short = heavy[0].Name + L.T(" pesando", " is heavy") + (heavy.Count > 1 ? " (+" + (heavy.Count - 1) + ")" : "");
            item.Advice = L.T("Usando o processador agora: ", "Using the CPU now: ") +
                          string.Join(", ", heavy.ConvertAll(h => h.Name + " (" + Math.Round(h.Percent).ToString(CultureInfo.InvariantCulture) + "%)").ToArray()) +
                          L.T(". Feche o que não for usar, ou deixe o Turbo fechar ao jogar.", ". Close what you will not use, or let Turbo close it when gaming.");
            return item;
        }

        private static ReadinessItem Driver(List<GpuDriver> drivers, DateTime now)
        {
            GpuDriver d = GamingDriver(drivers);
            if (d == null) return null;
            int months = Math.Max(0, (now.Year - d.Date.Year) * 12 + now.Month - d.Date.Month - (now.Day < d.Date.Day ? 1 : 0));
            bool old = months >= OldDriverMonths;
            string date = d.Date.ToString("MM/yyyy", CultureInfo.InvariantCulture);
            return new ReadinessItem
            {
                Kind = ReadinessKind.Driver,
                Name = L.T("Driver de vídeo", "Graphics driver"),
                Ok = old ? (bool?)null : true,
                State = date,
                Short = L.T("driver de vídeo de ", "graphics driver from ") + date,
                Advice = old
                    ? d.Name + L.T(": o driver tem " + months + " meses. Procure um mais novo no site do fabricante da placa ou do notebook.",
                                   ": the driver is " + months + " months old. Look for a newer one on the card or laptop maker's website.")
                    : d.Name
            };
        }

        /// <summary>
        /// O driver que vale: o da placa que roda os jogos. Num notebook com vídeo integrado e NVIDIA ou AMD, o integrado
        /// da Intel não conta. Entre as que sobram, o mais antigo. Datas de antes de 2010 são do driver básico do Windows.
        /// </summary>
        internal static GpuDriver GamingDriver(List<GpuDriver> drivers)
        {
            if (drivers == null) return null;
            var known = drivers.FindAll(d => d.Date.Year >= 2010);
            foreach (string vendor in new[] { "VEN_10DE", "VEN_1002" })
            {
                var dedicated = known.FindAll(d => (d.HardwareId ?? "").IndexOf(vendor, StringComparison.OrdinalIgnoreCase) >= 0);
                if (dedicated.Count == 0) continue;
                known = dedicated;
                break;
            }
            GpuDriver oldest = null;
            foreach (GpuDriver d in known)
                if (oldest == null || d.Date < oldest.Date) oldest = d;
            return oldest;
        }

        /// <summary>"8-19-2024" (mês-dia-ano, como o Windows grava no registro).</summary>
        internal static bool TryParseDriverDate(string text, out DateTime date)
        {
            return DateTime.TryParseExact(text ?? "", "M-d-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        /// <summary>Quem usou HeavyPercent ou mais do processador entre duas leituras, somando os processos de mesmo nome.</summary>
        internal static List<HeavyProgram> HeavyPrograms(IList<ProcessSample> before, IList<ProcessSample> after, double seconds, int processors)
        {
            var heavy = new List<HeavyProgram>();
            if (seconds <= 0) return heavy;
            var first = new Dictionary<int, ProcessSample>();
            foreach (ProcessSample s in before) first[s.Pid] = s;
            var ticks = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (ProcessSample s in after)
            {
                ProcessSample b;
                if (!first.TryGetValue(s.Pid, out b) || b.StartTime != s.StartTime) continue; // abriu agora, ou o PID foi reaproveitado
                long sum;
                ticks.TryGetValue(s.Name, out sum);
                ticks[s.Name] = sum + Math.Max(0, s.CpuTicks - b.CpuTicks);
            }
            double available = seconds * TimeSpan.TicksPerSecond * Math.Max(1, processors);
            foreach (KeyValuePair<string, long> pair in ticks)
            {
                double percent = Math.Min(100, pair.Value / available * 100);
                if (percent >= HeavyPercent) heavy.Add(new HeavyProgram { Name = pair.Key, Percent = percent });
            }
            heavy.Sort((a, b) => b.Percent.CompareTo(a.Percent));
            if (heavy.Count > MaxHeavy) heavy.RemoveRange(MaxHeavy, heavy.Count - MaxHeavy);
            return heavy;
        }

        // ---------------- Leitura ----------------

        /// <summary>
        /// Lê tudo, menos os monitores (a tela já lê). Demora SampleMs quando observa os programas: chame fora da thread
        /// da tela. Nunca lança: o que não der para ler fica de fora.
        /// </summary>
        /// <param name="games">Os jogos da lista: não contam como programa pesado.</param>
        /// <param name="watchPrograms">false com um jogo aberto: nada de medir no meio da partida (o Raio-X já mede).</param>
        public static ReadinessFacts Read(IList<string> games, bool watchPrograms)
        {
            var facts = new ReadinessFacts { Now = DateTime.Now, OnBattery = !PowerSource.OnAC, BatteryPercent = PowerSource.BatteryPercent };
            try
            {
                HomeRoute route = NetworkProbe.FindRoute();
                if (route != null) facts.Wifi = route.Wifi;
            }
            catch (Exception ex) { Log.Error(L.T("Checagem: ler a rede", "Check: read the network"), ex); }
            try { facts.Drivers = GpuDrivers.Read(); }
            catch (Exception ex) { Log.Error(L.T("Checagem: ler o driver de vídeo", "Check: read the graphics driver"), ex); }
            if (!watchPrograms) return facts;
            try
            {
                List<ProcessSample> before = MatchRecorder.ReadProcesses(games);
                var watch = Stopwatch.StartNew();
                Thread.Sleep(SampleMs);
                List<ProcessSample> after = MatchRecorder.ReadProcesses(games);
                facts.Heavy = HeavyPrograms(before, after, watch.Elapsed.TotalSeconds, Environment.ProcessorCount);
            }
            catch (Exception ex) { Log.Error(L.T("Checagem: ler os programas", "Check: read the programs"), ex); }
            return facts;
        }
    }

    /// <summary>
    /// As placas de vídeo presentes e a data do driver que cada uma usa. O registro guarda também drivers antigos já
    /// trocados: quem diz qual vale é o Windows (SetupAPI), que aponta a chave em uso de cada placa.
    /// </summary>
    internal static class GpuDrivers
    {
        private const int DIGCF_PRESENT = 0x2;
        private const int SPDRP_HARDWAREID = 0x1, SPDRP_DRIVER = 0x9;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public int cbSize;
            public Guid ClassGuid;
            public int DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "SetupDiGetClassDevsW")]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string enumerator, IntPtr parent, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref SP_DEVINFO_DATA data);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "SetupDiGetDeviceRegistryPropertyW")]
        private static extern bool SetupDiGetDeviceRegistryProperty(IntPtr set, ref SP_DEVINFO_DATA data, int property, out int type, byte[] buffer, int size, out int needed);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        public static List<GpuDriver> Read()
        {
            var found = new List<GpuDriver>();
            var display = new Guid("4d36e968-e325-11ce-bfc1-08002be10318"); // classe "Adaptadores de vídeo"
            IntPtr set = SetupDiGetClassDevs(ref display, "PCI", IntPtr.Zero, DIGCF_PRESENT); // só placas: nada de vídeo virtual ou USB
            if (set == InvalidHandle) return found;
            try
            {
                var data = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
                {
                    string driver = Property(set, ref data, SPDRP_DRIVER); // "{classe}\0001"
                    if (driver == null) continue;
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driver, false))
                    {
                        DateTime date;
                        if (k == null || !Readiness.TryParseDriverDate(k.GetValue("DriverDate") as string, out date)) continue;
                        found.Add(new GpuDriver
                        {
                            Name = k.GetValue("DriverDesc") as string ?? L.T("Placa de vídeo", "Graphics card"),
                            HardwareId = Property(set, ref data, SPDRP_HARDWAREID),
                            Date = date
                        });
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
            return found;
        }

        /// <summary>Uma propriedade de texto da placa (a primeira linha, se forem várias); null se não tem.</summary>
        private static string Property(IntPtr set, ref SP_DEVINFO_DATA data, int property)
        {
            int type, needed;
            var buffer = new byte[4096];
            if (!SetupDiGetDeviceRegistryProperty(set, ref data, property, out type, buffer, buffer.Length, out needed)) return null;
            string text = Encoding.Unicode.GetString(buffer, 0, Math.Min(needed, buffer.Length));
            int end = text.IndexOf('\0');
            if (end >= 0) text = text.Substring(0, end);
            return text.Length == 0 ? null : text;
        }
    }
}
