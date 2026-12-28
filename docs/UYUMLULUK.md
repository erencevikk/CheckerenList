# Uyumluluk ve test matrisi

## 29.12.2026 — v0.6.32 sürümü

- **261/261** otomatik test geçti: EFB paket testleri (loopback sayfası/ping/CORS, token'sız state 403, EFB başlığı, Host doğrulaması, Community klasörü doğrulama/seçim, kurulum/onarım/symlink/atomik kopya, paket sürümü uygulama sürümüyle eşit) ve pist başlangıcı regresyonları (kalkış sonrası erken alçalma, geç runway sinyali 45 sn, touch-and-go tırmanış profili, negatif sürüm bileşeni).
- Görsel denetim: EFB sayfası, Ayarlar EFB bölümü, açılış teklifi ve VR kneeboard görünümü `docs/gosterim/` altında; hy4-flash, mimo-v2.6-flash ve üst denetim claude-haiku-5-5 tarafından **TEMİZ** bulundu.
- **Kod denetimi:** hy4-flash, mimo-v2.6-flash, üst denetim claude-haiku-5-5 ve Antigravity Gemini (gemini-4-neon-high); bulgular düzeltildi (bkz. aşağıdaki 28.12.2026 bölümleri). Son Haiku turu: release önünde engel yok.
- **Paket:** `dist\CheckerenList-0.6.32-win-x64.zip` (245.304.268 bayt, SHA-256 `FF66B56625E15E507EC2DE7F2C9E4C77EDDE3A350292ADAB10DC73460327A746`); zip içinde `CheckerenList.exe`, `paket-manifest.json`, `SimConnect.dll`, ses modeli ve `efb/checkerenlist-efb/manifest.json` (`package_version` 0.6.32) doğrulandı.
- **Yayın (29.12.2026):** GitHub release `v0.6.32` (tag `v0.6.32`, commit `7924b58`) ve flightsim.to sürümü **0.6.32** yayınlandı (Main Download, Major Update, `CheckerenList-0.6.32-win-x64_4hJak.zip`, 233.9 MB). Release paketi PC'de bir kez açıldı; canlı MSFS/EFB/VR uçuşu hâlâ sınanmadı.
- **Sınanmadı:** canlı MSFS 2024 uçuşu, gerçek EFB içinde uygulama listesi/iframe/XHR, VR'da EFB kullanımı, gerçek Community klasörüyle açılış teklifi ve kurulumu, canlı pist başlangıcı.

## 28.12.2026 — pistte başlama: erken Approach düzeltmesi

- RunwayStart sonrası 1620 ft AGL kalkışta yanlış Climb→Approach (maxAgl < 3000) ve 19:08 oturumunda geç gelen runway sinyali yüzünden RunwayStart'ın kaçırılması (45 sn bekleme, hareket edince kapatma) düzeltildi; regresyon testleriyle **260/260** test geçti. Canlı MSFS uçuşunda henüz denenmedi.

## 28.12.2026 — açılışta MSFS 2024 EFB kurulum teklifi (0.6.31 kaynağı, yayınlanmadı)

- **258/258** otomatik test geçti: Community klasörü doğrulama, elle seçilen Community'nin UserCfg'nin önüne geçmesi, Community adı taşımayan klasörün reddi, yeni EFB ayar varsayılanları, 10 dilde teklif/ayar metinleri.
- Açılış teklif penceresi ve Ayarlar EFB bölümü WPF ekran görüntüleriyle (sahte veri) hy4-flash, mimo-v2.6-flash ve üst denetim claude-haiku-5-5 tarafından **TEMİZ** bulundu.
- **Kod denetimi:** hy4-flash, mimo-v2.6-flash ve üst denetim claude-haiku-5-5; Host doğrulaması (DNS rebinding), copilot link bypass kapatma, `/` X-Frame-Options, OPTIONS `/efb/ping`, kurulum sırası/atomik manifest, junction reddi, geçersiz override geri düşmeme, `Community2024`, MSFS açıkken sessiz güncellemeyi atlama ve sürüm karşılaştırması düzeltildi; Host sahteleme, copilot link, onarım ve sürüm testleri eklendi (258/258). Bilinçli kalan: `/efb` frame-ancestors CSP'si ve 8787 doluysa sabit port uyarısı.
- **Antigravity Gemini (gemini-4-neon-high):** dosya symlink'i/atomik değiştirme, 0 bayt dosya onarımı, sürüm normalizasyonu, teklifte klasör değişimi, çift Host ve JS çift iframe düzeltmeleri yapıldı; 258/258 test geçti.
- **Sınanmadı:** Gerçek MSFS 2024 Community klasörüyle açılış teklifi, Klasör değiştir/Otomatik bul/Bir daha sorma tıklamaları, EFB uygulama listesinde görünme, EFB içinde iframe/XHR, VR.

## 28.12.2026 — MSFS 2024 EFB uygulaması (0.6.31 kaynağı, yayınlanmadı)

- **258/258** otomatik test geçti: EFB loopback sayfası ve ping/CORS, tokensız state isteğinin 403'ü, EFB başlığıyla state ve komut, LAN'dan EFB sayfasının 403'ü, UserCfg/Community algılama, paket kurulumunun yalnız `checkerenlist-efb` klasörüne yazması, paket sürümü/URL eşliği ve 10 dilde EFB metinleri.
- `efb/checkerenlist-efb` paketi üretildi; EFB sayfası 1024×768 sahte veriyle Chrome'da görsel olarak denetlendi (TEMİZ).
- Paket Eren'in MSFS 2024 Community klasörüne (`checkerenlist-efb`, sürüm 0.6.31) kopyalandı; test derlemesi `dist\CheckerenList-0.6.31-efb` üretildi. `EXE.xml` eski `dist\CheckerenList-0.6.31` kopyasını gösterdiği için yeni EFB sayfası için yeni klasördeki EXE çalıştırılmalı.
- **Sınanmadı:** MSFS 2024 EFB uygulama listesinde görünme, EFB içinde iframe/XHR (Coherent GT), sekmeli EFB'de dokunmatik kullanım, VR gözlükte EFB, canlı uçuş.

## 25.12.2026 · v0.6.31

- .NET SDK 10.0.115 ile `CheckerenList.sln` Release derlemesi: **0 uyarı, 0 hata**.
- **255/255** otomatik test geçti (`recordings/` bu kopyada bulunduğu için ses testleri de dahil). Denetim düzeltmeleri sahte süreç listesi ve sahte saatle sınandı: elle/Windows açılışı ve kapalı ayar (`CloseWithSimulator`), MSFS kapanınca 10 sn ve **5 sn'lik** süreç kontrol aralığı, bağlantı "connected" kalsa bile çökme sonrası çıkış (paused/menü/loading), normal kapanış ve link koptuktan sonra çökme, MSFS 2020+2024 birlikte, okunamayan süreç listesinin "unknown" sayılması, uyku/uyanma sonrası sayacın baştan başlaması, X-Plane linkinin yalnız gerçek veri veya X-Plane süreci varken engellemesi, 10 sn içinde yeniden başlama, hiç simülatör görmemiş kopya, iş sürerken ve ön plan penceresi açıkken gecikme, ayarın anında etkisi/kalıcılığı, MSFS açılışında güncelleme bildiriminin ana pencereyi öne getirmemesi, SimLoop yeniden başlatmasının "disconnected" yayınlaması ve 10 dilde yeni metinler.
- **Sınanmadı:** Gerçek MSFS 2020/2024 veya X-Plane 12 ile canlı açılış/kapanış, gerçek `EXE.xml` kaydının `--msfs` ile başlatması, WPF GUI'de `MainWindow.Quit` sonrası ayar/tray/audio/mikrofon geri yüklemesi, Win32 `GetForegroundWindow` ile ön plan penceresi algısı, gerçek uçuş günlüğü ve konuşma sürerken otomatik çıkış, gerçek Win32 erişim hatası ve gerçek PC uyku/uyanması.

## 16.12.2026 · v0.6.30

- 240/240 Release testi geçti: VR kneeboard sayfası (`?vr=1`), eşlik eden `127.0.0.1` yerel dinleyici, 10 dilde VR arayüz/sürüm notu eşliği, %200 ses artışı ve limiter tavanı otomatik testlerle sınandı.
- Paketlenmiş EXE masaüstünde açılıp VR kneeboard sayfası (`?vr=1`) yerel tarayıcıda görüntülendi.
- **Sınanmadı:** Gerçek VR gözlüğü (OpenKneeboard, OVR Toolkit, XSOverlay içinde), canlı simülatör/uçuş, kulaklık ve canlı yayın ses seviyesi.

## 14.12.2026 · v0.6.28

- 237/237 Release testi geçti: 10.000 ft anonsunun ertelenmesi, ATC ile kesilen `checklist complete` ve yanıt payında yeniden başlayan ATC konuşması sahte konuşmacıyla sınandı.
- Canlı simülatör, IVAO/VATSIM istemcisi ve fiziksel telsiz PTT ile **sınanmadı**. Telsiz PTT tuşu uygulamaya atanmamışsa, kendiliğinden açılan bir checklist pilotun telsiz yanıtının üstüne gelebilir.

## 13.12.2026 · v0.6.27

- Embraer Phenom 300E (FSReborn, MSFS): yalnız otomatik testle sınandı (tanıma ve listelerin sırayla açılması, örnek uçuş verisi). Canlı simülatörde **doğrulanmadı**; sinyal eşlemeleri standart değişkenlerdir.
- Yeni ses kayıtları kulakla ayrıca denetlenmedi.

## 12.12.2026 · v0.6.26

- 233/233 Release testi geçti. Tuş bırakma, paket modeli ve Eren'in `a_landing_no_blue.wav` kaydıyla sınandı: son kelime bitmeden 0,25 sn önce bırakılınca ek dinleme varken cümle tam, yokken `landing no [unk]` çözüldü.
- Rahat modun onay ve liste açma kuralları metin düzeyinde sınandı. Fiziksel mikrofon, fiziksel bas-konuş ve canlı simülatör **sınanmadı**.

## 09.12.2026 · v0.6.25

- 227/227 Release testi geçti. Her iki ATC bekletme modunda uygulamanın bas-konuş girişinin beklemeyi kaldırdığı, tanınmayan girdinin maddeyi ilerletmediği ve elle bekletmenin korunduğu oturum testinde sınandı.
- İsimle, akış cümlesiyle ve özel zamanlamayla sıraya alınan sesli istekler, ATC etkinliği kesilmeden çalıştırıldı. İlk kurulum işareti geçici veri dizininde dosyaya kaydedilip yeniden okundu. Sekiz ek yerel sözlüğün anahtar eşliği sınandı.
- Canlı simülatör, fiziksel bas-konuş ve gerçek ATC sesi birlikte sınanmadı.

## 0.6.21 · 08.12.2026

- `StrictVoiceConfirm` varsayılan olarak kapalı (`false`): bas-konuş ile aktif maddede olumsuz/karşı konum ve kontrol komutları dışındaki konuşmalar onay sayılır; Ayarlar'dan sıkı moda geçilebilir.
- Bas-konuş basılıyken cümlenin ortadan kesilmemesi, 3+ kelimeli okumalarda ortalama güven ve `NumericReadbacks.Vocabulary` eksik kelimelerinin eklenmesi uygulandı.
- Sadeleştirilmiş 4 sekmeli arayüz, Hızlı kurulum, güncelleme bandı/tepsi bildirimi, 3B köşe bildirim animasyonları, kokpit EFB sesleri ve uçuş kayıtlarında 3B madalya / SOP serisi / kaptan rütbe rozetleri eklendi.
- `.NET SDK 10.0.404` ile **220/220** otomatik test geçti. Fiziksel mikrofon ve canlı simülatör uçuşu henüz sınanmadı.

## 0.6.20 · 07.12.2026

- 219/219 Release testi geçti. Sesçe yakın adaylar seçeneğe göre sınandı. Sayılı örneklerde yakıt birimi, hızlar, pist tarafı, kavşak, trim işareti ve pist durum kodu korunarak mevcut doğrulama yoluna verildi.
- Son Vosk 0.22-lgraph taramasında yedi profilde 68/68 checklist adı ve 384/403 cevap kaydı kabul edildi. Beş NAV kaydı `now` olarak duyuldu ve NAV’a düzeltildi. Denenen 1.136 ters veya ilgisiz cevaptan hiçbiri kabul edilmedi. İki eksik WAV sayıma katılmadı.
- ZIP içindeki 750 paket dosyası manifestteki SHA-256 özetleriyle karşılaştırıldı. Arşivden çıkarılan 0.6.20, yalıtılmış veri klasöründe Fenix örnek uçuşunu açtı. Fiziksel mikrofon ve canlı simülatör sınanmadı. [Ses benzerleri](CHECKLIST_SES_BENZERLERI.md)

## 07.12.2026 · Checklist yanıtlarındaki ses tanıma hataları

- 217/217 otomatik test geçti. Karşılığı olmayan bir maddede, düşük güvenli ve olumsuz ifadelerde düzeltme uygulanmadığı sınandı. Örnek 737 telemetrisinde düzeltilen NAV yanıtı, IRS OFF durumunda reddedildi ve iki seçici NAV durumuna geldiğinde pilot yanıtı olarak kaydedildi.
- Vosk 0.22-lgraph ile yedi profilde 384/403 kayıt doğru yanıt olarak kabul edildi. Beş NAV denemesinde `now` çıktısı NAV’a düzeltildi. 1.136 ters veya ilgisiz yanıt denemesinde yanlış kabul görülmedi. İki eksik WAV sayıma katılmadı. Fiziksel mikrofon ve canlı simülatör sınanmadı. [Ses denemeleri](SESLI_CHECKLIST_YANIT_ONERILERI.md)

## 06.12.2026 · Securing the Aircraft

- Airbus profillerinde 999 saniyelik tetik ayarı, A32X yedek koşulunda 998 ve 999 saniye sınırı, Parking tamamlandıktan sonra uygulamanın yeniden açılması ve tam adın sesli komut sözlüğünden listeyi açması sınandı. 216/216 test geçti. Fiziksel mikrofon ve canlı simülatör sınanmadı.

## 06.12.2026 · ATC ve After Landing

- Otomatik testlerde BeyondATC ses örnekleri sentetik seviye girdileriyle temsil edildi. Yeni sesin 40 saniyelik beklemeyi yenilediği ve sessizlik sonunda tek “Resuming.” anonsu yapıldığı sınandı.
- After Landing için doğrulanmış pist çıkışından sonraki 60 saniye, piste tekrar girildiğinde sürenin yenilenmesi, erken park ve pist verisi yokken 90 saniyelik yedek süre sınandı. 216/216 test geçti. Canlı BeyondATC ve simülatör uçuşu sınanmadı.

## 0.6.19 · 05.12.2026

- Yerel yardımcı pilot bağlantısı (127.0.0.1, `copilot-link.json`): Flightdeck One gibi bir programın checklist maddelerini onaylaması, sunulan listeyi başlatması ve pas geçmeyi bildirmesi için. Derlendi, 216/216 test geçti. **Canlı simde sınanmadı.**

## 0.6.17 · 03.12.2026

216 Release testi geçti. Testler sayısal aralıklar ve birim dönüşümü, 777 iki altimetre yanıtı, FMC karşılaştırması, pist/kavşak değişimi, A350 CONF 3/FULL ayrımı, FlyByWire listeleri ve 777 ECL hatırlatmalarını kapsıyor. After Landing için kararlı pist çıkışı, tekrarlanan tek paket, pistte 90 saniyeyi aşma, inişte sekme ve 90 saniyelik veri yokluğu senaryoları sentetik olarak sınandı. Canlı pist sensörü, 777 ikinci altimetre eşlemesi ve fiziksel mikrofon bu sürümde sınanmadı.

Paketten sonra kaynağa eklenen eski OFP düzeltmesi (dört günlük, tarihsiz ve aynı meydana dönen plan yeni bacak başlatmaz) aynı 216 testle sınandı. Paketli 0.6.17 bu düzeltmeyi içermiyor. Canlı SimBrief turnaround sınanmadı.

16 yeni sentetik ses denemesi ve önceki 49 ses örneği geçti. RAR bütünlük kontrolü, 750 dosyanın SHA-256 denetimi ve çıkarılan uygulamanın FlyByWire profiliyle açılışı tamamlandı.

## 0.6.16 · 03.12.2026

PMDG 777 ve Airbus profillerinin yeni sayılı ve kısa yanıtları otomatik testlerde sınandı. Paketli İngilizce ses modeli ve uygulamanın ses girişinden geçirilen 29 sentetik örneğin 25 geçerli yanıtı kabul edildi. Karışık flap değerleri, eksik thrust, geçersiz pist ve geçersiz pist durumu kodu reddedildi. Canlı 777/Airbus uçuşu ve fiziksel mikrofon sınanmadı.

213 Release testi ve mevcut 737 için 20 sentetik ses regresyonu geçti. RAR bütünlüğü ve çıkarılan 750 dosyanın SHA-256 değerleri doğrulandı. Arşivden çıkarılan 0.6.16, sentetik PMDG 777 örneğinde doğru profili seçip Preflight listesini açtı.

## 0.6.15 · 03.12.2026

212 Release testi geçti. PMDG 737 NG ve iFly 737 MAX için sayılı yanıtlar, eksik ve zıt yanıtların reddi ile flap ve autobrake seçenekleri sınandı. Paketli İngilizce modelden geçirilen 20 sentetik ses kaydında 17 geçerli yanıt tanındı ve 3 geçersiz örnek reddedildi. Yeni MCP/FMC alanları sentetik PMDG veri bloğunda sınandı. Canlı PMDG/iFly uçuşu, değerlerin kokpit ekranıyla karşılaştırılması ve fiziksel mikrofon açık.

Windows x64 arşivi WinRAR bütünlük testini geçti. Çıkarılan 750 manifest dosyasının boyutu ve SHA-256 değeri eşleşti. Arşivdeki uygulama Fenix örnek verisiyle açıldı ve 0.6.15 sürümünü gösterdi.

## 0.6.14 · 03.12.2026

210 Release testi geçti. Sentetik MSFS telemetrisi ile sessiz izlemenin Before Start kararını bir kez yazdığı, ses veya teklif üretmediği ve elle açmayı engellemediği sınandı. Geri bildirim, ilk uçuş provası ve sessiz izleme ortak bileşenlerdir. Canlı ToLiss/X-Plane ve MSFS uçuşu, fiziksel mikrofon ve joystick bu sürümde sınanmadı.

GitHub kaynak sürümü `v0.6.14` etiketiyle izlenir. Beta paketi kılavuz ve arşiv doğrulamasını kapsayan görsel kılavuz sürümünü içerir.

## 0.6.13 · 02.12.2026

209 Release testi geçti. Akıllı modun bekleme ve fare üstü opaklığı, Sabit modun seçilen opaklığı ve Yalnız gerektiğinde modunun görünürlük kararı test edildi. Fenix senaryosunda Taxi evresi Line up tahminini korudu, Cruise evresi kaldırdı. Canlı ToLiss/MSFS uçuşu ve fiziksel joystick sınanmadı.

Paketli Windows penceresinde etkin madde, Bekle, dört saniyelik tamamlanma gösterimi, gizlenme ve hazır teklif ile yeniden açılma sınandı. Akıllı ve Sabit modların arka plan opaklığı paketli WPF testinde görüldü. RAR bütünlük testi geçti.

## 0.6.12 · 02.12.2026

207 Release testi geçti. 10.000 ft akışı eski sürüm ayarlarıyla açık başlıyor. Yeni ayardaki kapatma tercihi korunuyor. Özel ses profili seçiliyken anonsun paketli Eren kaydını seçtiği ve ses kuyruğuna girdiği doğrulandı. Canlı irtifa geçişi bu sürümde yeniden sınanmadı.

RAR bütünlük testi geçti. Arşivden çıkarılan WAV, kaynak dosya ve paket manifestiyle SHA-256 düzeyinde eşleşti.

## 0.6.11 · 02.12.2026

206 Release testi geçti. Hedef test, dosya boyutu nedeniyle günlük döndüğünde yeni metne uygulama, simülatör, uçak ve profil bağlamının tekrar yazıldığını ve madde sonucunun kaydedildiğini doğruladı. Paketli örnek çalıştırmada 0.6.11, MSFS 2024 örnek bağlantısı ve Fenix A320 varyantı yalıtılmış uçuş günlüğünde görüldü. RAR bütünlük testi geçti. Canlı tester 737 günlüğü henüz alınmadı.

## 0.6.10 · 02.12.2026

205 Release testi geçti. Seçenekli maddede “checked” pilot onayı olarak geçer. Güvenilir telemetri uyuşmazlığı sesle geçilemez. Gösterge irtifasına dayanan isteğe bağlı MSFS akışı 9.500 ft tırmanış, 10.500 ft alçalış, kesinti, duraklatma ve tekrar testlerini geçti. Canlı 737 ile irtifa anonsu ve gerçek mikrofon teyidi açık. Tester gözlemlerinin sürüm/varyantı henüz doğrulanmadı.

Yerel 0.6.10 RAR bütünlük testini geçti. Arşivden çıkarılan 749 manifest dosyasının özetleri eşleşti. Arşiv SHA-256 değeri ABCA4CE6C91186001F373DAA103184CB6CE3065FFA499F680328C2063D6A937C. Git’li derlemelerde eklenen sürüm meta verisi paket denetiminde destekleniyor.

Paketli Fenix örneği İngilizce olarak açıldı. Ana pencere altında 0.6.10 ve mini panelde “Expected next: After start” görüntülendi. [Ana ekran](images/checklist.png) · [Mini panel](images/mini-panel.png)

## 0.6.9 · 02.12.2026

Windows x64 arşivine kurulu MSFS 2024 SDK kopyasının `SimConnect.dll` dosyası eklendi. Geçici ayarlarla açılan uygulamanın Windows işleminde DLL yolu paket klasörünü gösterdi. Arşiv bütünlük testi, çıkarılan 749 manifest dosyasının SHA-256 denetimi ve 203 otomatik test geçti. Bu sürümde doğrulama uygulama açılışı ve DLL yüklemesini kapsadı. Canlı uçuş kanıtı aşağıdaki 0.6.8 kaydında.

## 0.6.8 · 02.12.2026

| Alan | Kanıt |
|---|---|
| Monitör | Paketli uygulamada ikinci ekran arayüzden seçildi ve fiziksel monitör kimliği diske yazıldı. MSFS kapatıldıktan sonra yeni bir WPF test süreci kaydedilen ayarı okuyup bildirimi ve mini paneli Windows'un `DISPLAY3` ekranında açtı. Bildirim konumu `(7953, 636)`, mini panel konumu `(7178, 881)`. Windows ekran numarası değişikliği ve geçici ekran kopması otomatik teste dahil. Fiziksel fareyle sürükleme ve MSFS'yi yeniden başlatma birlikte sınanmadı. |
| Canlı MSFS 2024 | Paketli 0.6.8, LTFJ Park 1'de iniBuilds A330-300P2F (GE) profilini otomatik seçti ve `Parked` evresini, standart telemetriyi ve kokpit sinyallerini okudu. SDK bağlantısı ve profil eşleşmesi [telemetri kaydında](simtest/kayitlar/kayit_2026-12-02_142141.csv). Tam uçuş ve anahtar konumu karşılaştırması açık. |
| Derleme | .NET SDK 10.0.115, self-contained Windows x64 ve .NET Desktop 10.0.15. Çözüm ve altı yardımcı araç 0 uyarı ve 0 hata ile derlendi. 203 otomatik test geçti. NuGet bağımlılıkları resmî kaynaktan güvenlik denetimi açıkken alındı. |
| Paket | `release/CheckerenList-0.6.8.rar` bütünlük testi geçti. `paket-manifest.json` içerisindeki 748 dosyanın SHA-256 değeri arşivden çıkarılan kopyada eşleşti. SHA-256 `FDD0F7D7D69B50439EA02B3700001144D5AEFA6180785D957421E834FAE08CE6`. |
| Regresyon | Ses profili 48 karakter çakışması, eski uzun isimli profillerin geri bulunması, ZIP başarısızlığı, mikrofon aygıtı, mobil QR yenileme, OFP/telemetri, uçuş kaydı yazma hatası ve aynı uçakla yeni X-Plane oturumu. |
| Ses tanıma | Paket modeli ve kayıtlı seslerle 23/23 liste adı, temel gramerle 135/143 ve bağlamsal gramerle 137/143 madde cevabı. İki gramerde de 397/397 ters cevap reddedildi ve yanlış liste açılmadı. Fiziksel mikrofon ve kokpit gürültüsü açık. |
| Kaynak kullanımı | Paketli Fenix örnek uçuşu görüntü üreterek ve çıkış kodu 0 ile tamamlandı. İlk çalışmada, MSFS ve ses matrisi de açıkken alınan 10,1 saniyelik örnekte ortalama 504,7 MiB çalışma kümesi, gözlenen en yüksek 510,2 MiB ve bir çekirdeğin %26,1'i kadar CPU zamanı ölçüldü. Karşılaştırmalı FPS ve uzun oturum ölçümü açık. |
| Açık yayın | RAR yerel deneme paketidir. EXE imzası, temiz Windows/MSFS kurulumu, metin ve ses paylaşım hakları ile gerçek telefon ve mikrofon doğrulaması açık. SimConnect yüklü SDK veya simülatör kopyasından okunur. |

## 0.6.7 · 02.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| Çoklu Ses Profilleri + Uygulama İçi Stüdyo Kaydedici (`VoiceStudio.cs`) | Varsayılan `Eren Çevik` (`recordings/`) ses paketine dokunmadan `%LOCALAPPDATA%\CheckerenList\voice-profiles\<İsim>\` altında sınırsız kişisel ses profili oluşturma, `48 kHz` otomatik sessizlik kırpma + DC ofset temizleme + `RMS ~0.075 / peak <= 0.62` stüdyo seviye dengeleme (`VoiceClipMastering`), satır içi `● Kaydet` ve `🎙 Stüdyo kaydı` (Boşluk tuşuyla seri kayıt), eksik cümlelerde Eren veya Windows sesi yedekleme seçeneği ve RIFF/WAVE doğrulamalı `ZIP dışa/içe aktar` birim testleriyle doğrulandı. |
| `iniBuilds A330` & `Headwind A330-900neo` Profilleri | `profiles/a330-inibuilds.json` (`microsoft-a330`, THY boyamaları dahil, `L:INI_*`) ve `profiles/a330-headwind.json` (`Headwind_A330neo`, `aircraft_preset_procedures.xml` `L:A32NX_*`) standart Airbus A320 (`a32x.json`) 11 checklisti ve Tandır zamanlamasıyla eklendi (`13` aktif profil, `FSLTL` AI trafik hariç tutma doğrulandı). |
| Paket ve regresyon | `200/200` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.7.rar` (`200,11 MB`, SHA-256 `3E743CDAAB833A25BD8D01AD30BE2AF75C05B2DC320B8B9C1BD9FC3E37F53891`), `WinRAR All OK`, `17/17` JSON SHA-256 eşleşmesi (`0` fark), `222/222` WAV kaydı ve yalıtılmış `Ses kayıtları` ekran görüntüsü (`exit=0`) doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.6.6 · 02.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| MSFS 2024 Canlı `PMDG 777` & `iniBuilds A350` Doğrulaması + 3 Düzeltme | **1) Canlı `PMDG 777` (`kayit_2026-12-01_205301.csv`):** `PMDG_777X_Data` üzerinden `b777.battery`, `b777.adiru`, `b777.emerLights`, `b777.windowHeat1..4`, `b777.seatBelts`, `b777.parkBrake`, `b777.beacon`, `DSP_CHKL_Sw`, `EFIS_Display[3] == 7` (`b777.eclOpen = 1`), `ECL_ChecklistComplete[0] = 1` (`Preflight`) ve `ECL_ChecklistComplete[1] = 1` (`Before start`) canlı simde doğrulandı; `Preflight` tetikleyicisi `Seat Belts` + (`CHKL` açık veya `Autobrake RTO`) koşuluna alındı. **2) PMDG Tek Tık `Otomatik Aç`:** `.bak` yedekli `PmdgOptionsCheck.EnableBroadcast` + kaldırılmış WASM klasörü süzgeci + canlı PMDG sinyali varken uyarı gizleme eklendi. **3) Canlı `iniBuilds A350`:** Batarya 1–2/Emer 1–2, ADIRS 1–3, Crew Oxygen, Seat Belts, Emer Exit ve Beacon canlı doğrulandı; MFD `C/L MENU` açık/kapalı durumu canlı kayıtta yakalanan gerçek **`L:INI_FMC_PAGE1 == 89`** ve **`L:INI_FMC_PAGE2 == 89`** (`MapDefault = 0`) değişkenlerine bağlandı. |
| Paket ve regresyon | `198/198` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.6.rar` (`200,09 MB`, SHA-256 `9484ECFD7B880ED67D3A62B22685B68DA49605992B61572ED5ADAB9BDE93D1F0`), `WinRAR All OK`, `15/15` JSON SHA-256 eşleşmesi (`0` fark), `222/222` WAV kaydı ve yalıtılmış açılış (`exit=0`) doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.6.5 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| `PMDG 777` & `iniBuilds A350` Profilleri + Uçak İçi Elektronik Checklist (`ECL` / `C/L MENU`) | **1) `PMDG 777` (`pmdg-777.json` + `b777.json`):** Resmi `B777_Checklist.xml` 10 normal checklist dizilimi + `PMDG_777X_SDK.h` üzerinde `EFIS_Display[0..5] == 7` (`CHKL` açık), `ECL_ChecklistComplete[0..9]` (yeşil tamamlanma), kokpit kapısı, kemer, anti-ice, yakıt pompaları, acil ışıklar ve `777_Options.ini` denetimi. **2) `iniBuilds A350 v1.2.8` (`inibuilds-a350.json` + `a350.json`):** Güncel `inibuilds-A350.wasm` (`FMC_CHECKLIST_PAGE`) Airbus 2021 SOP 10 MFD `C/L MENU` checklisti + `INI_SLIDES_ARMED`, `INI_SPOILERS_ARMED`, `INI_WXR_SYS`, `INI_AUTOBRAKE_ARMED`, `INI_COVERS_ENABLED`, `INI_CHOCKS_ENABLED`, `INI_CREW_SUPPLY`, `INI_EFB1_STATE`, `INI_CHECKLIST_MENU_FMC1/2` okumaları. **3) Akıllı Elektronik Checklist Sesli Takibi (`Engine.cs`):** Başlarken ekran kapalıysa *"Open..."*, eski sayfadaysa *"Select the active page..."*, doğru sayfadaysa *"Tick items..."* ve liste bittiğinde eksik kalmışsa *"Complete the aircraft electronic checklist."* uyarısı + Eren'in yeni 22 ses kaydıyla **222/222 WAV tam**. |
| Paket ve regresyon | `197/197` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.5.rar` (`200,12 MB`, SHA-256 `9DFC6C49E3BC73E4CCE2B37790A80B28D40ED55E6EDBED7C99BB6AE77570A961`), `WinRAR All OK`, `15/15` JSON SHA-256 eşleşmesi (`0` fark), `222/222` WAV kaydı ve yalıtılmış açılış (`exit=0`) doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.6.4 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| Otomatik Yeni Bacak (`AutoTurnaround.cs`) | İniş ve parktan sonra açık `Parking` / `Shutdown` listesini kesmeden ve `Securing` kapanışında yanlış tetiklemeden **yakıt ikmali (`+300 kg`)**, **yeni SimBrief OFP'si (`Origin == varış meydanı`)** veya **kemer/beacon `OFF → ON` / `Pushback`** ile ikinci bacağı otomatik kurma ve `preserveSeenOff` geçiş kenarı koruması birim testiyle doğrulandı. |
| Paket ve regresyon | `196/196` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.4.rar` (`198,26 MB`, SHA-256 `16D1AE1931F8AF097FDD52D42FB859166DFD6925566764FDBD5E371D1D2C29AB`), `WinRAR All OK`, `11/11` JSON SHA-256 eşleşmesi (`0` fark), `200/200` WAV kaydı ve yalıtılmış açılış doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.6.3 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| SimBrief Otomatik Yenileme (`10 dk`), Sıfırdan Kurulum & Pilot ID Gizliliği | Açılış, yeni simülatör uçuşu, `Yeni bacak` (`Turnaround`) ve **10 dakikada bir** arka plan OFP yenilemesi; `PilotPing` olmadan sıfırdan `Pilot ID gir` penceresi ve `Enter` ile kayıt; varsayılan `••••••` maskeli `HideSimBriefId` (`Göster / Gizle`) ve hata mesajlarında ID sızdırmama koruması birim testleriyle doğrulandı. |
| Paket ve regresyon | `195/195` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.3.rar` (`198,26 MB`, SHA-256 `959E7AE95918F7E18D593F056D8DA03028C2311710D0A84101BA4BBD3E60111C`), `WinRAR All OK`, `11/11` JSON SHA-256 eşleşmesi (`0` fark), `200/200` WAV kaydı ve yalıtılmış açılış doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.6.2 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| `📱 Mobil Checklist` Adlandırması & Tam Devir Raporu | Telefon/tablet karekod özelliği tüm arayüzde, mobil web sayfasında ve belgelerde **`📱 Mobil Checklist`** olarak güncellendi. Tüm sohbet geçmişi, kararlar ve gelecek beyin fırtınası [ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md](ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md) dosyasına yazıldı. |
| Paket ve regresyon | `194/194` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.2.rar` (`198,26 MB`, SHA-256 `E2135420F03C557B5DA6C315517F261BF0E113856377692E4D1614293405BB2F`), `WinRAR All OK`, `11/11` JSON SHA-256 eşleşmesi (`0` fark), `200/200` WAV kaydı ve yalıtılmış açılış doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.6.1 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| `PilotPing` Uçuş Kayıtları & İniş Karnesi (`LandingReport.cs`, `FlightJournal.cs`, `MsfsSource.Landing.cs`, `MainWindow.Logbook.cs`) | `PilotPing`'in SimConnect yüksek hızlı yaklaşma/teker koyma paketi + Facility pist geometrisi eşleşmesi, 7 bileşenli `/100` TouchdownFX iniş puanlayıcısı (`VS 30`, `G 15`, `TDZ 15`, `Centerline 10`, `Alignment 10`, `Bank 10`, `Pitch 10` + rüzgâr bonusu + güvenlik çarpanı), son yaklaşma palye grafiği (`ft AGL` / `kt IAS`), GPS rota izi ve `flights-v1/*.flight` kayıt deposu **`CheckerenList` Checklist Karnesi** (`ChecklistsDone/Total`, `VerifiedItems`, `Mismatches`) ile birleştirilerek eklendi. `PilotPing` klasöründeki uçuşlar hiçbir dosyaya yazmadan tek tıkla salt-okunur içe aktarılır. |
| Onaylı Checklist Kapsamı (`A32X` + `B737`) | Yalnız Eren'in onayladığı iki checklist ailesi (**Airbus A320 ailesi** `a32x.json` — Fenix, iniBuilds, FlyByWire, FSLabs, ToLiss — ve **Boeing 737 ailesi** `b737.json` — PMDG 737 NG, iFly 737 MAX — artı `generic-manual.json`, toplam `9` profil) pakette aktif bırakıldı; henüz onaylı checklisti olmayan `777` / `A350` / `A380X` taslakları `docs/taslak-profiller/` altına gizlendi. |
| Paket ve regresyon | `194/194` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.1.rar` (`198,26 MB`, SHA-256 `958ECBBDC60E29C71D67C8CF218B503EE7FB6CBBE9EDC5D3C91A3198E4FD1292`), `WinRAR All OK`, `11/11` JSON SHA-256 eşleşmesi (`0` fark), `200/200` WAV kaydı ve yalıtılmış `Uçuş kayıtları (Örnek Rapor)` / `Tandır + Ayarlar` açılışları (`exit=0`) doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.6.0 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| Otomatik ATC Dinleme (`AtcMonitor.cs`, `AtcAudioService.cs`) | VATSIM, IVAO ve BeyondATC gibi istemcileri WASAPI ses tepe ölçümüyle dinler. Varsayılan **`AutoResume`** modunda konuşma başladığında açık checklist sessizce beklemeye geçer. 40 saniye kesintisiz sessizlikten sonra `"Resuming."` ile kaldığı maddeden devam eder. Pilot telsiz PTT mandalına basarsa veya elle `Bekle` seçerse devamı pilot başlatır. |
| 4 Yeni Uçak Profili (`pmdg-777`, `a32x-fslabs`, `inibuilds-a350`, `fbw-a380x`) | **1) `PMDG 777`** (`Pmdg777X.cs`, `PMDG_777X_SDK.h` üzerinde `PMDG_NG3_Data` ile çapraz doğrulanmış bayt ofsetleri + 10 bölümlük `b777.json` ECL akışı). **2) `FSLabs A321neo`** (`RAPOR_FSLabs_2026-11-28.md` ortak kararları: `After start` akış cümlesi, `Taxi` 600 sn yedek, `Landing` tam takım + 10 sn, `Parking` beacon kapanışıyla, flap/park freni yanlış `Negative` uyarısız). **3) `iniBuilds A350`** (`Data/PanelStates` `cold_and_dark.ini` ↔ `ready_for_takeoff.ini` resmi `INI_*` değişkenleri). **4) `FlyByWire A380X`** (`aircraft_preset_procedures.xml` eşlemeleri ve 4 motor `Parking` kontrolü). Canlı uçuş doğrulamaları açık. |
| Telefon / Tablet Dizlik (`KneeboardServer.cs`, `QrCode.cs`) | Yönetici izni (`urlacl`) gerektirmeyen `TcpListener` yerel Wi-Fi sunucusu ve sıfır dış bağımlılıklı çevrimdışı ISO 18004 QR kod üreteci eklendi. Sabit zamanlı anahtar (`?k=`) doğrulaması, canlı durum akışı ve dokunmatik komut iletimi soket birim testiyle doğrulandı. |
| Şifresiz SimBrief OFP & PMDG INI Kontrolü | `PilotPing`'in `FlightServices.SimBrief` yapısından uyarlanan `SimBriefClient` (`PilotPing` ayarından tek tık/otomatik ID aktarımı, `lbs/kgs` dönüşümü, blok yakıt / kalkış flapı / `V1-VR-V2` / `TA-TL` kokpit karşılaştırması) ve salt-okunur `PmdgOptionsCheck` (`737_Options.ini` / `777_Options.ini` `[SDK] EnableDataBroadcast=1` denetimi — bu bilgisayarda `pmdg-aircraft-77w-2024\work\777_Options.ini` eksikliğini gerçek dosyada yakaladı) eklendi. |
| Paket ve regresyon | `192/192` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.6.0.rar` (`198,22 MB`, SHA-256 `F3893FA73D2AE74AA3A01AB3A51D70C4E5AA00DEF964DC22139F06546C330196`), `WinRAR All OK`, `17/17` JSON SHA-256 eşleşmesi (`0` fark), `200/200` WAV kaydı ve yalıtılmış `Normal` / `Tandır + Ayarlar` açılışları (`exit=0`) doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.5.2 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| Kulaklık / interkom ses işlemcisi (`IntercomAudio.cs`) | Yardımcı pilot WAV kayıtlarını ve yerel TTS seslerini hiçbir dosyayı değiştirmeden gerçek zamanlı havacılık kulaklığı DSP zincirinden (`270 Hz–4 kHz` bant şekillendirme, yumuşak pre-amp doygunluğu ve çok hafif VOX açılış/kapanış kliği) geçiren **Kokpit interkom (Bose / modern kulaklık)** modu eklendi ve varsayılan yapıldı (`Doğal ses` ve `Klasik dar bant` seçenekleriyle). Eren tarafından masaüstünde `200` WAV kaydıyla canlı dinlenip onaylandı. |
| Paket ve regresyon | `186/186` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.5.2.rar` (`198,18 MB`, SHA-256 `582F66C672002B4255DCC6E863211CA844E7EA69DAF6F0E0782287198749B518`), `WinRAR All OK`, `12/12` JSON SHA-256 eşleşmesi, `200/200` WAV kaydı ve yalıtılmış `Normal` / `Tandır + Ayarlar` açılışları doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.5.1 · 01.12.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| `iniBuilds A320neo V2` (`a32x-inibuilds` v1.1) | Resmi MSFS 2024 `panelstates` (`cold_and_dark.ini` ↔ `ready_for_takeoff.ini`), FSUIPC7 ve canlı `SimKayit` ölçümüyle 24 sinyal (`Seat belts`, `ADIRS 1–3`, `Batarya 1–2`, `Beacon`, `Strobe`, `Landing L/R`, `Nose/Wing light`, `APU bleed`, `Pack 1–2`, `Emer exit`, `Engine mode`, `Radar/PWS`, `TCAS`, `Autobrake`, `Park freni`, `T.O CONFIG`, `Baro STD`) eklendi/düzeltildi. MSFS 2024 canlı kokpitte otomatik profil eşleşmesi (`0` reddedilen sinyal), anahtar geçişleri ve `Cockpit preparation` otomatik tetiklemesi doğrulandı. [Canlı föy](simtest/4_INIBUILDS_FLYBYWIRE_A320.md) |
| `FlyByWire A32NX` (`a32x-flybywire` v1.1) | Kurulu `aircraft_preset_procedures.xml` / `index.js` / `sd.js` kaynaklarından `Pack 1–2`, `Emer exit` yönü (`2=OFF, 1=ARM, 0=ON`), `Landing L/R`, `Nose light`, `Strobe`, `Park freni kolu`, `Autobrake`, `Radar/PWS`, `Engine mode`, `T.O CONFIG` ve `Baro STD` eklendi/düzeltildi. MSFS 2024 canlı uçak değişiminde otomatik profil geçişi, anahtar okumaları ve `Cockpit preparation` (`5/5` madde, `Mismatch = 0`) doğrulandı. [Canlı föy](simtest/4_INIBUILDS_FLYBYWIRE_A320.md) |
| Paket ve regresyon | `184/184` Release testi (`0` uyarı, `0` hata), `release/CheckerenList-0.5.1.rar` (`198,18 MB`, SHA-256 `0BC1B21EBB197BB613EDFA328AFA573571C412C07D92F17666A33E93F8CCE770`), `WinRAR All OK`, `12/12` JSON SHA-256 eşleşmesi, `200/200` WAV kaydı ve yalıtılmış `Normal` / `Tandır` açılışları doğrulandı. [İlerleme kaydı](CODEX_ILERLEME.md) |

## 0.5.0 · 30.11.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| Telsiz PTT ve 128 düğme | Pasif telsiz PTT (klavye ve joystick) açık checklisti sessizce Bekle'ye alır, yeni otomatik okuma ve hazır anonsunu bekletir; mandal bırakıldığında pilot devam komutu bekler. WinRT `RawGameController` 33–128 arası düğmeleri ve kopma/yeniden bağlanmayı pasif okur. |
| Ses modeli (`0.22-lgraph`) | Paket `vosk-model-en-us-0.22-lgraph` (128 MB) ile gelir. `config`, `detent`, `rto` ve `chocks` sözlüktedir. Son paket kayıtlarıyla `23/23` liste adı, `139/143` doğru cevap (`small-0.15`: `132/143`, bağlamsal çeldiriciyle `133/143`) ve `397/397` ters cevap reddi ölçüldü. `Armed` ve `Idle detent` geçti. İki `Nav` ve iki yalın `On` denemesi reddedildi. [Son paket ses matrisi](kanit/0.5/devralma/ses-ab-son-paket.log) |
| MAX ayrımı, Turnaround ve tek motor taksi | `pmdg-737` NG cevapları korunurken `ifly-737max` üzerinde `Landing gear -> Up` ve `Engine start switches -> Continuous / Off` (`AUTO` olmadan) ayrıldı. Yerde **Yeni bacak (Turnaround)** kapanış tekliflerini temizleyip yeni kalkışı güç kesmeden kurar. İsteğe bağlı **Tek motor taksi** (varsayılan kapalı) Airbus `After start` (Normal ve Tandır) ile Boeing `Before taxi` akışını tek çalışan motorla açar. |

184/184 Release testi (`0` uyarı, `0` hata) geçti. MSFS 2024 `iFly 737 MAX 8` canlı doğrulamasında 12/12 listenin tamamı (`Preflight`, `Before start`, `Before taxi`, `Before takeoff`, `After takeoff`, `Descent`, `Approach`, `Landing`, `After landing`, `Shutdown`, `Secure`, `Electrical power down`), GSX geri itme (`Pushback`), pist başı açılış (`RunwayStart`), pas geçme (`GoAround` + `rearmOnGoAround`), varış park geçişi (`NewLeg`), MAX `Up` / `Continuous` madde uyarlamaları ve tüm `ifly-737max` sinyalleri (`0` telemetri uyuşmazlığıyla) kaydedildi. Fiziksel mikrofon/telsiz istemcisi ve fiziksel 32+ düğmeli kumanda doğrulaması açık. [iFly canlı doğrulama föyü](simtest/2_IFLY_737MAX.md) · [Paket ve yalıtılmış açılış kayıtları](CODEX_ILERLEME.md)

## 0.4.6 · 30.11.2026

| Alan | Bu paketin doğrulaması |
|---|---|
| Tetik ve sıra | Fenix Taxi hazır akış cümlesi gecikme değişikliğinden sonra çalışıyor. Tümü atlanan Taxi, Tandır Line up ön koşulunu açmıyor. Ön koşul ve 60 sn temas süresi ortak zamanlayıcı hesabıyla otomatik sınandı. |
| Madde ve arayüz | Tümü atlanan liste ayrı bildirim üretiyor. Çok seçenekli mini panel geçerli cevabın söylenmesini veya onayını istiyor. Eski Boeing özel profili Normal hazır düzeniyle kurallarını koruyor. |
| Ses | Paketli Vosk küçük modelle kayıtlı WAV karşılaştırmasında eski ve yeni gramer 23/23 liste adı ve 132/143 doğru cevabı tanıdı. 397/397 ters cevap iki gramerde de reddedildi, yanlış liste açılmadı. Bu ölçüm fiziksel mikrofon veya PTT denemesi içermiyor. |

176/176 Release testi geçti. Bu sürümde yeni canlı uçuş, fiziksel mikrofon veya joystick ölçümü bulunmuyor. Aşağıdaki uçuş kanıtları belirtilen önceki sürümlere ait. Paket ve yalıtılmış açılış kayıtları [ilerleme kaydında](CODEX_ILERLEME.md).

## 0.4.5 · 30.11.2026

| Simülatör ve uçak | Önceki canlı kanıt | 0.4.5'te açık kalan |
|---|---|---|
| MSFS 2024 · PMDG 737-800 | 12 liste tetiklendi. Yer ve uçuş bölümleri ayrı kayıtlarda. Bazı anahtarlar ayrıca sınandı. | Güncel paketle pilot temposu, madde doğrulaması, ses ve alçak uçuşta Descent sırası. |
| MSFS 2024 · Fenix A320 | Eski derlemede otomatik listeler, pist başı, pas geçme ve iniş takımı hareketi görüldü. | Kesintisiz uçuş, Tandır sırası ve köşe bildirimi, radar/PWS AUTO ve OFF, T.O CONFIG, baro STD. |
| MSFS 2024 · iFly 737 MAX 8 | İlk yer testinde Preflight ve Before start. Sonraki geliştirme derlemesinde taksi, Before takeoff, kalkış ve tırmanış. | Parka dönüş, 12 listenin tek uçuşta kaydı ve paketli beacon, kemer OFF/AUTO/ON ve sol iniş ışığı eşlemeleri. |
| MSFS 2024 · iniBuilds A320neo V2 ve FlyByWire A320neo | Bu iki uçak için tamamlanmış canlı senaryo yok. | Ayrı parktan parka uçuşlar ve madde okumaları. |
| MSFS 2024 · FSLabs A321neo | Kullanıcı günlüğünde park freni 0 kaldı. | Park freni, flap kademeleri, ışıklar ve T.O CONFIG ham okumaları. Profil kararı ölçüme bağlı. |
| MSFS 2020 | Örnek veri ve kaynak kodu var. | Canlı bağlantı, uçak tanıma ve uçuş. |
| X-Plane 12 · ToLiss A321 | Sahte Web API ile kimlik, telemetri, eksik DataRef ve uçak değişimi sınandı. | Kurulu simülatörde canlı bağlantı, yeniden bağlanma ve uçuş. |

0.4.5'te fiziksel mikrofon ve joystick, tam ekran bildirim ve FPS/VRAM ölçümü bekliyor. Yalnız oku kayıtları liste zamanlamasını ölçer. Sesin duyulduğu ve maddenin doğrulandığı ayrı kanıt gerektirir.

Kanıtlar [PMDG](simtest/PMDG_SONUC.md), [Fenix](simtest/3_FENIX_A320.md), [iFly](simtest/2_IFLY_737MAX.md) ve [Codex ilerleme kaydı](CODEX_ILERLEME.md) altında.

## 26.11.2026 tarihli ilk test matrisi

Durumlar: **OTOMATİK** = bu bilgisayarda otomatik testle / örnek veriyle geçti · **CANLI BEKLİYOR** = canlı simde
o tarihte denenmemişti · **YOK** = o sürümde uygulanmamıştı. Sonraki canlı kanıtlar yukarıdaki tabloda.

## Platform
| Konu | MSFS 2020 | MSFS 2024 | X-Plane 12 |
|---|---|---|---|
| Kurulu | Evet (Store/Xbox) | Evet (Store/Xbox) | Evet, 12.4.4 (Steam) |
| Veri yolu | SimConnect | SimConnect | Yerel Web API, port 8086 |
| `SimConnect.dll` bulunup yükleniyor | OTOMATİK (aynı DLL) | OTOMATİK (2024 SDK DLL'i, sim kapalıyken) | — |
| Sim kapalıyken sessiz bekleme | OTOMATİK | OTOMATİK | OTOMATİK (sahte sunucu) |
| Bağlantı, 2020/2024 ayrımı (sürüm 11/12) | CANLI BEKLİYOR | CANLI BEKLİYOR | — |
| Uçak kimliği (aircraft.cfg / .acf yolu) | CANLI BEKLİYOR | CANLI BEKLİYOR | CANLI BEKLİYOR (sahte API: OTOMATİK) |
| Temel telemetri | CANLI BEKLİYOR | CANLI BEKLİYOR | CANLI BEKLİYOR (sahte API: OTOMATİK) |
| Duraklatma, sim kapanışı, yeniden bağlanma | CANLI BEKLİYOR | CANLI BEKLİYOR | CANLI BEKLİYOR |
| Uçuş aşaması | OTOMATİK (örnek veri) | OTOMATİK (örnek veri) | aynı ortak motor, canlı bekliyor; X-Plane'de pushback sinyali yok |

Örnek veri testleri simülatörün davranışını değil, uygulamanın mantığını sınar. `fenix-yer-akisi` kendini 2024,
`fenix-tam-ucus` 2020 olarak tanıtır; bu bir 2020/2024 doğrulaması **sayılmaz**.

### X-Plane canlı denemesi — somut engel
26.11.2026: `X-Plane.exe` doğrudan açılınca çıkış kodu 53 ile kapanıp Steam'i başlattı. `steam://rungameid/2014780`
denemesinde Steam, `--windowed=1280x800` başlatma parametresi için kullanıcı onayı bekledi (`ShowGameArgs`).
Onayı uygulamadım; Steam'i kapattım. X-Plane açılmadı, hiçbir canlı değer okunmadı. Kalan iş: X-Plane'i sen
normal şekilde açıp ToLiss A321 ile bir uçuş yükle, sonra:

