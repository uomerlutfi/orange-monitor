using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LibreHardwareMonitor.Hardware;

namespace OrangeMonitor
{
    /// <summary>Sensörleri LibreHardwareMonitorLib ile okur. Yalnız okur, fan vb. ayarlamaz.</summary>
    public class LhmKaynak : IKaynak
    {
        Computer pc; // null: kapalı, ilk okumada açılır

        public bool SurucuVar { get { return LibreHardwareMonitor.PawnIo.PawnIo.IsInstalled; } }

        static string Tur(HardwareType t)
        {
            switch (t)
            {
                case HardwareType.Cpu: return "cpu";
                case HardwareType.GpuNvidia: case HardwareType.GpuAmd: case HardwareType.GpuIntel: return "gpu";
                case HardwareType.Memory: return "ram";
                case HardwareType.Motherboard: case HardwareType.SuperIO: case HardwareType.EmbeddedController: return "anakart";
                case HardwareType.Storage: return "disk";
                default: return "diger";
            }
        }

        // Her donanım kendi hızında okunur. hafif = program arka planda (oyun oynanıyor olabilir).
        readonly Stopwatch saat = Stopwatch.StartNew();
        readonly Dictionary<IHardware, long> son = new Dictionary<IHardware, long>();
        readonly Dictionary<IHardware, double> sure = new Dictionary<IHardware, double>(); // ortalama okuma süresi, ms
        static readonly Dictionary<SensorType, string> turAd = Enum.GetValues(typeof(SensorType)).Cast<SensorType>().Distinct().ToDictionary(x => x, x => x.ToString());
        readonly HashSet<IHardware> bozuk = new HashSet<IHardware>(); // son okuması başarısız: eski değeri gösterilmez
        bool asilGpuVar;

        /// <summary>Tür aralığı ile yük sınırının büyüğü: hiçbir cihaz arka planda zamanın %1'inden fazlasını yiyemez.</summary>
        int Aralik(IHardware h, bool hafif)
        {
            double ms; sure.TryGetValue(h, out ms);
            return Math.Max(TurAralik(h, hafif), (int)Math.Min(60000, ms * (hafif ? 100 : 30)));
        }
        int TurAralik(IHardware h, bool hafif)
        {
            switch (h.HardwareType)
            {
                case HardwareType.Storage: return hafif ? 60000 : 10000;       // yavaş değişir, sorgusu pahalı
                case HardwareType.Motherboard: case HardwareType.SuperIO: case HardwareType.EmbeddedController: return hafif ? 10000 : 2000;
                case HardwareType.Memory: return h.Identifier.ToString() == "/ram" ? 0 : hafif ? 15000 : 5000; // modül sıcaklığı yavaş hattan okunur
                case HardwareType.GpuAmd: case HardwareType.GpuIntel: return hafif && asilGpuVar ? 30000 : 0;  // işlemcinin içindeki kart
                default: return 0;
            }
        }

        void Topla(IHardware h, List<Olcum> s, bool hafif)
        {
            long simdi = saat.ElapsedMilliseconds, once;
            if (!son.TryGetValue(h, out once) || simdi - once >= Aralik(h, hafif))
            {
                bool ilk = !son.ContainsKey(h);
                son[h] = simdi;
                try { h.Update(); bozuk.Remove(h); }
                catch (Exception e) { Gunluk.Yaz("Okunamadı: " + h.Name, e); bozuk.Add(h); } // tek bozuk cihaz diğerlerini durdurmasın
                double gecen = saat.Elapsed.TotalMilliseconds - simdi, ort;
                if (!ilk) sure[h] = sure.TryGetValue(h, out ort) ? (ort * 3 + gecen) / 4 : gecen; // ilk okuma hazırlık içerir, sayılmaz
                foreach (var x in h.Sensors) if (x.ValuesTimeWindow != TimeSpan.Zero) x.ValuesTimeWindow = TimeSpan.Zero; // kütüphane 24 saatlik geçmiş biriktirmesin
            }
            if (!bozuk.Contains(h)) foreach (var x in h.Sensors)
                if (x.Value.HasValue && !float.IsNaN(x.Value.Value) && !float.IsInfinity(x.Value.Value))
                    s.Add(new Olcum { Tur = turAd[x.SensorType], Ad = x.Name, Deger = x.Value.Value });
            foreach (var a in h.SubHardware) Topla(a, s, hafif);
        }

        public List<Donanim> Oku(bool hafif)
        {
            if (pc == null)
            {
                var yeni = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = true, IsStorageEnabled = true };
                yeni.Open(); pc = yeni;
            }
            var liste = pc.Hardware;
            asilGpuVar = liste.Any(h => h.HardwareType == HardwareType.GpuNvidia);
            var sonuc = new List<Donanim>();
            foreach (var h in liste)
            {
                string id = h.Identifier.ToString(), t = Tur(h.HardwareType);
                if (id == "/vram") continue; // Windows sanal bellek
                Donanim d = null;
                if (t == "ram") { id = "ram"; d = sonuc.FirstOrDefault(x => x.Id == "ram"); }
                if (d == null) sonuc.Add(d = new Donanim { Id = id, Tur = t, Ad = t == "ram" ? "Sistem belleği" : h.Name });
                Topla(h, d.S, hafif);
            }
            return sonuc;
        }

        public string Rapor() { return pc == null ? "Sensörler henüz açılmadı." : pc.GetReport(); }
        public void Kapat() { var p = pc; pc = null; son.Clear(); sure.Clear(); bozuk.Clear(); if (p != null) p.Close(); }
        /// <summary>Uykudan dönüşte ya da art arda hatada cihazları baştan tanır (sonraki okumada açılır).</summary>
        public void YenidenAc() { Kapat(); }
    }
}
