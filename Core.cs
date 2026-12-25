using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OrangeMonitor
{
    public class Olcum { public string Tur, Ad; public double Deger; }
    public class Donanim { public string Id, Tur, Ad; public List<Olcum> S = new List<Olcum>(); }
    public interface IKaynak { List<Donanim> Oku(bool hafif); string Rapor(); bool SurucuVar { get; } void Kapat(); void YenidenAc(); }

    public class Satir { public string Ad, Yazi; public int Seviye; public bool Ozet; }   // seviye: -2 düz, -1 yok, 0 iyi, 1 sıcak, 2 çok sıcak
    public class Cubuk { public string Ad, Yazi; public double Yuzde; public double? Sicaklik; }
    public class Kart
    {
        public string Id, Tur, Baslik, Ad, AnaAd;
        public double? Ana;
        public bool Toplu; // birden çok diski tek kutuda gösterir
        public string Buyuk; // sıcaklık yoksa büyük yazılacak değer
        public List<Satir> Satirlar = new List<Satir>();
        public List<Olcum> Ham;
        public List<Cubuk> Cubuklar = new List<Cubuk>();
    }

    public class MiniSatir { public string Anahtar, Ad, Sicaklik = "", Kullanim = ""; public int Seviye = -1; }

    public static class Hazirla
    {
        static readonly string[] Sira = { "cpu", "gpu", "ram", "anakart", "disk", "diger" };
        static readonly Dictionary<string, string> Baslik = new Dictionary<string, string> {
            {"cpu","İŞLEMCİ"},{"gpu","EKRAN KARTI"},{"ram","RAM"},{"anakart","ANAKART"},{"disk","DİSK"},{"diger","DİĞER"}};
        static readonly Dictionary<string, int[]> Esik = new Dictionary<string, int[]> {
            {"cpu",new[]{80,90}},{"gpu",new[]{78,86}},{"vram",new[]{95,105}},{"anakart",new[]{70,85}},
            {"ram",new[]{55,70}},{"disk",new[]{60,70}},{"diger",new[]{75,90}}};
        // Sıcaklık türünde gelen ama ölçüm değil sınır/fark olan değerler
        static readonly Regex OlcumDegil = new Regex("distance|limit|resolution|warning|critical", RegexOptions.IgnoreCase);

        public static bool Gercek(Olcum o) { return !OlcumDegil.IsMatch(o.Ad) && o.Deger > 0 && o.Deger < 125; }

        public static int Seviye(double? d, string tur)
        {
            if (d == null) return -1;
            return d >= Esik[tur][1] ? 2 : d >= Esik[tur][0] ? 1 : 0;
        }
        public static string Derece(double? d) { return d == null ? "yok" : Math.Round(d.Value) + " °C"; }

        public static double? Sec(IEnumerable<Olcum> s, string tur, params string[] adlar)
        {
            foreach (var ad in adlar)
                foreach (var o in s)
                    if (o.Tur == tur && o.Ad.Equals(ad, StringComparison.OrdinalIgnoreCase)) return o.Deger;
            return null;
        }
        static double? Gb(Donanim h, string ad)
        {
            var d = Sec(h.S, "Data", ad);
            return d ?? Sec(h.S, "SmallData", ad) / 1024;
        }

        public static List<Kart> Kartlar(IEnumerable<Donanim> liste)
        {
            return liste.Select(Yap).Where(k => k != null).OrderBy(k => Array.IndexOf(Sira, k.Tur)).ToList();
        }

        /// <summary>İşlemcinin içindeki ekran kartı, asıl kart varken kalabalık yapmasın.</summary>
        public static List<Kart> GpuAyikla(List<Kart> l)
        {
            var asil = l.Where(k => k.Tur == "gpu" && k.Ana != null && !(ToplamVram(k) < 1)).ToList();
            return asil.Count == 0 ? l : l.Where(k => k.Tur != "gpu" || asil.Contains(k)).ToList();
        }
        static double? ToplamVram(Kart k) { return Sec(k.Ham, "Data", "GPU Memory Total") ?? Sec(k.Ham, "SmallData", "GPU Memory Total") / 1024; }

        /// <summary>Kart görünümü için: gereksiz ekran kartı ayıklanır, diskler tek kutuda toplanır.</summary>
        public static List<Kart> Sade(List<Kart> l)
        {
            var s = GpuAyikla(l).Where(k => k.Tur != "disk").ToList();
            var disk = l.Where(k => k.Tur == "disk").ToList();
            if (disk.Count > 0)
            {
                var t = new Kart { Id = "diskler", Tur = "disk", Baslik = disk.Count > 1 ? "DİSKLER" : "DİSK", Ad = "", Toplu = true };
                foreach (var d in disk)
                    t.Cubuklar.Add(new Cubuk { Ad = d.Ad, Sicaklik = d.Ana, Yuzde = d.Cubuklar.Count > 0 ? d.Cubuklar[0].Yuzde : 0,
                                               Yazi = d.Cubuklar.Count > 0 ? d.Cubuklar[0].Yazi + " dolu" : "" });
                s.Add(t);
            }
            return s;
        }
        public static string KisaAd(string ad)
        {
            return ad.Replace("(TM)", "").Replace("(R)", "").Replace("NVIDIA GeForce", "GeForce").Replace("Gigabyte Technology Co., Ltd.", "Gigabyte").Trim();
        }

        public static readonly string[] MiniAdlar = { "CPU", "GPU", "VRAM", "RAM", "Anakart", "Disk" };

        /// <summary>Mini listenin satırları: ad, sıcaklık, kullanım. Birden çok diskte en sıcağı gösterir.</summary>
        public static List<MiniSatir> MiniListe(List<Kart> kartlar)
        {
            var l = new List<MiniSatir>();
            kartlar = GpuAyikla(kartlar);
            Func<double?, string> der = d => d == null ? "" : Math.Round(d.Value) + "°";
            Func<Kart, string, string> yuzde = (k, ad) => { var c = k.Cubuklar.FirstOrDefault(x => x.Ad == ad); return c == null ? "" : "%" + Math.Round(c.Yuzde); };
            Action<string, string, Kart, string> ekle = (a, ad, k, yuk) =>
                l.Add(new MiniSatir { Anahtar = a, Ad = ad, Sicaklik = der(k.Ana), Seviye = Seviye(k.Ana, k.Tur), Kullanim = yuzde(k, yuk) });
            foreach (var k in kartlar.Where(k => k.Tur == "cpu")) ekle("CPU", "CPU", k, "Kullanım");
            var gpu = kartlar.Where(k => k.Tur == "gpu").ToList();
            for (int i = 0; i < gpu.Count; i++)
            {
                string no = gpu.Count > 1 ? " " + (i + 1) : "";
                ekle("GPU", "GPU" + no, gpu[i], "Kullanım");
                var v = gpu[i].Satirlar[0]; string y = yuzde(gpu[i], "VRAM kullanımı");
                if (v.Seviye >= 0 || y != "")
                    l.Add(new MiniSatir { Anahtar = "VRAM", Ad = "VRAM" + no, Seviye = v.Seviye, Kullanim = y,
                                          Sicaklik = v.Seviye < 0 ? "" : v.Yazi.Replace(" °C", "°") });
            }
            foreach (var k in kartlar.Where(k => k.Tur == "ram")) ekle("RAM", "RAM", k, "RAM kullanımı");
            foreach (var k in kartlar.Where(k => k.Tur == "anakart" && k.Ana != null)) ekle("Anakart", "Anakart", k, "");
            var disk = kartlar.Where(k => k.Tur == "disk" && k.Ana != null).OrderByDescending(k => k.Ana).FirstOrDefault();
            if (disk != null) ekle("Disk", "Disk", disk, "");
            return l;
        }

        /// <summary>Tek cümlelik genel durum; en ciddi uyarı öne geçer.</summary>
        public static string Ozet(List<Kart> liste, out int seviye)
        {
            int en = 0; string yazi = "Sıcaklıklar normal";
            Action<int, string, double?> bak = (s, ad, d) => { if (s > en) { en = s; yazi = (s == 2 ? "Çok sıcak: " : "Isınıyor: ") + ad + " " + Derece(d); } };
            foreach (var k in liste)
            {
                bak(Seviye(k.Ana, k.Tur), k.AnaAd, k.Ana);
                foreach (var r in k.Satirlar.Where(r => r.Seviye > en))
                { en = r.Seviye; yazi = (en == 2 ? "Çok sıcak: " : "Isınıyor: ") + r.Ad + " " + r.Yazi; }
            }
            if (!liste.Any(k => k.Ana != null)) { en = -1; yazi = "Sıcaklık sensörü bulunamadı"; }
            seviye = en; return yazi;
        }

        static Kart Yap(Donanim h)
        {
            var k = new Kart { Ham = h.S, Id = h.Id, Tur = h.Tur, Ad = h.Ad, Baslik = Baslik[h.Tur], AnaAd = "Sıcaklık" };
            var sic = h.S.Where(o => o.Tur == "Temperature" && Gercek(o)).ToList();
            Action<string, double?, string> sicak = (ad, d, t) => k.Satirlar.Add(new Satir { Ad = ad, Yazi = Derece(d), Seviye = Seviye(d, t) });
            Action<string, string> duz = (ad, y) => k.Satirlar.Add(new Satir { Ad = ad, Yazi = y, Seviye = -2 });
            Action<string, double?> yuk = (ad, d) => { if (d != null) k.Cubuklar.Add(new Cubuk { Ad = ad, Yuzde = d.Value, Yazi = "%" + Math.Round(d.Value) }); };
            Action<string, double?, double?> bellek = (ad, dolu, top) => {
                if (dolu != null && top > 0) k.Cubuklar.Add(new Cubuk { Ad = ad, Yuzde = 100 * dolu.Value / top.Value, Yazi = dolu.Value.ToString("0.0") + " / " + top.Value.ToString("0.0") + " GB" }); };
            Action<double?> watt = d => { if (d > 0) duz("Güç", Math.Round(d.Value) + " W"); };
            Action<double?> saat = d => { if (d > 0) duz("Saat hızı", Math.Round(d.Value) + " MHz"); };
            Action fanlar = () => {
                foreach (var o in h.S.Where(o => o.Tur == "Fan" && o.Deger > 0).Take(4))
                    duz(o.Ad.IndexOf("fan", StringComparison.OrdinalIgnoreCase) >= 0 ? o.Ad : o.Ad + " fan", Math.Round(o.Deger) + " RPM"); };

            if (h.Tur == "cpu")
            {
                k.AnaAd = "CPU sıcaklığı";
                k.Ana = Sec(sic, "Temperature", "CPU Package", "Core (Tctl/Tdie)", "Core (Tctl)", "Core (Tdie)", "Core Average")
                        ?? (sic.Count > 0 ? sic.Max(o => o.Deger) : (double?)null);
                var cek = sic.Where(o => Regex.IsMatch(o.Ad, @"core #?\d|ccd\d", RegexOptions.IgnoreCase)).ToList();
                if (cek.Count > 0) { double m = cek.Max(o => o.Deger); sicak("En sıcak çekirdek", m, "cpu"); }
                yuk("Kullanım", Sec(h.S, "Load", "CPU Total"));
                saat(h.S.Where(o => o.Tur == "Clock" && o.Ad.IndexOf("core", StringComparison.OrdinalIgnoreCase) >= 0)
                        .Select(o => (double?)o.Deger).Max());
                watt(Sec(h.S, "Power", "CPU Package", "Package"));
            }
            else if (h.Tur == "gpu")
            {
                k.AnaAd = "GPU sıcaklığı";
                k.Ana = Sec(sic, "Temperature", "GPU Core");
                sicak("VRAM sıcaklığı", Sec(sic, "Temperature", "GPU Memory Junction", "GPU Memory"), "vram");
                k.Satirlar[0].Ozet = true;
                var hot = Sec(sic, "Temperature", "GPU Hot Spot");
                if (hot != null) sicak("Hot spot", hot, "vram");
                yuk("Kullanım", Sec(h.S, "Load", "GPU Core", "D3D 3D"));
                bellek("VRAM kullanımı", Gb(h, "GPU Memory Used"), Gb(h, "GPU Memory Total"));
                saat(Sec(h.S, "Clock", "GPU Core"));
                watt(Sec(h.S, "Power", "GPU Package", "GPU Core"));
                fanlar();
            }
            else if (h.Tur == "ram")
            {
                k.AnaAd = "RAM sıcaklığı";
                if (sic.Count > 0) k.Ana = sic.Max(o => o.Deger);
                if (sic.Count > 1) for (int i = 0; i < sic.Count; i++) sicak("Modül " + (i + 1), sic[i].Deger, "ram");
                double? dolu = Gb(h, "Memory Used"), bos = Gb(h, "Memory Available");
                bellek("RAM kullanımı", dolu, dolu + bos);
                if (k.Ana == null && k.Cubuklar.Count > 0)
                {
                    k.Buyuk = "%" + Math.Round(k.Cubuklar[0].Yuzde); k.AnaAd = "dolu  ·  sıcaklık sensörü yok";
                }
            }
            else
            {
                if (h.Tur == "diger" && sic.Count == 0) return null;
                k.AnaAd = h.Tur == "anakart" ? "Anakart sıcaklığı" : h.Tur == "disk" ? "Disk sıcaklığı" : "Sıcaklık";
                Olcum ana = null;
                foreach (var ad in new[] { "Motherboard", "System", "Mainboard", "Temperature", "Composite Temperature" })
                    if (ana == null) ana = sic.FirstOrDefault(o => o.Ad.Equals(ad, StringComparison.OrdinalIgnoreCase));
                if (ana == null) ana = sic.FirstOrDefault();
                if (ana != null) k.Ana = ana.Deger;
                foreach (var o in sic.Where(o => o != ana).OrderByDescending(o => o.Deger).Take(4)) sicak(o.Ad, o.Deger, h.Tur); // sade kalsın: en sıcak 4
                if (h.Tur == "disk") yuk("Doluluk", Sec(h.S, "Load", "Used Space")); else fanlar();
            }
            return k;
        }
    }
}
