// Brave'in açık sekmesine, adres çubuğuna ve düğmelerine sayfanın ana renginden ışık alan sıvı cam çizer.
// Pencere tıklamaları geçirir. Ekran renkleri yalnız bellekte işlenir, kaydedilmez ve gönderilmez.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Brave Liquid Glass")]
[assembly: System.Reflection.AssemblyProduct("Brave Liquid Glass")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

// Tıklamaları geçiren, yalnız ışık ekleyen pencere
class Katman : Form {
    public Katman() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Size = new Size(1, 1); }
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); } // görünürlüğü CamSekme yönetir
    protected override CreateParams CreateParams { get {
        var p = base.CreateParams;
        p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8000000; // LAYERED, TRANSPARENT, TOOLWINDOW, NOACTIVATE
        return p;
    } }
}

// Yuvarlak kesim Brave'in görünmez boyutlandırma kenarını da kaldırır: bu görünmez halka onun yerine tutulur
class Tutamak : Form {
    public IntPtr Brave;
    public Tutamak() { Text = "Cam Tutamak"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Opacity = .005; }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x8000000 | 0x80; return c; } } // NOACTIVATE, TOOLWINDOW
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x84) { // WM_NCHITTEST: köşelerde iki yöne, kenarlarda tek yöne boyutlandır
            long l = m.LParam.ToInt64(); int x = (short)(l & 0xFFFF) - Left, y = (short)(l >> 16 & 0xFFFF) - Top, k = 26;
            int yatay = x < k ? 1 : x >= Width - k ? 2 : 0, dikey = y < k ? 3 : y >= Height - k ? 6 : 0;
            m.Result = (IntPtr)(9 + yatay + dikey); return; // HTLEFT 10, HTRIGHT 11, HTTOP 12, ... HTBOTTOMRIGHT 17
        }
        if (m.Msg == 0xA1) { ReleaseCapture(); SetForegroundWindow(Brave); PostMessage(Brave, 0x112, (IntPtr)(0xF000 + m.WParam.ToInt64() - 9), IntPtr.Zero); return; } // SC_SIZE + yön
        base.WndProc(ref m);
    }
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
}

// İndirilen tek dosya kendini kullanıcı klasörüne kurar; yönetici izni gerekmez
static class Kurulum {
    const string KALDIR = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\BraveLiquidGlass";
    static readonly string Yer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\BraveLiquidGlass"), Exe = Path.Combine(Yer, "BraveLG.exe");
    static readonly string Kisayol = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Brave Liquid Glass.lnk");
    public static readonly string Tema = Path.Combine(Yer, "tema-siyah");

