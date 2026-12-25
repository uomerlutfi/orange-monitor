using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace OrangeMonitor
{
    /// <summary>Hata günlüğü: %APPDATA%\OrangeMonitor\gunluk.txt. Aynı hata 10 dakikada bir yazılır, dosya büyümez.</summary>
    public static class Gunluk
    {
        public static readonly string Klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OrangeMonitor");
        static readonly Dictionary<string, DateTime> son = new Dictionary<string, DateTime>();

        public static void Yaz(string ne, Exception e)
        {
            try
            {
                lock (son)
                {
                    string iz = ne + (e == null ? "" : e.GetType().Name + e.Message); DateTime t;
                    if (son.TryGetValue(iz, out t) && (DateTime.UtcNow - t).TotalMinutes < 10) return;
                    if (son.Count > 100) son.Clear();
                    son[iz] = DateTime.UtcNow;
                    Directory.CreateDirectory(Klasor);
                    string yol = Path.Combine(Klasor, "gunluk.txt");
                    if (File.Exists(yol) && new FileInfo(yol).Length > 200000) File.Delete(yol);
                    File.AppendAllText(yol, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ne + (e == null ? "" : "\r\n" + e) + "\r\n");
                }
            }
            catch (Exception) { } // günlük yazılamıyorsa programı durdurma
        }
    }

    /// <summary>Kırmızı sınırda birkaç saniye kalan sensörü bulur. Anlık sıçramalar uyarı vermez.</summary>
    public class Uyari
    {
        public const int Bekle = 5000, Sogu = 10000; // ms: kırmızıda kalma süresi / uyarının sönmesi için geçen süre
        readonly Dictionary<string, long> ilk = new Dictionary<string, long>(), sonSicak = new Dictionary<string, long>();
        public readonly HashSet<string> Etkin = new HashSet<string>();

        /// <summary>Yeni başlayan uyarıları döndürür.</summary>
        public List<MiniSatir> Bak(List<MiniSatir> satirlar, long simdi)
        {
            var yeni = new List<MiniSatir>();
            foreach (var s in satirlar)
            {
                if (s.Seviye == 2)
                {
                    if (!ilk.ContainsKey(s.Ad)) ilk[s.Ad] = simdi;
                    sonSicak[s.Ad] = simdi;
                    if (simdi - ilk[s.Ad] >= Bekle && Etkin.Add(s.Ad)) yeni.Add(s);
                }
                else
                {
                    long t;
                    if (!Etkin.Contains(s.Ad)) ilk.Remove(s.Ad);
                    else if (!sonSicak.TryGetValue(s.Ad, out t) || simdi - t >= Sogu) { Etkin.Remove(s.Ad); ilk.Remove(s.Ad); }
                }
            }
            // sensör listeden düştüyse uyarısı da sönsün
            foreach (var ad in sonSicak.Keys.Where(a => simdi - sonSicak[a] >= Sogu && !satirlar.Any(s => s.Ad == a)).ToList())
            { Etkin.Remove(ad); ilk.Remove(ad); sonSicak.Remove(ad); }
            return yeni;
        }
        public void Temizle() { ilk.Clear(); sonSicak.Clear(); Etkin.Clear(); }
    }

    /// <summary>Windows ile başlama. Görev Zamanlayıcı kullanılır: program yönetici izni istediği için normal başlangıç klasöründe her açılışta sorardı.</summary>
    public static class Baslangic
    {
        const string Gorev = "Orange Monitor";

        /// <summary>Yalnız Program Files altındaki kopya için açılır: herkesin değiştirebildiği bir dosyayı yönetici olarak başlatmak güvenli değildir.</summary>
        public static bool Uygun
        {
            get
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return pf != "" && Application.ExecutablePath.StartsWith(pf + "\\", StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>Görevin kendisine bakılır; program silinip kurulunca ayar dosyası yanıltmasın.</summary>
        public static bool Acik { get { return File.Exists(Path.Combine(Environment.SystemDirectory, "Tasks", Gorev)); } }

        public static string Xml(string exe, string kullanici)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + kullanici + "</UserId><Delay>PT15S</Delay></LogonTrigger></Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + kullanici + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>/arka</Arguments></Exec></Actions></Task>";
        }

        public static bool Ayarla(bool ac)
        {
            string dosya = null;
            try
            {
                if (!ac) return Calistir("/delete /tn \"" + Gorev + "\" /f");
                dosya = Path.GetTempFileName();
                string sid; using (var k = WindowsIdentity.GetCurrent()) sid = k.User.Value;
                File.WriteAllText(dosya, Xml(Application.ExecutablePath, sid), Encoding.Unicode);
                return Calistir("/create /tn \"" + Gorev + "\" /xml \"" + dosya + "\" /f");
            }
            catch (Exception e) { Gunluk.Yaz("Windows ile başlatma ayarlanamadı", e); return false; }
            finally { try { if (dosya != null) File.Delete(dosya); } catch (Exception) { } }
        }

        static bool Calistir(string arg)
        {
            string exe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
            using (var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (!p.WaitForExit(10000)) return false;
                if (p.ExitCode != 0) Gunluk.Yaz("schtasks çıkış kodu " + p.ExitCode, null);
                return p.ExitCode == 0;
            }
        }
    }

    /// <summary>Menüler için koyu tema.</summary>
    class KoyuCizer : ToolStripProfessionalRenderer
    {
        class Renkler : ProfessionalColorTable
        {
            static readonly Color Sec = Color.FromArgb(50, 55, 65);
            public override Color ToolStripDropDownBackground { get { return Pencere.KartR; } }
            public override Color ImageMarginGradientBegin { get { return Pencere.KartR; } }
            public override Color ImageMarginGradientMiddle { get { return Pencere.KartR; } }
            public override Color ImageMarginGradientEnd { get { return Pencere.KartR; } }
            public override Color MenuBorder { get { return Pencere.Cizgi; } }
            public override Color MenuItemBorder { get { return Sec; } }
            public override Color MenuItemSelected { get { return Sec; } }
            public override Color MenuItemSelectedGradientBegin { get { return Sec; } }
            public override Color MenuItemSelectedGradientEnd { get { return Sec; } }
            public override Color MenuItemPressedGradientBegin { get { return Sec; } }
            public override Color MenuItemPressedGradientEnd { get { return Sec; } }
            public override Color SeparatorDark { get { return Pencere.Cizgi; } }
            public override Color SeparatorLight { get { return Pencere.Cizgi; } }
        }
        public KoyuCizer() : base(new Renkler()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.Item.Enabled ? Pencere.Yazi : Pencere.Soluk, e.TextFormat);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { using (var b = new SolidBrush(Pencere.KartR)) e.Graphics.FillRectangle(b, e.AffectedBounds); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Pencere.Soluk; base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle; float b = Math.Min(r.Width, r.Height);
            var esk = e.Graphics.SmoothingMode; e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var p = new Pen(Pencere.Turuncu, Math.Max(2f, b / 8)))
                e.Graphics.DrawLines(p, new[] { new PointF(r.X + b * .2f, r.Y + b * .52f), new PointF(r.X + b * .42f, r.Y + b * .74f), new PointF(r.X + b * .82f, r.Y + b * .28f) });
            e.Graphics.SmoothingMode = esk;
        }
    }

    /// <summary>Kaydırılabilen çizim alanı. Kaydırma çubuğu elle çizilir ki koyu temada beyaz kalmasın.</summary>
    class Tuval : Panel
    {
        public int Kay, Icerik; public float Olcek = 1;
        bool cekiyor; int cekY, cekKay;
        public Tuval() { DoubleBuffered = true; ResizeRedraw = true; }
        int EnCok { get { return Math.Max(0, Icerik - ClientSize.Height); } }

        /// <summary>İçerik boyu değişince çağrılır. Konum düzeltildiyse true.</summary>
        public bool Ayarla(int icerik)
        {
            Icerik = icerik; int k = Math.Max(0, Math.Min(EnCok, Kay));
            if (k == Kay) return false;
            Kay = k; return true;
        }
        Rectangle Tutamak()
        {
            int H = ClientSize.Height; if (EnCok == 0) return Rectangle.Empty;
            int h = Math.Max((int)(30 * Olcek), (int)((long)H * H / Icerik)), en = (int)(5 * Olcek);
            return new Rectangle(ClientSize.Width - en - 2, (int)((long)(H - h) * Kay / EnCok), en, h);
        }
        public void CubukCiz(Graphics g)
        {
            var r = Tutamak(); if (r.IsEmpty) return;
            using (var b = new SolidBrush(cekiyor ? Pencere.Turuncu : Color.FromArgb(82, 89, 102))) g.FillRectangle(b, r);
        }
        void Git(int k) { k = Math.Max(0, Math.Min(EnCok, k)); if (k != Kay) { Kay = k; Invalidate(); } }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Git(Kay - (int)(e.Delta * Olcek / 2)); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var r = Tutamak(); if (e.Button != MouseButtons.Left || r.IsEmpty || e.X < r.X - 3) return;
            if (e.Y < r.Y || e.Y > r.Bottom) Git((int)((long)EnCok * (e.Y - r.Height / 2) / Math.Max(1, ClientSize.Height - r.Height)));
            cekiyor = true; cekY = e.Y; cekKay = Kay; Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (cekiyor) Git(cekKay + (int)((long)EnCok * (e.Y - cekY) / Math.Max(1, ClientSize.Height - Tutamak().Height)));
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (cekiyor) { cekiyor = false; Invalidate(); } }
    }
}
