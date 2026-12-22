# Brave Liquid Glass

A liquid glass look for the Brave browser on Windows. It turns the active tab, address bar, buttons and bookmarks into glass that takes its colour from the page you are on.

![Brave tabs, address bar and bookmarks in liquid glass, changing colour with each page](docs/demo.webp)

**[Download BraveLG.exe](https://github.com/alacran-8/BraveLiquidGlass/releases/latest/download/BraveLG.exe)** · [Türkçe](#türkçe)

A Brave theme can only change flat colours. This is a small program that draws real glass over the browser window, so it can bend, glow and move.

- The glass slides between tabs and follows a tab while you drag it.
- A light sweeps the address bar while a page loads.
- The active tab pulses with the sound Brave is playing.
- The window gets rounder corners with a glass edge.

## Install

1. Open `BraveLG.exe`. Windows may show "Windows protected your PC" because the file is not signed: choose **More info**, then **Run anyway**.
2. Choose **Yes**.

You only do this once. From then on it starts with Windows, waits in the background and appears whenever Brave is open. It has no taskbar or tray icon and needs no administrator rights.

**Settings:** open **Brave Liquid Glass** from the Start menu. You can change the glass strength, window corners, colour, sound pulse and rendering, or turn off automatic start.

**Theme:** no theme is needed, the glass looks great on Brave's default dark theme. For the black background in the picture, in the same menu choose **Add the black theme...** and follow the three steps. Brave only accepts themes from outside the store by hand.

**Remove:** Windows Settings > Apps > Brave Liquid Glass. If you added the black theme, remove it in Brave's settings.

## Performance

**Rendering > Graphics card** lowers processor use while the glass moves and runs at the full refresh rate of the screen, but takes about 35 MB more memory. If the graphics card cannot be used, the glass falls back to the processor.

While a full-screen game or video covers the screen Brave is on, the glass stops working until you leave it.

## Privacy

It reads the colours of the visible page from the screen, in memory only. It reads the volume level of Brave's sound, not the sound itself. Nothing is saved or sent, and the program makes no network connections.

## Good to know

- Tested on Windows 11 with Brave's default theme in dark mode and with the black theme. Light mode, picture themes and vertical tabs are not tested yet.
- Only the Brave window in front has glass.

## Glass new tab page (optional)

Download the source code, open `brave://extensions`, turn on **Developer mode**, choose **Load unpacked** and select the `yeni-sekme` folder.

## Build it yourself

Run `cam-sekme/derle.ps1` in PowerShell. It uses the compiler that ships with Windows, so there is nothing to install.

## Türkçe

Windows'ta Brave tarayıcısı için sıvı cam (liquid glass) görünümü. Açık sekmeyi, adres çubuğunu, düğmeleri ve yer imlerini, bulunduğun sayfanın rengini alan cama çevirir.

**Kurulum:** [BraveLG.exe](https://github.com/alacran-8/BraveLiquidGlass/releases/latest/download/BraveLG.exe) dosyasını indir, aç, **Evet** de. Dosya imzasız olduğu için Windows uyarı gösterebilir: **Ek bilgi**, sonra **Yine de çalıştır**. Bunu yalnız bir kez yaparsın. Sonra Windows ile başlar, arkada bekler ve Brave açılınca görünür. Görev çubuğunda simgesi olmaz, yönetici izni istemez.

**Ayarlar:** Başlat menüsünden **Brave Liquid Glass**'ı aç. Tema gerekmez, Brave'in varsayılan koyu temasında çok iyi görünür. Resimdeki siyah zemini istersen aynı menüde **Siyah temayı ekle...** de ve üç adımı izle.

**Performans:** **Çizim > Ekran kartı** işlemci kullanımını azaltır ve ekranın tam hızında çalışır, ama yaklaşık 35 MB fazla bellek ister. Tam ekran oyun ya da video Brave'in ekranını kaplayınca cam, sen çıkana kadar durur.

**Kaldırma:** Windows Ayarlar > Uygulamalar > Brave Liquid Glass. Siyah temayı eklediysen onu Brave ayarlarından kaldır.

**Gizlilik:** Ekran renkleri yalnız bellekte işlenir. Sesin kendisi değil, yalnız şiddeti okunur. Hiçbir şey kaydedilmez ve gönderilmez.

## License

[MIT](LICENSE). This is an independent project and is not affiliated with Brave Software.
