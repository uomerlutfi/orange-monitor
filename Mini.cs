using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OrangeMonitor
{
    /// <summary>%APPDATA%\OrangeMonitor\ayar.txt içinde anahtar=değer.</summary>
    public class Ayar
    {
        static readonly string Yol = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OrangeMonitor", "ayar.txt");
        public bool Mini, Hayalet, Liste, Yatay, Ayrinti, Uyar = true, Ses;
        public int PX = int.MinValue, PY; public int[] Kb = new int[2], Lb = new int[2]; // pencere yeri, kart ve liste boyutu (0 = kendiliğinden)
        public int X = int.MinValue, Y, Saydam = 80, Boyut = 13, Yenile = 2;
        public Dictionary<string, bool> Gruplar = new Dictionary<string, bool>(); // listede elle açılan/kapanan gruplar
        public HashSet<string> Gizli = new HashSet<string>();

        public static Ayar Yukle()
        {
            var a = new Ayar();
            try
            {
                foreach (var s in File.ReadAllLines(Yol))
                {
                    int i = s.IndexOf('='); if (i < 0) continue;
                    string k = s.Substring(0, i), v = s.Substring(i + 1); int n;
                    bool sayi = int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
                    if (k == "gizli") a.Gizli = new HashSet<string>(v.Split(',').Where(p => p != ""));
                    if (k == "grup") foreach (var p in v.Split(',').Where(p => p.Length > 2)) a.Gruplar[p.Substring(0, p.Length - 2)] = p.EndsWith("1");
                    if (!sayi) continue;
                    if (k == "uyar") a.Uyar = n == 1; else if (k == "ses") a.Ses = n == 1;
                    else if (k == "mini") a.Mini = n == 1; else if (k == "hayalet") a.Hayalet = n == 1;
                    else if (k == "yenile") a.Yenile = Math.Max(1, Math.Min(10, n)); else if (k == "px") a.PX = n; else if (k == "py") a.PY = n;
                    else if (k == "kw") a.Kb[0] = n; else if (k == "kh") a.Kb[1] = n; else if (k == "lw") a.Lb[0] = n; else if (k == "lh") a.Lb[1] = n;
                    else if (k == "liste") a.Liste = n == 1; else if (k == "yatay") a.Yatay = n == 1;
                    else if (k == "ayrinti") a.Ayrinti = n == 1; else if (k == "x") a.X = n; else if (k == "y") a.Y = n;
                    else if (k == "saydam") a.Saydam = Math.Max(30, Math.Min(100, n));
                    else if (k == "boyut") a.Boyut = Math.Max(10, Math.Min(24, n));
                }
            }
            catch (Exception) { } // ilk açılış ya da okunamayan dosya: varsayılanlar
            return a;
        }
        public void Kaydet()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Yol));
                Func<int, string> n = v => v.ToString(CultureInfo.InvariantCulture);
                string gecici = Yol + ".yeni"; // yarım yazılmış dosya ayarları silmesin
                File.WriteAllLines(gecici, new[] { "mini=" + (Mini ? 1 : 0), "hayalet=" + (Hayalet ? 1 : 0), "x=" + n(X), "y=" + n(Y),
                    "saydam=" + n(Saydam), "boyut=" + n(Boyut), "gizli=" + string.Join(",", Gizli),
                    "uyar=" + (Uyar ? 1 : 0), "ses=" + (Ses ? 1 : 0),
                    "yenile=" + n(Yenile), "px=" + n(PX), "py=" + n(PY), "kw=" + n(Kb[0]), "kh=" + n(Kb[1]), "lw=" + n(Lb[0]), "lh=" + n(Lb[1]),
                    "liste=" + (Liste ? 1 : 0), "yatay=" + (Yatay ? 1 : 0), "ayrinti=" + (Ayrinti ? 1 : 0),
                    "grup=" + string.Join(",", Gruplar.Select(p => p.Key + ":" + (p.Value ? 1 : 0))) });
                if (File.Exists(Yol)) File.Replace(gecici, Yol, null); else File.Move(gecici, Yol);
            }
            catch (Exception e) { Gunluk.Yaz("Ayarlar kaydedilemedi", e); }
        }
    }

    /// <summary>Her şeyin üstünde duran küçük liste. Hayalet modda tıklamalar içinden geçer.</summary>
    public class Mini : Form
    {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr ust, int x, int y, int w, int b, uint f);

        readonly Ayar ayar;
        readonly float o;
        List<MiniSatir> satirlar = new List<MiniSatir>();
        Font f, fk, fi;
        Point tutma; bool tutuyor; string sonIz; int sayac;
        HashSet<string> alarm = new HashSet<string>(); int yanma; // yanma: kalan yanıp sönme adımı
        readonly System.Windows.Forms.Timer yanip = new System.Windows.Forms.Timer { Interval = 500 }; // yalnız uyarı başlayınca çalışır

        public Mini(Ayar a, float olcek, ContextMenuStrip menu)
        {
            ayar = a; o = olcek;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            Text = "Orange Monitor Mini"; BackColor = Color.FromArgb(16, 18, 22); DoubleBuffered = true;
            ContextMenuStrip = menu; Cursor = Cursors.SizeAll;
            yanip.Tick += (s, e) => { if (--yanma <= 0) yanip.Stop(); Invalidate(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += EkranDegisti;
            Uygula();
            if (ayar.X == int.MinValue)
            {
                var r = Screen.PrimaryScreen.WorkingArea;
                ayar.X = r.Right - Width - P(16); ayar.Y = r.Top + P(16);
            }
            Location = new Point(ayar.X, ayar.Y); EkranaSigdir();
        }

        protected override bool ShowWithoutActivation { get { return true; } } // oyundan odak çalma
        protected override CreateParams CreateParams
        {
            get
            {
                var c = base.CreateParams;
                c.ExStyle |= 0x8 | 0x80;                                          // TOPMOST, TOOLWINDOW (Alt+Tab'da görünmez)
                if (ayar != null && ayar.Hayalet) c.ExStyle |= 0x20 | 0x08000000; // TRANSPARENT (tıklama geçer), NOACTIVATE
                return c;
            }
        }

        int P(double x) { return (int)Math.Round(x * o); }

        /// <summary>Ayar değişince çağrılır.</summary>
        public void Uygula()
        {
            foreach (var e in new[] { f, fk, fi }) if (e != null) e.Dispose();
            f = new Font("Segoe UI", ayar.Boyut * o, FontStyle.Regular, GraphicsUnit.Pixel);
            fk = new Font("Segoe UI", ayar.Boyut * o, FontStyle.Bold, GraphicsUnit.Pixel);
            fi = new Font("Segoe UI", 11 * o, FontStyle.Regular, GraphicsUnit.Pixel);
            // tam 1.0 verilirse katmanlı pencere kapanır ve tıklama geçişi bozulur
            Opacity = Math.Min(0.99, ayar.Saydam / 100.0);
            if (IsHandleCreated) UpdateStyles();
            Boyutla(); Invalidate();
        }

        int SatirBoy { get { return (int)(ayar.Boyut * o * 1.65); } }
        const string Ipucu = "Sürükleyip yerleştir.\nKilitle: Ctrl+Shift+F10\nAyarlar: sağ tık";

        const string IpucuYatay = "Sürükle  ·  Kilitle: Ctrl+Shift+F10  ·  Ayarlar: sağ tık";
        const TextFormatFlags Duz = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
        // yatay düzende sütunlar sabit genişlikte: sayı değiştikçe şerit titremesin
        int AdEn(MiniSatir s) { return TextRenderer.MeasureText(s.Ad, f, Size.Empty, Duz).Width + P(6); }
        int SicEn { get { return TextRenderer.MeasureText("100°", fk, Size.Empty, Duz).Width + P(6); } }
        int KulEn { get { return TextRenderer.MeasureText("%100", f, Size.Empty, Duz).Width; } }
        int HucreEn(MiniSatir s) { return AdEn(s) + (s.Sicaklik != "" ? SicEn : 0) + (s.Kullanim != "" ? KulEn : 0) + P(14); }

        void Boyutla()
        {
            if (ayar.Yatay)
            {
                int w = P(8) + (satirlar.Count == 0 ? P(90) : satirlar.Sum(s => HucreEn(s))), h = SatirBoy + P(8);
                if (!ayar.Hayalet) { w = Math.Max(w, TextRenderer.MeasureText(IpucuYatay, fi, Size.Empty, Duz).Width + P(20)); h += P(22); }
                if (Size != new Size(w, h)) { Size = new Size(w, h); EkranaSigdir(); }
                return;
            }
            int en = (int)(ayar.Boyut * o * 15), boy = Math.Max(1, satirlar.Count) * SatirBoy + P(12);
            if (!ayar.Hayalet) { en = Math.Max(en, P(170)); boy += P(54); }
            if (Size != new Size(en, boy)) { Size = new Size(en, boy); EkranaSigdir(); }
        }
        void EkranDegisti(object s, EventArgs e) { try { BeginInvoke((Action)EkranaSigdir); } catch (InvalidOperationException) { } } // oyun çözünürlük değiştirdi
        protected override void Dispose(bool d)
        {
            if (d) { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= EkranDegisti; yanip.Dispose(); foreach (var x in new[] { f, fk, fi }) if (x != null) x.Dispose(); }
            base.Dispose(d);
        }
        void EkranaSigdir()
        {
            var r = Screen.FromPoint(new Point(ayar.X, ayar.Y)).Bounds;
            Location = new Point(Math.Max(r.Left, Math.Min(ayar.X, r.Right - Width)), Math.Max(r.Top, Math.Min(ayar.Y, r.Bottom - Height)));
        }

        /// <summary>uyarilar: kırmızı gösterilecek satır adları; gizli satır da uyarı verirse görünür.</summary>
        public void Guncelle(List<MiniSatir> hepsi, HashSet<string> uyarilar)
        {
            var yeni = hepsi.Where(s => uyarilar.Contains(s.Ad) || !ayar.Gizli.Contains(s.Anahtar)).ToList();
            if (uyarilar.Any(a => !alarm.Contains(a))) { yanma = 20; yanip.Start(); } // 10 sn yanıp söner, sonra sabit kırmızı kalır
            alarm = new HashSet<string>(uyarilar);
            string iz = string.Join("|", yeni.Select(s => s.Ad + s.Sicaklik + s.Kullanim + s.Seviye + alarm.Contains(s.Ad)));
            if (iz != sonIz) { sonIz = iz; satirlar = yeni; Boyutla(); Invalidate(); } // değişmeyen ekranı yeniden çizme
            if (sayac++ % 5 != 0) return;
            // sonradan açılan "hep üstte" pencerelerin altında kalmasın; odak almaz
            try { SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); } catch (Exception) { }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && !ayar.Hayalet) { tutuyor = true; tutma = e.Location; }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (tutuyor) Location = new Point(Left + e.X - tutma.X, Top + e.Y - tutma.Y);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!tutuyor) return;
            tutuyor = false; ayar.X = Left; ayar.Y = Top; EkranaSigdir(); ayar.X = Left; ayar.Y = Top; ayar.Kaydet();
        }

        /// <summary>Uyarı veren satırın kırmızı zemini. Zemin çizildiyse true: yazılar beyaz olur.</summary>
        bool AlarmZemin(Graphics g, MiniSatir s, Rectangle r)
        {
            if (!alarm.Contains(s.Ad) || (yanip.Enabled && yanma % 2 == 1)) return false;
            using (var b = new SolidBrush(Color.FromArgb(200, 40, 34))) g.FillRectangle(b, r);
            return true;
        }

        void YatayCiz(Graphics g)
        {
            int x = P(10), y = P(4);
            if (satirlar.Count == 0) TextRenderer.DrawText(g, "Okunuyor…", f, new Rectangle(x, y, Width, SatirBoy), Pencere.Soluk, Duz);
            foreach (var s in satirlar)
            {
                bool al = AlarmZemin(g, s, new Rectangle(x - P(5), 0, HucreEn(s) - P(4), SatirBoy + P(8)));
                int x2 = x; TextRenderer.DrawText(g, s.Ad, f, new Rectangle(x2, y, AdEn(s), SatirBoy), al ? Color.White : Pencere.Soluk, Duz); x2 += AdEn(s);
                if (s.Sicaklik != "") { TextRenderer.DrawText(g, s.Sicaklik, fk, new Rectangle(x2, y, SicEn, SatirBoy), al ? Color.White : Pencere.Renk(s.Seviye), Duz); x2 += SicEn; }
                if (s.Kullanim != "") TextRenderer.DrawText(g, s.Kullanim, f, new Rectangle(x2, y, KulEn + P(4), SatirBoy), Pencere.Yazi, Duz);
                x += HucreEn(s);
            }
            if (ayar.Hayalet) return;
            TextRenderer.DrawText(g, IpucuYatay, fi, new Rectangle(P(10), y + SatirBoy, Width, P(20)), Pencere.Soluk, Duz);
            using (var p = new Pen(Pencere.Turuncu, P(1))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (ayar.Yatay) { YatayCiz(e.Graphics); return; }
            var g = e.Graphics; int y = P(6), sol = P(10), gen = Width - P(20);
            var b = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            if (satirlar.Count == 0)
                TextRenderer.DrawText(g, "Okunuyor…", f, new Rectangle(sol, y, gen, SatirBoy), Pencere.Soluk, b);
            foreach (var s in satirlar)
            {
                bool al = AlarmZemin(g, s, new Rectangle(0, y, Width, SatirBoy));
                TextRenderer.DrawText(g, s.Ad, f, new Rectangle(sol, y, gen * 38 / 100, SatirBoy), al ? Color.White : Pencere.Soluk, b);
                TextRenderer.DrawText(g, s.Sicaklik, fk, new Rectangle(sol + gen * 38 / 100, y, gen * 30 / 100, SatirBoy), al ? Color.White : Pencere.Renk(s.Seviye), b | TextFormatFlags.Right);
                TextRenderer.DrawText(g, s.Kullanim, f, new Rectangle(sol + gen * 68 / 100, y, gen - gen * 68 / 100, SatirBoy), Pencere.Yazi, b | TextFormatFlags.Right);
                y += SatirBoy;
            }
            if (ayar.Hayalet) return;
            if (satirlar.Count == 0) y += SatirBoy;
            TextRenderer.DrawText(g, Ipucu, fi, new Rectangle(sol, y + P(4), gen, P(52)), Pencere.Soluk, TextFormatFlags.NoPadding);
            using (var p = new Pen(Pencere.Turuncu, P(1))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }
}