    // Kurulu değilse sorar. true: bu süreç artık kapanmalı
    public static bool Sor() {
        if (string.Equals(Application.ExecutablePath, Exe, StringComparison.OrdinalIgnoreCase) || CamSekme.AcilistaMi()) return false; // kurulu ya da elle ayarlanmış kopya
        var c = MessageBox.Show(CamSekme.L("Brave Liquid Glass kurulsun mu?\n\nBrave açılınca arkada kendiliğinden çalışır, görev çubuğunda simgesi olmaz. Ayarlar için Başlat menüsünden Brave Liquid Glass'ı aç. İstediğin zaman Windows Ayarlar > Uygulamalar'dan kaldırabilirsin.\n\nHayır: kurmadan, yalnız bu sefer çalıştır.",
            "Install Brave Liquid Glass?\n\nIt runs in the background whenever Brave is open and shows no taskbar icon. To change settings, open Brave Liquid Glass from the Start menu. You can remove it any time in Windows Settings > Apps.\n\nNo: run it just this once without installing."), "Brave Liquid Glass", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (c == DialogResult.Yes) {
            try { Kur(); } catch (Exception e) { MessageBox.Show(CamSekme.L("Kurulamadı: ", "Could not install: ") + e.Message, "Brave Liquid Glass", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
        return c != DialogResult.No;
    }
    public static void Kur() {
        CalisaniKapat(); Directory.CreateDirectory(Tema);
        if (!string.Equals(Application.ExecutablePath, Exe, StringComparison.OrdinalIgnoreCase)) File.WriteAllBytes(Exe, File.ReadAllBytes(Application.ExecutablePath));
        using (var k = typeof(Kurulum).Assembly.GetManifestResourceStream("tema.json")) using (var h = File.Create(Path.Combine(Tema, "manifest.json"))) k.CopyTo(h);
        CamSekme.AcilisYaz(true, Exe);
        var tip = Type.GetTypeFromProgID("WScript.Shell"); object kabuk = Activator.CreateInstance(tip);
        object kis = tip.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, kabuk, new object[] { Kisayol });
        kis.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, kis, new object[] { Exe }); kis.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, kis, null);
        using (var k = Registry.CurrentUser.CreateSubKey(KALDIR)) {
            k.SetValue("DisplayName", "Brave Liquid Glass"); k.SetValue("DisplayIcon", Exe); k.SetValue("Publisher", "alacran-8"); k.SetValue("DisplayVersion", typeof(Kurulum).Assembly.GetName().Version.ToString(3));
            k.SetValue("UninstallString", "\"" + Exe + "\" --kaldir"); k.SetValue("QuietUninstallString", "\"" + Exe + "\" --kaldir --sessiz"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024));
        }
        Process.Start(Exe);
    }
    public static void Kaldir(bool sessiz) {
        if (!sessiz && MessageBox.Show(CamSekme.L("Brave Liquid Glass kaldırılsın mı?", "Remove Brave Liquid Glass?"), "Brave Liquid Glass", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        CalisaniKapat(); CamSekme.AcilisYaz(false); File.Delete(Kisayol);
        Registry.CurrentUser.DeleteSubKeyTree(KALDIR, false); Registry.CurrentUser.DeleteSubKeyTree(@"Software\BraveLiquidGlass", false);
        // Çalışan dosya kendini silemez: kapanmasını bekleyip klasörü sil
        if (Directory.Exists(Yer)) Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Yer + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }
    // Görev çubuğunda simge yok: program çalışırken yeniden açılınca ayar menüsü çıkar
    public const int AYAR_AC = 0x8001;
    public static void AyarAc() {
        IntPtr h = FindWindow(null, "Brave Liquid Glass"); uint pid; if (h == IntPtr.Zero) return;
        GetWindowThreadProcessId(h, out pid); AllowSetForegroundWindow(pid); PostMessage(h, AYAR_AC, IntPtr.Zero, IntPtr.Zero);
    }
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
    // Düzgün kapanan cam, Brave'in köşelerini geri verir
    static void CalisaniKapat() {
        IntPtr h = FindWindow(null, "Brave Liquid Glass"); uint pid; if (h == IntPtr.Zero) return;
        GetWindowThreadProcessId(h, out pid);
        try { using (var p = Process.GetProcessById((int)pid)) { if (p.Id == Process.GetCurrentProcess().Id) return; PostMessage(h, 16, IntPtr.Zero, IntPtr.Zero); p.WaitForExit(5000); } } catch (ArgumentException) { }
    }
    public static void TemaAc() {
        Clipboard.SetText("brave://extensions"); Process.Start("explorer.exe", "\"" + Yer + "\"");
        MessageBox.Show(CamSekme.L("1. Brave'de adres çubuğuna yapıştır (Ctrl+V) ve Enter'a bas: brave://extensions\n2. Sağ üstten Geliştirici modu'nu aç.\n3. Açılan klasördeki tema-siyah klasörünü o sayfaya sürükle.",
            "1. Paste into Brave's address bar (Ctrl+V) and press Enter: brave://extensions\n2. Turn on Developer mode at the top right.\n3. Drag the tema-siyah folder from the window that opened onto that page."), CamSekme.L("Siyah tema", "Black theme"));
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string sinif, string ad);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
}

class CamSekme : Katman {
    const int PAY = 16, SUTUN = 48, SATIR = 16, TON = 18; // pencere payı, örnekleme ızgarası, renk tonu dilimi
    const string AYAR = @"HKEY_CURRENT_USER\Software\BraveLiquidGlass", ACILIS = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static int yalnizPid; static Point? testFare; // test için: --pid N [x y]

    // Algılayıcı iş parçacığının son ölçümü; sekmeler Brave penceresine göre
    class Durum { public IntPtr Brave; public RectangleF Sekme; public List<RectangleF> Hepsi; public float[] Renk; public float Olcek; public RectangleF[] Cubuk; public float SayfaUst; public bool Yukleniyor, Suruk; public RectangleF Serit; public Color[] Zemin; } // Cubuk: araç çubuğu, adres çubuğu, düğme grupları
    class Yay {
        public float X, V, Hedef;
        public void Otur(float x) { X = Hedef = x; V = 0; }
        public bool Adim(float sert, float sonum, float esik) {
            V += ((Hedef - X) * sert - V * sonum) * .004f; X += V * .004f;
            if (Math.Abs(Hedef - X) + Math.Abs(V) * .02f > esik) return true;
            X = Hedef; V = 0; return false;
        }
    }

    IntPtr brave; Point braveKonum; List<RectangleF> sekmeler = new List<RectangleF>();
    readonly Yay[] cam = { new Yay(), new Yay(), new Yay(), new Yay() }, gezen = { new Yay(), new Yay(), new Yay(), new Yay() }; // x, y, w, h
    readonly Yay gezenGuc = new Yay(), bas = new Yay(), isikX = new Yay(), isikY = new Yay(), isikGuc = new Yay(), iz = new Yay(); // iz: camın geriden gelen kuyruğu
    readonly float[] renk = new float[6], renkHedef = new float[6]; // ana ve ikinci ışık rengi
    float olcek = 1, guc = 1; bool canli, gorunur, uyandir; // uyandir: animasyon biterken gelen yeni hedef kaybolmasın
    Point sonFare; volatile bool bitti; readonly AutoResetEvent dikkat = new AutoResetEvent(false); volatile int dikkatAn; // Brave'de sekme değişti ya da tıklandı: hemen bak, yarım saniye sık bak
    readonly Katman cubuk = new Katman(); string cubukAnahtar; Rectangle cubukYer; float[] cubukBeyaz, cubukRenk, cubukCam, cubukKenar, cubukOrt; readonly Yay cubukGuc = new Yay(), yukGuc = new Yay();
    readonly Katman[] kenar = { new Katman(), new Katman(), new Katman(), new Katman() }; readonly Tutamak tutamak = new Tutamak(); Rectangle kenarYer; string kenarAnahtar; int kose = 18; // pencere köşesi
    readonly HashSet<IntPtr> kesilen = new HashSet<IntPtr>(); // köşesi yuvarlatılan Brave pencereleri
    Color[] zemin; // sekme şeridinin ve araç çubuğunun düz rengi: Brave'in hapın dışında kalan köşeleri bununla örtülür
    RectangleF adresYer; float[] sabitRenk; bool sesAcik = true; volatile float sesHedef; float ses; readonly Stopwatch saat = Stopwatch.StartNew();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly System.Windows.Forms.Timer fareSaati = new System.Windows.Forms.Timer { Interval = 15 };
    WinEventProc olay; IntPtr kanca, onKanca; uint kancaPid;

    [STAThread] static void Main(string[] a) {
        if (a.Length == 2 && a[0] == "--baslangic") { AcilisYaz(a[1] == "ac"); return; }
        if (a.Length >= 2 && a[0] == "--pid") yalnizPid = int.Parse(a[1]);
        if (a.Length == 4) testFare = new Point(int.Parse(a[2]), int.Parse(a[3]));
        SetProcessDpiAwarenessContext((IntPtr)(-4)); Application.EnableVisualStyles();
        if (a.Length > 0 && a[0] == "--kur") { Kurulum.Kur(); return; }
        if (a.Length > 0 && a[0] == "--kaldir") { Kurulum.Kaldir(a.Length > 1 && a[1] == "--sessiz"); return; }
        if (a.Length == 0 && Kurulum.Sor()) return;
        bool ilk;
        using (new Mutex(true, "BraveLiquidGlass" + yalnizPid, out ilk)) {
            if (!ilk) { Kurulum.AyarAc(); return; }
            Application.Run(new CamSekme());
        }
    }

    CamSekme() {
        Text = "Brave Liquid Glass"; cubuk.Text = "Cam Cubuk"; foreach (var k in kenar) k.Text = "Cam Kenar";
        MenuKur();
        FormClosed += delegate { bitti = true; GpuBirak(); menu.Dispose(); cubuk.Dispose(); foreach (var k in kenar) k.Dispose(); tutamak.Dispose(); foreach (var h in kesilen) Birak(h); if (kanca != IntPtr.Zero) UnhookWinEvent(kanca); UnhookWinEvent(onKanca); };
        olay = PencereOynadi; onKanca = SetWinEventHook(3, 3, IntPtr.Zero, olay, 0, 0, 0); // FOREGROUND
        fareSaati.Tick += delegate { if (oyun == 1) { fareSaati.Interval = 500; return; } UsteAl(); if (!canli && (FareOku() || Math.Abs(sesHedef - ses) > .03f)) Canlandir(); };
        IntPtr zorla = Handle; zorla = cubuk.Handle; foreach (var k in kenar) zorla = k.Handle; zorla = tutamak.Handle; hazir = true; CizimKur();
        var t = new Thread(Algila); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start();
        t = new Thread(SesDinle); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start();
    }

    // ---- Ayar menüsü ----
    internal static string L(string tr, string en) { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? tr : en; }
    internal static bool AcilistaMi() { using (var k = Registry.CurrentUser.OpenSubKey(ACILIS)) return k != null && string.Equals(k.GetValue("BraveLiquidGlass") as string, "\"" + Application.ExecutablePath + "\"", StringComparison.OrdinalIgnoreCase); }
    internal static void AcilisYaz(bool ac, string yol = null) {
        using (var k = Registry.CurrentUser.CreateSubKey(ACILIS))
            if (ac) k.SetValue("BraveLiquidGlass", "\"" + (yol ?? Application.ExecutablePath) + "\""); else k.DeleteValue("BraveLiquidGlass", false);
    }
    // Alt menüde tek seçim; seçim kayıt defterinde saklanır
    static ToolStripMenuItem Secim(string baslik, string anahtar, int varsayilan, string[] adlar, Action<int> uygula) {
        var m = new ToolStripMenuItem(baslik); int secili = Registry.GetValue(AYAR, anahtar, varsayilan) as int? ?? varsayilan;
        if (secili < 0 || secili >= adlar.Length) secili = varsayilan;
        for (int i = 0; i < adlar.Length; i++) {
            int n = i; var o = new ToolStripMenuItem(adlar[i]) { Checked = i == secili }; m.DropDownItems.Add(o);
            o.Click += delegate {
                foreach (ToolStripMenuItem x in m.DropDownItems) x.Checked = x == o;
                Registry.SetValue(AYAR, anahtar, n); uygula(n);
            };
        }
        uygula(secili); return m;
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    protected override void WndProc(ref Message m) {
        if (m.Msg == Kurulum.AYAR_AC) { SetForegroundWindow(Handle); menu.Show(Cursor.Position); menu.Focus(); return; } // öne geçmezse menü dışarı tıklayınca kapanmaz
        base.WndProc(ref m);
    }
    void MenuKur() {
        var m = menu;
        Action yenile = delegate { if (gorunur) { kenarAnahtar = null; KenarKur(); if (!canli) { Ciz(); CizCubuk(); } } };
        m.Items.Add(Secim(L("Cam gücü", "Glass strength"), "Guc", 1, new[] { L("Hafif", "Subtle"), L("Normal", "Normal"), L("Güçlü", "Vivid") }, n => { guc = new[] { .65f, 1, 1.4f }[n]; yenile(); }));
        m.Items.Add(Secim(L("Pencere köşeleri", "Window corners"), "Kose", 1, new[] { L("Brave'in kendi köşesi", "Brave default"), L("Yuvarlak", "Round"), L("Çok yuvarlak", "Extra round") }, n => { kose = new[] { 8, 18, 26 }[n]; yenile(); }));
        float[][] renkler = { null, new[] { .10f, .50f, .95f, .30f, .25f, .95f }, new[] { .55f, .25f, .95f, .90f, .25f, .75f }, new[] { .95f, .25f, .50f, .95f, .45f, .35f }, new[] { .15f, .85f, .45f, .10f, .75f, .75f }, new[] { .95f, .50f, .12f, .95f, .75f, .20f }, new[] { .75f, .75f, .80f, .75f, .75f, .80f } };
        m.Items.Add(Secim(L("Renk", "Colour"), "Renk", 0, new[] { L("Sayfanın rengi", "From the page"), L("Mavi", "Blue"), L("Mor", "Purple"), L("Pembe", "Pink"), L("Yeşil", "Green"), L("Turuncu", "Orange"), L("Beyaz", "White") }, n => sabitRenk = renkler[n]));
        m.Items.Add(Secim(L("Ses ışığı", "Sound pulse"), "Ses", 0, new[] { L("Açık", "On"), L("Kapalı", "Off") }, n => { sesAcik = n == 0; if (!sesAcik) sesHedef = 0; }));
        m.Items.Add(Secim(L("Çizim", "Rendering"), "Cizim", 0, new[] { L("İşlemci", "Processor"), L("Ekran kartı", "Graphics card") }, n => { gpuIste = n == 1; if (hazir) CizimKur(); }));
        m.Items.Add(new ToolStripSeparator());
        var acilis = new ToolStripMenuItem(L("Brave ile kendiliğinden başlat", "Start automatically with Brave"));
        acilis.Click += delegate { AcilisYaz(!AcilistaMi()); };
        m.Opening += delegate { acilis.Checked = AcilistaMi(); };
        if (Directory.Exists(Kurulum.Tema)) m.Items.Add(L("Siyah temayı ekle...", "Add the black theme..."), null, delegate { Kurulum.TemaAc(); });
        m.Items.Add(acilis); m.Items.Add(L("Çıkış", "Exit"), null, delegate { Close(); });
    }

    // ---- Çizim yolu: ekran kartı isteğe bağlıdır, açılamazsa ya da sürücü düşerse işlemciyle sürer ----
    bool gpuIste, hazir, cubukDoku; GpuAygit gpu; GpuPencere camG, cubukG; GpuYuzey camY, cubukY; Rectangle camGYer, cubukGYer; readonly float[] camSabit = new float[48], cubukSabit = new float[24];
    IntPtr CamH { get { return camY != null ? camG.Handle : Handle; } }
    IntPtr CubukH { get { return cubukY != null ? cubukG.Handle : cubuk.Handle; } }
    void CizimKur() {
        if (gpuIste == (camY != null)) return;
        ShowWindow(CamH, 0); ShowWindow(CubukH, 0);
        if (gpuIste) try {
            gpu = new GpuAygit(); camG = new GpuPencere(); cubukG = new GpuPencere();
            var c = new GpuYuzey(gpu, camG.Handle, GpuHlsl.Sekme, camSabit.Length * 4); cubukY = new GpuYuzey(gpu, cubukG.Handle, GpuHlsl.Cubuk, cubukSabit.Length * 4); camY = c;
        } catch (Exception e) { if (!(e is InvalidOperationException || e is ExternalException || e is DllNotFoundException || e is EntryPointNotFoundException)) throw; GpuBirak(); }
        else GpuBirak();
        cubukAnahtar = null; cubukRenk = null; // maske yeniden hesaplanıp öbür yola verilir
        if (gorunur) { Ciz(); ShowWindow(CamH, 8); UsteAl(); dikkat.Set(); }
    }
    void GpuBirak() {
        if (camY != null) camY.Dispose(); if (cubukY != null) cubukY.Dispose(); if (camG != null) camG.Dispose(); if (cubukG != null) cubukG.Dispose(); if (gpu != null) gpu.Dispose();
        camY = cubukY = null; camG = cubukG = null; gpu = null; camGYer = cubukGYer = Rectangle.Empty; cubukAnahtar = null; cubukRenk = null;
    }
    // Pencere yerinde durur, cam içinde kayar: yer ve görüntü ayrı karelere düşüp titremez
    static bool Yerlestir(GpuPencere p, GpuYuzey y, Rectangle r, ref Rectangle son) {
        if (r == son) return true;
        if (r.Size != son.Size && !y.Boyutla(r.Width, r.Height)) return false;
        SetWindowPos(p.Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x4 | 0x10); son = r; return true;
    }
    void GpuDustu() { GpuBirak(); if (!gorunur) return; Ciz(); ShowWindow(Handle, 8); UsteAl(); dikkat.Set(); }
    static void Yaz(float[] h, int i, float a, float b, float c, float e) { h[i * 4] = a; h[i * 4 + 1] = b; h[i * 4 + 2] = c; h[i * 4 + 3] = e; }
    bool CizCamGpu(Kutu A, Kutu B, Kutu yer, float g, bool iki, float otur, float pay, float kay, float kenar, float kalin) {
        int X = (int)(kenarYer.X - pay), Y = (int)Math.Floor(cam[1].Hedef - 8 * olcek), W = kenarYer.Width + (int)(2 * pay), H = (int)(cam[3].Hedef + pay + 12 * olcek);
        if (!Yerlestir(camG, camY, new Rectangle(braveKonum.X + X, braveKonum.Y + Y, W, H), ref camGYer)) return false;
        var h = camSabit; Color z = zemin == null ? Color.Black : zemin[0];
        Yaz(h, 0, X, Y, W, H); Yaz(h, 1, A.X, A.Y, A.W, A.H); Yaz(h, 2, B.X, B.Y, B.W, B.H); Yaz(h, 3, yer.X, yer.Y, yer.W, yer.H); Yaz(h, 4, A.R, B.R, yer.R, olcek);
        Yaz(h, 5, g, iki ? 1 : 0, otur, zemin == null ? 0 : 1); Yaz(h, 6, isikX.X, isikY.X, Sinirla(isikGuc.X), guc); Yaz(h, 7, ses, pay, kay, kenar); Yaz(h, 8, kalin, 0, 0, 0);
        Yaz(h, 9, renk[0], renk[1], renk[2], 0); Yaz(h, 10, renk[3], renk[4], renk[5], 0); Yaz(h, 11, z.R / 255f, z.G / 255f, z.B / 255f, 0);
        return camY.Ciz(h);
    }
    bool CizCubukGpu() {
        int W = cubukYer.Width, H = cubukYer.Height;
        if (!Yerlestir(cubukG, cubukY, new Rectangle(braveKonum.X + cubukYer.X, braveKonum.Y + cubukYer.Y, W, H), ref cubukGYer)) return false;
        if (cubukDoku) {
            var a = new float[W * H * 4];
            for (int i = 0; i < W * H; i++) { a[i * 4] = cubukBeyaz[i]; a[i * 4 + 1] = cubukRenk[i]; a[i * 4 + 2] = cubukCam[i]; a[i * 4 + 3] = cubukKenar[i]; }
            if (!cubukY.Doku(0, W, H, a)) return false;
            for (int i = 0; i < W * H; i++) a[i * 4] = cubukOrt[i];
            if (!cubukY.Doku(1, W, H, a)) return false;
            a = null;
            cubukDoku = false; Array.Clear(cubukDepo, 0, 5); cubukBeyaz = cubukCam = cubukKenar = cubukOrt = null; cubukRenk = new float[0]; GC.Collect(); // artık ekran kartında, bellekteki büyük diziler geri verilir
        }
        var h = cubukSabit; Color z = zemin == null ? Color.Black : zemin[1];
        float yx = adresYer.X - cubukYer.X + (adresYer.Width + 240 * olcek) * (float)(saat.Elapsed.TotalSeconds % 1.5 / 1.5) - 120 * olcek;
        Yaz(h, 0, W, H, olcek, guc); Yaz(h, 1, isikX.X - cubukYer.X, isikY.X - cubukYer.Y, Sinirla(cubukGuc.X), Sinirla(yukGuc.X)); Yaz(h, 2, yx, (int)(adresYer.Bottom - cubukYer.Y), (int)(adresYer.X - cubukYer.X), (int)(adresYer.Right - cubukYer.X));
        Yaz(h, 3, renk[0], renk[1], renk[2], zemin == null ? 0 : 1); Yaz(h, 4, renk[3], renk[4], renk[5], 0); Yaz(h, 5, z.R / 255f, z.G / 255f, z.B / 255f, 0);
        return cubukY.Ciz(h);
    }

    // ---- Ses: Brave'in çaldığı sesin o anki şiddeti; ses kaydedilmez ----
    void SesDinle() {
        var olcerler = new List<IAudioMeterInformation>(); var s = Stopwatch.StartNew(); double tarama = -9; float maks = .01f;
        while (!bitti) {
            float tepe = 0;
            try {
                if (!sesAcik || !gorunur || oyun != 0) { sesHedef = 0; Thread.Sleep(500); continue; }
                if (s.Elapsed.TotalSeconds - tarama > 3) { tarama = s.Elapsed.TotalSeconds; SesTara(olcerler); }
                foreach (var o in olcerler) { float v; if (o.GetPeakValue(out v) == 0) tepe = Math.Max(tepe, v); }
            } catch (COMException) { olcerler.Clear(); } catch (InvalidCastException) { olcerler.Clear(); }
            maks = Math.Max(Math.Max(tepe, maks * .996f), .01f); // sessiz videoda da nabız görünsün
            sesHedef = tepe < .0005f ? 0 : (float)Math.Pow(tepe / maks, 1.5);
            Thread.Sleep(tepe > 0 ? 33 : 400);
        }
    }
    static void SesTara(List<IAudioMeterInformation> olcerler) {
        olcerler.Clear();
        IMMDevice aygit; object o; var g = typeof(IAudioSessionManager2).GUID;
        if (((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(0, 1, out aygit) != 0 || aygit.Activate(ref g, 23, IntPtr.Zero, out o) != 0) return;
        IAudioSessionEnumerator liste; int n;
        if (((IAudioSessionManager2)o).GetSessionEnumerator(out liste) != 0 || liste.GetCount(out n) != 0) return;
        for (int i = 0; i < n; i++) {
            object ot; uint pid;
            if (liste.GetSession(i, out ot) != 0) continue;
            ((IAudioSessionControl2)ot).GetProcessId(out pid);
            try { using (var p = Process.GetProcessById((int)pid)) if (p.ProcessName == "brave") olcerler.Add((IAudioMeterInformation)ot); } catch (ArgumentException) { }
        }
    }

    // ---- Algılama: sekmelerin yeri ve sayfanın renkleri ----
    void Algila() {
        Color[] sonZemin = null;
        IntPtr h = IntPtr.Zero; AutomationElement serit = null; float[] sonRenk = null; int kayip = 0, tur = 0; RectangleF sonSekme = RectangleF.Empty;
        AutomationElement arac = null; RectangleF[] kutular = null; int aracTur = 0, sonGen = 0, oturma = 0; RectangleF yenile = RectangleF.Empty; bool yukleniyor = false; int cop = Environment.TickCount;
        int renkAn = 0, renkKac = 0, renkAra = 500, zeminAn = 0, yukAn = 0, aracAn = 0; int zeminKac = 0; bool onde = false; // sıradaki okumaların zamanı
        var kosul = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem);
        var istek = new CacheRequest(); istek.Add(AutomationElement.BoundingRectangleProperty); istek.Add(SelectionItemPattern.IsSelectedProperty);
        while (!bitti) {
            Durum d = null; int bekle = 70; bool acik = true;
            try {
                IntPtr on = GetForegroundWindow(), yeni = BraveMi(on) ? on : IsWindow(h) && IsWindowVisible(h) ? h : BraveBul();
                if (yeni != h) { h = yeni; serit = arac = null; kutular = null; aracTur = 0; sonRenk = null; }
                if (gorunur) oyun = OyunMu(on, h); if (oyun == 1 && gorunur) { dikkat.WaitOne(1000); continue; } // cam olduğu gibi kalır; başka pencere öne gelince olay uyandırır
                if (h == IntPtr.Zero) { acik = false; bekle = 3000; } // Brave kapalı: uyu
                else if (IsIconic(h)) bekle = 200;
                else {
                    if (serit == null) serit = Bul(AutomationElement.FromHandle(h), ControlType.Tab, 0);
                    if (serit == null) bekle = 600; // PWA ya da açılır pencere: sekme çubuğu yok
                    else {
                        RECT w, k = Icerik(h); GetWindowRect(h, out w); int simdi = Environment.TickCount;
                        var g = new LASTINPUT { Boy = 8 }; GetLastInputInfo(ref g); uint bos = (uint)simdi - g.An; bool dikkatli = (uint)(simdi - dikkatAn) < 500;
                        List<RectangleF> hepsi; RectangleF s, alan = RectangleF.Empty; bool suruk = false;
                        for (int i = 0; ; i++) { // pencere okuma sırasında kaydıysa yerler tutmaz: yeniden oku
                            s = SekmeOku(serit, kosul, istek, w, out hepsi); suruk = false;
                            if (s.IsEmpty) { // Brave sürüklenen sekmeyi listeden çıkarıp yanındaki ayrı bölüme taşır
                                var ana = TreeWalker.RawViewWalker.GetParent(serit);
                                if (ana != null) { s = SekmeOku(ana, kosul, istek, w, out hepsi); suruk = !s.IsEmpty; }
                                if (suruk) { var b = ana.Current.BoundingRectangle; alan = new RectangleF((float)b.X - w.l, 0, (float)b.Width, 1); }
                            }
                            RECT w2; GetWindowRect(h, out w2); if (i == 3 || (w2.l == w.l && w2.t == w.t)) break;
                            w = w2; k = Icerik(h);
                        }
                        float ox = w.l + s.X + s.Width / 2, oy = w.t + s.Y + s.Height / 2;
                        bool tamEkran = ox > k.l && ox < k.r && oy > k.t && oy < k.b; // sayfa sekmeyi örtüyor
                        if (!s.IsEmpty && !tamEkran) {
                            if (suruk) sonSekme = s; else if (s != sonSekme) { sonSekme = s; tur = aracTur = renkKac = 0; renkAn = simdi + 60; sonRenk = null; } // yeni sekme: eski renkle karıştırma
                            tur++;
                            if (!suruk && simdi - renkAn >= 0 && (oyun == 0 || renkKac < 2) && SayfaAcikta(h, k)) { // üstünü örten pencerenin rengini alma
                                var once = sonRenk; sonRenk = renkKac < 2 ? Renkler(k) ?? sonRenk : Yumusat(sonRenk, Renkler(k)); bool ayni = once != null && sonRenk != null && !once.Where((r, i) => Math.Abs(r - sonRenk[i]) > .012f).Any();
                                renkKac++; renkAra = !ayni ? 400 : Math.Min(renkAra * 2, bos < 1000 ? 600 : 1600); renkAn = simdi + renkAra; // değişmeyen sayfaya seyrek bak
                            }
                            if (aracTur == 0 || simdi - aracAn > (bos < 1000 ? 1200 : 4000) || w.r - w.l != sonGen) {
                                aracTur = 1; aracAn = simdi; // düğmeler seyrek değişir
                                int eskiGen = sonGen; sonGen = w.r - w.l; var eskiKutu = kutular;
                                try {
                                    if (arac == null) arac = Bul(AutomationElement.FromHandle(h), ControlType.ToolBar, 0);
                                    kutular = arac == null ? null : CubukOku(arac, w, GetDpiForWindow(h) / 96f, out yenile);
                                } catch (ElementNotAvailableException) { arac = null; kutular = null; aracTur = 0; }
                                RECT w2; GetWindowRect(h, out w2); if (eskiKutu != null && w2.r - w2.l == eskiGen && (w2.l != w.l || w2.t != w.t)) { kutular = eskiKutu; oturma = 2; } // taşınan pencerede düğmeler yerinde durur
                                // Pencere büyürken alan eski, düğmeler yeni yerinde okunabilir: ölçü üst üste aynı çıkana kadar yeniden oku
                                if (kutular == null ? eskiKutu != null : eskiKutu == null || !kutular.SequenceEqual(eskiKutu)) oturma = 3;
                                if (oturma > 0) { oturma--; aracTur = 0; }
                            }
                            if (!suruk && simdi - yukAn >= 0) { yukleniyor = !yenile.IsEmpty && YukleniyorMu(h, new Point((int)(w.l + yenile.X + yenile.Width / 2), (int)(w.t + yenile.Y + yenile.Height / 2)), GetDpiForWindow(h) / 96f); yukAn = simdi + (yukleniyor || bos < 3000 ? 400 : 2000); }
                            if (onde != (h == on)) { onde = h == on; zeminAn = simdi + 250; zeminKac = 0; } // tema rengi öne gelince değişebilir
                            if (!suruk && (sonZemin == null || simdi - zeminAn >= 0)) { var z = ZeminOku(h, w, s, kutular, GetDpiForWindow(h) / 96f); zeminAn = simdi + (z == null || zeminKac++ < 2 ? 500 : 5000); sonZemin = z ?? sonZemin; }
                            d = new Durum { Suruk = suruk, Serit = alan, Zemin = sonZemin, Yukleniyor = yukleniyor, Cubuk = kutular, SayfaUst = k.b > k.t ? k.t - w.t : 0, Brave = h, Olcek = GetDpiForWindow(h) / 96f, Renk = sonRenk, Sekme = s, Hepsi = hepsi };
                        }
                        bekle = oturma > 0 ? 70 : h != on || bos > 1000 ? 500 : 200; // sekme değişimi ve tıklama zaten uyandırır
                        if (bekle == 500 && Environment.TickCount - cop > 60000) { cop = Environment.TickCount; GC.Collect(); } // boştayken belleği geri ver
                        if (oyun != 0) bekle = 1000;
                        if (dikkatli) bekle = !suruk && simdi - dikkatAn < 200 ? 30 : 80; // sürüklenen sekmeyi fare izler
                        if (tamEkran) kayip = 9;
                    }
                }
            } catch (ElementNotAvailableException) { serit = null; }
            catch (ExternalException) { serit = null; } // COM ve Win32: ekran kilitliyken CopyFromScreen Win32Exception atar
            catch (InvalidOperationException) { serit = null; }
            // Sekme değişirken bir an seçili sekme bulunamayabilir: cam yanıp sönmesin
            kayip = d == null && acik && !IsIconic(h) ? kayip + 1 : 0;
            if (kayip > 0 && kayip < 5) { Thread.Sleep(30); continue; }
            try { if (!bitti) BeginInvoke((Action)delegate { Uygula(d); }); } catch (InvalidOperationException) { return; }
            Thread.Sleep(30); if (bekle > 30) dikkat.WaitOne(bekle - 30);
        }
    }

    // Sekmelerin yeri; dönen değer seçili sekmedir
    static RectangleF SekmeOku(AutomationElement kok, Condition kosul, CacheRequest istek, RECT w, out List<RectangleF> hepsi) {
        hepsi = new List<RectangleF>(); var s = RectangleF.Empty; AutomationElementCollection liste;
        using (istek.Activate()) liste = kok.FindAll(TreeScope.Descendants, kosul);
        foreach (AutomationElement e in liste) {
            var b = e.Cached.BoundingRectangle;
            if (b.IsEmpty || b.Width < 8) continue;
            var r = new RectangleF((float)b.X - w.l, (float)b.Y - w.t, (float)b.Width, (float)b.Height);
            hepsi.Add(r); if (true.Equals(e.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty))) s = r;
        }
        return s;
    }

    // Öndeki pencere ekranını bütünüyle kaplıyorsa (oyun, tam ekran video): 1 Brave'in ekranında, 2 öbür ekranda. Kare hızı için 1'de cam durur, 2'de yalnız ses ışığı ve ekran okuma durur
    volatile int oyun;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    static int OyunMu(IntPtr on, IntPtr h) {
        if (on == IntPtr.Zero || on == h || BraveMi(on)) return 0;
        string ad = Sinif(on); if (ad == "Progman" || ad == "WorkerW") return 0; // masaüstü
        if ((GetWindowLong(on, -16) & 0xC00000) == 0xC00000) return 0; // başlıklı pencere: görev çubuğu gizliyken büyütülünce de ekranı kaplar, oyun değildir
        RECT r; GetWindowRect(on, out r); var e = Screen.FromHandle(on);
        return !Rectangle.FromLTRB(r.l, r.t, r.r, r.b).Contains(e.Bounds) ? 0 : e.Equals(Screen.FromHandle(h)) ? 1 : 2;
    }

    static string Sinif(IntPtr h) { var ad = new System.Text.StringBuilder(64); GetClassName(h, ad, 64); return ad.ToString(); }
    static uint bilinenPid; static bool bilinenBrave; // süreç adını sormak pahalı
    static bool BraveMi(IntPtr h) {
        if (h == IntPtr.Zero || Sinif(h) != "Chrome_WidgetWin_1") return false;
        uint pid; GetWindowThreadProcessId(h, out pid);
        if (yalnizPid != 0) return pid == yalnizPid;
        if (pid == bilinenPid) return bilinenBrave;
        try { using (var p = Process.GetProcessById((int)pid)) bilinenBrave = p.ProcessName == "brave"; } catch (ArgumentException) { return false; }
        bilinenPid = pid; return bilinenBrave;
    }
    static IntPtr BraveBul() { // en üstteki görünür Brave penceresi
        IntPtr b = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr _) {
            if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0 || !BraveMi(h)) return true;
            b = h; return false;
        }, IntPtr.Zero);
        return b;
    }