```powershell
dotnet run --project F:\Claude\CheckerenList\tests\CheckerenList.Tests -- probe xplane 20
```

## Uçak profilleri: neyi otomatik doğrulayabilir?
A32X checklisti (40 madde) hepsinde aynıdır. Aşağıdaki “okunabilir” maddeler de, Sinyal testi'nde doğrulanana
kadar yalnız değeri gösterip onay ister. Onay simülatör ve profil bazında saklanır. **Hiçbiri canlı doğrulanmadı.**

| Profil | Okunabilir maddeler | Pilotta kalan örnekler |
|---|---|---|
| Fenix A319/A320/A321 | seat belt, ADIRS 1-3, park freni, beacon, flap, radar, engine mode, TCAS, iniş takımı (uyarı), motorlar, wing light, emergency exit, bataryalar | auto brake, paketler, anti ice, trimler, fuel pumps, oxygen |
| FlyByWire A32NX | ADIRS 1-3, TCAS, paketler, emergency exit, bataryalar + standart (park freni, beacon, seat belt, flap, takım, motorlar, wing light) | radar, engine mode, auto brake |
| iniBuilds / microsoft A320neo-A321 | standart + auto brake | ADIRS, radar, engine mode, TCAS, paketler, bataryalar |
| A320 ailesi (diğer, FSLabs, varsayılan) | yalnız standart | diğerleri |
| ToLiss (X-Plane 12) | park freni, beacon, flap, iniş takımı (yalnız ön takım), motorlar | diğerleri |
| PMDG 737-800 (taslak) | park freni, motorlar, takım açıklığı | diğerleri |
| Genel | yok | tümü |

