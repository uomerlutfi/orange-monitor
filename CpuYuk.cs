using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OrangeMonitor
{
    /// <summary>
    /// CPU kullanımı, Windows'un "% Processor Utility" sayacından (Görev Yöneticisi'nin ölçüsü).
    /// Süreye dayalı ölçümler (LibreHardwareMonitor'ün değeri ve "% Processor Time") Windows 11'de oyun gibi
    /// kısa ve sık işlerde kullanımı çok düşük gösterebiliyor: gerçek bir bilgisayarda CS2 açıkken %2 görüldü.
    /// </summary>
    public class CpuYuk
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string kaynak, IntPtr veri, out IntPtr sorgu);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr sorgu, string yol, IntPtr veri, out IntPtr sayac);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr sorgu);
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr sayac, uint bicim, IntPtr tur, out Deger deger);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr sorgu);

        [StructLayout(LayoutKind.Explicit, Size = 16)]
        struct Deger { [FieldOffset(0)] public uint Durum; [FieldOffset(8)] public double Sayi; }

        [DllImport("kernel32.dll")] static extern bool QueryIdleProcessorCycleTime(ref uint boy, [Out] ulong[] cevrim);
        [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr islem, out ulong cevrim);

        IntPtr sorgu, toplam, sure;
        readonly List<IntPtr> is_ = new List<IntPtr>(); // iş parçacığı başına sayaç
        int tur;

        public bool Var { get; private set; }
        /// <summary>İki örnek alınmadan yüzde hesaplanamaz; o ana kadar false.</summary>
        public bool Hazir { get { return Var && tur >= 2 && Toplam != null; } }
        public double? Toplam { get; private set; }
        public double? Sure { get; private set; }   // "% Processor Time", yalnız rapor için
        public double? Cevrim { get; private set; } // boşta çevrim sayısından, yalnız rapor için
        double bosOnce; long anOnce;
        public double?[] Is { get; private set; }

        public CpuYuk()
        {
            Is = new double?[0];
            try
            {
                if (PdhOpenQueryW(null, IntPtr.Zero, out sorgu) != 0) return;
                const string kok = "\\Processor Information(";
                if (PdhAddEnglishCounterW(sorgu, kok + "_Total)\\% Processor Time", IntPtr.Zero, out sure) != 0) { Kapat(); return; }
                string olcu = "% Processor Utility";
                if (PdhAddEnglishCounterW(sorgu, kok + "_Total)\\" + olcu, IntPtr.Zero, out toplam) != 0) { toplam = sure; olcu = "% Processor Time"; } // Windows 7
                for (int i = 0; i < Environment.ProcessorCount; i++)
                {
                    IntPtr s;
                    if (PdhAddEnglishCounterW(sorgu, kok + "0," + i + ")\\" + olcu, IntPtr.Zero, out s) != 0) break;
                    is_.Add(s);
                }
                Is = new double?[is_.Count];
                Var = true;
            }
            catch (Exception e) { Gunluk.Yaz("Windows CPU sayacı açılamadı, kütüphanenin değeri kullanılacak", e); }
        }

        static double? Al(IntPtr s)
        {
            Deger d;
            if (s == IntPtr.Zero || PdhGetFormattedCounterValue(s, 0x200, IntPtr.Zero, out d) != 0 || d.Durum > 1) return null; // 0x200: double
            return double.IsNaN(d.Sayi) ? (double?)null : Math.Max(0, Math.Min(100, d.Sayi));
        }

        public void Oku()
        {
            if (!Var) return;
            Toplam = null;
            if (PdhCollectQueryData(sorgu) != 0) return;
            if (++tur < 2) return;
            Toplam = Al(toplam); Sure = Al(sure); CevrimOlc();
            for (int i = 0; i < is_.Count; i++) Is[i] = Al(is_[i]);
        }

        /// <summary>İşlemcinin sayaç hızı, Hz (çevrim sayıları turbo hızından bağımsız olarak bu hızda artar).</summary>
        static readonly double hz = HzBul();
        static double HzBul()
        {
            try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) return Convert.ToDouble(k.GetValue("~MHz")) * 1e6; }
            catch (Exception) { return 0; }
        }

        void CevrimOlc()
        {
            try
            {
                int n = Environment.ProcessorCount; var b = new ulong[n]; uint boy = (uint)(n * 8);
                if (hz <= 0 || !QueryIdleProcessorCycleTime(ref boy, b)) return;
                double bos = 0; foreach (var x in b) bos += x;
                long an = System.Diagnostics.Stopwatch.GetTimestamp(); double sn = (an - anOnce) / (double)System.Diagnostics.Stopwatch.Frequency;
                if (anOnce != 0 && sn > 0) Cevrim = Math.Max(0, Math.Min(100, 100 * (1 - (bos - bosOnce) / (hz * sn * n))));
                bosOnce = bos; anOnce = an;
            }
            catch (Exception) { }
        }

        /// <summary>Bu programın harcadığı işlemci süresi, saniye. Windows'un süre ölçümü kısa işleri kaçırdığı için çevrimden hesaplanır.</summary>
        public static double ProgramSn(System.Diagnostics.Process p)
        {
            try { ulong c; if (hz > 0 && QueryProcessCycleTime(p.Handle, out c)) return c / hz; } catch (Exception) { }
            p.Refresh(); return p.TotalProcessorTime.TotalSeconds;
        }

        public void Kapat()
        {
            Var = false;
            if (sorgu != IntPtr.Zero) { try { PdhCloseQuery(sorgu); } catch (Exception) { } sorgu = IntPtr.Zero; }
        }
    }
}
