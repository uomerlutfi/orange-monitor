using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OrangeMonitor
{
    public class AgacSatir { public string Ad, Esik; public Olcum O; public double Min, Max; }
    public class SadeBolum { public string Baslik, Ad; public List<AgacSatir> Satirlar = new List<AgacSatir>(); }
    public class AgacGrup
    {
        public string Anahtar, Ad, Tur;
        public List<AgacSatir> Satirlar = new List<AgacSatir>();
        public AgacSatir Ozet;   // grup kapalıyken başlıkta görünen sensör
        public bool Acik;
    }
    public class AgacParca { public string Ad, Tur, Anahtar; public bool Acik; public double? Ana; public List<AgacGrup> Gruplar = new List<AgacGrup>(); }

    /// <summary>Liste görünümünün verisi: tüm sensörler, en düşük ve en yüksek değerleriyle.</summary>
    public class Agac
    {
        static readonly string[,] Turler = {
            {"Temperature","Sıcaklık"},{"Load","Kullanım"},{"Fan","Fan"},{"Power","Güç"},{"Clock","Saat hızı"},{"Data","Bellek"},
            {"SmallData","Bellek"},{"Voltage","Voltaj"},{"Current","Akım"},{"Control","Fan kontrolü"},{"Throughput","Aktarım hızı"},{"Level","Seviye"}};
        readonly Dictionary<string, double[]> uc = new Dictionary<string, double[]>();
        public List<AgacParca> Parcalar = new List<AgacParca>();

        public void Sifirla() { uc.Clear(); }

        public void Guncelle(List<Kart> kartlar)
        {
            var yeni = new List<AgacParca>();
            foreach (var k in kartlar)
            {
                var p = new AgacParca { Ad = k.Ad, Tur = k.Tur, Ana = k.Ana, Anahtar = "p." + Regex.Replace(k.Ad, "[^A-Za-z0-9]", "") };
                var sayac = new Dictionary<string, int>();
                for (int i = 0; i < Turler.GetLength(0); i++)
                {
                    string tur = Turler[i, 0];
                    var g = new AgacGrup { Anahtar = k.Tur + "." + tur, Ad = Turler[i, 1], Tur = tur };
                    foreach (var o in k.Ham.Where(o => o.Tur == tur))
                    {
                        if (tur == "Temperature" && !Hazirla.Gercek(o)) continue;
                        string a = k.Id + "|" + tur + "|" + o.Ad; int n;
                        sayac.TryGetValue(a, out n); sayac[a] = n + 1; if (n > 0) a += "#" + n; // aynı adlı sensörler karışmasın
                        double[] u;
                        if (!uc.TryGetValue(a, out u)) uc[a] = u = new[] { o.Deger, o.Deger };
                        u[0] = Math.Min(u[0], o.Deger); u[1] = Math.Max(u[1], o.Deger);
                        if (tur == "Fan" && k.Tur != "gpu" && u[1] <= 0) continue; // boş fan soketi
                        g.Satirlar.Add(new AgacSatir { Ad = o.Ad, O = o, Min = u[0], Max = u[1] });
                    }
                    if (g.Satirlar.Count == 0) continue;
                    if (tur == "Load") g.Ozet = g.Satirlar.FirstOrDefault(s => s.Ad == "CPU Total" || s.Ad == "GPU Core" || s.Ad == "Used Space");
                    if (g.Ozet == null && (tur == "Temperature" || tur == "Load" || tur == "Clock" || tur == "Fan"))
                        g.Ozet = g.Satirlar.OrderByDescending(s => s.O.Deger).First();
                    if (g.Ozet == null && tur == "Power") g.Ozet = g.Satirlar.FirstOrDefault(s => s.Ad.Contains("Package"));
                    var ayni = p.Gruplar.FirstOrDefault(x => x.Ad == g.Ad); // Data + SmallData tek grup
                    if (ayni != null) ayni.Satirlar.AddRange(g.Satirlar); else p.Gruplar.Add(g);
                }
                if (p.Gruplar.Count > 0) yeni.Add(p);
            }
            Parcalar = yeni;
            SadeKur(kartlar);
        }

        public List<SadeBolum> Bolumler = new List<SadeBolum>();

        void Izle(SadeBolum b, Kart k, string ad, string tur, double? d, string esik)
        {
            if (d == null) return;
            string a = "sade|" + k.Id + "|" + ad; double[] u;
            if (!uc.TryGetValue(a, out u)) uc[a] = u = new[] { d.Value, d.Value };
            u[0] = Math.Min(u[0], d.Value); u[1] = Math.Max(u[1], d.Value);
            b.Satirlar.Add(new AgacSatir { Ad = ad, Esik = esik, O = new Olcum { Tur = tur, Ad = ad, Deger = d.Value }, Min = u[0], Max = u[1] });
        }

        /// <summary>Sade liste: her parçadan yalnız gerçekten bakılan değerler, Türkçe adlarla.</summary>
        void SadeKur(List<Kart> hepsi)
        {
            var l = new List<SadeBolum>(); SadeBolum disk = null;
            foreach (var k in Hazirla.GpuAyikla(hepsi))
            {
                Func<string, string[], double?> bul = (tur, adlar) => Hazirla.Sec(k.Ham.Where(o => tur != "Temperature" || Hazirla.Gercek(o)), tur, adlar);
                Func<string, double?> gb = ad => bul("Data", new[] { ad }) ?? bul("SmallData", new[] { ad }) / 1024;
                if (k.Tur == "disk")
                {
                    if (disk == null) disk = new SadeBolum { Baslik = "Disk sıcaklığı", Ad = "" };
                    Izle(disk, k, k.Ad, "Temperature", k.Ana, "disk"); continue;
                }
                var b = new SadeBolum { Ad = Hazirla.KisaAd(k.Ad) };
                if (k.Tur == "cpu")
                {
                    b.Baslik = "İşlemci";
                    Izle(b, k, "Sıcaklık", "Temperature", k.Ana, "cpu");
                    Izle(b, k, "Kullanım", "Load", bul("Load", new[] { "CPU Total" }), null);
                    Izle(b, k, "Saat hızı", "Clock", k.Ham.Where(o => o.Tur == "Clock" && o.Ad.StartsWith("Core #") || o.Tur == "Clock" && o.Ad.StartsWith("CPU Core #"))
                        .Select(o => (double?)o.Deger).Max(), null);
                    Izle(b, k, "Güç", "Power", bul("Power", new[] { "CPU Package", "Package" }), null);
                }
                else if (k.Tur == "gpu")
                {
                    b.Baslik = "Ekran kartı";
                    Izle(b, k, "Sıcaklık", "Temperature", k.Ana, "gpu");
                    Izle(b, k, "Hot spot", "Temperature", bul("Temperature", new[] { "GPU Hot Spot" }), "vram");
                    Izle(b, k, "VRAM sıcaklığı", "Temperature", bul("Temperature", new[] { "GPU Memory Junction", "GPU Memory" }), "vram");
                    Izle(b, k, "Kullanım", "Load", bul("Load", new[] { "GPU Core", "D3D 3D" }), null);
                    Izle(b, k, "VRAM kullanımı", "Data", gb("GPU Memory Used"), null);
                    Izle(b, k, "Saat hızı", "Clock", bul("Clock", new[] { "GPU Core" }), null);
                    Izle(b, k, "Güç", "Power", bul("Power", new[] { "GPU Package", "GPU Core" }), null);
                    Izle(b, k, "Fan", "Fan", k.Ham.Where(o => o.Tur == "Fan").Select(o => (double?)o.Deger).Max(), null);
                }
                else if (k.Tur == "ram")
                {
                    b.Baslik = "RAM"; b.Ad = "";
                    Izle(b, k, "Sıcaklık", "Temperature", k.Ana, "ram");
                    Izle(b, k, "Kullanım", "Data", gb("Memory Used"), null);
                }
                else
                {
                    b.Baslik = k.Tur == "anakart" ? "Anakart" : "Diğer";
                    Izle(b, k, "Sıcaklık", "Temperature", k.Ana, k.Tur);
                    int n = 0;
                    foreach (var o in k.Ham.Where(o => o.Tur == "Fan" && o.Deger > 0))
                        if (n++ < 4) Izle(b, k, o.Ad.Replace("Fan #", "Fan "), "Fan", o.Deger, null);
                }
                if (b.Satirlar.Count > 0) l.Add(b);
            }
            if (disk != null && disk.Satirlar.Count > 0) l.Add(disk);
            Bolumler = l;
        }

        /// <summary>Kullanıcının seçimi; yoksa parçalar (işlemci hariç) ve uzun gruplar kapalı başlar.</summary>
        public void AcikBelirle(Ayar a)
        {
            foreach (var p in Parcalar) { bool s; p.Acik = a.Gruplar.TryGetValue(p.Anahtar, out s) ? s : p.Tur == "cpu"; }
            foreach (var g in Parcalar.SelectMany(p => p.Gruplar))
            {
                bool s;
                g.Acik = a.Gruplar.TryGetValue(g.Anahtar, out s) ? s : g.Satirlar.Count <= (g.Tur == "Temperature" ? 12 : 8);
            }
        }

        public static string Bicim(Olcum o, double d)
        {
            var c = CultureInfo.GetCultureInfo("tr-TR");
            switch (o.Tur)
            {
                case "Temperature": return d.ToString("0.0", c) + " °C";
                case "Load": case "Control": case "Level": return "%" + d.ToString("0.0", c);
                case "Fan": return d.ToString("0", c) + " RPM";
                case "Power": return d.ToString("0.0", c) + " W";
                case "Clock": return d.ToString("0", c) + " MHz";
                case "Voltage": return d.ToString("0.000", c) + " V";
                case "Current": return d.ToString("0.0", c) + " A";
                case "Data": return d >= 1000 ? (d / 1024).ToString("0.0", c) + " TB" : d.ToString("0.0", c) + " GB";
                case "SmallData": return d >= 1024 ? (d / 1024).ToString("0.0", c) + " GB" : d.ToString("0", c) + " MB";
                default: return d >= 1048576 ? (d / 1048576).ToString("0.0", c) + " MB/s" : (d / 1024).ToString("0", c) + " KB/s";
            }
        }
    }
}