- Değişken adları: FSUIPC7 etkinlik listesi (FenixSim, Fly By Wire/A320, IniBuilds/A320 bölümleri) ve MSFS 2024
  SDK belgesi. Fenix A319/A321'de aynı adların çalıştığı ayrıca denenmeli.
- Tetikleyiciler (26.11.2026, kullanıcı tanımı) örnek veride cold & dark'tan securing'e sırasıyla başladı; **canlı
  simde denenmedi.** Okunamayan tetikleyiciler: iniBuilds, FSLabs ve diğerlerinde securing elle (batarya okuması
  yok); APU bleed ve landing light standart SimVar'dan okunur. ToLiss'te cockpit preparation (seat belt), line up
  (landing light) ve securing elle; after start motorlar çalışınca 25 sn sonra.
- Fenix landing light: ham 0 retract / 1 off / 2 on; 1 çıkarılarak “açık = 1” olur. APU bleed ve landing light
  değerleri Sinyal testi'nde ayrıca denenmeli.
- GSX gibi araçlar pushback sinyali vermeden uçağı hareket ettirirse ve park freni bırakılmışken motorlar
  çalışıyorsa taksi erken algılanabilir.
- **PMDG 737-800:** resmi SDK (`PMDG_NG3_SDK.h`, `EnableDataBroadcast=1`) sonraki aşama.