    // Web içeriğine inmeden sekme şeridini ya da araç çubuğunu arar
    static AutomationElement Bul(AutomationElement e, ControlType aranan, int derin) {
        if (derin > 12) return null;
        for (var c = TreeWalker.RawViewWalker.GetFirstChild(e); c != null; c = TreeWalker.RawViewWalker.GetNextSibling(c)) {
            var tip = c.Current.ControlType;
            if (tip == aranan) return c;
            if (tip == ControlType.Document) continue;
            var r = Bul(c, aranan, derin + 1);
            if (r != null) return r;
        }
        return null;
    }

    // Araç çubuğu, adres çubuğu ve yan yana duran düğme grupları; Brave penceresine göre
    static RectangleF[] CubukOku(AutomationElement arac, RECT w, float o, out RectangleF yenile) {
        yenile = RectangleF.Empty;
        Func<System.Windows.Rect, RectangleF> cevir = b => b.IsEmpty ? RectangleF.Empty : new RectangleF((float)b.X - w.l, (float)b.Y - w.t, (float)b.Width, (float)b.Height);
        var yazi = arac.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
        var tum = cevir(arac.Current.BoundingRectangle);
        if (yazi == null || tum.IsEmpty) return null;
        var adres = cevir(TreeWalker.RawViewWalker.GetParent(yazi).Current.BoundingRectangle);
        var dugmeler = new List<RectangleF>(); var istek = new CacheRequest(); istek.Add(AutomationElement.BoundingRectangleProperty); istek.Add(AutomationElement.ClassNameProperty);
        var dugmeKosul = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
        using (istek.Activate()) foreach (AutomationElement e in arac.FindAll(TreeScope.Descendants, dugmeKosul)) {
            var b = cevir(e.Cached.BoundingRectangle);
            if (e.Cached.ClassName == "ReloadButton") yenile = b;
            // Büyütülmüş pencerede Brave uçtaki düğmenin tıklama alanını ekran kenarına uzatır: cam simgede kalsın
            float fazla = b.Width - 28 * o;
            if (fazla > 0 && fazla < 14 * o) { if (b.X - tum.X < 2 * o) b = RectangleF.FromLTRB(b.X + fazla, b.Y, b.Right, b.Bottom); else if (tum.Right - b.Right < 2 * o) b.Width -= fazla; }
            if (b.Width > 8 && b.Height > 8 && !adres.IntersectsWith(b) && tum.Contains(b)) dugmeler.Add(b);
        }
        dugmeler.Sort((a, b) => a.X.CompareTo(b.X));
        var sonuc = new List<RectangleF> { tum, adres };
        foreach (var b in dugmeler) {
            int n = sonuc.Count - 1;
            if (n > 1 && b.X - sonuc[n].Right < 9 * o) sonuc[n] = RectangleF.Union(sonuc[n], b); else sonuc.Add(b);
        }
        // Hemen alttaki yer imi çubuğu: her yer imi ayrı cam
        for (var k = TreeWalker.RawViewWalker.GetNextSibling(arac); k != null; k = TreeWalker.RawViewWalker.GetNextSibling(k)) {
            var b = cevir(k.Current.BoundingRectangle);
            if (k.Current.ControlType != ControlType.ToolBar || b.Height < 8 || Math.Abs(b.Y - tum.Bottom) > 6 * o) continue;
            using (istek.Activate()) foreach (AutomationElement e in k.FindAll(TreeScope.Children, dugmeKosul)) {
                var y = cevir(e.Cached.BoundingRectangle); if (y.Width > 8 && y.Height > 8 && b.Contains(y)) sonuc.Add(y);
            }
            break;
        }
        return sonuc.ToArray();
    }

