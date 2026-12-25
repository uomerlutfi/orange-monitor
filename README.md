# Orange Monitor

Windows için sade sıcaklık ve sistem monitörü: işlemci, ekran kartı, VRAM, RAM, anakart ve diskler.

![Kart görünümü](ekran/kart.png)
![Liste görünümü](ekran/liste.png)

*Ekran görüntülerindeki değerler örnektir.*

## Özellikler

- Kart ve Liste görünümü, Değer / Min / Max
- Mini liste: her şeyin üstünde duran, istediğin yere sürüklenen küçük liste (dikey ya da yatay)
- Hayalet mod: tıklamalar mini listenin içinden geçer
- Sıcaklık uyarısı: çok ısınan satır mini listede kırmızı yanıp söner, istenirse ses çalar
- Windows ile başlama
- Arka plandayken sensörleri seyrek okur
- İnternete bağlanan kod içermez, veri toplamaz

## Kurulum

Releases sayfasından `OrangeMonitor-Setup.exe` dosyasını indirip çalıştır. 64 bit Windows ve .NET Framework 4.7.2 veya üstü gerekir.

- Sensörleri okumak için yönetici izni ister. CPU ve anakart değerleri için PawnIO sürücüsünü kurar.
- Dosya dijital imzalı değildir, Windows "bilinmeyen yayıncı" uyarısı gösterebilir.
- Hangi sensörlerin göründüğü donanıma bağlıdır.

## Kısayollar

| Tuş | İşlev |
| --- | --- |
| Ctrl+Shift+F9 | Mini listeyi göster / gizle |
| Ctrl+Shift+F10 | Hayalet mod aç / kapat |

Oyunda görünmesi için oyunu çerçevesiz pencere (borderless) modunda çalıştır.

## Derleme

Windows'da `derle.bat` dosyasına çift tıkla (kurulum dosyası için NSIS gerekir). Visual Studio ile `OrangeMonitor.csproj` de açılabilir.

## Kullanılan bileşenler

Sensörleri [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) okur. Tam liste: [LISANSLAR.txt](LISANSLAR.txt)

## Lisans

Orange Monitor kodu [MIT](LICENSE) lisanslıdır. Kullanılan bileşenler kendi lisanslarına tabidir.