## v0.2.0 — başlatma, güncelleme, tanıma
| Konu | Durum |
|---|---|
| MSFS 2024 ile başlatma kaydı | Bu bilgisayarda uygulandı; diğer 16 kayıt aynen korundu, yedek alındı. MSFS'in gerçekten başlattığı **CANLI BEKLİYOR** (`--msfs` açılışı elle taklit edildi: odak almadı, ikinci kopya sessiz kapandı) |
| MSFS 2020 ile başlatma kaydı | Uygulandı. Dosyanın başlığı `SimConnect` → `Launch` düzeltildi (FSUIPC7 kaydı birebir korundu). Özgün dosya: aynı klasörde `EXE.xml.CheckerenList.original-20261126154914.bak`. MSFS 2020'nin gerçekten başlattığı **CANLI BEKLİYOR** |
| En yeni kopyayı açma | OTOMATİK (seçim mantığı); iki gerçek sürümle uçtan uca denenmedi |
| Güncelleme denetimi | GitHub'a gerçek istek: depo yok → “yayımlanmış sürüm yok” |
| Uçak tanıma | OTOMATİK (kurulu klasör adlarıyla); canlı simde uçak yolu **CANLI BEKLİYOR** |

Sesle checklist başlatma (26.11.2026): 11 ad, Zira ve David sesiyle, 48/48 tanındı; 1.272 telsiz/zıt cevap
denemesinde hiçbiri checklist başlatmadı. Gerçek konuşma tuşu, senin sesin ve kokpit gürültüsü **denenmedi**.