    // Brave yüklenmeyi bildirmez: yenile simgesinin ortası boştur, yüklenirken çıkan X'in ortası doludur
    static bool YukleniyorMu(IntPtr h, Point m, float o) {
        if (GetAncestor(WindowFromPoint(m), 2) != h) return false;
        int k = (int)Math.Round(4 * o);
        using (var b = new Bitmap(2 * k + 2, 2 * k + 2, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(m.X - k, m.Y - k, 0, 0, b.Size);
            Func<int, int, float> isik = (x, y) => (b.GetPixel(x, y).GetBrightness() + b.GetPixel(x + 1, y).GetBrightness() + b.GetPixel(x, y + 1).GetBrightness() + b.GetPixel(x + 1, y + 1).GetBrightness()) / 4;
            float cevre = (isik(0, k) + isik(2 * k, k) + isik(k, 0) + isik(k, 2 * k)) / 4;
            return Math.Abs(isik(k, k) - cevre) > .22f;
        }
    }

    // Şerit: sekmenin iki yanındaki boşluk. Araç çubuğu: düğmelerin üstündeki boşluk (adres çubuğunun üstü örtülü olabilir). Işık yalnız eklendiği için en koyusu gerçek zemindir
    static Color[] ZeminOku(IntPtr h, RECT w, RectangleF s, RectangleF[] kutular, float o) {
        var n = new List<Point> { new Point((int)s.X, (int)(s.Y + 7 * o)), new Point((int)s.Right - 1, (int)(s.Y + 7 * o)) };
        if (kutular != null) foreach (var r in kutular.Skip(2)) if (r.Y < kutular[0].Bottom - 1) n.Add(new Point((int)(r.X + r.Width / 2), (int)(r.Y - 2 * o)));
        foreach (var q in n) if (GetAncestor(WindowFromPoint(new Point(w.l + q.X, w.t + q.Y)), 2) != h) return null;
        var renkler = new List<Color>(); int x0 = n.Min(q => q.X), y0 = n.Min(q => q.Y); // her ekran okuması Windows'u bekletir: hepsi tek seferde
        using (var b = new Bitmap(n.Max(q => q.X) - x0 + 1, n.Max(q => q.Y) - y0 + 1, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(w.l + x0, w.t + y0, 0, 0, b.Size);
            foreach (var q in n) renkler.Add(b.GetPixel(q.X - x0, q.Y - y0));
        }
        Func<IEnumerable<Color>, Color> koyu = l => l.OrderBy(r => r.R + r.G + r.B).FirstOrDefault();
        return new[] { koyu(renkler.Take(2)), koyu(renkler.Skip(2)) };
    }

    static RECT Icerik(IntPtr h) {
        RECT k = new RECT(); int alan = 0;
        EnumChildWindows(h, delegate(IntPtr c, IntPtr _) {
            RECT r;
            if (Sinif(c) == "Chrome_RenderWidgetHostHWND" && IsWindowVisible(c) && GetWindowRect(c, out r)
                && (r.r - r.l) * (r.b - r.t) > alan) { k = r; alan = (r.r - r.l) * (r.b - r.t); }
            return true;
        }, IntPtr.Zero);
        return k;
    }

    static bool SayfaAcikta(IntPtr h, RECT k) {
        for (int i = 1; i < 8; i++) // okunan alana yayılmış yedi nokta
            if (GetAncestor(WindowFromPoint(new Point(k.l + (k.r - k.l) * i / 8, k.t + (k.b - k.t) / 2 * (1 + i % 3) / 4)), 2) != h) return false;
        return true;
    }

    static float[] Renkler(RECT k) {
        if (k.r <= k.l || k.b <= k.t) return null;
        using (var b = new Bitmap(SUTUN, SATIR, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
            using (var g = Graphics.FromImage(b)) {
                IntPtr dst = g.GetHdc(), src = GetDC(IntPtr.Zero);
                SetStretchBltMode(dst, 4); // HALFTONE: alan ortalaması
                StretchBlt(dst, 0, 0, SUTUN, SATIR, src, k.l, k.t, k.r - k.l, Math.Max((k.b - k.t) / 2, 1), 0xCC0020);
                ReleaseDC(IntPtr.Zero, src); g.ReleaseHdc(dst);
            }
            // Sayfanın kopyası değil, baskın bir ya da iki tonu: camı aydınlatan ışığın rengi
            var ton = new float[TON, 4]; float parlaklik = 0, canli = 0;
            for (int y = 0; y < SATIR; y++) for (int x = 0; x < SUTUN; x++) {
                var c = b.GetPixel(x, y); float en = Math.Max(c.R, Math.Max(c.G, c.B)) / 255f, az = Math.Min(c.R, Math.Min(c.G, c.B)) / 255f, a = (en - az) * (en - az);
                parlaklik += en; canli += a; int t = (int)(c.GetHue() / 360 * TON) % TON;
                ton[t, 0] += c.R / 255f * a; ton[t, 1] += c.G / 255f * a; ton[t, 2] += c.B / 255f * a; ton[t, 3] += a;
            }
            parlaklik /= SUTUN * SATIR; canli /= SUTUN * SATIR;
            int bir = EnGuclu(ton, -1), iki = EnGuclu(ton, bir);
            if (ton[iki, 3] < ton[bir, 3] * .35f) iki = bir;
            float renkli = Math.Min(canli / .012f, 1), gri = .30f + .45f * parlaklik; // renksiz sayfada nötr ışık
            var o = new float[6]; int n = 0;
            foreach (int t in new[] { bir, iki }) {
                float en = Math.Max(Math.Max(ton[t, 0], Math.Max(ton[t, 1], ton[t, 2])), 1e-6f);
                for (int c = 0; c < 3; c++, n++) o[n] = gri * (c == 2 ? 1.06f : 1) * (1 - renkli) + ton[t, c] / en * .95f * renkli;
            }
            return o;
        }
    }
    static int EnGuclu(float[,] ton, int haric) { // haric verilirse ondan belirgin farklı ton aranır
        int e = haric < 0 ? 0 : haric; float g = -1;
        for (int t = 0; t < TON; t++) {
            int f = Math.Abs(t - haric); if (haric >= 0 && Math.Min(f, TON - f) < 2) continue;
            if (ton[t, 3] > g) { g = ton[t, 3]; e = t; }
        }
        return e;
    }
    // Kaydırma ve videoda ışık titremesin diye renk yavaşça izlenir
    static float[] Yumusat(float[] eski, float[] yeni) {
        if (eski == null || yeni == null) return yeni ?? eski;
        var o = new float[6]; for (int i = 0; i < 6; i++) o[i] = eski[i] + (yeni[i] - eski[i]) * .5f;
        return o;
    }

    // ---- Hareket ----
    void Uygula(Durum d) {
        if (d == null) { if (gorunur) { ShowWindow(CamH, 0); ShowWindow(CubukH, 0); gorunur = false; fareSaati.Stop(); KenarKur(); } return; }
        bool yeni = !gorunur || d.Brave != brave;
        if (d.Brave != brave) {
            brave = d.Brave; uint pid; GetWindowThreadProcessId(brave, out pid);
            if (pid != kancaPid) {
                if (kanca != IntPtr.Zero) UnhookWinEvent(kanca);
                kanca = SetWinEventHook(0x8004, 0x800C, IntPtr.Zero, olay, pid, 0, 0); kancaPid = pid; // REORDER..NAMECHANGE
            }
        }
        RECT w; GetWindowRect(brave, out w); braveKonum = new Point(w.l, w.t);
        olcek = d.Olcek; sekmeler = d.Hepsi;
        var h = new[] { d.Sekme.X, d.Sekme.Y, d.Sekme.Width, d.Sekme.Height };
        bool oynadi = yeni;
        bool tut = (d.Suruk || suruk) && GetAsyncKeyState(1) < 0; Point f; GetCursorPos(out f); // sürüklenen sekme fareyle gider; tek sekmede pencerenin kendisi kayar
        if (tut && d.Hepsi.Count > 1) {
            if (kavPencere != brave) { kavPencere = brave; kav = h[0] - (f.X - w.l); } // sekme başka pencereye bırakılıyor
            if (d.Suruk) { surukBas = d.Serit.X; surukSon = Enb(d.Serit.Right - h[2], surukBas); }
            suruk = true; h[0] = SurukYer(f.X - w.l);
        } else suruk = false;
        for (int i = 0; i < 4; i++) {
            if (Math.Abs(h[i] - cam[i].Hedef) > .5f) oynadi = true;
            cam[i].Hedef = h[i]; if (yeni) cam[i].Otur(h[i]);
        }
        if (d.Zemin != null && (zemin == null || !zemin.SequenceEqual(d.Zemin))) { zemin = d.Zemin; oynadi = cubukKirli = true; }
        if (sabitRenk != null) d.Renk = sabitRenk;
        if (d.Renk != null) for (int i = 0; i < renk.Length; i++) {
            if (Math.Abs(d.Renk[i] - renkHedef[i]) > .02f) { oynadi = true; renkHedef[i] = d.Renk[i]; } // gözle seçilmeyen değişim için yeniden boyama
        }
        iz.Hedef = h[0] + h[2] / 2; if (yeni) { iz.Otur(iz.Hedef); gezenGuc.Otur(0); }
        if (FareOku()) oynadi = true;
        bool ilk = !gorunur; gorunur = true;
        yukGuc.Hedef = d.Yukleniyor && !Sade() ? 1 : 0; if (yukGuc.Hedef != yukGuc.X) oynadi = true;
        KenarKur();
        if (CubukKur(d) || ilk) CizCubuk();
        ShowWindow(CubukH, d.Cubuk == null ? 0 : 8);
        if (ilk) { Ciz(); ShowWindow(CamH, 8); fareSaati.Start(); }
        UsteAl();
        if (oynadi) { uyandir = true; if (!canli) Canlandir(); }
    }

    // Fareyi okur; üzerine gelinen sekmeye ikinci bir cam damlası gönderir. Bir şey değiştiyse true.
    bool tikli, seritte, suruk; float kav, surukBas, surukSon; IntPtr kavPencere; // kav: basıldığı anda sekmenin sol ucunun fareye uzaklığı
    float SurukYer(float x) { return Enk(Enb(x + kav, surukBas), surukSon); }
    bool FareOku() {
        Point f; GetCursorPos(out f);
        if (testFare.HasValue) f = new Point(braveKonum.X + testFare.Value.X, braveKonum.Y + testFare.Value.Y);
        float x = f.X - braveKonum.X, y = f.Y - braveKonum.Y;
        bool serit = y > cam[1].Hedef - 10 * olcek && y < cam[1].Hedef + cam[3].Hedef + 6 * olcek && x > 0 && GetAncestor(WindowFromPoint(f), 2) == brave;
        bool cubukta = !serit && cubukRenk != null && cubukYer.Contains((int)x, (int)y) && GetAncestor(WindowFromPoint(f), 2) == brave;
        bool basili = serit && GetAsyncKeyState(1) < 0, ustunde = false, secili = false, kaydi = false;
        if (suruk && GetAsyncKeyState(1) >= 0) { suruk = false; Dikkat(); }
        if (suruk) {
            float yer = SurukYer(x); secili = basili = true; Dikkat();
            if (Math.Abs(yer - cam[0].X) > .1f) { cam[0].Otur(yer); iz.Otur(yer + cam[2].X / 2); kaydi = uyandir = true; }
        }
        else if (serit) foreach (var s in sekmeler) {
            if (!s.Contains(x, y)) continue;
            if (basili && !tikli) { kavPencere = brave; kav = s.X - x; surukBas = sekmeler.Min(q => q.X); surukSon = sekmeler.Max(q => q.Right) - s.Width; }
            secili = Math.Abs(s.X - cam[0].Hedef) < 1 && Math.Abs(s.Y - cam[1].Hedef) < 1;
            if (secili) break;
            var h = new[] { s.X, s.Y, s.Width, s.Height }; ustunde = true;
            for (int i = 0; i < 4; i++) { gezen[i].Hedef = h[i]; if (gezenGuc.X < .05f) gezen[i].Otur(i == 0 ? h[0] + (cam[0].X - h[0]) * .25f : h[i]); } // damla açık sekmeden kopar
            break;
        }
        float g = ustunde ? 1 : 0, b = basili && (secili || ustunde) ? 1 : 0, i2 = serit ? 1 : 0, i3 = cubukta ? 1 : 0;
        bool degisti = kaydi || g != gezenGuc.Hedef || b != bas.Hedef || i2 != isikGuc.Hedef || i3 != cubukGuc.Hedef || ((serit || cubukta) && f != sonFare);
        bool tik = serit && GetAsyncKeyState(1) < 0; if (tik || tikli || serit != seritte) Dikkat(); tikli = tik; seritte = serit; // sürükleme, tıklama ve şeritten çıkınca sekmeler yer değiştirir
        int ara = serit || cubukta || (uint)(Environment.TickCount - dikkatAn) < 500 ? 15 : 30; if (fareSaati.Interval != ara) fareSaati.Interval = ara;
        gezenGuc.Hedef = g; bas.Hedef = b; isikGuc.Hedef = i2; cubukGuc.Hedef = i3; sonFare = f;
        if (serit || cubukta) { isikX.Hedef = x; isikY.Hedef = y; if (isikGuc.X + cubukGuc.X < .02f) { isikX.Otur(x); isikY.Otur(y); } }
        return degisti;
    }

    bool cubukKirli, kenarKirli; int kenarSira; // kirli: son çizimden sonra rengi değişti
    void Canlandir() {
        canli = true;
        bool sade = Sade(), tamCubuk = true; double kenarAn = 0; // tamCubuk: renk durunca çubuk bir kez bütünüyle boyanır
        var s = Stopwatch.StartNew(); double son = 0, birikim = 0; double cubukAn = 0, tamAn = -1; bool hareket = true, renkli = true, nabiz = true, yukle = true, sekmede = true;
        while ((hareket || renkli || nabiz || yukle || uyandir) && !bitti && gorunur) {
            FareOku(); if (uyandir) { hareket = sekmede = true; uyandir = false; }
            double an = s.Elapsed.TotalSeconds; birikim += Math.Min(an - son, .04); son = an;
            for (; birikim >= .004; birikim -= .004) {
                hareket = renkli = nabiz = yukle = false; bool sekme = false;
                for (int i = 0; i < 4; i++) {
                    if (sade) { cam[i].Otur(cam[i].Hedef); gezen[i].Otur(gezen[i].Hedef); continue; }
                    sekme |= cam[i].Adim(380, 31, .15f); sekme |= gezen[i].Adim(520, 34, .15f);
                }
                if (sade) iz.Otur(iz.Hedef); else sekme |= iz.Adim(170, 24, .15f);
                sekme |= gezenGuc.Adim(260, 30, .006f); sekme |= bas.Adim(900, 34, .01f);
                bool isik = isikX.Adim(700, 52, .3f) | isikY.Adim(700, 52, .3f); sekme |= isikGuc.Adim(140, 24, .006f) || isik && isikGuc.X > 0; hareket |= sekme | isik; sekmede |= sekme; hareket |= cubukGuc.Adim(140, 24, .006f); yukle = yukGuc.Adim(90, 19, .006f) || yukGuc.X > 0;
                float sh = sade ? 0 : sesHedef; ses += (sh - ses) * (sh > ses ? .12f : .025f); // vuruşta çabuk parlar, yavaş söner
                if (Math.Abs(sesHedef - ses) > .02f && !sade) nabiz = true;
                for (int i = 0; i < renk.Length; i++) {
                    renk[i] += (renkHedef[i] - renk[i]) * .018f;
                    if (Math.Abs(renkHedef[i] - renk[i]) > .006f) renkli = true;
                }
            }
            hareket |= suruk; if (sekmede || renkli || nabiz) Ciz(); sekmede = false; // fare adres çubuğundayken sekme camı aynı kalır
            if (cubukGuc.X > .005f || (cubukY != null && (renkli || yukle)) ? an - cubukAn > (cubukY != null ? .003 : .007) : (renkli || yukle) && an - cubukAn > (yukGuc.X > 0 ? .032 : .075)) {
                tamCubuk |= renkli || yukle; bool tam = tamCubuk && an - tamAn > .03; CizCubuk(!tam); cubukAn = an; // çubuğun tamamını boyamak pahalı
                if (tam) { tamCubuk = false; tamAn = an; }
            }
            kenarKirli |= renkli; cubukKirli |= renkli || yukle || cubukGuc.X > 0;
            if (renkli && an - kenarAn > .04) { CizKenar(kenarSira++ % 4); kenarAn = an; } // her karede tek şerit: hareket takılmaz
            // İşlemciyle çizerken ~150 kare yeter, ekran kartı ekranın hızına yetişir; yalnız renk değişiyorsa ~25 kare
            Point k = braveKonum; double sure = !hareket ? .032 : camY != null ? .003 : .0062;
            do { if (hareket) DwmFlush(); else MsgWaitForMultipleObjects(0, IntPtr.Zero, false, (uint)Math.Max((sure - s.Elapsed.TotalSeconds + an) * 1000, 1), 0x4FF); Application.DoEvents(); } while (!bitti && k == braveKonum && s.Elapsed.TotalSeconds - an < sure);
        }
        Ciz(); if (cubukKirli) CizCubuk(); if (kenarKirli) CizKenar(); cubukKirli = kenarKirli = false; canli = false;
    }
    static bool Sade() { return !SystemInformation.UIEffectsEnabled || !AnimasyonAcik(); }
    static bool AnimasyonAcik() { bool a = true; SystemParametersInfo(0x1042, 0, ref a, 0); return a; }

    // Brave'in hemen üstünde, onun menü ve ipuçlarının altında kal
    void UsteAl() { Ustune(tutamak.Handle, brave); IntPtr alt = tutamak.Handle; foreach (var k in kenar) { Ustune(k.Handle, alt); alt = k.Handle; } Ustune(CubukH, alt); Ustune(CamH, CubukH); }
    static void Ustune(IntPtr h, IntPtr alt) { IntPtr ust = GetWindow(alt, 3); if (ust != h) SetWindowPos(h, ust, 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }

    void Dikkat() { dikkatAn = Environment.TickCount; dikkat.Set(); }

    void PencereOynadi(IntPtr k, uint o, IntPtr h, int nesne, int cocuk, uint t, uint z) {
        if (o == 3 || (o == 0x800C && h == brave && nesne == 0)) Dikkat(); // pencere öne geldi ya da başlık değişti: başka sekme açıldı
        if (o == 0x8004 && gorunur) { UsteAl(); return; } // tıklanan Brave kendini camın önüne alır; olay masaüstü adına gelir
        if ((o != 3 && o != 0x800B) || h != brave || nesne != 0 || !gorunur) return;
        if (o == 3) { UsteAl(); return; } // öne gelen Brave camı örtmesin
        RECT w; GetWindowRect(brave, out w);
        string boyut = kenarAnahtar; KenarKur(); if (boyut != kenarAnahtar) Dikkat();
        if (w.l == braveKonum.X && w.t == braveKonum.Y) return;
        braveKonum = new Point(w.l, w.t); if (!canli) Ciz();
        if (cubukY != null) { cubukGYer.Location = new Point(w.l + cubukYer.X, w.t + cubukYer.Y); }
        SetWindowPos(CubukH, IntPtr.Zero, w.l + cubukYer.X, w.t + cubukYer.Y, 0, 0, 0x1 | 0x4 | 0x10);
    }

    // ---- Çizim: kenarı dışbükey, içi berrak cam; renk alttan giren ışıktır ----
    // Math.Min ve Math.Max .NET Framework'te her pikselde ayrı çağrıdır; bunlar yerine gömülür
    [System.Runtime.CompilerServices.MethodImpl(256)] static float Enb(float a, float b) { return a > b ? a : b; }
    [System.Runtime.CompilerServices.MethodImpl(256)] static float Enk(float a, float b) { return a < b ? a : b; }
    static int Enb(int a, int b) { return a > b ? a : b; }
    static int Enk(int a, int b) { return a < b ? a : b; }
    [System.Runtime.CompilerServices.MethodImpl(256)] static float Sinirla(float x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
    static float Us(float x) { return (float)Math.Exp(x); }
    struct Kutu {
        public float X, Y, W, H, R; // merkez, yarı boyut, köşe
        [System.Runtime.CompilerServices.MethodImpl(256)] public float Uzaklik(float x, float y, out float nx, out float ny) {
            float px = x - X, py = y - Y, sx = px < 0 ? -1 : 1, sy = py < 0 ? -1 : 1;
            float qx = px * sx - W + R, qy = py * sy - H + R, ox = Enb(qx, 0), oy = Enb(qy, 0), len = (float)Math.Sqrt(ox * ox + oy * oy);
            nx = ny = 0;
            if (len > 0) { nx = sx * ox / len; ny = sy * oy / len; } else if (qx > qy) nx = sx; else ny = sy;
            return len + Enk(Enb(qx, qy), 0) - R;
        }
    }
    // Brave sekme dolgusunu alanının 3 yatay, 4 dikey piksel içine, 8 piksel köşeyle çizer
    Kutu KutuYap(Yay[] y, float ic) {
        float o = olcek, uz = Enk(Math.Abs(y[0].V) / 90, 26 * o); // hızla giderken uzar, incelir
        var k = new Kutu { X = y[0].X + y[2].X / 2, Y = y[1].X + y[3].X / 2, W = y[2].X / 2 + uz / 2 - ic - 3 * o, H = y[3].X / 2 - uz * .08f - ic - 4 * o };
        k.W = Enb(k.W, 2); k.H = Enb(k.H, 2); k.R = Enk(k.W, k.H); return k; // hap biçimi
    }
    // Brave'in 8 piksel köşeli zemininin hapın dışında kalan payı (0-1); tas: ne kadar dışarısı da örtülür (adres çubuğunun odak çerçevesi)
    float Tasan(Kutu k, float x, float y, float tas = 1.5f) {
        if (Math.Abs(x - k.X) > k.W + tas || Math.Abs(y - k.Y) > k.H + tas) return 0;
        float a, b, hap = Sinirla(.5f - k.Uzaklik(x, y, out a, out b)); if (hap >= 1) return 0;
        k.R = Enk(8 * olcek, k.R); return (1 - hap) * Sinirla(tas - k.Uzaklik(x, y, out a, out b));
    }

    // Cam başına yalnız x'e bağlı değerler; piksel döngüsünde yeniden hesaplanmaz
    class Sutun { public float[] Ust = new float[0], Alt, Havuz, Sizinti, R, G, B; }
    readonly Sutun sutunA = new Sutun(), sutunB = new Sutun(); float[] lekeX = new float[0]; readonly float[] sonme = new float[1024]; // sonme: camın dışına sızan ışığın uzaklıkla azalması
    void SutunKur(Sutun s, Kutu E, int X, int W) {
        if (s.Ust.Length < W) { int n = W + 256; s.Ust = new float[n]; s.Alt = new float[n]; s.Havuz = new float[n]; s.Sizinti = new float[n]; s.R = new float[n]; s.G = new float[n]; s.B = new float[n]; }
        for (int x = 0; x < W; x++) {
            float u0 = (X + x + .5f - E.X + E.W) / (2 * E.W), orta = 2 * u0 - 1, gu = (u0 - .20f) / .26f, ga = (u0 - .78f) / .30f; // üst solda beyaz, karşı köşede renkli parlama
            float gecis = Sinirla(u0); gecis = gecis * gecis * (3 - 2 * gecis);
            float r = renk[0] + (renk[3] - renk[0]) * gecis, g = renk[1] + (renk[4] - renk[1]) * gecis, b = renk[2] + (renk[5] - renk[2]) * gecis;
            float kis = Enk(1, .62f / Enb(.2126f * r + .7152f * g + .0722f * b, .01f));
            s.Ust[x] = .22f + .78f * Us(-gu * gu); s.Alt[x] = .30f + .70f * Us(-ga * ga); s.Havuz[x] = 1 - .55f * orta * orta; s.Sizinti[x] = 1 - .5f * orta * orta;
            s.R[x] = r * kis; s.G[x] = g * kis; s.B[x] = b * kis;
        }
    }

    unsafe void Ciz() {
        float o = olcek, pay = PAY * o, g = Sinirla(gezenGuc.X), kay = 16 * o;
        Kutu A = KutuYap(cam, 1.3f * bas.X * o), B = KutuYap(gezen, 6 * (1 - g) * o);
        float cek = Enk(Enb(iz.X - A.X, -80 * o), 80 * o); // kuyruk yetişene kadar cam sıvı gibi uzar ve incelir
        A.X += cek / 2; A.W += Math.Abs(cek) / 2; A.H = Enb(A.H - Math.Abs(cek) * .05f, 2); A.R = Enk(A.R, A.H);
        bool iki = g > .01f;
        Kutu yer = new Kutu { X = cam[0].Hedef + cam[2].Hedef / 2, Y = cam[1].Hedef + cam[3].Hedef / 2, W = Enb(cam[2].Hedef / 2 - 3 * o, 2), H = Enb(cam[3].Hedef / 2 - 4 * o, 2) }; yer.R = Enk(yer.W, yer.H);
        float otur = zemin == null ? 0 : 1 - Sinirla(Math.Abs(A.X - yer.X) / (6 * o)); // cam yoldayken örtme
        float sol = A.X - A.W, sag = A.X + A.W, ust = A.Y - A.H, alt = A.Y + A.H;
        if (iki) { sol = Enk(sol, B.X - B.W); sag = Enb(sag, B.X + B.W); ust = Enk(ust, B.Y - B.H); alt = Enb(alt, B.Y + B.H); }
        int X = (int)Math.Floor(sol - pay), Y = (int)Math.Floor(ust - kay / 4 - 2), W = (int)(sag + pay) - X + 2, H = (int)(alt + pay) - Y + 2;
        float fx = isikX.X, fy = isikY.X, fg = Sinirla(isikGuc.X);
        float kenar = Enk(12 * o, A.H), kalin = 16 * o;
        if (camY != null) { if (!CizCamGpu(A, B, yer, g, iki, otur, pay, kay, kenar, kalin)) GpuDustu(); return; }
        // DIB'e doğrudan yazılır: GDI+ alfa 0 olan renkli pikselleri siler
        if (W > camBoy.Width || H > camBoy.Height) {
            if (camDc != IntPtr.Zero) { DeleteDC(camDc); DeleteObject(camBmp); }
            camBoy = new Size(Enb(W + 200, camBoy.Width), Enb(H + 20, camBoy.Height)); var bilgi = new BITMAPINFO { Boy = 40, W = camBoy.Width, H = -camBoy.Height, Planes = 1, Bit = 32 };
            camDc = CreateCompatibleDC(IntPtr.Zero); camBmp = CreateDIBSection(camDc, ref bilgi, 0, out camVeri, IntPtr.Zero, 0); SelectObject(camDc, camBmp); if (camBmp == IntPtr.Zero) camBoy = Size.Empty;
        }
        if (camBmp != IntPtr.Zero) {
            int gen = camBoy.Width; RtlZeroMemory(camVeri, (IntPtr)(gen * H * 4));
            SutunKur(sutunA, A, X, W); if (iki) SutunKur(sutunB, B, X, W);
            if (lekeX.Length < W) lekeX = new float[W + 256];
            for (int x = 0; x < W; x++) { float dx = (X + x + .5f - fx) / (46 * o); lekeX[x] = Us(-dx * dx); } // fareyi izleyen ışık
            int sonmeN = Enk((int)(pay * 8) + 2, sonme.Length); for (int i = 0; i < sonmeN; i++) sonme[i] = Us(-i / 8f / (5 * o)) * Sinirla((pay - i / 8f) / pay);
            float dolu = guc * (1 + .6f * ses), disGuc = .30f + 1.1f * ses, ucA = yer.W - yer.R - 1, ucB = B.W - B.R - 1;
            // İki camın arasındaki boşluk atlanır
            int bos0 = W, bos1 = W;
            if (iki) { Kutu l = A.X < B.X ? A : B, r = A.X < B.X ? B : A; bos0 = (int)(l.X + l.W + pay) + 2 - X; bos1 = (int)(r.X - r.W - pay) - 2 - X; }
            // Camın düz orta bölümünde uzaklık satır boyunca aynıdır; öbür camın etkisi buraya ulaşmaz
            float etki = pay + kay;
            int etkiB0 = iki ? (int)(B.X - B.W - etki) - X - 1 : W, etkiB1 = iki ? (int)(B.X + B.W + etki) - X + 2 : W; // ikinci cam bunun dışını değiştirmez
            for (int y = 0; y < H; y++) {
                byte* p = (byte*)camVeri + y * gen * 4;
                int ortaA0, ortaA1, ortaB0 = -1, ortaB1 = -1; float gy = Y + y + .5f, araA = kay + 1 + Enb(Math.Abs(gy - A.Y) - A.H, 0), araB = kay + 1 + Enb(Math.Abs(gy - B.Y) - B.H + (1 - g) * 10 * o, 0);
                Aralik(A, iki, B, araA, X, W, out ortaA0, out ortaA1); if (iki) Aralik(B, true, A, araB, X, W, out ortaB0, out ortaB1);
                if (otur > 0) { ortaA0 = Enb(ortaA0, (int)Math.Ceiling(yer.X - ucA) - X + 1); ortaA1 = Enk(ortaA1, (int)(yer.X + ucA) - X - 1); }
                float dikA = Sinirla((gy - A.Y + A.H) / (2 * A.H)), dikB = Sinirla((gy - B.Y + B.H) / (2 * B.H)), dA = (1 - dikA) / .42f, dB = (1 - dikB) / .42f;
                float havuzA = Us(-dA * dA), havuzB = Us(-dB * dB), ly = (gy - fy) / (30 * o), lekeY = fg * Us(-ly * ly); // alttan giren ışık havuzu
                for (int x = 0; x < W; x++, p += 4) {
                    if (x == ortaA0 && ortaA1 > x) { Orta(p, x, ortaA1, y, A, gy, 0, sutunA, dikA, havuzA, lekeY, dolu, disGuc, pay, kenar, kalin); p += (ortaA1 - x) * 4; x = ortaA1; }
                    if (x == ortaB0 && ortaB1 > x) { Orta(p, x, ortaB1, y, B, gy, (1 - g) * 10 * o, sutunB, dikB, havuzB, lekeY, dolu * .42f * g, disGuc, pay, kenar, kalin); p += (ortaB1 - x) * 4; x = ortaB1; }
                    if (x == bos0 && bos1 > x) { p += (bos1 - x) * 4; x = bos1; }
                    float gx = X + x + .5f, nx, ny, d = A.Uzaklik(gx, gy, out nx, out ny), canlilik = 1; bool ikinci = false;
                    if (x >= etkiB0 && x < etkiB1) { // yumuşak birleşim: yaklaşan iki cam sıvı gibi kaynaşır
                        float mx, my, b = B.Uzaklik(gx, gy, out mx, out my) + (1 - g) * 10 * o, fark = Enb(kay - Math.Abs(d - b), 0) / kay, az = fark / 2;
                        float payB = b < d ? 1 - az : az; // pikselde ikinci camın payı
                        ikinci = b < d;
                        nx += (mx - nx) * payB; ny += (my - ny) * payB; d = Enk(d, b) - fark * fark * kay / 4;
                        canlilik = 1 + (.42f * g - 1) * payB;
                    }
                    if (d > pay) continue;
                    Sutun s = ikinci ? sutunB : sutunA; float dik = ikinci ? dikB : dikA;
                    if (d > .5f) { // camın dışı
                        if (dik > 0) {
                            float si = disGuc * sonme[Enk((int)(d * 8), 1023)] * dik * dik * s.Sizinti[x], ku = (((x * 73 ^ y * 151) * 37 & 63) / 64f) / 255, tu = dolu * canlilik, r0 = si * s.R[x], g0 = si * s.G[x], b0 = si * s.B[x];
                            p[2] = (byte)(Enk(r0 * tu + (r0 > .004f ? ku : 0), 1) * 255); p[1] = (byte)(Enk(g0 * tu + (g0 > .004f ? ku : 0), 1) * 255); p[0] = (byte)(Enk(b0 * tu + (b0 > .004f ? ku : 0), 1) * 255);
                        }
                        goto kose;
                    }
                    float ic = Sinirla(.5f - d), egim = 0, ustIsik = 0, altIsik = 0, ters = 0, yuz = 0, boyN = 0;
                    if (d > -kenar) { // düz iç bölgede eğim yoktur
                        float t = Enb(-d / kenar, .02f), q = 1 - t, k = 1 - q * q * q * q, kok = (float)Math.Sqrt(Math.Sqrt(k)), yan = -(nx * .42f + ny * .907f); // ana ışık üstten, biraz soldan
                        boyN = Enk((float)Math.Sqrt(nx * nx + ny * ny), 1); float eg = kalin / kenar * q * q * q / (kok * kok * kok) * boyN;
                        egim = eg / (float)Math.Sqrt(1 + eg * eg); yuz = Enb(yan, 0); ters = Enb(-yan, 0);
                        ustIsik = yuz * yuz * s.Ust[x]; altIsik = ters * s.Alt[x];
                    }
                    float leke = lekeX[x] * lekeY, parilti = Sinirla(1 - dik / .46f), beyaz = .022f + .075f * parilti * parilti + .20f * egim * egim * egim * yuz + .05f * leke;
                    float renkGuc = .035f + .26f * (ikinci ? havuzB : havuzA) * s.Havuz[x] + .34f * egim * egim * (.15f + .85f * ters) + .10f * leke;
                    float sizinti = d < -1 ? 0 : (1 - ic) * disGuc * (d > 0 ? sonme[Enk((int)(d * 8), 1023)] : 1) * dik * dik * s.Sizinti[x];
                    float tum = dolu * canlilik, kum = (((x * 73 ^ y * 151) * 37 & 63) / 64f) / 255; // kum: koyu geçişte bantlaşmayı önler
                    float cr = .10f + .60f * altIsik, cb = .06f + .80f * ustIsik + .34f * altIsik * altIsik + .45f * leke;
                    for (int c = 0; c < 3; c++) {
                        float r = c == 0 ? s.R[x] : c == 1 ? s.G[x] : s.B[x];
                        float cizgi = boyN > 0 ? Sinirla((1.5f * o + d + (c - 1) * .22f * o) / (1.15f * o)) * boyN : 0; // kanallar hafif kayık: kenarda ince renk saçılması
                        float f = ic * (r * (renkGuc + cizgi * cr) + beyaz + cizgi * cb) + sizinti * r;
                        p[2 - c] = (byte)(Enk(f * tum + (f > .004f ? kum : 0), 1) * 255);
                    }
                    // p[3] = 0 kalır: ışık eklenir, altındaki yazı silinmez. Yalnız taşan köşeler şerit rengiyle örtülür
                    kose: float ort = otur > 0 && Math.Abs(gx - yer.X) > ucA ? otur * Tasan(yer, gx, gy) : 0; if (iki && zemin != null && Math.Abs(gx - B.X) > ucB) ort = Enb(ort, g * Tasan(B, gx, gy));
                    if (ort > 0) Ort(p, ort, zemin[0]);
                }
            }
            var boy = new Size(W, H); var kaynak = Point.Empty; var konum = new Point(braveKonum.X + X, braveKonum.Y + Y);
            var karisim = new BLEND { Alpha = 255, Format = 1 };
            UpdateLayeredWindow(Handle, IntPtr.Zero, ref konum, ref boy, camDc, ref kaynak, 0, ref karisim, 2);
        }
    }
    IntPtr camDc, camBmp, camVeri; Size camBoy;
    static void Aralik(Kutu k, bool iki, Kutu oteki, float etki, int X, int W, out int x0, out int x1) {
        float sol = k.X - k.W + k.R, sag = k.X + k.W - k.R;
        if (iki) { if (oteki.X >= k.X) sag = Enk(sag, oteki.X - oteki.W - etki); else sol = Enb(sol, oteki.X + oteki.W + etki); }
        x0 = Enb((int)Math.Ceiling(sol) - X + 1, 0); x1 = Enk((int)sag - X - 1, W - 1);
    }
    // Ciz'deki piksel hesabının aynısı; satır boyunca değişmeyenler bir kez hesaplanır
    unsafe void Orta(byte* p, int x, int son, int y, Kutu k, float gy, float ek, Sutun s, float dik, float havuz, float lekeY, float tum, float disGuc, float pay, float kenar, float kalin) {
        float o = olcek, nx, ny, d = k.Uzaklik(k.X, gy, out nx, out ny) + ek; if (d > pay || (d > .5f && dik <= 0)) return;
        float ic = Sinirla(.5f - d), siz = d < -1 ? 0 : (1 - ic) * disGuc * (d > 0 ? sonme[Enk((int)(d * 8), 1023)] : 1) * dik * dik;
        float egim = 0, ters = 0, yuz = 0, kr = 0, kg = 0, kb = 0;
        if (d > -kenar) {
            float t = Enb(-d / kenar, .02f), q = 1 - t, kok = (float)Math.Sqrt(Math.Sqrt(1 - q * q * q * q)), eg = kalin / kenar * q * q * q / (kok * kok * kok);
            egim = eg / (float)Math.Sqrt(1 + eg * eg); yuz = Enb(-ny * .907f, 0); ters = Enb(ny * .907f, 0);
            float e = 1.5f * o + d, a = 1.15f * o; kr = Sinirla((e - .22f * o) / a); kg = Sinirla(e / a); kb = Sinirla((e + .22f * o) / a);
        }
        float parilti = Sinirla(1 - dik / .46f), beyaz0 = .022f + .075f * parilti * parilti + .20f * egim * egim * egim * yuz, guc0 = .035f + .34f * egim * egim * (.15f + .85f * ters), h0 = .26f * havuz, ust = .80f * yuz * yuz;
        for (; x < son; x++, p += 4) {
            float leke = lekeX[x] * lekeY, alt = ters * s.Alt[x], renkGuc = ic * (guc0 + h0 * s.Havuz[x] + .10f * leke) + siz * s.Sizinti[x], beyaz = ic * (beyaz0 + .05f * leke), kum = (((x * 73 ^ y * 151) * 37 & 63) / 64f) / 255;
            float cr = ic * (.10f + .60f * alt), cb = ic * (.06f + ust * s.Ust[x] + .34f * alt * alt + .45f * leke);
            float r = s.R[x] * (renkGuc + kr * cr) + beyaz + kr * cb, g = s.G[x] * (renkGuc + kg * cr) + beyaz + kg * cb, b = s.B[x] * (renkGuc + kb * cr) + beyaz + kb * cb;
            p[2] = (byte)(Enk(r * tum + (r > .004f ? kum : 0), 1) * 255); p[1] = (byte)(Enk(g * tum + (g > .004f ? kum : 0), 1) * 255); p[0] = (byte)(Enk(b * tum + (b > .004f ? kum : 0), 1) * 255);
        }
    }

    static unsafe void Ort(byte* p, float ort, Color z) {
        p[0] = (byte)Enk(p[0] + z.B * ort, 255); p[1] = (byte)Enk(p[1] + z.G * ort, 255); p[2] = (byte)Enk(p[2] + z.R * ort, 255); p[3] = (byte)(ort * 255);
    }

    // ---- Üst çubuk: şekil bir kez hesaplanır, renk değişince yalnız yeniden boyanır ----
    bool CubukKur(Durum d) {
        string anahtar = d.Cubuk == null ? null : olcek + "|" + d.SayfaUst + "|" + string.Join("|", d.Cubuk);
        if (anahtar == cubukAnahtar) return false;
        cubukAnahtar = anahtar; cubukRenk = null;
        if (anahtar == null) return false;
        float o = olcek; var tum = d.Cubuk[0];
        float alt = d.SayfaUst >= tum.Bottom - 4 && d.SayfaUst < tum.Bottom + 60 * o ? d.SayfaUst : tum.Bottom; // yer imi çubuğu da içeride
        adresYer = d.Cubuk[1]; var y0 = cubukYer = Rectangle.Round(RectangleF.FromLTRB(tum.X, tum.Y, tum.Right, alt)); int W = y0.Width, H = y0.Height;
        if (cubukDepo[0] == null || cubukDepo[0].Length != W * H) for (int n = 0; n < 5; n++) cubukDepo[n] = new float[W * H];
        var beyaz = cubukDepo[0]; var renkM = cubukDepo[1]; cubukCam = cubukDepo[2]; cubukKenar = cubukDepo[3]; cubukOrt = cubukDepo[4]; for (int n = 2; n < 5; n++) Array.Clear(cubukDepo[n], 0, W * H);
        for (int y = 0, i = 0; y < H; y++) { // sayfanın ışığı alttan yukarı sızar
            float v = (H - y - .5f) / (.55f * H), satir = .20f * Us(-v * v) + (y >= H - o ? .25f : 0);
            for (int x = 0; x < W; x++, i++) { renkM[i] = satir; beyaz[i] = ((x * 73 ^ y * 151) * 37 & 63) / 64f / 255; }
        }
        for (int n = 1; n < d.Cubuk.Length; n++) {
            var r = d.Cubuk[n]; bool adres = n == 1;
            var k = new Kutu { X = r.X + r.Width / 2, Y = r.Y + r.Height / 2, W = r.Width / 2, H = r.Height / 2 }; k.R = Enk(k.W, k.H);
            float pay = 6 * o, kuvvet = adres ? 1 : r.Y >= tum.Bottom - 1 ? .5f : .7f;
            for (int y = Enb((int)(r.Y - pay) - y0.Y, 0); y < Enk(r.Bottom + pay - y0.Y, H); y++)
                for (int x = Enb((int)(r.X - pay) - y0.X, 0); x < Enk(r.Right + pay - y0.X, W); x++) {
                    float nx, ny, gx = y0.X + x + .5f, gy = y0.Y + y + .5f, e = k.Uzaklik(gx, gy, out nx, out ny);
                    if (e > pay) continue;
                    int i = y * W + x; cubukOrt[i] = Enb(cubukOrt[i], Tasan(k, gx, gy, adres ? .5f + 3 * o : 1.5f)); float ic = Sinirla(.5f - e), u = (gx - r.X) / r.Width, dik = Sinirla((gy - r.Y) / r.Height);
                    float yan = -(nx * .42f + ny * .907f), yuz = Enb(yan, 0), ters = Enb(-yan, 0);
                    float gu = (u - .18f) / .24f, ga = (u - .80f) / .28f, ustIsik = yuz * yuz * (.25f + .75f * Us(-gu * gu)), altIsik = ters * (.30f + .70f * Us(-ga * ga));
                    float cizgi = Sinirla((1.4f * o + e) / (1.1f * o)), derin = (1 - dik) / .45f, parilti = Sinirla(1 - dik / .5f);
                    cubukCam[i] = Enb(cubukCam[i], ic); cubukKenar[i] = Enb(cubukKenar[i], ic * cizgi);
                    beyaz[i] += ic * kuvvet * (.012f + .05f * parilti * parilti + cizgi * (.05f + .55f * ustIsik + .20f * altIsik * altIsik));
                    renkM[i] = renkM[i] * (1 - .6f * ic) + ic * kuvvet * (.03f + .20f * Us(-derin * derin) + cizgi * (.08f + .50f * altIsik))
                        + (e < -1 ? 0 : (1 - ic) * .14f * kuvvet * dik * dik * Us(-Enb(e, 0) / (3 * o)) * Sinirla((pay - e) / pay));
                }
        }
        cubukBeyaz = beyaz; cubukRenk = renkM; cubukDoku = true; return true;
    }

    readonly float[][] cubukDepo = new float[5][]; float[] cubukLeke = new float[0];
    IntPtr cubukDc, cubukBmp, cubukVeri; Size cubukBoy; float sonIsik;
    unsafe void CizCubuk(bool yalnizIsik = false) { // yalnizIsik: renk aynı, yalnız fareyi izleyen ışık oynadı
        if (cubukRenk == null) return;
        if (cubukY != null) { if (!CizCubukGpu()) GpuDustu(); return; }
        int W = cubukYer.Width, H = cubukYer.Height; var ton = new float[W * 3];
        for (int x = 0; x < W; x++) {
            float g = (x + .5f) / W, lum = 0; g = g * g * (3 - 2 * g);
            for (int c = 0; c < 3; c++) { float r = ton[x * 3 + c] = renk[c] + (renk[c + 3] - renk[c]) * g; lum += (c == 1 ? .7152f : c == 0 ? .2126f : .0722f) * r; }
            for (int c = 0; c < 3; c++) ton[x * 3 + c] *= Enk(1, .62f / Enb(lum, .01f)) * guc * 255;
        }
        if (cubukBoy != cubukYer.Size) {
            if (cubukDc != IntPtr.Zero) { DeleteDC(cubukDc); DeleteObject(cubukBmp); }
            var bilgi = new BITMAPINFO { Boy = 40, W = W, H = -H, Planes = 1, Bit = 32 }; cubukDc = CreateCompatibleDC(IntPtr.Zero);
            cubukBmp = CreateDIBSection(cubukDc, ref bilgi, 0, out cubukVeri, IntPtr.Zero, 0); SelectObject(cubukDc, cubukBmp); cubukBoy = cubukBmp == IntPtr.Zero ? Size.Empty : cubukYer.Size; yalnizIsik = false;
        }
        if (cubukBmp == IntPtr.Zero) return;
        float fg = Sinirla(cubukGuc.X), fx = isikX.X - cubukYer.X, fy = isikY.X - cubukYer.Y, ex = 170 * olcek;
        float yuk = Sinirla(yukGuc.X), yx = adresYer.X - cubukYer.X + (adresYer.Width + 240 * olcek) * (float)(saat.Elapsed.TotalSeconds % 1.5 / 1.5) - 120 * olcek; int ay = (int)(adresYer.Bottom - cubukYer.Y), as0 = (int)(adresYer.X - cubukYer.X), as1 = (int)(adresYer.Right - cubukYer.X);
        int x0 = yalnizIsik ? Enb((int)(Enk(fx, sonIsik) - ex) - 1, 0) : 0, x1 = yalnizIsik ? Enk((int)(Enb(fx, sonIsik) + ex) + 2, W) : W; sonIsik = fx;
        if (x1 <= x0) return;
        if (cubukLeke.Length < W) cubukLeke = new float[W];
        if (fg > 0) for (int x = x0; x < x1; x++) { float dx = (x - fx) / (62 * olcek); cubukLeke[x] = Us(-dx * dx); }
        for (int y = 0; y < H; y++) {
            int i = y * W + x0; byte* p = (byte*)cubukVeri + i * 4; float ly = (y - fy) / (30 * olcek), lekeY = fg * Us(-ly * ly);
            for (int x = x0; x < x1; x++, i++, p += 4) {
                float b = cubukBeyaz[i] * guc * 255, r = cubukRenk[i];
                if (lekeY > .002f && Math.Abs(x - fx) < ex && cubukCam[i] > 0) { // camın içinde fareyi izleyen ışık
                    float leke = lekeY * cubukLeke[x];
                    b += leke * (.05f * cubukCam[i] + .42f * cubukKenar[i]) * guc * 255; r += leke * (.20f * cubukCam[i] + .45f * cubukKenar[i]);
                }
                if (yuk > 0 && y < ay && x >= as0 && x < as1 && cubukCam[i] > 0) { // yüklenirken adres çubuğundan geçen ışık
                    float dx = (x - yx) / ((x > yx ? 34 : 95) * olcek), dalga = yuk * Us(-dx * dx);
                    b += dalga * (.03f * cubukCam[i] + .45f * cubukKenar[i]) * guc * 255; r += dalga * (.38f * cubukCam[i] + .8f * cubukKenar[i]);
                }
                for (int c = 0; c < 3; c++) p[2 - c] = (byte)Enk(b + r * ton[x * 3 + c], 255);
                p[3] = 0; if (cubukOrt[i] > 0 && zemin != null) Ort(p, cubukOrt[i], zemin[1]);
            }
        }
        Point konum = new Point(braveKonum.X + cubukYer.X, braveKonum.Y + cubukYer.Y), kaynak = Point.Empty; var boy = cubukYer.Size; var karisim = new BLEND { Alpha = 255, Format = 1 }; var kirli = new RECT { l = x0, r = x1, b = H };
        var u = new ULWBILGI { Boy = Marshal.SizeOf(typeof(ULWBILGI)), Konum = &konum, Olcu = &boy, Dc = cubukDc, Kaynak = &kaynak, Karisim = &karisim, Bayrak = 2, Kirli = &kirli };
        UpdateLayeredWindowIndirect(cubuk.Handle, ref u);
    }

    // ---- Pencere kenarı: Brave penceresini yuvarlak keser, kesiğin üstüne cam çizgi ve gölge çizer ----
    void KenarKur() {
        if (!IsWindow(brave) || IsIconic(brave)) { KenarGoster(0); ShowWindow(tutamak.Handle, 0); kenarAnahtar = null; return; }
        RECT w; GetWindowRect(brave, out w); uint dpi = GetDpiForWindow(brave);
        int c = GetSystemMetricsForDpi(32, dpi) + GetSystemMetricsForDpi(92, dpi) - 1; // görünmez boyutlandırma kenarı; üstte yoktur
        var ekran = Screen.FromHandle(brave).Bounds;
        bool tam = IsZoomed(brave) || (w.l <= ekran.Left && w.t <= ekran.Top && w.r >= ekran.Right && w.b >= ekran.Bottom);
        string anahtar = brave + "|" + (w.r - w.l) + "|" + (w.b - w.t) + "|" + tam + kose + olcek + gorunur;
        if (anahtar == kenarAnahtar) {
            RECT b; var pay = new RECT(); // Brave çerçeve payını ve dikdörtgen bölgesini kendi geri koyabilir: payı sıfırla, gerekirse yeniden kes
            if (kesilen.Contains(brave) && (DwmExtendFrameIntoClientArea(brave, ref pay) != 0 | GetWindowRgnBox(brave, out b) == 0 || b.l != kenarYer.X || b.r != kenarYer.Right || b.b != kenarYer.Bottom)) Kes();
            for (int i = 0; i < 4; i++) { var q = KenarParca(i); SetWindowPos(kenar[i].Handle, IntPtr.Zero, w.l + kenarYer.X - GOLGE + q.X, w.t + kenarYer.Y - GOLGE + q.Y, 0, 0, 0x1 | 0x4 | 0x10); } SetWindowPos(tutamak.Handle, IntPtr.Zero, w.l, w.t, 0, 0, 0x1 | 0x4 | 0x10); return; }
        kenarAnahtar = anahtar; kenarYer = new Rectangle(c, 0, w.r - w.l - 2 * c, w.b - w.t - c);
        if (IsZoomed(brave)) { kenarYer = Rectangle.Intersect(Rectangle.FromLTRB(w.l, w.t, w.r, w.b), Screen.FromHandle(brave).WorkingArea); kenarYer.Offset(-w.l, -w.t); } // büyütülmüş pencere ekrandan taşar
        // Kesilmeyen büyütülmüş pencereyi Windows ekrana ayrı katmandan basar, cam ekranda görünmez (ekran görüntüsünde görünür)
        if (IsZoomed(brave) ? gorunur : !tam && kose > 8) {
            int r = (int)(2 * kose * olcek), kapali = 1; var sifir = new RECT();
            // Windows kesilen köşeyi kendi çerçeve rengiyle doldurmasın
            DwmSetWindowAttribute(brave, 38, ref kapali, 4); DwmSetWindowAttribute(brave, 2, ref kapali, 4); DwmExtendFrameIntoClientArea(brave, ref sifir);
            Kes(); kesilen.Add(brave);
            if (!tam) using (var yol = new System.Drawing.Drawing2D.GraphicsPath()) {
                int W = w.r - w.l, H = w.b - w.t; float q = r, x0 = c + 1, x1 = kenarYer.Right - 1, y1 = kenarYer.Bottom - 1;
                yol.AddArc(x0, 0, q, q, 180, 90); yol.AddArc(x1 - q, 0, q, q, 270, 90); yol.AddArc(x1 - q, y1 - q, q, q, 0, 90); yol.AddArc(x0, y1 - q, q, q, 90, 90); yol.CloseFigure();
                var halka = new Region(new Rectangle(0, 0, W, H)); halka.Exclude(yol);
                tutamak.Brave = brave; tutamak.Bounds = new Rectangle(w.l, w.t, W, H); var eski = tutamak.Region; tutamak.Region = halka; if (eski != null) eski.Dispose();
            }
        } else if (kesilen.Remove(brave)) Birak(brave);
        ShowWindow(tutamak.Handle, !tam && kesilen.Contains(brave) && gorunur ? 8 : 0);
        braveKonum = new Point(w.l, w.t); CizKenar(); KenarGoster(!gorunur || (tam && !(IsZoomed(brave) && kose > 8)) ? 0 : 8);
    }

    void Kes() { // bölge verildikten sonra Windows'undur, silinmez
        int r = kose > 8 ? (int)(2 * kose * olcek) : 4;
        SetWindowRgn(brave, CreateRoundRectRgn(kenarYer.X, kenarYer.Y, kenarYer.Right + 1, kenarYer.Bottom + 1, r, r), true);
    }
    static void Birak(IntPtr h) {
        int acik = 0; var ust = new RECT { t = 1 };
        SetWindowRgn(h, IntPtr.Zero, true); DwmSetWindowAttribute(h, 2, ref acik, 4); DwmSetWindowAttribute(h, 38, ref acik, 4); DwmExtendFrameIntoClientArea(h, ref ust);
    }

    const int GOLGE = 20;
    void KenarGoster(int n) { foreach (var k in kenar) ShowWindow(k.Handle, n); }
    int KenarSerit { get { return GOLGE + (int)(Math.Max(kose, 10) * olcek) + 2; } }
    // Tam ekran tek pencere yerine dört ince şerit: üst, alt, sol, sağ
    Rectangle KenarParca(int i) {
        int W = kenarYer.Width + 2 * GOLGE, H = kenarYer.Height + 2 * GOLGE, s = Math.Min(KenarSerit, Math.Min(W, H) / 2);
        return i == 0 ? new Rectangle(0, 0, W, s) : i == 1 ? new Rectangle(0, H - s, W, s) : new Rectangle(i == 2 ? 0 : W - s, s, s, Math.Max(H - 2 * s, 1));
    }
    unsafe void CizKenar(int tek = -1) { // tek: yalnız o şerit
        bool buyuk = IsZoomed(brave); // büyütülmüşte köşenin dışı siyaha boyanır, gölge yoktur
        if (kenarAnahtar == null || !gorunur || (buyuk && kose <= 8)) return;
        float o = olcek; int W = kenarYer.Width + 2 * GOLGE, H = kenarYer.Height + 2 * GOLGE;
        var k = new Kutu { X = W / 2f, Y = H / 2f, W = kenarYer.Width / 2f, H = kenarYer.Height / 2f, R = kose * o };
        IntPtr ekran = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(ekran);
        int kose0 = KenarSerit;
        for (int n = 0; n < 4; n++) {
            if (tek >= 0 && n != tek) continue;
            var q = KenarParca(n); var bilgi = new BITMAPINFO { Boy = 40, W = q.Width, H = -q.Height, Planes = 1, Bit = 32 };
            IntPtr veri, bmp = CreateDIBSection(dc, ref bilgi, 0, out veri, IntPtr.Zero, 0);
            if (bmp == IntPtr.Zero) continue;
            for (int y = q.Top; y < q.Bottom; y++) {
                byte* p = (byte*)veri + ((y - q.Top) * q.Width - q.Left) * 4;
                bool icBos = n < 2 && Enk(y, H - 1 - y) - GOLGE > 9 * o + 1; // pencerenin içi boş
                for (int x = q.Left; x < q.Right; x++) {
                    if (icBos && x == kose0 && W - kose0 > x) x = W - kose0;
                    float nx, ny, d = k.Uzaklik(x + .5f, y + .5f, out nx, out ny); if (d < -9 * o || (buyuk && (x < GOLGE || y < GOLGE || x >= W - GOLGE || y >= H - GOLGE))) continue;
                    float u = Sinirla((x - GOLGE) / (float)kenarYer.Width), gc = u * u * (3 - 2 * u), yan = -(nx * .42f + ny * .907f), yuz = Enb(yan, 0), ters = Enb(-yan, 0), gu = (u - .2f) / .25f;
                    float hat = Sinirla(1.25f * o - Math.Abs(d + .5f * o)), disi = Sinirla(d + .5f), sg = Enb(d, 0) / (9 * o); // hat, kesiğin tırtığını örter
                    float golge = buyuk ? disi : disi * .34f * Us(-sg * sg) * (.55f + .45f * y / H) * Sinirla((GOLGE - d) / 6), ic = (1 - disi) * .13f * Us(d / (3 * o));
                    float beyaz = .07f + .42f * yuz * yuz * (.25f + .75f * Us(-gu * gu));
                    for (int c = 0; c < 3; c++) {
                        float r = (renk[c] + (renk[c + 3] - renk[c]) * gc) * Enk(guc, 1);
                        p[x * 4 + 2 - c] = (byte)(Enk(hat * (beyaz + r * (.30f + .40f * ters)) + (1 - hat) * ic * r, 1) * 255);
                    }
                    p[x * 4 + 3] = (byte)(Sinirla(hat + (1 - hat) * golge) * 255);
                }
            }
            IntPtr eski = SelectObject(dc, bmp);
            var boy = q.Size; var kaynak = Point.Empty; var konum = new Point(braveKonum.X + kenarYer.X - GOLGE + q.X, braveKonum.Y + kenarYer.Y - GOLGE + q.Y);
            var karisim = new BLEND { Alpha = 255, Format = 1 };
            UpdateLayeredWindow(kenar[n].Handle, ekran, ref konum, ref boy, dc, ref kaynak, 0, ref karisim, 2);
            SelectObject(dc, eski); DeleteObject(bmp);
        }
        DeleteDC(dc); ReleaseDC(IntPtr.Zero, ekran);
    }

    // ---- Windows API ----
    struct RECT { public int l, t, r, b; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int Boy, W, H; public short Planes, Bit; public int Sikistirma, Resim, X, Y, Kullanilan, Onemli, Renk; }
    unsafe struct ULWBILGI { public int Boy; public IntPtr Ekran; public Point* Konum; public Size* Olcu; public IntPtr Dc; public Point* Kaynak; public int Renk; public BLEND* Karisim; public int Bayrak; public RECT* Kirli; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindowIndirect(IntPtr h, ref ULWBILGI u);
    delegate void WinEventProc(IntPtr k, uint o, IntPtr h, int nesne, int cocuk, uint t, uint z);
    delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr p);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEventProc f, uint p, uint t, uint g);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr e, ref Point k, ref Size b, IntPtr s, ref Point sp, int renk, ref BLEND a, int f);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref BITMAPINFO b, uint k, out IntPtr v, IntPtr s, uint o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr d, int m);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint r);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjects(uint n, IntPtr h, bool hepsi, uint ms, uint ne);
    [DllImport("kernel32.dll")] static extern void RtlZeroMemory(IntPtr p, IntPtr n);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, ref bool c, uint d);
    struct LASTINPUT { public uint Boy, An; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT g);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr bolge, bool ciz);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out RECT r);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int ne, ref int deger, int boy);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref RECT m);
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int ne, uint dpi);

    // Windows ses oturumları (Core Audio); kullanılmayan yöntemler yalnız sırayı korur
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDeviceEnumerator {
        void EnumAudioEndpoints(); [PreserveSig] int GetDefaultAudioEndpoint(int akis, int rol, out IMMDevice aygit); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDevice {
        [PreserveSig] int Activate(ref Guid id, int baglam, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionManager2 {
        void GetAudioSessionControl(); void GetSimpleAudioVolume(); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator liste); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionEnumerator {
        [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object oturum); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionControl2 {
        void GetState(); void GetDisplayName(); void SetDisplayName(); void GetIconPath(); void SetIconPath(); void GetGroupingParam(); void SetGroupingParam();
        void RegisterAudioSessionNotification(); void UnregisterAudioSessionNotification(); void GetSessionIdentifier(); void GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out uint pid); }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioMeterInformation {
        [PreserveSig] int GetPeakValue(out float tepe); }
}
