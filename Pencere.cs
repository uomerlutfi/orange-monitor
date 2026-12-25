using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace OrangeMonitor
{
    public class Pencere : Form
    {
        static Color R(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }
        internal static readonly Color Arka = R(0x14161a), KartR = R(0x1e2127), Cizgi = R(0x323741), Yazi = R(0xeceef1), Soluk = R(0x9aa1ac),
            Yesil = R(0x4cc38a), Sari = R(0xf4c542), Kirmizi = R(0xf2645a), Turuncu = R(0xff8a1f);
        const int Gecmis = 90;

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint degistirici, uint tus);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int ne, ref int deger, int boy);

        readonly Ayar ayar = Ayar.Yukle();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        const int BaslikBoy = 44;
        Size eldeBoy; int icerik; // son çizimde kaplanan yükseklik
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string ad);
        static readonly uint GosterMesaji = GosterMesajiAl();
        public static uint GosterMesajiAl() { try { return RegisterWindowMessage("OrangeMonitor-goster"); } catch (Exception) { return 0; } }
        Mini mini;
        readonly Agac agac = new Agac();
        readonly List<KeyValuePair<Rectangle, KeyValuePair<string, bool>>> tiklama = new List<KeyValuePair<Rectangle, KeyValuePair<string, bool>>>(); // başlık -> (anahtar, açık mı)
        bool cikis, bildirildi;
        readonly IKaynak kaynak;
        readonly Tuval tuval = new Tuval();
        readonly Label durum = new Label();
        readonly NotifyIcon tepsi = new NotifyIcon();
        readonly Dictionary<string, List<double>> gecmis = new Dictionary<string, List<double>>();
        readonly Dictionary<string, double> tepe = new Dictionary<string, double>();
        readonly Dictionary<int, Font> yaziTipi = new Dictionary<int, Font>();
        readonly object kilit = new object(); // sensör kütüphanesine aynı anda tek iş parçacığı girer
        readonly Thread okur;
        volatile bool dur, arkada, uyku, yenidenAc;
        bool arkaBasla, basladi, tus9, tus10; // tus: kısayolu başka program kapmadıysa true
        readonly Uyari uyari = new Uyari();
        readonly Stopwatch saat = Stopwatch.StartNew();
        long sonIyi, uykuBasi, sonSes = -60000, sonBalon = -300000, denemeBitis; // saat üzerinden ms
        readonly System.Windows.Forms.Timer bekci = new System.Windows.Forms.Timer { Interval = 15000 }; // okuma takılırsa eski değeri gösterme
        readonly AutoResetEvent uyandir = new AutoResetEvent(false);
        double okumaMs, yuk = -1; // programın kendi yükü, menüde gösterilir
        List<Kart> kartlar;
        string hata;
        readonly float o;

        /// <param name="arka">Windows ile başladı: pencere açılmaz, yalnız mini liste gelir.</param>
        public Pencere(IKaynak k, bool arka)
        {
            kaynak = k; arkaBasla = arka;
            ToolStripManager.Renderer = new KoyuCizer();
            using (var g = CreateGraphics()) o = Math.Max(1f, g.DpiX / 96f);
            AutoScaleMode = AutoScaleMode.None;
            Text = "Orange Monitor";
            BackColor = Arka; ForeColor = Yazi;
            ClientSize = new Size(ModEn(), P(420));
            MinimumSize = new Size(P(400), P(240));
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var ust = new Panel { Dock = DockStyle.Top, Height = P(BaslikBoy), BackColor = Arka };
            durum.Font = F(14, true); durum.ForeColor = Soluk; durum.Text = "Sensörler taranıyor…";
            durum.Dock = DockStyle.Fill; durum.AutoEllipsis = true; durum.Padding = new Padding(P(14), P(13), 0, 0);
            var sag = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
                                            Width = P(186), Padding = new Padding(0, P(8), 0, 0) };
            var kartD = Dugme("Kart", 54); var listeD = Dugme("Liste", 54); var menuD = Dugme("Menü", 56);
            menuD.Margin = new Padding(P(8), 0, 0, 0);
            Action boya = () => { foreach (var d in new[] { kartD, listeD }) { bool sec = (d == listeD) == ayar.Liste; d.BackColor = sec ? Turuncu : KartR; d.ForeColor = sec ? Arka : Yazi; } };
            Action<bool> mod = l => { if (ayar.Liste == l) return; ayar.Liste = l; ayar.Kaydet(); boya(); ModUygula(); };
            kartD.Click += (s, e) => mod(false); listeD.Click += (s, e) => mod(true);
            menuD.Click += (s, e) => menu.Show(menuD, new Point(0, menuD.Height));
            sag.Controls.Add(kartD); sag.Controls.Add(listeD); sag.Controls.Add(menuD); boya();
            ust.Controls.Add(durum); ust.Controls.Add(sag); // Fill olan önce eklenir
            tuval.ContextMenuStrip = menu;

            tuval.Olcek = o; tuval.Dock = DockStyle.Fill; tuval.BackColor = Arka;
            tuval.Paint += Ciz; tuval.MouseClick += ListeTikla;
            tuval.MouseEnter += (s, e) => { if (ActiveForm == this) tuval.Focus(); };
            Controls.Add(tuval); Controls.Add(ust);

            menu.Items.Add("-"); // boş menüde Opening iptal edilir
            menu.Opening += (s, e) => { MenuKur(); e.Cancel = false; };
            tepsi.Icon = Icon; tepsi.Text = "Orange Monitor"; tepsi.ContextMenuStrip = menu; tepsi.Visible = true;
            tepsi.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Goster(); };
            Resize += (s, e) => { if (WindowState == FormWindowState.Minimized) Hide(); };

            okur = new Thread(Dongu) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            if (arkaBasla) WindowState = FormWindowState.Minimized;
            Shown += (s, e) =>
            {
                if (arkaBasla) { arkada = true; Hide(); } else YerYukle();
                if (arkaBasla || ayar.Mini) MiniAc(true);
                Basla();
            };
            bekci.Tick += (s, e) => { if (!uyku && saat.ElapsedMilliseconds - sonIyi > 90000) SensorSustu(); };
            Microsoft.Win32.SystemEvents.PowerModeChanged += Guc;
            Activated += (s, e) => { if (arkada) { arkada = false; uyandir.Set(); } };
            Deactivate += (s, e) => arkada = true;
            ResizeBegin += (s, e) => eldeBoy = Size;
            ResizeEnd += (s, e) => YerKaydet();
            FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing && !cikis && mini != null)
                {
                    e.Cancel = true; Hide(); // mini liste açıkken X programı kapatmaz
                    if (!bildirildi) tepsi.ShowBalloonTip(4000, "Orange Monitor çalışıyor", "Mini liste açık kaldı. Tamamen kapatmak için bu simgeye sağ tıklayıp Çıkış de.", ToolTipIcon.Info);
                    bildirildi = true; return;
                }
                dur = true; uyandir.Set(); tepsi.Visible = false;
            };
            FormClosed += (s, e) => { Microsoft.Win32.SystemEvents.PowerModeChanged -= Guc; if (Monitor.TryEnter(kilit, 3000)) try { kaynak.Kapat(); } catch (Exception) { } finally { Monitor.Exit(kilit); } };
        }

        void Basla() { if (basladi) return; basladi = true; okur.Start(); bekci.Start(); }

        // ------------------------------------------------- uyku ve takılma
        void Guc(object s, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Suspend) { uykuBasi = saat.ElapsedMilliseconds; uyku = true; }
            else if (e.Mode == Microsoft.Win32.PowerModes.Resume) { sonIyi = saat.ElapsedMilliseconds; yenidenAc = true; uyku = false; uyandir.Set(); }
        }
        void SensorSustu()
        {
            Gunluk.Yaz("Sensörler 90 saniyedir yanıt vermiyor", null);
            durum.Text = "Sensörler yanıt vermiyor"; durum.ForeColor = Kirmizi;
            if (mini != null) mini.Guncelle(new List<MiniSatir>(), new HashSet<string>());
        }

        // ------------------------------------------------- pencere boyutu ve yeri
        int[] ModKayit { get { return ayar.Liste ? ayar.Lb : ayar.Kb; } }
        int ModEn() { return ModKayit[0] > 0 ? ModKayit[0] : P(ayar.Liste ? 450 : 640); }

        /// <summary>Kullanıcı elle boyut vermediyse pencere içeriğe göre açılır, büyümesi sınırlıdır.</summary>
        void ModUygula()
        {
            tuval.Kay = 0;
            if (WindowState != FormWindowState.Normal) { tuval.Invalidate(); return; }
            var a = Screen.FromControl(this).WorkingArea;
            ClientSize = new Size(Math.Min(ModEn(), a.Width - P(20)), ModKayit[1] > 0 ? ModKayit[1] : ClientSize.Height);
            tuval.Refresh(); BoyUydur();
        }
        void BoyUydur()
        {
            if (WindowState != FormWindowState.Normal || !Visible || kartlar == null || ModKayit[1] > 0 || icerik == 0) return;
            var a = Screen.FromControl(this).WorkingArea;
            int h = Math.Min(P(BaslikBoy) + icerik, Math.Min(P(680), a.Height - P(50)));
            if (Math.Abs(ClientSize.Height - h) > 1) ClientSize = new Size(ClientSize.Width, h);
            if (Bottom > a.Bottom) Top = Math.Max(a.Top, a.Bottom - Height);
        }
        void YerYukle()
        {
            if (ModKayit[1] > 0) ClientSize = new Size(ModKayit[0], ModKayit[1]);
            var r = new Rectangle(ayar.PX, ayar.PY, Width, P(40));
            if (ayar.PX != int.MinValue && Screen.AllScreens.Any(s => Rectangle.Intersect(s.WorkingArea, r).Width > P(100)))
                Location = new Point(ayar.PX, ayar.PY);
        }
        void YerKaydet()
        {
            if (WindowState != FormWindowState.Normal) return;
            ayar.PX = Left; ayar.PY = Top;
            if (eldeBoy != Size) { ModKayit[0] = ClientSize.Width; ModKayit[1] = ClientSize.Height; }
            ayar.Kaydet();
        }
        Button Dugme(string ad, int en)
        {
            var d = new Button { Text = ad, Font = F(13), FlatStyle = FlatStyle.Flat, Size = new Size(P(en), P(28)), Margin = new Padding(0),
                                 TabStop = false, BackColor = KartR, ForeColor = Yazi };
            d.FlatAppearance.BorderColor = Cizgi;
            return d;
        }
        int P(double x) { return (int)Math.Round(x * o); }
        Font F(int boy, bool kalin = false)
        {
            int a = kalin ? -boy : boy; Font f;
            if (!yaziTipi.TryGetValue(a, out f))
                yaziTipi[a] = f = new Font("Segoe UI", boy * o, kalin ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }
        void Goster()
        {
            Show(); WindowState = FormWindowState.Normal;
            if (arkaBasla) { arkaBasla = false; YerYukle(); } // gizli başladıysa yer ve boyut ilk açılışta yüklenir
            Activate();
        }

        // ------------------------------------------------- mini liste ve kısayollar
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int bir = 1; if (DwmSetWindowAttribute(Handle, 20, ref bir, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref bir, 4); } catch (Exception) { } // koyu başlık çubuğu
            // Ctrl+Shift (0x6) + F9 / F10. Ctrl+Alt bilerek yok: Türkçe klavyede AltGr ile çakışır
            try { tus9 = RegisterHotKey(Handle, 1, 0x4006, 0x78); tus10 = RegisterHotKey(Handle, 2, 0x4006, 0x79); } catch (Exception) { }
        }
        protected override void OnHandleDestroyed(EventArgs e)
        {
            try { UnregisterHotKey(Handle, 1); UnregisterHotKey(Handle, 2); } catch (Exception) { }
            base.OnHandleDestroyed(e);
        }
        protected override void WndProc(ref Message m)
        {
            if (GosterMesaji != 0 && m.Msg == (int)GosterMesaji) Goster(); // program ikinci kez açıldı
            if (m.Msg == 0x312) { if ((int)m.WParam == 1) MiniAc(mini == null); else HayaletYap(mini == null || !ayar.Hayalet); }
            base.WndProc(ref m);
        }

        void MiniAc(bool ac)
        {
            if (ac && mini == null)
            {
                mini = new Mini(ayar, o, menu);
                if (kartlar != null) mini.Guncelle(Hazirla.MiniListe(kartlar), uyari.Etkin);
                mini.Show();
            }
            else if (!ac && mini != null) { mini.Dispose(); mini = null; } // büyük pencere açılmaz: oyundan odak çalardı
            ayar.Mini = mini != null; ayar.Kaydet();
        }
        void HayaletYap(bool ac) { ayar.Hayalet = ac; if (mini == null) MiniAc(true); AyarUygula(); }
        void AyarUygula()
        {
            ayar.Kaydet();
            if (mini == null) return;
            if (kartlar != null) mini.Guncelle(Hazirla.MiniListe(kartlar), uyari.Etkin);
            mini.Uygula();
        }

        /// <summary>Menü her açılışta güncel durumla kurulur; eskisi alt menüleriyle birlikte bırakılmazsa bellek birikir.</summary>
        void MenuTemizle()
        {
            var eski = menu.Items.Cast<ToolStripItem>().ToList(); menu.Items.Clear();
            Action<ToolStripItem> birak = null;
            birak = i =>
            {
                var m = i as ToolStripMenuItem;
                if (m != null && m.HasDropDownItems)
                {
                    var alt = m.DropDown;
                    foreach (var x in m.DropDownItems.Cast<ToolStripItem>().ToList()) birak(x);
                    i.Dispose(); alt.Dispose();
                }
                else i.Dispose();
            };
            foreach (var i in eski) birak(i);
        }
        void MenuKur()
        {
            MenuTemizle();
            Action<ToolStripItemCollection, string, bool, Action, string> ekle = (yer, ad, secili, is_, kisayol) =>
            {
                var i = new ToolStripMenuItem(ad) { Checked = secili, ShortcutKeyDisplayString = kisayol };
                i.Click += (s, e) => is_(); yer.Add(i);
            };
            if (!Visible) { ekle(menu.Items, "Pencereyi aç", false, Goster, null); menu.Items.Add(new ToolStripSeparator()); }
            ekle(menu.Items, "Mini liste", mini != null, () => MiniAc(mini == null), tus9 ? "Ctrl+Shift+F9" : "kısayol dolu");
            ekle(menu.Items, "Hayalet mod", ayar.Hayalet, () => HayaletYap(!ayar.Hayalet), tus10 ? "Ctrl+Shift+F10" : "kısayol dolu");
            var ma = new ToolStripMenuItem("Mini liste ayarları");
            var duz = new ToolStripMenuItem("Düzen"); var say = new ToolStripMenuItem("Görünürlük"); var boy = new ToolStripMenuItem("Yazı boyutu"); var sat = new ToolStripMenuItem("Satırlar");
            ekle(duz.DropDownItems, "Dikey (alt alta)", !ayar.Yatay, () => { ayar.Yatay = false; AyarUygula(); }, null);
            ekle(duz.DropDownItems, "Yatay (tek şerit)", ayar.Yatay, () => { ayar.Yatay = true; AyarUygula(); }, null);
            foreach (var n in new[] { 40, 60, 80, 100 }) { int v = n; ekle(say.DropDownItems, "%" + v, ayar.Saydam == v, () => { ayar.Saydam = v; AyarUygula(); }, null); }
            foreach (var n in new[] { 11, 13, 16, 20 }) { int v = n; ekle(boy.DropDownItems, v == 11 ? "Küçük" : v == 13 ? "Normal" : v == 16 ? "Büyük" : "Çok büyük", ayar.Boyut == v, () => { ayar.Boyut = v; AyarUygula(); }, null); }
            foreach (var n in Hazirla.MiniAdlar) { string v = n; ekle(sat.DropDownItems, v, !ayar.Gizli.Contains(v), () => { if (!ayar.Gizli.Remove(v)) ayar.Gizli.Add(v); AyarUygula(); }, null); }
            var yen = new ToolStripMenuItem("Arka planda yenileme");
            foreach (var n in new[] { 1, 2, 3, 5 }) { int v = n; ekle(yen.DropDownItems, v + " saniyede bir", ayar.Yenile == v, () => { ayar.Yenile = v; AyarUygula(); }, null); }
            ma.DropDownItems.AddRange(new ToolStripItem[] { duz, say, boy, sat, yen }); menu.Items.Add(ma);
            menu.Items.Add(new ToolStripSeparator());
            ekle(menu.Items, "Tüm sensörleri göster", ayar.Ayrinti, () => { ayar.Ayrinti = !ayar.Ayrinti; ayar.Kaydet(); ModUygula(); }, null);
            ekle(menu.Items, "Min / Max sıfırla", false, () => { agac.Sifirla(); tepe.Clear(); if (kartlar != null) agac.Guncelle(kartlar); tuval.Invalidate(); }, null);
            ekle(menu.Items, "Pencere boyutunu sıfırla", false, () => { ModKayit[0] = ModKayit[1] = 0; ayar.Kaydet(); ModUygula(); }, null);
            menu.Items.Add(new ToolStripSeparator());
            ekle(menu.Items, "Windows ile başlat", Baslangic.Acik, BaslatDegis, null);
            var uy = new ToolStripMenuItem("Sıcaklık uyarısı"); var so = new ToolStripMenuItem("Sorun giderme");
            ekle(uy.DropDownItems, "Çok ısınınca uyar", ayar.Uyar, () => { ayar.Uyar = !ayar.Uyar; uyari.Temizle(); AyarUygula(); }, null);
            ekle(uy.DropDownItems, "Sesli uyarı", ayar.Ses, () => { ayar.Ses = !ayar.Ses; ayar.Kaydet(); }, null);
            ekle(uy.DropDownItems, "Uyarıyı dene", false, UyariDene, null);
            ekle(so.DropDownItems, "Sensör raporu kaydet…", false, RaporKaydet, null);
            ekle(so.DropDownItems, "Hata günlüğü klasörü", false, () => { try { Directory.CreateDirectory(Gunluk.Klasor); Process.Start("explorer.exe", "\"" + Gunluk.Klasor + "\""); } catch (Exception e) { Gunluk.Yaz("Klasör açılamadı", e); } }, null);
            menu.Items.Add(uy); menu.Items.Add(so);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Orange Monitor " + typeof(Pencere).Assembly.GetName().Version.ToString(3)) { Enabled = false });
            if (yuk >= 0) menu.Items.Add(new ToolStripMenuItem("Programın yükü: %" + yuk.ToString("0.0") + " işlemci  ·  okuma " + okumaMs.ToString("0") + " ms") { Enabled = false });
            ekle(menu.Items, "Çıkış", false, () => { cikis = true; Close(); }, null);
        }

        void BaslatDegis()
        {
            bool acik = Baslangic.Acik;
            if (!acik && !Baslangic.Uygun)
            {
                MessageBox.Show(this, "Bunun için programı önce Setup ile kurman gerekiyor.", "Orange Monitor"); return;
            }
            if (!Baslangic.Ayarla(!acik)) MessageBox.Show(this, "Windows ile başlatma ayarı değiştirilemedi. Ayrıntı hata günlüğünde.", "Orange Monitor");
        }

        // ------------------------------------------------- sıcaklık uyarısı
        void UyariDene()
        {
            if (mini == null) MiniAc(true);
            denemeBitis = saat.ElapsedMilliseconds + 8000;
            if (ayar.Ses) System.Media.SystemSounds.Exclamation.Play();
            if (kartlar != null) mini.Guncelle(Hazirla.MiniListe(kartlar), new HashSet<string> { "CPU" });
        }
        void UyariBak(List<MiniSatir> satirlar)
        {
            long t = saat.ElapsedMilliseconds;
            if (ayar.Uyar)
            {
                var yeni = uyari.Bak(satirlar, t);
                if (ayar.Ses && uyari.Etkin.Count > 0 && t - sonSes >= 60000) { sonSes = t; System.Media.SystemSounds.Exclamation.Play(); }
                if (yeni.Count > 0 && mini == null && t - sonBalon >= 300000)
                {
                    sonBalon = t; // mini liste kapalıysa Windows bildirimi
                    tepsi.ShowBalloonTip(5000, "Çok sıcak: " + yeni[0].Ad + " " + yeni[0].Sicaklik + "C", "Havalandırmayı ve fanları kontrol et.", ToolTipIcon.Warning);
                }
            }
            if (mini != null) mini.Guncelle(satirlar, t < denemeBitis ? new HashSet<string>(uyari.Etkin) { "CPU" } : uyari.Etkin);
        }

        void Dongu()
        {
            var islem = Process.GetCurrentProcess(); var sw = new Stopwatch();
            double cpu0 = CpuYuk.ProgramSn(islem); long t0 = Stopwatch.GetTimestamp();
            int hatalar = 0;
            while (!dur)
            {
                if (uyku && saat.ElapsedMilliseconds - uykuBasi < 60000) { uyandir.WaitOne(5000); continue; }
                if (uyku) { sonIyi = saat.ElapsedMilliseconds; uyku = false; yenidenAc = true; } // uyanma haberi gelmediyse
                if (yenidenAc)
                {
                    yenidenAc = false;
                    for (int i = 0; i < 10 && !dur; i++) Thread.Sleep(500); // sürücüler kendine gelsin
                    lock (kilit) { if (dur) return; try { kaynak.YenidenAc(); } catch (Exception e) { Gunluk.Yaz("Sensörler yeniden açılamadı", e); } }
                }
                List<Kart> yeni = null; string h = null; bool hafif = arkada;
                sw.Restart();
                lock (kilit)
                {
                    if (dur) return;
                    try { yeni = Hazirla.Kartlar(kaynak.Oku(hafif)); } catch (Exception e) { h = e.Message; Gunluk.Yaz("Sensör okuma hatası", e); }
                }
                hatalar = h == null ? 0 : hatalar + 1;
                if (hatalar > 0 && hatalar % 5 == 0) yenidenAc = true;
                okumaMs = sw.Elapsed.TotalMilliseconds;
                double sn = (Stopwatch.GetTimestamp() - t0) / (double)Stopwatch.Frequency;
                if (sn >= 10)
                {
                    double c = CpuYuk.ProgramSn(islem);
                    yuk = 100 * (c - cpu0) / sn / Environment.ProcessorCount;
                    cpu0 = c; t0 = Stopwatch.GetTimestamp();
                }
                try { BeginInvoke((Action)(() => Guncelle(yeni, h))); } catch (InvalidOperationException) { return; }
                // pencere önde değilse seyrek oku; öne gelince uyandir bekletmeden yeniler
                uyandir.WaitOne(hatalar > 0 ? Math.Min(30, 1 << Math.Min(hatalar, 5)) * 1000 : hafif ? ayar.Yenile * 1000 : 1000);
            }
        }

        void Guncelle(List<Kart> yeni, string h)
        {
            hata = h;
            if (yeni != null)
            {
                sonIyi = saat.ElapsedMilliseconds; kartlar = yeni; agac.Guncelle(yeni);
                foreach (var k in yeni.Where(k => k.Ana != null))
                {
                    List<double> g;
                    if (!gecmis.TryGetValue(k.Id, out g)) gecmis[k.Id] = g = new List<double>();
                    g.Add(k.Ana.Value); if (g.Count > Gecmis) g.RemoveAt(0);
                    double t; tepe[k.Id] = tepe.TryGetValue(k.Id, out t) ? Math.Max(t, k.Ana.Value) : k.Ana.Value;
                }
                tepsi.Text = "Orange Monitor" + string.Concat(yeni.Where(k => (k.Tur == "cpu" || k.Tur == "gpu") && k.Ana != null)
                    .Take(2).Select(k => "\n" + k.Tur.ToUpperInvariant() + " " + Hazirla.Derece(k.Ana)));
            }
            int sv = 2;
            durum.Text = h == null ? Hazirla.Ozet(yeni, out sv) : "Okuma hatası";
            durum.ForeColor = Renk(sv);
            if (yeni != null) UyariBak(Hazirla.MiniListe(yeni));
            arkada = !Visible || ActiveForm != this;
            if (Visible) { tuval.Refresh(); BoyUydur(); }
        }

        void RaporKaydet()
        {
            using (var d = new SaveFileDialog { FileName = "OrangeMonitor-rapor.txt", Filter = "Metin|*.txt" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { string r; lock (kilit) r = kaynak.Rapor(); File.WriteAllText(d.FileName, r); }
                catch (Exception e) { MessageBox.Show(this, "Rapor kaydedilemedi: " + e.Message, "Orange Monitor"); }
            }
        }

        // ---------------------------------------------------------------- çizim
        internal static Color Renk(int s) { return s == 2 ? Kirmizi : s == 1 ? Sari : s == 0 ? Yesil : s == -1 ? Soluk : Yazi; }

        void Yaz(Graphics g, string t, Font f, Color r, int x, int y, int en, bool sag = false)
        {
            TextRenderer.DrawText(g, t, f, new Rectangle(x, y, Math.Max(1, en), f.Height + P(2)), r,
                (sag ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        void Ciz(object s, PaintEventArgs e)
        {
            var g = e.Graphics;
            int W = tuval.ClientSize.Width, ara = P(10), kay = -tuval.Kay, bas = P(2);
            string not = null;
            if (hata != null) not = "Sensörler okunamadı: " + hata;
            else if (kartlar != null && !kaynak.SurucuVar)
                not = "PawnIO sürücüsü kurulu değil: CPU ve anakart sıcaklığı okunamaz. Kurmak için Orange Monitor kurulumunu yeniden çalıştır.";
            if (not != null)
            {
                var ol = TextRenderer.MeasureText(not, F(13), new Size(W - ara * 4, 9999), TextFormatFlags.WordBreak);
                var kutu = new Rectangle(ara, bas + kay, W - ara * 2, ol.Height + P(20));
                using (var b = new SolidBrush(KartR)) g.FillRectangle(b, kutu);
                using (var p = new Pen(Sari)) g.DrawRectangle(p, kutu);
                kutu.Inflate(-ara, -P(10));
                TextRenderer.DrawText(g, not, F(13), kutu, Yazi, TextFormatFlags.WordBreak);
                bas += ol.Height + P(20) + ara;
            }
            int dip = bas;
            if (kartlar != null && ayar.Liste) dip = ListeCiz(g, ara, bas, kay, W - ara * 2);
            else if (kartlar != null)
            {
                int sutun = Math.Max(1, Math.Min(3, (W - ara) / P(290)));
                int en = (W - ara * (sutun + 1)) / sutun;
                var y = Enumerable.Repeat(bas, sutun).ToArray();
                foreach (var k in ayar.Ayrinti ? kartlar : Hazirla.Sade(kartlar))
                {
                    int i = Array.IndexOf(y, y.Min());
                    y[i] += KartCiz(g, k, ara + i * (en + ara), y[i] + kay, en) + ara;
                }
                dip = y.Max();
            }
            if (ayar.Liste) dip += ara / 2;
            icerik = kartlar == null ? 0 : dip;
            if (tuval.Ayarla(dip)) tuval.Invalidate();
            tuval.CubukCiz(g);
        }

        /// <summary>Tek sütun liste. Sade hâlde işe yarayan değerler; "tüm sensörler"de açılır kapanır başlıklar. Alt kenarı döndürür.</summary>
        int ListeCiz(Graphics g, int x, int y, int kay, int en)
        {
            tiklama.Clear();
            int sb = P(21), vw = Math.Min(P(78), en * 19 / 100), sag = x + en - P(8);
            Font f = F(13), fk = F(13, true);
            Action<string, string, bool> baslik = (ad, alt, sutunlar) =>
            {
                using (var b = new SolidBrush(KartR)) g.FillRectangle(b, x, y + kay, en, P(24));
                using (var b = new SolidBrush(Turuncu)) g.FillRectangle(b, x, y + kay, P(3), P(24));
                int aw = TextRenderer.MeasureText(g, ad, fk, Size.Empty, TextFormatFlags.NoPadding).Width + P(8);
                Hucre(g, ad, fk, Yazi, x + P(10), y + kay, aw, P(24), false);
                Hucre(g, alt, F(12), Soluk, x + P(10) + aw, y + kay, en - aw - P(18) - (sutunlar ? 3 * vw : 0), P(24), false);
                if (sutunlar) for (int n = 0; n < 3; n++) Hucre(g, new[] { "Değer", "Min", "Max" }[n], F(12), Soluk, sag - (3 - n) * vw, y + kay, vw, P(24), true);
                y += P(26);
            };
            if (!ayar.Ayrinti)
            {
                foreach (var bol in agac.Bolumler)
                {
                    baslik(bol.Baslik, bol.Ad, bol == agac.Bolumler[0]); // sütun adları yalnız en üstte
                    foreach (var s in bol.Satirlar)
                    {
                        Hucre(g, s.Ad, f, Yazi, x + P(10), y + kay, en - P(22) - 3 * vw, sb, false);
                        Degerler(g, s, null, f, fk, sag, y + kay, vw, sb);
                        y += sb;
                    }
                    y += P(5);
                }
                return y;
            }
            agac.AcikBelirle(ayar);
            Hucre(g, "Açmak için başlığa tıkla", F(12), Soluk, x + P(4), y + kay, en, sb, false); y += sb;
            foreach (var p in agac.Parcalar)
            {
                tiklama.Add(new KeyValuePair<Rectangle, KeyValuePair<string, bool>>(new Rectangle(x, y + kay, en, P(24)), new KeyValuePair<string, bool>(p.Anahtar, p.Acik)));
                int by = y;
                baslik("     " + Hazirla.KisaAd(p.Ad), "", p.Acik);
                UcgenCiz(g, x + P(10), by + kay + P(12), p.Acik);
                if (!p.Acik)
                {
                    if (p.Ana != null) Hucre(g, Hazirla.Derece(p.Ana), fk, Renk(Hazirla.Seviye(p.Ana, p.Tur)), sag - P(100), by + kay, P(100), P(24), true);
                    y += P(3); continue;
                }
                foreach (var gr in p.Gruplar)
                {
                    tiklama.Add(new KeyValuePair<Rectangle, KeyValuePair<string, bool>>(new Rectangle(x, y + kay, en, sb), new KeyValuePair<string, bool>(gr.Anahtar, gr.Acik)));
                    UcgenCiz(g, x + P(12), y + kay + sb / 2, gr.Acik);
                    Hucre(g, gr.Acik ? gr.Ad : gr.Ad + " (" + gr.Satirlar.Count + ")", fk, Turuncu, x + P(26), y + kay, en - P(34) - (gr.Acik ? 0 : 3 * vw), sb, false);
                    if (!gr.Acik && gr.Ozet != null) Degerler(g, gr.Ozet, p.Tur, f, fk, sag, y + kay, vw, sb);
                    y += sb;
                    if (gr.Acik) foreach (var s in gr.Satirlar)
                    {
                        Hucre(g, s.Ad, f, Yazi, x + P(26), y + kay, en - P(38) - 3 * vw, sb, false);
                        Degerler(g, s, p.Tur, f, fk, sag, y + kay, vw, sb);
                        y += sb;
                    }
                }
                y += P(5);
            }
            return y;
        }

        void Hucre(Graphics g, string t, Font f, Color r, int x, int y, int en, int boy, bool sag)
        {
            TextRenderer.DrawText(g, t, f, new Rectangle(x, y, Math.Max(1, en), boy), r, (sag ? TextFormatFlags.Right : TextFormatFlags.EndEllipsis) |
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        void Degerler(Graphics g, AgacSatir s, string tur, Font f, Font fk, int sag, int y, int vw, int boy)
        {
            bool sic = s.O.Tur == "Temperature";
            string t = s.Esik ?? tur; if (s.Esik == null) t = tur == "gpu" && (s.Ad.Contains("Memory") || s.Ad.Contains("Hot Spot")) ? "vram" : tur;
            Hucre(g, Agac.Bicim(s.O, s.O.Deger), sic ? fk : f, sic ? Renk(Hazirla.Seviye(s.O.Deger, t)) : Yazi, sag - 3 * vw, y, vw, boy, true);
            Hucre(g, Agac.Bicim(s.O, s.Min), f, Soluk, sag - 2 * vw, y, vw, boy, true);
            Hucre(g, Agac.Bicim(s.O, s.Max), f, Soluk, sag - vw, y, vw, boy, true);
        }
        void UcgenCiz(Graphics g, int x, int y, bool acik)
        {
            int a = P(4);
            var n = acik ? new[] { new Point(x, y - a / 2), new Point(x + 2 * a, y - a / 2), new Point(x + a, y + a) }
                         : new[] { new Point(x + a / 2, y - a), new Point(x + a / 2 + a + a / 2, y), new Point(x + a / 2, y + a) };
            using (var b = new SolidBrush(Turuncu)) g.FillPolygon(b, n);
        }
        void ListeTikla(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !ayar.Liste) return;
            foreach (var t in tiklama)
                if (t.Key.Contains(e.Location))
                {
                    ayar.Gruplar[t.Value.Key] = !t.Value.Value; ayar.Kaydet(); tuval.Invalidate(); return;
                }
        }

        int KartCiz(Graphics g, Kart k, int x, int y, int en)
        {
            int ic = P(12), sol = x + ic, gen = en - 2 * ic;
            // sade görünüm: yalnız özet satırlar ve ısınan sensörler
            var satirlar = k.Satirlar.Where(r => ayar.Ayrinti || r.Ozet && r.Seviye >= 0 || r.Seviye > 0).ToList();
            int ust = k.Toplu ? P(34) : P(74), boy = ust + k.Cubuklar.Count * P(34) + satirlar.Count * P(22) + P(6);
            using (var b = new SolidBrush(KartR)) g.FillRectangle(b, x, y, en, boy);
            using (var p = new Pen(Cizgi)) g.DrawRectangle(p, x, y, en, boy);
            int bw = TextRenderer.MeasureText(g, k.Baslik, F(12, true), Size.Empty, TextFormatFlags.NoPadding).Width + P(8);
            Yaz(g, k.Baslik, F(12, true), Yazi, sol, y + P(9), bw);
            if (k.Tur != "ram") Yaz(g, Hazirla.KisaAd(k.Ad), F(12), Soluk, sol + bw, y + P(9), gen - bw);
            if (!k.Toplu)
            {
                var renk = Renk(Hazirla.Seviye(k.Ana, k.Tur)); double t;
                if (k.Buyuk != null) Yaz(g, k.Buyuk, F(30, true), Yazi, sol, y + P(27), P(130));
                else if (k.Ana == null) Yaz(g, "Sıcaklık yok", F(16), Soluk, sol, y + P(38), gen);
                else Yaz(g, Hazirla.Derece(k.Ana), F(30, true), renk, sol, y + P(27), P(130));
                if (k.Buyuk != null) Yaz(g, "sıcaklık sensörü yok", F(12), Soluk, sol + P(130), y + P(45), gen - P(130), true);
                else if (tepe.TryGetValue(k.Id, out t)) Yaz(g, "en yüksek " + Math.Round(t) + "°", F(12), Soluk, sol + P(130), y + P(45), gen - P(130), true);
                List<double> gc;
                if (ayar.Ayrinti && k.Ana != null && gecmis.TryGetValue(k.Id, out gc) && gc.Count > 1)
                {
                    float gx = sol + P(110), gw = gen - P(205), gy = y + P(36), gh = P(26);
                    double lo = gc.Min() - 3, hi = gc.Max() + 3;
                    var n = gc.Select((d, i) => new PointF(gx + gw * (i + Gecmis - gc.Count) / (Gecmis - 1),
                                                           gy + gh * (float)(1 - (d - lo) / (hi - lo)))).ToArray();
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var p = new Pen(renk, 2 * o) { LineJoin = LineJoin.Round }) g.DrawLines(p, n);
                    g.SmoothingMode = SmoothingMode.None;
                }
            }
            int yy = y + ust;
            foreach (var c in k.Cubuklar)
            {
                int sicEn = c.Sicaklik != null ? P(48) : 0, yaziEn = P(k.Toplu ? 70 : 110);
                Yaz(g, c.Ad, F(13), k.Toplu ? Yazi : Soluk, sol, yy, gen - yaziEn - sicEn);
                Yaz(g, c.Yazi, F(13), k.Toplu ? Soluk : Yazi, sol + gen - yaziEn - sicEn, yy, yaziEn, true);
                if (c.Sicaklik != null) Yaz(g, Hazirla.Derece(c.Sicaklik), F(13, true), Renk(Hazirla.Seviye(c.Sicaklik, k.Tur)), sol + gen - sicEn, yy, sicEn, true);
                using (var b = new SolidBrush(Cizgi)) g.FillRectangle(b, sol, yy + P(21), gen, P(4));
                using (var b = new SolidBrush(Turuncu)) g.FillRectangle(b, sol, yy + P(21), (int)(gen * Math.Max(0, Math.Min(100, c.Yuzde)) / 100), P(4));
                yy += P(34);
            }
            foreach (var r in satirlar)
            {
                Yaz(g, r.Ad, F(13), Soluk, sol, yy, gen - P(90));
                Yaz(g, r.Yazi, F(13), Renk(r.Seviye), sol + gen - P(90), yy, P(90), true);
                yy += P(22);
            }
            return boy;
        }
    }
}