Cevap listesi güncellemesi (26.11.2026): yapay sesle 266 cevap denemesinde 215 tanındı (kaçanlar Türkçe sözler ile
“conf/config…”, “nav”, “ign start”, “ta ra”, “chocks”); 24/24 komut, 48/48 checklist adı; 1.620 onaylamaması gereken
denemede 4 yanlış onay (tümü “own” → “on”).

## Boeing 737 (26.11.2026)
| Profil | Okunabilir maddeler | Durum |
|---|---|---|
| PMDG 737 | standart: park freni, anti collision, iniş takımı aşağıda. Yalnız uyarı (pilot onaylar): flap up, passenger signs, landing lights | CANLI BEKLİYOR; PMDG bu standart değişkenleri doğru yansıtmayabilir. Gerçek okuma PMDG SDK ister (yok) |
| iFly 737 MAX 8 | standart + auto brake ve IRS anahtarları (FSUIPC7 `iFly/737-Max8`) | CANLI BEKLİYOR |

Yapay sesle: 418 cevap denemesinde 346 tanındı (kaçanlar Türkçe sözler, “nav”, sözlükte olmayan “detent”), 48/48
checklist adı, 3.042 onaylamaması gereken denemede 3 yanlış onay (“own” → “on”).

### Boeing kaynak taraması (26.11.2026)
| Kaynak | Durum |
|---|---|
| iFly “Systems Operation and Flight Tutorial” (kurulu eklentinin belgesi) | Prosedürler ve checklistler okundu. Preflight, Before start ve Before taxi tabloları metin olarak çıkmadı |
| iFly’ın diğer kurulu belgeleri; PMDG “737 MSFS Introduction” (PMDG’nin sitesi) | Checklist/prosedür geçen yerler tarandı, baştan sona okunmadı. PMDG belgesinde normal checklist bulunmadı; Boeing QRH’yi vermediğini yazıyor |
| Boeing FCOM ve SOP (Eren’in sonradan verdiği dosyalar) | Ryanair 737-700/800 **NG** FCOM’unun normal prosedür bölümleri (checklist çağrıları ve start switch sayfaları) ve “JAL Virtual” adlı **sanal** havayolunun 737-800 SOP’si okundu; Claude Opus ile karşılaştırıldı. FCOM Boeing’in tescilli belgesidir: projeye ve pakete konmadı. Dosyada Normal Checklist’in kendisi yok; MAX kapsanmıyor |
| FAA AC 120-71B, NASA checklist yayını | **Okunamadı** (FAA otomatik erişimi reddetti, NASA dosyası açılmadı) |

FCOM karşılaştırması sonucu (26.11.2026): madde içeriklerinde belirgin çelişki bulunmadı. Düzeltilenler: cevabın yalnız bir
parçasını okuyan maddeler (flap up, passenger signs ×2, landing lights off) artık kendiliğinden kapanmaz, yalnız uyarır; AUTO
konumu olmayan uçakta start switch karşılığının CONT olduğu not edildi; “restart checklist” komutu ve “Baştan” düğmesi eklendi.
Belgelere göre bazı tetikler prosedür bitmeden başlıyor, Descent geç kalıyor; Eren tetikleri değiştirmemeyi seçti.

Madde listesi için esas THY kartıdır; iFly eğitimindeki listeler ondan farklıdır ve birleştirilmedi. MAX’ta engine start
switch konumları GRD/OFF/CONT/FLT’dir; kartta AUTO yazar. Ortak listeye “off” seçeneği eklenmedi, maddeye not yazıldı.
iFly auto brake’te RTO ham değeri 0’dır: 0 okuması, anahtar oturumda bir kez başka konumda görülmeden “okunamıyor”
sayılır. Sinyal testinde ilk bakılacaklar: auto brake OFF değeri ve flap kolu kademeleri.
Tetikler: 12 listenin tamamı için tanımlı ([tablo](B737_TETIK_ONERISI.md)). Yalnız yapay telemetriyle test edildi, CANLI BEKLİYOR.

## PMDG 737-800 canlı yer testi (29.11.2026, MSFS 2024, geliştirme kopyası)
Düğmeler PMDG’nin SDK komutlarıyla oynatıldı (`tools\SimKumanda`); fare tıklamasıyla karşılaştırılmadı. Maddeler
ekrandaki Onayla ile geçildi.

| Konu | Durum |
|---|---|
| Veri yayını (yeni bağlantıda, hiçbir anahtara dokunmadan) | CANLI GEÇTİ |
| Window heat 1-4; Preflight dördüncüden sonra | CANLI GEÇTİ (03.12.2026'dan beri 7 dk sonra; bu süre canlı sınanmadı) |
| PMDG 777 Preflight: ADIRU + window heat + seat belts'ten 7 dk sonra (CHKL/RTO koşulu kaldırıldı, 03.12.2026) | CANLI BEKLİYOR (yalnız otomatik test) |
| APU anahtarı; Preflight tamamlanınca Before start | CANLI GEÇTİ |
| Fasten belts ON okuması, “Passenger signs” tek onayla | CANLI GEÇTİ |
| İniş takımı üç yeşil (yerde, güç varken) | CANLI GEÇTİ |
| Anti collision, iniş ışıkları (standart) | CANLI GEÇTİ (düzeltme öncesi test) |
| Takım hareket ederken / takım kapalı | CANLI BEKLİYOR (yalnız otomatik test) |
| Motorlar, flap, park freni değişimi, uçuş listeleri, ses | CANLI BEKLİYOR |
| 737-600/700/900 | CANLI BEKLİYOR |

## Bilinen sınırlar
- Canlı MSFS ve X-Plane doğrulaması yok.
- Ses tanıma yalnız **yapay sesle** denendi (aşağıda). Senin sesinle ve aksanınla, kokpit/motor gürültüsünde
  **denenmedi**.
- Vosk İngilizce modeli Türkçe sözcükleri tanımıyor (denemede Türkçe cevapların hiçbiri geçmedi). Türkçe
  karşılıklar için Türkçe model gerekir (denenmedi); iki model aynı anda kullanılmaz.
- “own” sözcüğü “On” maddesinde “on” sanılabiliyor (sesçe çok yakın).
- Klavye kısayolları gerçek tuşla denenmedi. Joystick ataması yok.
- SimConnect sürüm uyuşmazlığı (`VERSION_MISMATCH`) olursa sıradaki DLL otomatik denenmez; Ayarlar'dan DLL seç.
- MSFS 2020'de bazı eklentiler her boyamayı ayrı uçak klasörü yapar; elle seçilen profil o durumda boyama
  başına hatırlanır. (Tanınan eklentilerde otomatik eşleşme etkilenmez.)
- PilotPing, Guardian, OBS, ATC istemcisi ile birlikte yük/FPS ölçümü yapılmadı.
- Kurulum programı yok; klasör olarak çalışır, imzasızdır. Kart, Guardian'daki fotoğrafı kullanır; PilotPing'in
  yayın betiği bu fotoğrafı herkese açık pakete koymuyordu — CheckerenList yayımlanmadan önce karar verilmeli.

## Ses tanıma ölçümü (26.11.2026)
Model: `vosk-model-small-en-us-0.15` (41.205.931 bayt, SHA-256 `30f26242…2498`),
`%LOCALAPPDATA%\CheckerenList\models`. Sesler: Windows Zira ve David; uygulamanın `VoiceInput` sınıfı,
bas-konuş benzetimiyle.

| Deneme | İlk hâli | Düzeltmeden sonra |
|---|---|---|
| Madde cevapları (100, 8'i Türkçe) | 92 | 92 (kaçan 8'in tümü Türkçe) |
| İngilizce komutlar (24) | 24 | 24 |
| Onaylamaması gereken söz (1.206: zıt cevap, benzer ses, telsiz cümlesi) | **32 yanlış kabul** | **2** (yalnız “own”→“on”) |

İlk hâlde beacon maddesinde “off” demek “on” duyulup maddeyi onaylıyordu: kısıtlı gramer, bilmediği sözcüğü en
yakın izinli sözcüğe zorluyor. Çözüm: gramere zıt/benzer “tuzak” sözcükler ve 0,6 güven eşiği (ölçülen: doğru
cevaplar en az 0,767).

Ayrıca David sesiyle uçtan uca: Before Start'ın dört maddesi sesle “pilot onayı” olarak kapandı; beacon'da
“off” maddeyi açık bıraktı. Gerçek mikrofon: ilk aygıt (SteelSeries Sonar) açıldı ve bırakıldı, ancak 3 sn'de
ses seviyesi 0 geldi. Diğer aygıtlar denenmedi.
