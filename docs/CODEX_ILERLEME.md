# CheckerenList Codex ilerlemesi

## 29.12.2026 — v0.6.32 sürümü (release)

- **Kapsam:** 0.6.31 kaynağında kalan MSFS 2024 EFB tablet uygulaması (`checkerenlist-efb`) ve açılışta EFB kurulum/güncelleme teklifi (Community klasörü seçimi/otomatik bul/"bir daha sorma", Ayarlar → Gelişmiş bölümü) ilk kez yayınlanıyor; ayrıca pistte başlama düzeltmeleri: kalkıştan hemen sonra yanlış Approach (`maxAgl >= 3000` şartı), geç runway sinyali için 45 sn bekleme (hareket edince arama kapanır), touch-and-go sonrası tırmanış profilinin sıfırlanması (`Phase.Enter(Takeoff)` `maxAgl`'ı sıfırlar) ve `MsfsEfb.CompareVersions` negatif bileşenleri 0'a kırpar.
- **Sürüm:** `CheckerenList.App.csproj` **0.6.32**, `ReleaseNotes.cs` + 8 locale dosyasında 0.6.32 sürüm notu (tr/en), `efb/build.ps1` ile EFB paketi 0.6.32 olarak yeniden üretildi (`manifest.json` `package_version` 0.6.32), README rozet/indirme/SHA adları ve yol haritası, `tools/paket/BENI OKU.txt` 0.6.32.
- **Denetimler:** hy4-flash, mimo-v2.6-flash, claude-haiku-5-5 ve Antigravity Gemini (gemini-4-neon-high) kod denetimleri; bulgular düzeltildi (bkz. aşağıdaki 28.12.2026 bölümleri). Son Haiku turu: release önünde engel yok. Ardından 2 küçük bulgu düzeltildi ve bu oturumda regresyon testleri eklendi: touch-and-go sonrası erken alçalma Approach sayılmaz; negatif sürüm bileşeni 0'a kırpılır.
- **Sınama:** `.NET SDK 10.0.404` Release derlemesi; **261/261** otomatik test geçti (yeni 2 regresyon testi dahil).
- **Sınanmadı:** canlı MSFS 2024 uçuşu, gerçek EFB içinde uygulama listesi/iframe/XHR, VR'da EFB kullanımı, gerçek Community klasörüyle açılış teklifi, canlı pist başlangıcı.
- **Release:** `tools/yayinla.ps1` ile `dist\CheckerenList-0.6.32` üretildi (EFB paketi `package_version` 0.6.32, EXE 0.6.32, `paket-manifest.json` 766 dosya); `dist\CheckerenList-0.6.32-win-x64.zip` 245.304.268 bayt, SHA-256 `FF66B56625E15E507EC2DE7F2C9E4C77EDDE3A350292ADAB10DC73460327A746`; kopyaları `release\0.6.32\` içinde, notlar `release\0.6.32\notlar.md`.
- **Yayın (29.12.2026, Eren'in onayıyla):** commit `7924b58`, tag `v0.6.32`; `git push origin main` + `git push origin v0.6.32`; GitHub release `v0.6.32` (zip + sha256.txt, "CheckerenList 0.6.32"). flightsim.to: `CheckerenList – Voice Checklist Copilot (Virtual First Officer)` sürümü **0.6.32** (Main Download, Major Update, dosya `CheckerenList-0.6.32-win-x64_4hJak.zip`, 233.9 MB, onaylı). Release paketi PC'de bir kez açılıp sürümü doğrulandı.

## 28.12.2026 — pistte başlama: kalkıştan hemen sonra yanlış Approach (v0.6.31 kaynağı)

- **Belirti:** Pistte başlayan Fenix A321 uçuşunda (ucus-gunlugu 19:49:57 RunwayStart, 19:54:34 kalkış) uygulama kalkıştan 19 sn sonra 1620 ft AGL'de Approach checklistini okumaya başladı (`read approach (its moment)`, 19:55:40).
- **Neden:** `Phase.Next` içindeki Climb→Approach kuralı (`lowAndDown && vs < -300 && (gearDown || flapsOut)`) kalkıştan hemen sonraki hafif alçalmayı/ufku kapatmayı, gear ve flap'lar hâlâ dışarıdayken gerçek yaklaşma sayıyordu; Approach tetikleyicisi (Descent/Approach + AGL < 10000) da hemen ateşleniyordu. RunwayStart, ≤ Taxi fazlı departure listelerini doğru şekilde bastırıyordu; sorun Approach'un erken fazından geliyordu.
- **İkinci neden (19:08 oturumu):** O oturumda hiç `RunwayStart` algılanmadı; 19:08:45'te Parked başlayıp 19:09:08'de motorsuz/beacon gelince `Before start` okundu. Fenix'in runway/gerçek sinyalleri 15 sn'den geç gelebiliyor; `RunwayLookSeconds` 15→45 sn yapıldı ve uçak hareket etmeye başlayınca (gs>1) arama kapatılıyor. Geç runway sinyali testi eklendi; kapıda başlayan uçuşu etkilemez.
- **Düzeltme (`src/CheckerenList.Core/Phase.cs`):** `maxAgl` (bu bacakta ulaşılan en yüksek AGL) eklendi; Climb→Approach artık yalnız `maxAgl >= 3000` olduktan sonra (gerçek bir tırmanış sonrası inişte) kabul ediliyor. Test eklendi: pistten kalkıp 1600 ft AGL'de -400 fpm ile flap/gear dışarıda uçmak Climb'da kalır ve hiçbir checklist okumaz; 3000 ft AGL üzerine çıkıp sonra alçalmak hâlâ Approach'a geçer. **260/260** test geçti.

## 28.12.2026 — v0.6.31 kaynağı: açılışta MSFS 2024 EFB kurulum teklifi (PilotPing benzeri)

- **PilotPing incelemesi:** PilotPing açılışta Community klasörünü ve kendi paketlerini (`pilotping-efb`, `pilotping-panel`) tarar; eksik/eski paket için "Kur / Şimdi değil / Bir daha sorma" teklif penceresi gösterir, Community klasörünü elle değiştirme/otomatik bulma sunar ve yalnız kendi paket klasörlerine dokunur; `--msfs` ile başlatılınca teklif göstermez. Bu akış CheckerenList'in WPF yapısına uyarlandı.
- **Eklenenler:**
  - `EfbOfferWindow` (`src/CheckerenList.App/EfbOfferWindow.cs`): açılışta MSFS 2024 Community klasörü bulunduysa ve `checkerenlist-efb` kurulu değilse veya eskiyse teklif penceresi — başlık, açıklama, kurulu/yeni sürüm satırı, Community yolu, **Klasör değiştir...** / **Otomatik bul**, onay kutusu, **Kur / Güncelle**, **Şimdi değil**, **Bir daha sorma**, sonuç ve MSFS'i yeniden başlatma notu. Kurulumda yalnız `<Community>\checkerenlist-efb` klasörüne yazılır.
  - `MsfsEfb.IsUsableCommunityFolder` (var olan, adı `Community` olan, sürücü kökü olmayan klasör), `FindCommunityFolder(..., overridePath)` elle seçimi tercih eder, `Install` doğrulaması; Store (`%LOCALAPPDATA%\Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\UserCfg.opt`) ve Steam (`%APPDATA%\Microsoft Flight Simulator 2024\UserCfg.opt`) desteklenir.
  - `Settings.EfbCommunityFolder` ve `Settings.EfbStartupPromptDisabled`; Ayarlar → Gelişmiş → MSFS 2024 EFB tablet uygulaması bölümünde Community yolu, Klasör değiştir/Otomatik bul, durum ve Kur/Güncelle düğmesi, "Açılışta öner" onay kutusu (etiket iki satıra sarılır).
  - Açılış akışı (`MainWindow.xaml.cs` OnReady): normal açılışta (İlk Kurulum sonrası, Yenilikler penceresi yoksa) teklif; `--msfs` ile açılışta veya "Bir daha sorma" seçiliyken sessiz güncelleme; MSFS 2024 Community klasörü yoksa hiç rahatsız etmez; izole/ekran görüntüsü kipinde çalışmaz. Ayarlar'daki kurulum Mobil Checklist sunucusunu açar.
  - 12 yeni arayüz metni 10 dile eklendi (8 locale dosyası); README, `docs/UYUMLULUK.md`, `BENI OKU.txt` güncellendi.
- **Sınama:** `.NET SDK 10.0.404` Release derlemesi 0 uyarı / 0 hata; **258/258** test geçti (Community klasörü doğrulama, elle seçilen klasörün UserCfg'nin önüne geçmesi, `Community` adı taşımayan klasörün reddi, yeni ayar varsayılanları, 10 dilde yeni metinler). EFB paketi değişmedi (sayfa/JS aynı, sürüm 0.6.31).
- **Görsel denetim:** `efb-offer.efb-offer.png` (açılış teklifi) ve `efb-settings.png` (Ayarlar EFB bölümü) sahte veriyle üretildi. hy4-flash ve mimo-v2.6-flash ilk turda teklif penceresini TEMİZ, Ayarlar görüntüsünü KUSURLU buldu (EFB bölümü kapalı "Advanced settings" altındaydı; ardından "Offer at startup" etiketi taşıyordu). Görüntü yakalama düzeltildi ve etiket iki satıra sarıldı; ikinci turda iki model de TEMİZ verdi. Üst denetim claude-haiku-5-5: her iki görsel TEMİZ.
- **Bağımsız kod denetimi (28.12.2026):** hy4-flash, mimo-v2.6-flash ve üst denetim claude-haiku-5-5 `7c132cf..619c7ce` aralığını inceledi. Gerçek bulgular düzeltildi: loopback EFB erişimine `Host` başlığı doğrulaması (DNS rebinding), copilot link'te EFB bypass'ının kapatılması (`allowEfbClients: false`), `/` sayfasına `X-Frame-Options: DENY`, `/efb/ping` OPTIONS preflight desteği, kurulumun önce kopyalama sonra sunucu/ayar sırası, `manifest.json` en son kopyalanarak yarım kopyanın eski sürüm gibi kalması, paket klasöründe junction/symlink reddi, geçersiz elle Community seçiminin otomatik klasöre düşmemesi, `Community2024` desteği, MSFS 2024 açıkken sessiz güncellemenin atlanması, sürüm karşılaştırmalı güncelleme (geriye dönüş yok), eksik/bozuk paket onarımı.
- **Antigravity Gemini (gemini-4-neon-high) kod denetimi:** `7c132cf..b8ff22d` incelendi. Düzeltilenler: hedef dosya symlink'i reddi + aynı klasörde geçici dosya ve `File.Move` ile atomik değiştirme (kopya/onarım), 0 baytlık dosya tam sayılmaz, `SyncEfbPackageSilently` eksik paketi de onarır, `CompareVersions` 4 bileşen/pre-release normalizasyonu, teklif penceresinde klasör değişince kurulu sürüm yeniden okunur ve güncel klasöre kurulum kapalı, `IsMsfs2024Running` süreç handle'larını kapatır ve okunamazsa yazmaz, çift `Host` başlığı reddi, EFB JS ilk açılışta iframe'i iki kez oluşturmaz ve ping gövdesini doğrular, `efb/build.ps1` çıktıdaki `VERSION`'ı app sürümüyle eşitler.
- **Bilinçli kalanlar:** `/efb` için `frame-ancestors` CSP'si Coherent GT'de denenmeden eklenmedi (clickjacking riski belgeli); 8787 portu doluysa EFB sabit portu nedeniyle bağlanamaz (uyarı yok); yayın öncesi sürüm artırılıp `efb/build.ps1` çalıştırılmalı — `v0.6.31` etiketi zaten yayınlandı, aynı sürüm numarasıyla paket güncellemesi dağıtılamaz.
- **Sınanmadı:** Teklif penceresinin gerçek MSFS 2024 Community klasörüyle açılıp kurulum yapması, Klasör değiştir/Otomatik bul ve "Bir daha sorma" akışının gerçek tıklamalarla denenmesi, MSFS 2024 EFB listesinde görünme, EFB içinde iframe/XHR, VR'da kullanım, canlı uçuş.

## 28.12.2026 — v0.6.31 kaynağı: MSFS 2024 EFB tablet uygulaması (yayınlanmadı)

- **Ne yapıldı:** CheckerenList için MSFS 2024'ün uçak içi EFB tabletinde görünen `checkerenlist-efb` paketi eklendi (`efb/`). EFB uygulaması (`CheckerenList`) `http://127.0.0.1:8787/efb` sayfasını iframe ile gösterir; sayfa büyük, yüksek kontrastlı, dokunmatik düğmeli (Onayla / Bekle / Tekrarla / Atla) ve mevcut mobil API'nin aynısını kullanır. VR'da kokpitteki EFB'den açılabilir.
- **Sunucu:** `KneeboardServer` yalnız loopback'e `/efb/ping` (CORS `*`) ve `/efb` sayfasını QR token'ı olmadan verir; `/api/state` ve `/api/cmd` token'sız isteklerde yalnız loopback + `X-CheckerenList-EFB: 1` başlığıyla kabul edilir. LAN'dan `/efb` 403 döner. Mobil sayfa ve `?vr=1` değişmedi.
- **Ayarlar:** Ayarlar → Gelişmiş → "MSFS 2024 EFB tablet uygulaması": durum (kurulu sürüm), **EFB uygulamasını kur** düğmesi (paketi `UserCfg.opt` → `InstalledPackagesPath\Community\checkerenlist-efb` içine kopyalar, Mobil Checklist sunucusunu açar, MSFS açıksa yeniden başlatma notu verir). Uygulama açılışta yalnız kendi paketi eskiyse sessizce günceller; başka Community paketine dokunmaz. Tüm yeni metinler 10 dile eklendi (8 locale dosyası güncellendi).
- **Paket:** `efb/build.ps1` SDK gerektirmeden `efb/checkerenlist-efb/` paketini üretir (manifest + layout + statik JS/SVG/thumbnail); `tools/yayinla.ps1` paketi `efb/` altında dağıtıma kopyalar.
- **Sınama:** `.NET SDK 10.0.404` ile Release derlemesi 0 uyarı / 0 hata; **258/258** test geçti (EFB loopback sayfası/ping/CORS, tokensız state 403, EFB başlığıyla state ve komut, LAN'dan EFB sayfası 403, UserCfg ayrıştırma, paket kurulumunun yalnız kendi klasörüne yazması, paket sürümü/URL eşliği, 10 dilde EFB metinleri). EFB sayfası sahte durumla Chrome'da 1024×768 görsel olarak denetlendi (alt ajan: TEMİZ). `efb/checkerenlist-efb` paketi SDK'sız üretildi; fspackagetool bu makinede `0x87E5002B` ile çıktı.
- **Yerel kurulum:** Paket Eren'in Community klasörüne (`C:\Users\eren1\AppData\Local\Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\Packages\Community\checkerenlist-efb`, sürüm 0.6.31) kopyalandı; test derlemesi `dist\CheckerenList-0.6.31-efb` üretildi. `EXE.xml` hâlâ eski `dist\CheckerenList-0.6.31` kopyasını gösteriyor; yeni EFB sayfası için `dist\CheckerenList-0.6.31-efb\CheckerenList.exe` çalıştırılmalı.
- **Sınanmadı:** MSFS 2024'ün EFB uygulama listesinde görünmesi, EFB içindeki iframe/XHR davranışı (Coherent GT), VR'da EFB'den dokunmatik kullanım, gerçek uçuş.

## 25.12.2026 · v0.6.31

- **MSFS kapanınca kendiliğinden çıkış:** Yalnız MSFS'in `EXE.xml` (`--msfs`) ile başlattığı kopya kendini kapatır. `FlightSimulator` / `FlightSimulator2024` süreci hiç görülmediyse kapanmaz; ilk görüldükten sonra ikisi de 10 sn yoksa normal çıkış yolu (`MainWindow.Quit`) çalıştırılır. Süreç listesi bağlantı durumundan bağımsız olarak 5 sn'de bir okunur; böylece MSFS duraklatılmış/menüde/yükleme ekranındayken çökse bile bağlantı "connected" kalsa dahi 10 sn içinde çıkılır. Okunamayan süreç listesi "unknown" sayılır ve 10 sn'yi başlatmaz/sürdürmez; PC uyku/uyanma sonrası sayaç baştan başlar. X-Plane linki kapanmayı yalnız X-Plane gerçekten veri gönderiyorsa veya X-Plane süreci varsa engeller. Linkin kopması tek başına neden değildir. Elle veya Windows'la açılan kopya açık kalır; `--msfs` başka başlatma yoluyla paylaşılmadığı için yeni argüman gerekmedi ve hand-off tüm argümanları (işareti de) aktarıyor.
- **Çıkış güvenliği ve ayar:** Önce uçuş günlüğü/journal yazımı ve konuşma biter; görünür ve ön planda bir uygulama penceresi varsa gizlenene/küçültülene kadar beklenir. Otomatik çıkışta kayıt hatası diyaloğu gösterilmez. `Settings.CloseWithSimulator` (varsayılan açık) Ayarlar → Hızlı kurulum'da; değişikliği anında etki eder ve kaydedilir, 10 dile çevrildi. 0.6.31 sürüm notları eklendi. MSFS açılışında güncelleme bulunsa da ana pencere öne getirilmez; SimLoop kaynak değişiminde yeniden başlarken "disconnected" yayınlar (denetim düzeltmeleri).
- **Sınama:** .NET SDK 10.0.115 ile Release derlemesi 0 uyarı / 0 hata. **255/255** test geçti (`recordings/` ile birlikte). Denetim bulguları için eklenen testler eski kodda başarısız olan çökme/bağlantı, unknown süreç listesi, uyku/uyanma, X-Plane veri/süreç koşulu, ayarın anında etkisi, güncelleme bildirimi ve SimLoop yeniden başlatma davranışlarını kapsar. Gerçek MSFS/X-Plane, GUI'de otomatik çıkış, ön plan penceresi algısı, gerçek Win32 erişim hatası, gerçek uyku/uyanma ve normal çıkışta tray/audio geri yükleme canlı sınanmadı.

## 16.12.2026 · v0.6.30

- **VR uyumlu kneeboard görünümü:** Mevcut mobil kneeboard sayfasına (`KneeboardServer.cs`) büyük, yüksek kontrastlı, kaydırma istemeyen bir okuma modu (`?vr=1`; ekran boyutundan bağımsız olarak sayfa içinden de açılıp kapanabilir) eklendi. Etkin checklist adını, ilerlemeyi, etkin maddeyi, beklenen yanıtı ve sıradaki 3 maddeyi otomatik takip ederek gösterir; telefon düzenini bozmaz.
- **Yerel `127.0.0.1` desteği ve Ayarlar → VR'da kullan:** Sunucu yerel ağ IP'sine bağlansa bile aynı bilgisayardaki VR araçlarının (OpenKneeboard Web Dashboard, OVR Toolkit, XSOverlay) her zaman erişebilmesi için eşlik eden `127.0.0.1` dinleyicisi ve `LocalUrl(vr: true)` eklendi. Ayarlar'a OpenKneeboard, OVR Toolkit ve XSOverlay için tek tıkla VR adresi kopyalama ve kısa kurulum adımları koyuldu; tüm yeni metinler 10 dile çevrildi.
- **Mini HUD pencere yakalama kontrolü:** `MiniWindow` sabit başlıklı (`CheckerenList mini`) ve tıklamayı geçiren (`WS_EX_TRANSPARENT`) bir pencere değildir; Sabit modda yakalanabilir. `WS_EX_TOOLWINDOW` nedeniyle bazı yakalayıcılarda görünmeyebileceğinden ana öneri `127.0.0.1` VR kneeboard sayfası olarak belgelendi.
- **Ses seviyesi %200 + limiter (0.6.29 yayınlanmadan bu sürüme alındı):** Ses ayarı %200'e kadar açılıyor. %100 üstünde tepe limiteri (anında kısma, 80 ms toparlanma, tavan 0,95) patlamayı önlüyor. %100 ve altı eskisi gibi. 232 kayıt ses zincirinden (Kulaklık efekti açık) geçirilip ölçüldü: %90 → -17,4 LUFS, %150 → -14,3 LUFS, %200 → -13,4 LUFS.
- 240 otomatik test geçti. Yeni paket yerel bilgisayarda açılıp VR kneeboard görünümü tarayıcıda gözle kontrol edildi; **VR gözlük, canlı simülatör/uçuş ve canlı yayın/kulaklık ses testi sınanmadı**.

## 14.12.2026 · v0.6.28

- 12.12 uçuşunda alçalışta 10.000 ft anonsu duyulmadı. Günlükte geçiş kaydı vardı, ses yoktu; en olası neden ATC beklemesinin (yanıt payı 40 sn) anonsun 35 saniyelik ömrünü aşması. ATC sesi günlüğe yazılmadığı için kanıtlanmadı.
- Anons artık ATC'yi beklemiyor. Açık checklist, süren konuşma, basılı PTT veya kullanılamayan telemetri varsa 3 dakikaya kadar erteleniyor; yarıda kesilirse tekrar ediliyor; sonuç ve neden günlüğe yazılıyor.
- Telsizin kestiği `checklist ready` ve `checklist complete` tekrar söyleniyor. Sırasını bekleyen checklist için 40 sn yerine 8 sn ATC sessizliği yetiyor; o sırada ATC yeniden konuşursa checklist duruyor. Açıkken ATC ile duran checklistin 40 sn sonra sürmesi değişmedi.
- 237 otomatik test geçti. Uçuşta, canlı ATC istemcisiyle sınanmadı.

## 13.12.2026 · v0.6.27

- Yeni profil `profiles/phenom-300e.json` (FSReborn Embraer Phenom 300E): 12 liste, 52 madde. Cümleler özgün; aşama sırası FSReborn kılavuzunun (v1.08) normal prosedürleriyle karşılaştırıldı, metin kopyalanmadı. Yalnız standart değerler okunuyor (park freni, beacon, strobe, takım, flap, motorlar).
- Eren'in 9 yeni ses kaydı `recordings/` klasörüne eklendi (toplam 232). Kayıtsız kalan checklist cümlesi ya da sistem anonsu yok; test artık bunu istisnasız denetliyor.
- README'deki "özel profil düzenleyicisi ile yeni uçak eklenir" yanlışı düzeltildi: düzenleyici yalnız zamanlamayı değiştirir.
- 234 otomatik test geçti. Phenom profili örnek uçuş verisiyle sınandı, uçakta denenmedi.

## 12.12.2026 · v0.6.26

- 12.12 uçuş günlüğünde 50 sesli denemenin 12'si işlemedi: `landing no blue` yanındaki fazladan söz "no" yüzünden ret sayılıyordu (4), checklist adı tam duyulmuyordu (4), tekil tanıma hataları (4).
- **Ses onayı** üç seçenekli oldu; **Rahat** varsayılan (`VoiceStrictness`). Bas-konuş basılıyken ret ve komutlar dışında her söz açık maddeyi onaylar; yalnız anlaşılmayan ses için en az 0,5 sn gerekir. Adında başlığın bir kısmı geçen ya da "start" / "checklist" denen istek listeyi açar. Eşikler: yanıt 0,6 → 0,4, liste açma 0,8 → 0,6. `skip` / `undo` / `restart` eski eşiklerde. Eski `StrictVoiceConfirm=true` ayarı Sıkı olarak taşınır.
- Her modda: tuş bırakıldıktan sonra 0,3 sn daha dinleniyor; bırakınca 900 ms yankı beklemesi uygulanıp kısa cevabın sessizce düşmesi giderildi; beklenen yanıtın parçası olan "no" ret sayılmıyor.

## 09.12.2026 · v0.6.25

- Uygulamanın bas-konuş tuşu ATC beklemesini ses tanımadan kaldırıyor. Elle bekletme ve telsiz PTT önceliği korunuyor. ATC konuşurken açık mikrofon kapısı kapanıyor. Sesle sıraya alınan listeler açıldığında kendi ATC davranışını koruyor.
- İlk kurulum **Başlat** düğmesiyle tamamlanıyor. Uçuş raporu ve panoya kopyalanan metin seçili uygulama dilini kullanıyor. Beş eksik arayüz anahtarı sekiz ek sözlüğe eklendi.
- Yerel NuGet paketleriyle 227/227 Release testi geçti. Fiziksel tuş, mikrofon ve canlı simülatör ile ATC istemcisi birlikte sınanmadı.

## 08.12.2026 · 0.6.21 Esnek ses onayı, sadeleştirilmiş arayüz, 3B animasyonlar ve kaptan ödülleri

- **Varsayılan esnek ses onayı (`StrictVoiceConfirm = false`):** Aktif checklist maddesinde bas-konuş ile konuşulduğunda, söylenen söz kontrol komutu (`skip`, `hold`, `undo`, `repeat`, `restart`), açık olumsuzluk (`no`, `not`, `negative`...) veya açık karşı konum (`on` beklerken `off`, `up` beklerken `down` vb.) olmadığı sürece maddeyi onaylar; simülatör telemetrisi varsa switch doğrulaması yine uygulanır. Zorluk/birebir eşleşme isteyenler **Ayarlar → Mikrofon ve sesli komut → Sıkı ses doğrulaması** seçeneğini açabilir.
- **Bas-konuş cümle bölünmesi ve uzun okuma iyileştirmeleri:** Bas-konuş tuşu basılıyken Vosk'un nefes/duraksama anında cümleyi ortadan kesmesi engellendi; tüm kayıt tuş bırakılınca tek parça çözülür. 3+ kelimeli cümlelerde güven skoru `Min` yerine ortalama ile hesaplanır. `NumericReadbacks.Vocabulary` içine `degrees`, `knots`, `hectopascals`, `inches`, `mcp` vb. eksik kalıp kelimeleri eklendi; `ChecklistSpeechVariants` `on` listesine `oh` eklendi.
- **Sadeleştirilmiş arayüz & güncelleme bandı:** Ana sekmeler 4 başlığa indirildi (gelişmiş sekmeler Ayarlar'dan isteğe bağlı açılır), ikincil butonlar `Diğer ▾` menüsüne alındı, Ayarlar **Hızlı kurulum** + daraltılabilir **Gelişmiş ayarlar** şeklinde düzenlendi. Yeni sürüm bulunduğunda üstte `UpdateBanner` ve tepsi balonu gösterilir (`--msfs` küçültülmüş başlangıçta da çalışır).
- **3B köşe bildirimi & kokpit EFB sesi:** Blender 5.3 ile üretilen 24 karelik 3B sprite şeritleri (`anim_confirm.png`, `anim_complete.png`, `anim_warning.png`), 3 sn tamamlanma kartı, kayarak kapanma ve isteğe bağlı kokpit onay sesleri (`sfx_tick.wav`, `sfx_complete.wav`) eklendi.
- **Uçuş raporları: 3B Checklist madalyaları, SOP serisi ve kaptan rütbeleri:** Zorunlu checklistlerin tamamlanmasıyla (isteğe bağlı kapanış/devir listeleri hariç) **Tam SOP**, **Sıfır Uyuşmazlık** ve **Kusursuz Uçuş** 3B madalyaları, toplam madalya/SOP serisi sayaçları ve **Yardımcı Pilot**, **Hat Kaptanı**, **Baş Kaptan (Check Airman)** 3B rütbe rozetleri eklendi.
- **Sınama durumu:** Kullanıcı dizinine `.NET SDK 10.0.404` kuruldu ve `220/220` otomatik test geçti. Fiziksel mikrofon ve canlı simülatör uçuşu henüz sınanmadı.

## 07.12.2026 · 0.6.20 Checklist ses benzerleri

- Standart checklist cevaplarına ve sayısal okumalara sesçe yakın Vosk yazımları eklendi. Örneğin `auto break for` AUTOBRAKE FOUR, `flaps won plus eff` CONF 1+F, `gear dawn` GEAR DOWN olarak işlenir. Tam ifade açık maddeye bağlanır. Dolgu sesleri ve sayı olabilen kısa sözcükler ekipman adıyla birlikte aranır. [Ses benzerleri](CHECKLIST_SES_BENZERLERI.md)
- Vosk önce standart sözlükle çözümler. İlk sonuç düşük güvenli veya tanınmamışsa aynı ses bellekteki kısa tampon üzerinden ses benzerleri sözlüğüyle yeniden değerlendirilir. Geçerli bir ilk sonuç korunur.
- Ana penceredeki dört checklist modunun adı ve seçili modun ne yaptığına ilişkin kısa açıklama güncellendi.
- .NET SDK 10.0.115 ile 219 Release testi geçti. Windows x64 paketi uygulama, Vosk modeli, SimConnect.dll ve .NET 10 çalışma zamanını içerir. ZIP’te 750 dosyanın SHA-256 özeti doğrulandı ve çıkarılan uygulama yalıtılmış Fenix örnek verisiyle açıldı. Fiziksel mikrofon ve canlı simülatör sınanmadı.

## 07.12.2026 · Checklist yanıtlarındaki ses tanıma hataları

- Vosk’un `now`, `arms` ve `idle descent` çıktıları, açık maddede karşılığı varsa sırasıyla NAV, ARMED veya IDLE DETENT olarak işlenir. Eşik değişikliği yalnız ölçülen NAV → `now` dönüşümüne uygulanır. Telemetri kontrolü mevcut onay yolundan geçer. [Ölçülen eşleşmeler](SESLI_CHECKLIST_YANIT_ONERILERI.md)
- .NET SDK 10.0.115 ile derleme ve 217 otomatik test geçti. Fiziksel mikrofon ve canlı simülatör sınanmadı.

## 06.12.2026 · Securing the Aircraft

- A32X ve A350 profillerinde Parking tamamlandıktan ve profil koşulları sağlandıktan sonraki otomatik bekleme 999 saniyeye çıkarıldı. “Securing the aircraft” tam adıyla süre dolmadan açılabilir. “Securing checklist” ve “last passenger left” komutları da kullanılabilir.
- 216/216 otomatik test geçti. Fiziksel mikrofon ve canlı simülatör sınanmadı.

## 06.12.2026 · ATC ve After Landing bekleme süreleri

- Otomatik ATC modu son algılanan sesten sonra 40 saniye kesintisiz sessizlik bekler. Yeni konuşma süreyi baştan başlatır. Süre dolunca açık checklist “Resuming.” diyerek kaldığı maddeden devam eder.
- After Landing, doğrulanan pist çıkışının ilk ölçümünden 60 saniye sonra açılır. Bu süre içinde park edilirse bekleme devam eder. Güvenilir pist çıkışı verisi yoksa teker koyduktan sonraki 90 saniyelik yedek süre kullanılır.
- 216/216 otomatik test geçti. Canlı BeyondATC ve simülatör uçuşu sınanmadı.

## 05.12.2026 · 0.6.19 Yerel yardımcı pilot bağlantısı

- Mobil checklist (kneeboard) ile aynı durum/komut arayüzü artık her açılışta yalnız 127.0.0.1 üzerinde de açılıyor (rastgele boş port, her açılışta yeni 32 haneli anahtar). Port, anahtar ve süreç numarası `%LOCALAPPDATA%\CheckerenList\copilot-link.json` dosyasına yazılıyor, uygulama kapanırken dosya siliniyor. Mobil checklist ayarı kapalı olsa da bu bağlantı açık; ağa (LAN) açılmıyor.
- Amaç: aynı bilgisayarda uçağı uçuran bir program (Flightdeck One) checklist'i CheckerenList'e okutsun, maddeleri pilot olarak onaylasın (`confirm`), sunulan listeyi başlatsın ve pas geçmeyi bildirsin. Komut listesine `goaround` eklendi (yerel arayüzdeki go-around eylemiyle aynı).
- Uygulama simülatöre yine hiçbir şey yazmıyor.
- 216/216 test geçti. Bağlantı dosyası ve uçtan uca onay canlı simde sınanmadı.

## 03.12.2026 · 0.6.18 ilk checklist 7 dakika bekler

- Eren'in canlı PMDG 737 uçuşunda Preflight, dördüncü window heat açıldıktan 3 sn sonra geldi (günlükte 23:20:09 dört anahtar 1, 23:20:12 okuma başladı). Seat belts bu listeyi tetiklemiyor; window heat akışın erken bir adımı olduğu için liste erken geliyordu. PMDG_NG3_Data bayt yerleri (window heat 230–233, fasten belts 219) kurulu SDK başlığına karşı yeniden hesaplandı, doğru.
- Eren'in kararıyla bekleme süreleri: PMDG/iFly 737 Preflight window heat'ten 7 dk sonra (3 sn idi), A32X Cockpit preparation seat belts'ten 7 dk sonra (3 dk idi), A350 Cockpit preparation seat belts'ten 7 dk sonra (2 dk idi). PMDG 777 Preflight artık ADIRU, dört window heat ve seat belts (AUTO/ON) sağlandıktan 7 dk sonra geliyor (4 sn idi); 0.6.6'da eklenen "CHKL açık veya autobrake RTO" koşulu kaldırıldı. Koşul 3 sn'den uzun bozulursa süre baştan başlar. Cümleyle veya adıyla açma eskisi gibi hemen çalışır.
- 216/216 Release testi geçti (sekiz test yeni süreye göre güncellendi, 737 testine "window heat'ten hemen sonra gelmez" denetimi eklendi, 777 testi CHKL'siz 7 dk beklemeye çevrildi). Canlı simde sınanmadı. 0.6.18 paketi bu değişikliği ve 0.6.17 paketinden sonra kaynağa giren eski SimBrief OFP düzeltmesini içerir.

## 03.12.2026 · 0.6.17 Yanıt doğrulama, pist çıkışı ve ECL

- Sayılı yanıtlar alanlarına ayrılıyor. V hızlarının sırası ve makul sayı aralıkları denetleniyor. Pound/kg ve inHg/hPa dönüşümleri ile okunabilen değerler karşılaştırılıyor. Söylenen değer geçmişte pilot yanıtı olarak görünür.
- 777, etiketsiz sıralı kalkış hızları ve iki ayrı altimetre yanıtını kabul ediyor. İkinci MSFS altimetre eşlemesi Sinyal testi üzerinden doğrulandığında kokpit karşılaştırmasına katılıyor. ECL için görüş alanı ve tamamlama verisiyle desteklenen hatırlatmalar kullanılıyor.
- 737 pound yakıt ve derate/assumed temperature yanıtları, Airbus pist/kavşak ve açıkça belirtilen CAT III NO DH yanıtları eklendi. Bildirilen pist veya iki açık giriş noktası değişirse kalkış verisinin yeniden kontrolü isteniyor. A350’de CONF 3 ile FULL ayrı seçenek.
- FlyByWire Taxi ve Landing listelerinde Cabin ready, Parking listesinde Yellow electric pump eklendi. Radar yanıtı radar ve PWS konumunu birlikte söyler. Yeni ses satırları paket kaydı yoksa Windows sesiyle okunur.
- After Landing otomatik açılışı güncel pist üstü gözlemini izleyen iki saniyelik kararlı pist dışı veriyi bekliyor. Görülebilen pist üstü konumunda 90 saniye dolsa da açılmıyor. Güvenilir pist verisi yoksa teker koyduktan 90 saniye sonra yerde açılıyor.
- Otomatik yeni bacak, kalkış meydanı varış meydanı olsa bile eski (en çok 20 dk önceki varıştan önce üretilmiş) ya da üretim zamanı bilinmeyen SimBrief OFP ile başlamıyor. Aynı meydana dönen plan da yeni bacak sayılmıyor. Bu durumda yakıt ikmali, kalkış hazırlığı veya elle başlatma yolu kalıyor. 0.6.9 denetimindeki "eski OFP yeni bacak başlattı" bulgusu için regresyon testi eklendi. Test düzeltme geri alınınca kırılıyor. Bu düzeltme RAR paketlendikten sonra kaynağa girdi, paketli 0.6.17 içinde yok. Canlı SimBrief ile sınanmadı.
- 216 Release testi, 16 yeni sentetik ses denemesi ve 49 önceki ses regresyonu geçti. Windows x64 RAR bütünlük kontrolünü geçti. Çıkarılan 750 dosyanın özetleri manifestle eşleşti ve uygulama sentetik FlyByWire verisiyle 0.6.17 olarak açıldı. Paket yerel bağımlılık önbelleğiyle üretildi. NuGet güvenlik denetimi bu koşuda çalıştırılmadı.

## 03.12.2026 · 0.6.16 Boeing 777 ve Airbus sesli yanıtları

- PMDG 777’ye sayılı uçuş aletleri, MCP, kalkış hızları, trim, VREF/minimums ve altimetre yanıtları eklendi. RTO için açık söyleyiş ve flap değerleri için tekrar seçenekleri eklendi.
- A320 ailesi, A330, ToLiss A321 ve A350’de yakıt miktarı, baro, kalkış hızları ve FLEX/TOGA, pitch trim, pist/SID, FCU irtifası ve minimums yanıtları eklendi. A350 pist durumu, frenleme raporu, RTO ve BTV söyleyişleri genişletildi. [Yanıt örnekleri](CEVAP_LISTESI.md)
- Yeni sayılı yanıtlar pilot onayı olarak işlenir. Kokpitten okunabilen yakıt ve QNH ekranda gösterilir. 777 ve A350 elektronik checklist pilot kutucukları kokpitte elle işaretlenir.
- 213 Release testi, 29 yeni sentetik ses örneği ve 20 önceki 737 ses örneği geçti. Windows x64 arşivi bütünlük testini geçti. Çıkarılan 750 dosya manifesto ile eşleşti ve uygulama sentetik PMDG 777 verisiyle Preflight listesini açtı. Canlı uçuş ve fiziksel mikrofon sınanmadı. Paket yerel bağımlılık önbelleğiyle üretildi. NuGet güvenlik denetimi bu koşuda çalıştırılmadı.

## 03.12.2026 · 0.6.15 Boeing 737 sayılı yanıtları

- PMDG 737 NG ve iFly 737 MAX, 737 checklistinde sayılı alet, yakıt, MCP, V hızı, trim, basınçlandırma, iniş verisi ve altimetre yanıtlarını kabul ediyor. Flap için üç tekrarlı konum ve green light, autobrake için RTO'nun açık söylenişi ve alçalışta tek sayı eklendi. [Yanıt örnekleri](CEVAP_LISTESI_B737.md)
- PMDG 737 veri yayınından MCP IAS/heading/altitude, FMC V1/VR/V2 ve iniş flapı/VREF okunduğunda ilgili maddede gösterilir. Bu alanlar otomatik onay koşulu olarak kullanılmaz.
- 212 Release testi ve uygulamanın ses girişinden geçirilen 20 sentetik kayıt kontrolü geçti. Canlı PMDG/iFly uçuşu ve fiziksel mikrofon sınanmadı.
- Yerel Windows x64 RAR bütünlük testini geçti. Çıkarılan 750 dosya boyut ve SHA-256 ile manifestle eşleşti. Arşivden çıkarılan uygulama Fenix örnek verisiyle 0.6.15 olarak açıldı. Paket, önbellekteki bağımlılıklarla üretildi. Bu koşuda NuGet güvenlik denetimi çalıştırılmadı.

## 03.12.2026 · 0.6.14 kaynak ve paket eşlemesi

- 0.6.10–0.6.14 arasındaki uygulama, otomatik test ve paketleme değişiklikleri sürüm kaynaklarına alındı. Windows beta paketi aynı commit'ten üretilir. Git etiketi `v0.6.14` sürüm kaynaklarını gösterir.

## 03.12.2026 · 0.6.14 görsel kılavuz

- README iki dilli hızlı başlangıç, İngilizce uçak tablosu, gerçek 0.6.14 arayüz görüntüleri ve sorun giderme adımlarıyla yenilendi. Depodaki kaynak sürümü ve kapalı test paketi ayrı belirtiliyor.
- Paket kılavuzu dört sayfaya çıktı. Türkçe ve İngilizce bölümler kurulum, prova, checklist, Mini HUD ve uçuş günlüğünü gerçek ekran görüntüleriyle anlatıyor. Dört sayfa Poppler ile işlenip görsel olarak incelendi.
- Yedi belge ve görsel dosyası GitHub ana dalına `9bf09e6` ile gönderildi. GitHub README HTML çıktısı doğrulandı. `CheckerenList-0.6.14-Gorsel-Kilavuz.rar` için arşiv bütünlüğü, manifestteki 750 dosya ve arşivden çıkarılan yeni PDF kontrol edildi.

## 03.12.2026 · 0.6.14 Checklist geri bildirimi ve ilk uçuş

- Mini HUD üç saniye boyunca telemetri, sesli pilot onayı veya manuel pilot onayını gösterir. Uyuşmazlık ve telemetri yokluğu da kaynağın yanında belirtilir. Kabul edilmeyen bir sesli yanıt için mevcut maddeye bağlı kısa duyulan/beklenen satırı görünür.
- Ayarlar → Prova ve sessiz izleme, gerçek mikrofon ve ses çıkışıyla simülatörsüz prova açar. Atanan Onayla tuşu veya joystick düğmesi ayrı doğrulanır. Prova checklist veya geçmişe madde eklemez.
- Sessiz izleme varsayılan kapalıdır. Tetik kararları `ucus-gunlugu.txt` dosyasına `shadow would start` / `shadow would offer` satırları olarak yazılır. Elle açılan checklistler çalışır. Ön koşulu bir checklistin tamamlanmasına bağlı tetikler, o koşul gerçekleşene kadar oluşmaz. Otomatik 10.000 ft ve yeni bacak duyuruları devre dışı kalır.
- Güncelleme sorgusunun GitHub adresi depo origin'i ile eşleşiyor. Depo özel ve anonim `releases/latest` isteği 404 döndü. Uygulama artık bu durumda herkese açık bir sürüme erişilemediğini bildirir.
- 210 Release testi geçti. Dağıtım EXE'si izole veri klasöründe Fenix örneğiyle açıldı; Ayarlar, sürüm ve sessiz izleme durumu görüldü. RAR bütünlüğü ve paketteki SimConnect.dll özeti kontrol edildi. Canlı uçuş ve fiziksel giriş aygıtları sınanmadı.

## 02.12.2026 · 0.6.13 Mini HUD görünüm modları

- Ayarlar → Mini HUD içinde **Akıllı**, **Sabit** ve **Yalnız gerektiğinde** modları, yüzde 20–100 arka plan opaklığı ve aktif/bekleyen önizleme eklendi. Varsayılan Akıllı modda panel boşta soluklaşır, üzerine gelince geri belirginleşir. Metin ayrı katmanda okunur kalır.
- Yalnız gerektiğinde modu etkin/bekletilen checklisti, hazır teklifi, uyarıyı ve kısa tamamlanma sonucunu gösterir. Tekrar görünür olduğunda kayıtlı Mini HUD konumu kullanılır.
- Beklenen checklist yalnız geçerli uçuş evresine uyan otomatik adaylardan seçilir. Seyirde geride kalan Line up artık sonraki liste olarak görünmez.
- 209 Release testi geçti. Fiziksel joystick ve canlı ToLiss/MSFS uçuşu bu sürümde sınanmadı.

## 02.12.2026 · 0.6.12 10.000 ft ses kaydı

- Eren’in gönderdiği “Ten thousand flow” kaydından bir okuma alındı. Kenar sessizliği kırpıldı ve 48 kHz mono 16 bit WAV olarak pakete eklendi.
- Tırmanışta 9.500 ft ve alçalışta 10.500 ft gösterge irtifasında aynı paket kaydı kullanılır. Bu anons Windows sesi ve özel ses profili yerine gönderilen kaydı kullanır.
- Kayıtlı anons ilk açılış ve eski sürümden yükseltmede açık başlar. 0.6.12’de Ayarlar’dan kapatılan tercih sonraki açılışta korunur.
- 207 Release testi geçti. İrtifa eşiklerinin ve ses dosyası seçiminin otomatik kapsamı var. Canlı simde eşik geçişi yeniden sınanmadı.

## 02.12.2026 · 0.6.11 tek dosyalık tester günlüğü

- Uçuş günlüğü sürüm, simülatör kimliği ve bildirdiği sürüm, uçak adı/modeli/varyantı ve etkin profil bilgilerini oturum değişince yazar. Günlük boyut sınırında döndüğünde bu bilgiler yeni dosyanın başına tekrar gelir.
- Checklist maddesi tamamlandığında veya yeniden açıldığında sonuç, eldeki cevap, telemetri okuması, uyuşmazlık ve eksik veri durumu aynı .txt dosyasına yazılır. Tanınan söz ve güven puanı mevcut ses satırlarında yer alır. Yolun kişisel klasör kısmı yerine uçak klasörü/varyantı kaydedilir.
- Tester’dan istenecek dosya **Ayarlar → Uçuş günlüğünü göster → ucus-gunlugu.txt**. Simülatörün sağlamadığı uçak/telemetri bilgileri boş görünür.

## 02.12.2026 · GitHub devri ve 0.6.10 tester paketi

- İlk Git geçmişi 4f0a308 (0.6.9). GitHub özel depo, kontrol anında main = f128cb8. README, GPL metni, proje PDF'leri, Antigravity değerlendirmesi ve asistan kuralları GitHub'da kayıtlı. Sürüm sayfasında v0.6.9 bulunmadı.
- 0.6.10 yerel değişiklikleri. GitHub kelime logosuna açık ve koyu arka planda okunur koyu zemin, daha kısa iki dilli README ve iki sayfalık EN/TR kılavuz, İngilizce uçak tablosu, mevcut YouTube adresi. Doğrudan bağış URL'si teyit bekliyor.
- Uygulama sürümü ana pencerenin altına eklendi. Mini panel hazır listeyi veya profil sırasından beklenen sonraki listeyi gösteriyor. Tahmin bir tetik garantisi taşımıyor.
- Genel sesli “checked” çok seçenekli maddelerde pilot onayı olarak kabul ediliyor. Belirli bir kol konumu uydurulmuyor. Güvenilir telemetriyle açık uyuşmazlık sesle geçilemiyor.
- Ayarlar'daki isteğe bağlı MSFS 10.000 ft akışı gösterge irtifasını okur. 9.500 ft tırmanış ve 10.500 ft alçalış kesişimlerinde iniş ışıkları ve transponder hatırlatılır. Uçuş başına her yönde tek tetik. Checklistlerin mevcut tetikleri ve simülatör kumandaları olduğu gibi kalır.
- 205 Release testi geçti. Yeni sınamalar seçenekli maddede pilot onayı, güvenilir uyuşmazlığın engellenmesi, tırmanış/alçalış eşiği, duraklama, telemetri boşluğu ve tekrar anonsunu kapsıyor. Canlı 737 test uçuşu, fiziksel mikrofon ve canlı irtifa uyarısı açık.
- Yereldeki 0.6.9 bağımsız denetimi ayrı sürüm baz çizgisini ve önceki AI kararlarını kaydeder.

### 737 tester geri bildirimi

Tester, seyir öncesinde checklistlerin kendiliğinden sıraya girdiğini ve ses tanımayı olumlu bulduğunu bildirdi. Test sürümü, uçak varyantı ve varış sonucu teyit bekliyor. Ekran görüntülerinde “pilot onayladı (ses)” ve “telemetri uyuşmadı” ayrı kayıtlar. Bilerek yanlış söylenen anti-collision cevabı ilk uyarıyı aldı. Sonraki kabulün güvenilirlik türü için günlük gerekir.

| Gözlem | Kaynakta karşılığı |
|---|---|
| PACKS AUTO dışındayken geçti | Before taxi ve After takeoff PACKS maddelerinde telemetri kuralı bulunmuyor. “Auto” veya “checked” kabul edilirse pilot onayıdır. |
| “Flaps 5 green light” ilk seferde geçmedi | “Flaps five green light” kabul edilen ifadeler arasında. Ham tanınan metin, güven puanı, checklist maddesi ve kokpit konumu gerekli. Ekran görüntüsü tanıma hatası ile uyuşmazlığı ayırmıyor. |
| Engine start switch OFF kabul edilmedi | Before taxi, NG için Auto/Continuous, MAX için Continuous bekliyor. After takeoff listesinde OFF geçerli. Liste adı, varyant ve gerçek kumanda konumu gerekli. |
| Before taxi taxi light sorusu gelmedi | Bu adla ayrı bir madde bulunmuyor. SOP’ye göre ayrı bir madde isteniyorsa hangi işletme/akışta geçmesi gerektiği teyit edilmeli. |
| Mini panelde sıradaki liste adı | 0.6.10'a eklendi. Hazır ve beklenen ifadeleri ayrı. |

Tester’a gönderilebilecek kısa metin:

> Hocam, 737 notlarını ayırabilmek için program sürümünü, MSFS sürümünü ve tam uçağı (PMDG NG mi, iFly MAX mı) yazar mısın? Packs, flaps ve engine start switch anında hangi checklist açıktı, kokpitte ne seçiliydi, tam olarak ne söyledin ve ne oldu? Mümkünse Geçmiş’teki ilgili satırları veya uçuş günlüğünden o anın 30 saniyelik kesitini paylaş. Tüm dosyaya gerek yok. Varsa kişisel ad ve simbrief bilgini çıkartabilirsin. İnişten sonra Approach, Landing ve Parking’in kendiliğinden gelip gelmediğini de yazarsan çok işime yarar.

## 29.11.2026 · G1 · Bitti

- Değişenler: `Engine.cs`, `CopilotSession.cs`, `Scheduler.cs`, `tests/CheckerenList.Tests/Program.cs`.
- Geri Al tamamlanma kaydını hemen kaldırıyor. Sıradaki ve henüz açılmamış `AfterCompleted` teklifi geri çekiliyor, yeniden tamamlanınca tekrar değerlendiriliyor. Daha önce açılan bağlı listenin kaydı korunuyor.
- Geri Al ile yeniden açılan liste, geçerli uçuş kaydından parkta ve havada yeniden okunuyor. Uçuş kaydı biçimi aynı, yeni açık liste işaretini eski uygulama sürümleri yorumlayamaz. Yeni oturum listeyi baştan okur.
- Kırmızı: 127 geçti, iki hedef test beklenen hatalarla kaldı. Yeşil: 129/129. Çözüm ve uygulama derlemesi 0 uyarı, 0 hata.
- Astra incelemelerinde normal kayıtların geri yüklemesi ve parkta çift teklif riski bulundu. İkisi de düzeltildi. Parkta yeniden açılan After landing için regresyon kapsamı eklendi.
- Canlı kanıt: gerekmedi. Paket veya sürüm üretilmedi.
- Geri dönüş: `docs/yedek/G1-oncesi`.

## 29.11.2026 · G2 · Bitti

- Değişenler: `Engine.cs`, `Speech.cs`, `MainWindow.Views.cs` ve testler.
- Yalnız oku canlı veri kaybında durur. Bağlantı döndüğünde aynı maddeyi baştan seslendirir. Madde ancak soru ve cevabın ikisi de çalındığında ilerler. Ses hatası görünür ve maddede bekler. Tekrarla ile yeniden denenebilir. Bilinçli kesme ayrı sonuçtur.
- Kırmızı: 129 geçti, 2 hedef test kaldı. İlk yeşil: 131/131. Astra'nın kod incelemesinden sonra bağlantı kaybı ve mod değiştirme testi, örnek veri dışında sessiz oynatma koruması ve kesintide Tekrarla bildirimi eklendi. G2b ile birlikte 133/133, çözüm 0 uyarı / 0 hata.
- Donanımla ses ve canlı sim kopması denenmedi. Paket yok.
- Geri dönüş: `docs/yedek/G2-oncesi`.

## 29.11.2026 · G2b · Bitti

- Değişenler: `Engine.cs`, `MainWindow.Views.cs`, testler. Bağlı canlı sim duraklatılmışken elle onay reddedilir ve sebep görünür. Devam edince veya bağlantı yokken elle onay çalışır.
- Kırmızı: 131 geçti, 1 hedef test kaldı. Yeşil: 133/133, çözüm 0 uyarı / 0 hata.
- Astra ortak giriş noktasını ve kopma senaryolarını inceledi. Fiziksel düğme ve sim ile sınanmadı. Paket yok.
- Geri dönüş: `docs/yedek/G2b-oncesi`.

## 29.11.2026 · G3 · Bitti

- Değişenler: `Scheduler.cs`, `CopilotSession.cs`, `MainWindow.Views.cs`, testler. K1: Tandır düzeninde Line up'ın anı gelirse Taxi hazır teklifi görünür. Taxi pilot tarafından tamamlanana veya kendi şartıyla başlayıp bitene kadar Line up bekler. Süresi geçen teklifler düşer. Reddedilen kalkışta yeniden hatırlatılabilir.
- Uçuşta zamanlama değişirse açılmamış teklifler ve bekleme sayaçları temizlenir. Açık liste, tamamlanmış listeler ve uçuş evresi korunur. Aynı düzeni tekrar seçmek mevcut teklifi bozmaz.
- Kırmızı: 133 geçti, hedef K1 testi kaldı. Yeşil: 136/136, çözüm 0 uyarı / 0 hata. Fenix ve genel Airbus profilleri üç modda sınandı. T.O CONFIG ve 600 sn yolları, elle başlatma, köşe bildirimi modeli, kalkış iptali ve geçersiz Line up, düzen değiştirme kapsandı.
- Astra, Geri Al sonrasında bekleyen Line up ve reddedilen kalkıştan sonraki hatırlatmayı inceledi. İki durum düzeltildi. Canlı kokpit ve sağ üst pencere bu turda sınanmadı. Paket yok.
- Geri dönüş: `docs/yedek/G3-oncesi`.

## 29.11.2026 · G4 · Bitti

- Değişenler: `Telemetry.cs`, `Verification.cs`, `Profile.cs`, `MsfsSource.cs`, testler.
- L:Var varlık kanıtı taze ham değerden alınır. Eşlemesiz bir konum okunamaz kalır. Dönüştürülen eşlemelerde onay anahtarı tam offset, sıralı map ve momentary değerlerini içerir. Düz eşlemelerin eski anahtarı korunur.
- Kırmızı: 136 geçti, 2 hedef test kaldı. Yeşil: 138/138, çözüm 0 uyarı / 0 hata. Canlı Fenix ışığı ve iFly kemeri bu düzeltmeyle denenmedi. Paket yok.
- Astra gecikmiş bir paketin varlık kanıtı olarak kalabileceğini buldu. Gözlem zamanı çağırandan geçirildi ve hedef test eklendi.
- Geri dönüş: `docs/yedek/G4-oncesi`.

## 29.11.2026 · G5 · Bitti

- Değişenler: `MsfsSource.cs` ve testler. PMDG açıkça geçersiz blok bildirdiğinde adaptör önceki okumaları siler. Sessiz yayın ve yeni geçerli blokla toparlanma korunur.
- Kırmızı: 138 geçti, geçersiz blok hedef testi kaldı. Yeşil: 139/139, çözüm 0 uyarı / 0 hata. Astra kodu ve adaptör regresyonunu inceledi.
- Canlı SimConnect ve PMDG ile sınanmadı. Paket yok.
- Geri dönüş: `docs/yedek/G5-oncesi-20261129-223008`.

## 29.11.2026 · G6 · Bitti

- Değişenler: `Input.cs`, `MainWindow.xaml.cs`, uygulama/test proje dosyaları ve testler.
- Her ses sonucunda metin, başlangıç bağlamı ve kendi güven puanı birlikte iletilir. Adla liste seçme eşiği aynı. Mikrofon kendiliğinden kesilince hata görünür ve 5 saniye sonra yeniden denenir. Önceki aygıttan gecikmiş olay ve önceki yarım cümle atılır. Gramer kurulamazsa aynı gramer tekrar denenir.
- Kırmızı: 139 geçti, sahte mikrofonun durduğu hedef test kaldı. Yeşil: 141/141, çözüm 0 uyarı / 0 hata. Geciken düşük ve yüksek güvenli iki sonuç ayrıca test edildi.
- Astra'nın geribildirimiyle mikrofon ve gramer hataları ayrıldı, eski aygıt olayı testte gerçekten çağrıldı.
- Fiziksel mikrofon ve gerçek kopma denenmedi. Paket yok.
- Geri dönüş: `docs/yedek/G6-oncesi`.

## 29.11.2026 · G7 · Bitti

- Değişenler: `Phase.cs`, `CopilotSession.cs`, `Verification.cs`, `Profile.cs`, testler.
- 180° geçişinde kısa boylam farkı canlı oturumda ve kayıttan açılışta ortak hesaplanır. Doğrulamada karar veren dalların örnek zamanı kullanılır. Döngüsel zincir, liste kimlikleriyle profil yükleme hatası olur.
- Kırmızı: 141 geçti, 3 hedef test kaldı. Yeşil: 144/144, çözüm 0 uyarı / 0 hata.
- Canlı kanıt gerekmedi. Paket yok.
- Geri dönüş: `docs/yedek/G7-oncesi`.

## 29.11.2026 · G8 · Bitti

- Değişenler: `App.xaml.cs`, `Settings.cs`, `CopilotSession.cs`, `Profile.cs`, testler.
- Özel profilde geçersiz null alan yükleme hatası ve konum bilgisi verir. Ayarlarda hatalı alan varsayılana döner, geçerli alanlar ve bilinmeyen JSON anahtarları korunur. Geçersiz başlatma seçeneği ve yalıtılmış çalıştırmada başlatma komutu dosya keşfinden önce reddedilir.
- Kırmızı: 144 geçti, 3 hedef test kaldı. Yeşil: 147/147, çözüm 0 uyarı / 0 hata. Uygulamaya yalıtılmış klasörde `on`, `off` ve hatalı değer verildi. Üçü de çıkış kodu 2 ile kapandı. Bulunan EXE.xml dosyasının SHA-256 değeri değişmedi.
- Gerçek MSFS başlatma kaydı üzerinde komut denenmedi. Paket yok.
- Geri dönüş: `docs/yedek/G8-oncesi`.

## 30.11.2026 · G10 · Bitti

- Ayarlar etkin DLL'i ve sonraki açılış için seçili yolu ayrı gösterir. Yollar farklıysa yeniden başlatma bilgisi görünür. Seçilen yol başlangıçta yükleyici tarafından doğrulanır.
- Değişenler: MainWindow.Views.cs. Önceki oturumda bırakılan hedef test 147/148 → 148/148. Çözüm derlemesi 0 hata ve 0 uyarı.
- Gerçek DLL değiştirme ve canlı MSFS denenmedi. Geri dönüş: docs/yedek/G10-oncesi.

## 30.11.2026 · G11 · Bitti

- X-Plane telemetrisi her sorgu turunda okunur. Uçak kimliği 2 saniyede bir okunur. 20 saniyelik yeniden arama yalnız eksik DataRef'leri sorgular. Uçak değişiminde oturum kimliği yenilenir.
- Değişenler: XPlaneSource.cs, tests/CheckerenList.Tests/Program.cs. Sahte sunucuda bir isteğe bağlı DataRef eksikken ikinci tur 4 kimlik + 15 telemetri isteğinden 0 kimlik + 15 telemetri isteğine indi. Eksik alanın sonradan görünmesi ve uçak değişimi ayrıca sınandı. 150/150, 0 hata ve 0 uyarı.
- Canlı X-Plane ve gerçek uçak değişim gecikmesi ölçülmedi. Geri dönüş: docs/yedek/G11-oncesi.

## 30.11.2026 · G12 · Bitti

- Uçuş günlüğünde metin olarak duyulan cümle ve kendi güven puanı, madde onayı/reddi, Negative anındaki ham ve dönüştürülmüş değer, örnek zamanı ve tetik koşulu durum geçişleri var. Mevcut 512 KiB döndürme kullanılıyor, ses kaydı oluşturulmuyor.
- Değişenler: Engine.cs, CopilotSession.cs, MainWindow.xaml.cs, tests/CheckerenList.Tests/Program.cs. Çelişki ve Tandır strobe geçişi regresyonları dâhil 150/150. Çözüm derlemesi 0 hata ve 0 uyarı.
- Fiziksel mikrofon, canlı ses aygıtı ve canlı tetik ölçülmedi. Geri dönüş: docs/yedek/G12-oncesi.

## 30.11.2026 · G13 · Bitti

- A32X ve B737'nin uygun maddelerine uzun eş cevaplar eklendi. Kısa cevaplar korunuyor. Komut ve ters konum testleri geçiyor.
- Değişenler: profiles/checklists/a32x.json, profiles/checklists/b737.json, tests/CheckerenList.Tests/Program.cs. Kırmızı 150 geçti / 1 kaldı, yeşil 151/151. Çözüm derlemesi 0 hata ve 0 uyarı.
- Fiziksel mikrofon doğrulanmadı. Bu tur Astra incelemesi alınmadı. Geri dönüş: docs/yedek/G13-oncesi.

## 30.11.2026 · G14 · Bitti

- Fenix radar On için radar ve PWS birlikte değerlendirilir. After landing Off radar ile tamamlanır, PWS AUTO ekranda uyarı verir. İlk görülmemiş ham PWS sıfırı bilinmiyor kalır. Örnek Fenix uçuşları PWS değerini içeriyor.
- Fenix eşleme adayı: L:S_WR_PRED_WS, OFF=0 / AUTO=1 (AVSIM LINDA başlığı 625807). Değişenler: profil, ortak A32X tanımı, Core doğrulama ve motor, WPF okuma satırı, iki örnek ve testler. Kırmızı 151 geçti / 1 kaldı, yeşil 152/152. Çözüm 0 hata ve 0 uyarı.
- Güncel Fenix kokpitinde eşleme doğrulanmadı. Bu tur Astra incelemesi alınmadı. Geri dönüş: docs/yedek/G14-oncesi. Örneklerde eklenen tek sinyal a32x.pws.

## 30.11.2026 · G15 · Bitti

- Checklist kartında yalnız etkin uçak için Başlat düğmesi görünür. Tamamlanmış veya zaten açık liste yeniden başlatılmaz. Yarım kalmış liste pilotça açılabilir. Etkin listeyi değiştirmeden önce varsayılanı Hayır olan soru gelir. Kayda alınan uçuşta karttan açılmış liste yeniden açılır ve ilk maddeden okunur.
- Değişenler: MainWindow.Card.cs, FlightStore.cs, FlightState.cs, CopilotSession.cs ve testler. Oturum kaydı regresyonu dâhil 153/153, çözüm 0 hata ve 0 uyarı.
- Canlı WPF kartı ve fiziksel giriş donanımı denenmedi. Geri dönüş: docs/yedek/G15-oncesi.

## 30.11.2026 · L0 ve L1 · Kısmi / takıldı

- SolKoltuk iFly pilotunda yaklaşmadaki flap 10 kademesi hiç üretilemiyordu. Ayrı çalışma kopyasında 4 → flap 10 ve 5 → flap 15 ayrıldı. Çalışma kopyası: F:\workspace\CheckerenList-iFly-20261130\Program.cs. Derleme 0 hata, 5 mevcut kullanılmayan değişken/fonksiyon uyarısı. Asıl SolKoltuk yolu bu oturumda yazılabilir alan dışında.
- SimKayit yeniden derlendi, 0 hata ve 0 uyarı. Önceki SolKoltuk kaydı F:\Claude\SolKoltuk\kayitlar\ifly_145116.csv içinde final ve pas geçme evreleri var; touchdown/park kaydı yok. Ayrı uygulama telemetrisi kalkış ve tırmanışa kadar.
- MSFS 2024 başlatma denemesi sim penceresi üretmedi. Windows arayüzüne iki erişim yolu da kullanılamadı (CODEX_CLI_PATH ve native pipe). Yeni canlı ölçüm oluşmadı. 12 listenin bir uçuşta kaydı, üç sinyal, kemer AUTO ve kokpit temposu bekliyor.
- Gerçek kullanıcı ayarında Mode=3 (Yalnız oku). Bu dosya yazılabilir alan dışında. Yalıtılmış paket denemelerinde Mode=1 (Manuel) kullanıldı. Geri dönüş: docs/yedek/L0-oncesi.

## 30.11.2026 · P1 · Bitti (iFly canlı kanıtı kısmi)

- Paket: release/CheckerenList-0.4.5.rar. SHA-256: 0E7B2FB1BA7D99D5B4AA3FD82F319E669EDAA3636E01A15A555029F21F862C47.
- Release 153/153, 0 hata. NuGet güvenlik denetimi çevrimdışı NU1900 bildirdi. RAR testi geçti. Arşivden çıkarılan dosyalarda 12 profil/örnek kaynakla SHA-256 eşleşti ve EXE sürümü 0.4.5. Yalıtılmış Normal ve Tandır açılışları doğru ayarla ekran çıktısı aldı, ikisi de kod 0 ile kapandı.
- Paket, SimConnect DLL'i ve Vosk modelini içeriyor. SimConnect ayarındaki etkin DLL satırı yükleme gerçekleştiğinde yenileniyor. 0.4.4 arşivi ayrı duruyor.
- Açık incelemeler: G13, G14 ve paket için yeni Astra incelemesi alınmadı. Gerçek sim, ses ve mikrofon bu sürümle doğrulanmadı. 0.4.6–0.4.8 için yeni canlı kanıt bekleniyor.

## 30.11.2026 · D1 · Bitti

- README, 0.4.5 paket yolu, Tandır sırası, checklist kartı ve Vosk bilgisiyle güncellendi. UYUMLULUK.md güncel sürüm için önceki canlı kanıtı ve açık doğrulamaları gösteriyor.
- Sırada iFly parktan parka, iniBuilds A320neo V2 ve FlyByWire A320neo. Fenix ve FSLabs canlı doğrulamaları ile fiziksel mikrofon/joystick, FPS/VRAM, MSFS 2020 ve X-Plane ölçümleri de açık.

## 30.11.2026 · Özel checklist profilleri · Deneme paketi hazır

- Uçak profiline bağlı adlandırılmış ayarlar, Normal/Tandır temel düzeni, checklist bazında otomatik, hazır bildirimi, elle, sesli komut ve sesli komut/otomatik modları eklendi.
- Koşullar hepsi/en az biri olarak birleşir. Durum veya yeni geçiş, bekleme, önceki checklist, safhaya göre son kullanma, pas geçme ve eksik veri için yedek hazır bildirimi düzenlenebilir. Sinyal değişimleri ve mevcut veri görülebilir. Replay JSON ilk tetik anını gösterir.
- Özel komut bas-konuş ile alınır. Komut çakışmaları kayıttan önce denetlenir. Sürmekte olan checklist bölünmez. Gereken safha veya ön koşul geçerliliğini kaybederse sıradaki komut düşer.
- 158/158 Release testi geçti. WPF denemesinde sesli bir Taxi kuralı oluşturuldu, kaydedildi, yeniden okundu ve hazır düzen etkinleştirildi. Yayımlanan EXE yalıtılmış örnek veriyle açılıp kapandı. RAR bütünlük testi geçti. Canlı sim ve mikrofon açık. NuGet denetimi bu ortamda NU1900 raporladı.
- Yerel paket: release/CheckerenList-0.4.6-preview.1.rar. SHA-256: 4370C27293B71C9F2D01D2ED6DD0003A786AC689B6EECA37F26257D7F526848F. Geri dönüş: docs/yedek/OzelProfil-oncesi.

## 30.11.2026 · Bildirim ekranı seçimi · 0.4.6-preview.2

- Ayarlar > Bildirim modu > Bildirim ekranı ile checklist bildiriminin hedef ekranı seçilip kaydedilir. Bildirim seçilen ekranın çalışma alanının sağ üstüne yerleşir. Seçili ekran yoksa ana ekran kullanılır.
- 159/159 Release testi geçti. Negatif ekran koordinatları ve ölçeklenmiş pencere genişliği sınandı. Paket, bağlı olmayan ekran ayarıyla örnek checklist bildirimini üretti. test oturumunda tek ekran görüldüğü için fiziksel çift ekran geçişi denenmedi.
- RAR bütünlük testi geçti. Paket: release/CheckerenList-0.4.6-preview.2.rar. SHA-256: 34C6B16EA196DF062E090ADF02FDE0D64AFAE7245593D21D48062CCCFD744A28.

## 30.11.2026 · 0.4.6-preview.3 · Bitti

### Düzeltmeler ve birim testleri

| Alan | Tetik ve sıra | Madde doğrulaması | Ses |
| --- | --- | --- | --- |
| Canlı biçimli L:Var (Replay=false) | İlk 0 → 1 geçişi yakalandı. Karşı konumda yedek bildirim yok. Eksik, bayat ve sıfırın varlığı kanıtlanmamış veride hazır bildirimi doğrulandı. | Var olduğu kanıtlanmamış sıfır, doğrulanmış durum sayılmadı. | |
| Hazır kural düzenleme | B737 Shutdown post-flight koruması, Fenix Line up / Tandır sırası ve A32X Parking ön koşulları korundu. Çoklu ReadFirst, AfterCompleted değerleri ve inişe temas süresi kaydetme ve gecikme değişikliği testlerinden geçti. | | |
| Özel kural ve bildirim | | Motor ile köşe bildirimi aynı otomatik ilerleme ölçütünü kullanır. Çok seçenekli maddede geçerli cevabın söylenmesi veya onaylanması istenir. | Standart ad, açık checklist maddesini tekrar eder. Kısıt tanımlanmayan Otomatik, Hazır bildirimi ve Elle modlarında standart adla başlatma çalışır. Özel cümle ve safha koşulları sınandı. |

- Kırmızı aşamada davranış testleri 160 geçti / 7 kaldı. Ayrı sürüm meta verisi regresyonunda 167 geçti / 1 kaldı. Son Release koşusu **171/171**. Çözüm ve paket derlemesi **0 hata / 0 uyarı**. Çevrimdışı NuGet güvenlik denetimi bu koşulda `NuGetAudit=false` ile kapatıldı.
- Sürüm testleri aday DLL'den ve çalışan derlemeden tam etiketi okudu. Hand-off, EXE.xml hedefi ve bilinen kopya kaydı için ortak sıralama test edildi. `preview.1 < preview.2 < preview.3 < preview.10 < 0.4.6`. XML düzenleme testi geçici bir EXE.xml kullandı.
- Kod incelemesinde önizleme başlangıcı, profil kopyalama ve replay değerlendirmesi aynı hata yakalama bloğunda. Geçersiz veri hatası önizleme durum metnine yazılıyor.
- Değişenler: `Scheduler.cs`, `Verification.cs`, `CustomTiming.cs`, `CopilotSession.cs`, `Engine.cs`, `AppVersion.cs`, `MsfsStartup.cs`, `ReleaseUpdates.cs`, `LaunchControl.cs`, `App.xaml.cs`, `MainWindow.Timing.cs`, `MainWindow.Views.cs`, `MainWindow.xaml.cs`, uygulama proje dosyası, `tests/CheckerenList.Tests/Program.cs`, `README.md` ve `tools/paket/BENI OKU.txt`.

### Paket ve yalıtılmış uygulama kontrolü

- `release/CheckerenList-0.4.6-preview.3.rar` · SHA-256 `6EEF67EA96434C54913ECC317C6244AEC9752F4021A0253756058552F6F5AC6A`.
- RAR bütünlüğü ve ayıklama başarılı. Arşivdeki 12 profil/örnek JSON'u kaynakla SHA-256 eşleşti. SimConnect, Vosk, kılavuz ve güncel BENI OKU dosyası pakette. EXE ve DLL ürün sürümü `0.4.6-preview.3`.
- Normal düzen ayıklanan arşivden, Tandır düzeni yayın klasöründen yalıtılmış `--data-dir` ve Fenix yer örneğiyle açıldı. İkisi de ekran çıktısı üretti ve kod 0 ile kapandı. Geliştirici kartında tam sürüm etiketi ve ayrı özel profil açılışında “Özel profil yönetiyor” satırı görüldü.
- Kanıt: `docs/kanit/0.4.6-preview.3/` (derleme/test ve arşiv doğrulama günlükleri, yalıtılmış uçuş günlükleri ve ekran görüntüleri). Canlı uçuş kanıtı yok. Gerçek simülatör, fiziksel mikrofon ve çok seçenekli maddenin köşe bildirimi canlıda doğrulanmadı. Geçersiz replay hata metni etkileşimli WPF oturumunda denenmedi.
- Gerçek EXE.xml ve `%LOCALAPPDATA%\CheckerenList` dosyalarına erişilmedi. Geri dönüş: `docs/yedek/preview.3-oncesi-20261130-171119/`.

## 30.11.2026 · 0.4.6 · Bitti

### Çekirdek düzeltmeler ve kanıt

| Alan | Tetik ve sıra | Madde doğrulaması | Ses |
| --- | --- | --- | --- |
| Özel zamanlama | Hazır `FlowPhrases`, `FlowPhases` ve `FlowAfterFlight` korunuyor. Gecikmesi düzenlenmiş Fenix Taxi, hazır kabin raporu cümlesiyle açıldı. Eski Boeing Tandır kaydı kurallarıyla Normal düzende açılıyor. | | Açık bir özel ses politikası kendi komut yolunu kullanmayı sürdürüyor. |
| Tamamlanma | Tümü atlanan Taxi Tandır Line up ön koşulunu açmıyor. Kısmi atlama ve Yalnız oku sırası mevcut davranışı sürdürüyor. | Ana ekran ve köşe bildirimi tüm maddelerin atlandığını ayrı gösteriyor. Geri Al son atlanan maddeyi açıyor. | |
| Canlı kural kontrolü | Düzenleyici ve zamanlayıcı aynı tetik uygunluğu hesabını kullanıyor. Başlama/tamamlanma ayrımı ve temastan sonra 59/60 sn sınırı otomatik sınandı. Düzenleyici geçen ve kalan süreyi gösteriyor. | Mini panelde geçerli seçeneğin söylenmesi veya onaylanması istendiği görüldü. Ana ekrandaki düğme Durdur olarak güncellendi. | |
| Sözlük | | | Yüklü model `FindWord` ile ifadeyi bütün olarak denetliyor. Eksik sözcüklü ifade gramerden çıkarılıyor ve özel komut düzenleyicisi eksik sözcükleri bildiriyor. Kart ve açık madde yüklü modele göre söylenebilir karşılıkları sunuyor. K4, K6 ve çeldirici listesi korundu. |

- Kırmızı aşama **171 geçti / 2 kaldı**. Son Release koşusu **176/176**, derleme **0 hata / 0 uyarı**. Sıra ve tamamlanma testlerinin hazırlığında bütün maddeleri atlama yerine pilot onayı kullanıldı. Çevrimdışı derlemede NuGet güvenlik denetimi `NuGetAudit=false` ile kapatıldı.
- Paketli Vosk küçük model ve kayıtlı WAV'larla eski/yeni gramer karşılaştırması **23/23 liste adı**, **132/143 doğru cevap**, **397/397 ters cevap reddi** ve **0 yanlış liste açma** verdi. Her iki gramer aynı sonucu verdi. Fiziksel mikrofon, bas-konuş ve kokpit gürültüsü bu denemede yok.
- Değişenler: `CustomTiming.cs`, `Profile.cs`, `CopilotSession.cs`, `Engine.cs`, `Notice.cs`, `Scheduler.cs`, `Input.cs`, `MainWindow.Card.cs`, `MainWindow.Timing.cs`, `MainWindow.Views.cs`, `MainWindow.xaml.cs`, uygulama proje dosyası, test koşucusu, README, UYUMLULUK ve paket BENI OKU dosyası.

### Paket ve yalıtılmış açılış

- Paket: `release/CheckerenList-0.4.6.rar`. SHA-256 `64E44789C2E949A03BA85A1BC07F4B99C6747521C0640376C8456934E4CF7E9B`. RAR bütünlüğü geçti. Paketten çıkarılan 12 profil/örnek JSON'u kaynakla SHA-256 eşleşti. EXE ve DLL ürün etiketi `0.4.6`.
- Arşivden çıkarılan uygulama yalıtılmış `--data-dir` ile Normal ve Tandır Fenix örneklerinde kod 0 ile kapandı. Açılış kartında `v0.4.6`, checklist kartında sözlükle süzülen cevaplar ve mini panelde çok seçenekli madde talimatı görsel olarak kontrol edildi.
- Kanıt: `docs/kanit/0.4.6/`. Canlı uçuş, fiziksel mikrofon/joystick ve özel komut düzenleyicisinin etkileşimli hata görünümü bu pakette denenmedi. Gerçek EXE.xml ve `%LOCALAPPDATA%\CheckerenList` dosyalarına erişilmedi. Geri dönüş: `docs/yedek/0.4.6-oncesi-20261130-181917/`.

## 30.11.2026 · 0.5 Adım 1 · Bitti

- Radyo tuşu pasif okunuyor. Aktif liste sessiz Bekle'ye geçiyor. Mandal basılıyken mikrofon kapanıyor ve otomatik okuma ile hazır anonsu bekliyor. Pilot devam komutu verir.
- Windows Gaming Input 128 düğmeye kadar pasif okuma sağlar. Eşleşen ilk 32 düğmede eski WinMM sıralaması korunur. Düğme 33, 128, bağlantı kaybı ve takılı gelen düğmenin atamayı tetiklememesi otomatik sınandı.
- Kırmızı 176 geçti / 2 kaldı. Yeşil 179/179, Release 0 hata / 0 uyarı. Kaynak değişiklikleri: joystick ve WinRT okuyucuları, PTT giriş/ayar/yönlendirme, oturum ve testler.
- Fiziksel joystick, sim ve telsiz istemcisiyle canlı deneme yapılmadı. Yedek: `docs/yedek/0.5-adim1-oncesi-20261130-185732/`.

## 30.11.2026 · 0.5 Adım 2 · Bitti

- `vosk-model-en-us-0.22-lgraph` (128 MB) indirildi, `models/vosk-model-en-us-0.22-lgraph` ve yayın betiğine (`tools/yayinla.ps1`) varsayılan paket modeli olarak bağlandı; `VoiceInput.ChooseModelFolder` kullanıcı klasöründeki eski `small-0.15` kopyası dursa bile paketli `0.22-lgraph` modelini önceliklendirir (açık `VoiceModelFolder` seçimi her zaman korunur).
- Kayıtlı gerçek WAV dosyalarıyla A/B matrisi (`docs/kanit/0.5/ses-ab.log`):
  - `vosk-model-small-en-us-0.15`: `config/detent/rto/chocks` sözlükte yok; liste adları `23/23`, doğru cevap `132/143` (bağlamsal eşsesli süzmeyle `133/143`, `a_armed` `1.00 True`), yanlış onay `0/397`, `FinalResult p95 = 7.5 ms`.
  - `vosk-model-en-us-0.22-lgraph`: `config`, `detent`, `rto`, `chocks` sözlükte mevcut; liste adları `23/23`, doğru cevap **`138/143`** (`config one plus f`, `config two`, `config three`, `idle detent`, `r t o`, `armed` tamamı geçti), yanlış onay **`0/397`**, yanlış liste açma `0`, `FinalResult p95 = 67.2 ms`.
- Ayarlar sekmesinde etkin model adı ve sözlük doğrulaması durumu gösterilir. Yedek: `docs/yedek/0.5-adim2-oncesi-20261130-190205/`.

## 30.11.2026 · 0.5 Adım 3 ve 0.5.0 Paket · Bitti

### Eklenen özellikler ve birim testleri

| Alan | Uygulanan değişiklik | Doğrulama |
| --- | --- | --- |
| iFly 737 MAX cevap ayrımı | `AircraftProfile.ItemOverrides` şema ve null doğrulamasıyla eklendi. `pmdg-737` NG cevapları (`Up and off`, `Auto / Continuous`) aynen korundu; `ifly-737max` üzerinde `after_takeoff.gear_up -> Up` (`b737.gearLever == 0` guard ile), `before_taxi.start_switches_taxi -> Continuous`, `landing.start_switches_landing -> Continuous` ve `after_takeoff.start_switches_climb -> Off / Continuous` (`AUTO` olmadan) ayrıldı. | NG/MAX karşılaştırmalı birim testi, sesli komut kabul/ret kontrolü ve geçersiz anahtar reddi geçti. |
| Yeni bacak (Turnaround) | `CopilotSession.StartNewLeg()`, `PhaseEngine.StartNewLeg()`, `FlightStore.Clear()`, ana ekran **Yeni bacak** düğmesi, uçuş evresi menüsü ve `turnaround` klavye kısayolu eklendi. Yalnız yerde düşük hızda (`gs < 5`) çalışır; bekleyen kapanış tekliflerini (`Secure`, `Securing`, `Electrical power down`) temizler ve kalkış öncesi listeleri uçağı cold & dark kapatmaya zorlamadan yeniden kurar. | Uçuşta reddedilme, parkta sıfırlama ve güç kesmeden ikinci bacak `Preflight` tetikleme testi geçti. |
| Tek motor taksi | `AppSettings.SingleEngineTaxi` ve `ChecklistScheduler.EffectiveRequires` eklendi (varsayılan `false`). Açıldığında Airbus `After start` (Normal, Tandır çalışan motor `N1 >= 17` koşulu ve `hand signal received` akış cümlesi) ile Boeing `Before taxi` (`gs < 1` korunarak) tek çalışan motorla ilerleyebilir; sıfır motorda açılmaz. | Varsayılan kapalı koruma, 0 motor reddi, Boeing yer hızı sınırı ve Airbus Normal/Tandır tek motor testleri geçti. |

- Release derlemesi **0 hata / 0 uyarı** (`NuGetAudit=false`). Birim testleri **184/184 geçti** (`NoticeBoard.Clear` çapraz kontrol regresyonu dâhil).
- Çapraz kontrolde giderilen 3 kenar durumu: (1) `PrepareVoiceGuide` sonrasında `Ayarlar → Etkin ses modeli` satırının anında yenilenmesi (`settingsActiveVoiceModel`), (2) `Yeni bacak` sırasında kalan köşe bildiriminin `NoticeBoard.Clear()` ile hemen kapanması, (3) özel profil replay önizlemesine `SingleEngineTaxi` seçeneğinin aktarılması.
- Paket: `release/CheckerenList-0.5.0.rar` (198,18 MB) · SHA-256 `D46D7E8BD5CFF327F115455B6A34B00EA7F3251768D24374675C7CA8EB3192DD`.
- RAR bütünlük testi (`Rar.exe t`) `All OK`. Arşivden ayıklanan `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.5.0`; 12 profil/örnek JSON dosyası kaynakla SHA-256 eşleşti; `models/vosk-model-en-us-0.22-lgraph/am/final.mdl`, `SimConnect.dll`, **200/200 tam ses kaydı** (`F:\MACTEN GELENLER\Untitledtghjk.wav` içinden kırpılmasız 3. `Up` kesiti `a_up.wav` olarak eklendi, kırpılmasız 2. `Nav` kesiti `a_nav.wav` olarak yenilendi; eski `a_nav.wav` `docs/yedek/0.5-ses-oncesi/` altında yedeklendi), kılavuz, güncel `BENI OKU.txt` ve `LISANSLAR.txt` pakette.
- Arşivden çıkarılan kopya yalıtılmış `--data-dir` ile Normal, Tandır+Ayarlar ve Checklist Kartı (`--card-phrases`) senaryolarında açıldı; ekran görüntüleri (`docs/kanit/0.5/normal-0.5.0.png`, `docs/kanit/0.5/tandir-ayarlar-0.5.0.png`, `docs/kanit/0.5/kart-0.22-lgraph-0.5.0.png`) gözle kontrol edildi ve tüm süreçler `exit=0` ile kapandı.
- Gerçek MSFS `EXE.xml` (`5088A175E45DEDAB27E61229903187F4A316E3A4F117F0868E004D8B9AA04122`) ve `%LOCALAPPDATA%\CheckerenList` kullanıcı dosyalarına dokunulmadı. Geri dönüş yedeği: `docs/yedek/0.5-adim3-oncesi-20261130-193008/`.

## 30.11.2026 · 0.5.0 iFly canlı denemeyi devralma · Kısmi

- Mevcut RAR'ın SHA-256 değeri doğrulandı, WinRAR tekrar `All OK` verdi. Kaynak çözüm derlemesi 0 hata / 0 uyarı, 184/184 birim testi. Paket ikilileri yeniden üretilmedi.
- İlk denemede LTFJ 208A'da Preflight, Before start ve Before taxi kaydedildi. Üç listedeki 31 madde geçmişte `ReadAloud`. Ham kemer OFF/AUTO/ON, beacon ve sol iniş ışığı okumaları ve eksik uçuş safhaları [iFly canlı föyünde](simtest/2_IFLY_737MAX.md). Madde onayı ve fiziksel ses ayrı doğrulama gerektiriyor.
- Arşivden çıkarılan kopya ayrı `--data-dir` ile açık simülatöre canlı bağlandı. 21:07'de iFly, yer hızı 0, park freni çekili, iki motor çalışır. İlk ajan kaydına yazılmadı. Devralma çıktısı: `docs/kanit/0.5/devralma/`.
- GSX menüsü kısayol ve araç çubuğu denemelerinde açılmadı. Taksi ve hava bölümü kaydedilemedi. Simülatör ve önceki kayıtçı çalışır durumda bırakıldı. Gerçek `EXE.xml` ve `%LOCALAPPDATA%\CheckerenList` dosyalarına erişilmedi. Canlı doğrulamada kalanlar, taksiden varış parkına uzanan kayıt ile MAX takım kolu UP ve start switch cevapları.
- Son arşivdeki WAV ve varsayılan `0.22-lgraph` ile Fenix A320 ve PMDG 737 ses matrisi tekrar çalıştırıldı. `139/143` doğru cevap, `23/23` liste adı, `0/397` ters cevap kabulü, `0` yanlış liste açılışı. `Armed` ve `Idle detent` geçti. Yenilenen `Nav` kaydı iki maddede de `now` olarak duyulup reddedildi. `Generators` ve `Engine bleeds` için yalın `On` kayıtları eşik altında kaldı. `FinalResult` p95 değeri bu çalıştırmada `144,3 ms`. Ayrı çevrimdışı kontrolde iFly MAX `Up` yanıtı `1,00` güvenle kabul edildi. [Son paket ses matrisi](kanit/0.5/devralma/ses-ab-son-paket.log) · [MAX kayıt testi](kanit/0.5/devralma/max-up-nav.log)

### 30.11.2026 · 208A'dan geri itme · Kısmi

- Motorlar kapalıyken EFB içinden GSX açıldı. 208A'dan gerçek geri itme tamamlandı. Uygulama `Parked → Pushback → Parked` geçişini kaydetti. İlk denemede motor 2 seçicisi OFF (`10`) konumunda kalmıştı. Sonraki ölçüm APU `%100` iken jeneratörün baraya bağlı olmadığını gösterdi. `BUS TRANSFER` AUTO (`0`) ve APU GEN ile iki bara ve iki pnömatik hat geri geldi. GRD (`0`) seçilince motor 2'nin N2 devri yükseldi. [iFly canlı föyü](simtest/2_IFLY_737MAX.md) · [APU ölçümü](kanit/0.5/devralma/apu-olcum/transfer.log)
- Devam oturumunda iki motor GRD ile çalıştı, motor jeneratörleri baraları devraldı ve GSX çekicisi ayrıldı. İlk 1,12 km apron taksisi tamamlandı. `Before takeoff` 21:46:47'de tetiklendi. `Before taxi` beklemeden çıkamadan tetik koşulu kapandı. Uçak apron kavşağına park freniyle durdu. PFD ATT/HDG uyarıları, kalkış ve varış açık. [Taksi kaydı](simtest/kayitlar/taksi_214631.csv)
- Kaynak veya paket değişmedi. Salt okunur APU ölçüm aracının derlemesi 0 hata ve 0 uyarı. Ürün birim testleri bu simülatör kontrolünde yeniden çalıştırılmadı. Kaynak yedeği `docs/yedek/0.5-ifly-ucusa-devam-oncesi-20261130-211713/`.

### 30.11.2026 · LTFJ 06L kalkış, uçuş turu, pas geçme, 06R iniş ve tam kapanış zinciri · Bitti

- `LTFJ 06L` pist başında bekleyen `iFly 737-MAX8 Turkish TC-LCD (178Seat)` uçağına paketlenmiş `dist/CheckerenList-0.5.0/CheckerenList.exe` (yalıtılmış `--data-dir docs/kanit/0.5/canli-ifly-ucus`, `Mode=3`) ve `SimKayit` bağlandı.
- `22:39:09` itibarıyla `RunwayStart` (`EngineStart -> EngineStart`) algılandı; yerdeki ilk 4 liste tekrarlanmadan bastırıldı.
- `22:40:38`'de `06L` kalkışı başladı; tırmanış, `7.200 ft` düz uçuş, Marmara rüzgâr altı alçalması (`Climb -> Descent`), ilk son yaklaşmada otomatik pas geçme (`22:56:33 GoAround Approach -> Climb`), yeniden kurulan (`rearmOnGoAround`) ikinci yaklaşma, `06R` merkez hattına iniş (`23:11:08`, `-664 ft/dk`, `G 0,94`, merkezden `10 m`) ve tam duruş (`23:12:08`) tamamlandı.
- Kapanış zincirinde APU `%100` devreye alındı, kemer/çakar/iniş ışıkları kapatıldı, her iki motor `Cut off` yapılarak `23:14:33`'te `AfterLanding -> Parked (NewLeg)` ve `23:14:41`'de `Shutdown` okundu; ardından her iki IRS `OFF` (`0/0`) konumuna alınarak `23:16:46`'da `Secure` ve `23:17:08`'de `Electrical power down` otomatik okundu.
- Önceki yer ve taksi oturumlarıyla birlikte **12/12 Boeing 737 listesinin tamamı** canlı MSFS 2024 `iFly 737 MAX 8` üzerinde doğrulandı; uçuş/varış/kapanış oturumundaki `43/43` maddede **`Mismatch = 0`** kaydedildi (`MAX Landing gear -> Up`, `Engine start switches -> Continuous`, `std.gearExtended = 1`, `b737.irs1/2 = 20 -> 0` dâhil).
- Gerçek MSFS `EXE.xml` (`5088A175E45DEDAB27E61229903187F4A316E3A4F117F0868E004D8B9AA04122`) ve `%LOCALAPPDATA%\CheckerenList` dosyalarına hiç dokunulmadı; kaynak kod ve `release/CheckerenList-0.5.0.rar` (`D46D7E8BD5CFF327F115455B6A34B00EA7F3251768D24374675C7CA8EB3192DD`) değişmedi. Kanıtlar: [2_IFLY_737MAX.md](simtest/2_IFLY_737MAX.md), [ucus-gunlugu.txt](kanit/0.5/canli-ifly-ucus/ucus-gunlugu.txt), [2026-11-30.jsonl](kanit/0.5/canli-ifly-ucus/history/2026-11-30.jsonl), [kayit_2026-11-30_223857.csv](simtest/kayitlar/kayit_2026-11-30_223857.csv), [ifly_224038.csv](simtest/kayitlar/ifly_224038.csv).

## 01.12.2026 · 0.5.1 (iniBuilds A320neo V2 & FlyByWire A32NX profilleri + Paket) · Bitti

- **Canlı tespit ve profil güncellemeleri:** MSFS 2024'te `iniBuilds A320neo V2` canlı denemesinde standart `CABIN SEATBELTS ALERT SWITCH` değerinin `0` kaldığı `SimKayit` ile saptandı. Resmi `StreamedPackages\fs24-microsoft-aircraft-a320neo\content\data\panelstates` (`cold_and_dark.ini` ↔ `ready_for_takeoff.ini`), `flybywire-aircraft-a320-neo` kaynak dosyaları (`aircraft_preset_procedures.xml`, `index.js`, `sd.js`) ve `FSUIPC7\events.txt` taranarak `profiles/a32x-inibuilds.json` (`v1.1`) ve `profiles/a32x-flybywire.json` (`v1.1`) içindeki 24 sinyalin tamamı eklendi/düzeltildi; `tools/SimKayit/Program.cs` uçak değişiminde sinyal önbelleğini yenileyecek ve Airbus `L:` adaylarını izleyecek şekilde güncellendi.
- **Canlı MSFS 2024 doğrulaması:** Her iki uçakta da `0` reddedilen profil sinyali, otomatik uçak/profil geçişi (`a32x-inibuilds -> a32x-flybywire`), Batarya 1–2, ADIRS 1–3 (`NAV`), Kemer (`OFF/AUTO/ON`), Emergency exit (`OFF/ARM`), Altimetre `STD/QNH` okumaları ve `Cockpit preparation` otomatik tetiklemesi (`00:38:24` iniBuilds, `00:44:07` FlyByWire; `5/5` madde `Mismatch = 0`) canlı doğrulandı. Ayrıntılar: [4_INIBUILDS_FLYBYWIRE_A320.md](simtest/4_INIBUILDS_FLYBYWIRE_A320.md).
- **Derleme, test ve paket (`0.5.1`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **184/184 geçti**.
  - Paket: `release/CheckerenList-0.5.1.rar` (`198,18 MB`) · SHA-256 `0BC1B21EBB197BB613EDFA328AFA573571C412C07D92F17666A33E93F8CCE770`.
  - `Rar.exe t` -> `All OK`. Arşivden çıkarılan kopyada `CheckerenList.exe` ve `CheckerenList.dll` sürümü `0.5.1`, `12/12` profil/örnek JSON SHA-256 eşleşmesi `0` fark, `200/200` WAV ses kaydı, `vosk-model-en-us-0.22-lgraph` ve `SimConnect.dll` tam; yalıtılmış `--data-dir` ile `Normal` ve `Tandır` açılışları `exit=0` ile tamamlandı (`docs/kanit/0.5.1/`).
  - Gerçek MSFS `EXE.xml` (`5088A175E45DEDAB27E61229903187F4A316E3A4F117F0868E004D8B9AA04122`) korundu. Yedekler: `docs/yedek/simkayit-fbw-ini-oncesi-20261130-2348/`, `docs/yedek/ini-fbw-profil-oncesi-20261201/`, `docs/yedek/0.5.1-oncesi-20261201/`.

## 01.12.2026 · 0.5.2 (Kokpit interkom / kulaklık DSP efekti + Paket) · Bitti

- **Özellik:** Ham WAV kayıtlarına ve TTS önbelleğine dokunmadan NAudio oynatma hattına gerçek zamanlı, sıfır tahsisli (zero-allocation) `IntercomProcessor` (`src/CheckerenList.Core/IntercomAudio.cs` + `Speech.cs`) eklendi.
  - Varsayılan ayar **`IntercomEffect.Headset`** (*"Kokpit interkom (Bose / modern kulaklık)"*): kademeli `270/180 Hz` yüksek geçiren + `2.150 Hz` `+4,2 dB` mevcudiyet EQ + `3.850/4.200 Hz` alçak geçiren filtre, yumuşak `tanh` doygunluk ve `5 ms` açılış / `10 ms` kapanış VOX mikro-kliği.
  - Alternatifler: **`IntercomEffect.Off`** (*"Doğal ses (kapalı)"* — bit-özdeş passthrough) ve **`IntercomEffect.Classic`** (*"Klasik dar bant"* — `350 Hz–3 kHz`, daha belirgin PTT/squelch kliği).
  - Eski `settings.json` dosyalarından yükseltmelerde (`Intercom` anahtarı yokken) otomatik olarak `Headset` seçilir; kullanıcının açıkça seçtiği `Off` (`0`) kaydı korunur.
  - **Sesi dene (`Parking brake → Set`)** düğmesi anlık A/B karşılaştırması için aktif okumayı kesip hem soruyu hem cevabı art arda çalacak şekilde geliştirildi ve Eren tarafından canlı dinlenerek onaylandı.
- **Derleme, test ve paket (`0.5.2`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **186/186 geçti** (`DSP bant/tepe/stereo/tail` ve `varsayılan/yükseltme ayar` testleri eklendi).
  - Paket: `release/CheckerenList-0.5.2.rar` (`198,18 MB`) · SHA-256 `582F66C672002B4255DCC6E863211CA844E7EA69DAF6F0E0782287198749B518`.
  - `Rar.exe t` -> `All OK`. Arşivden çıkarılan `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.5.2`, `12/12` profil/örnek JSON SHA-256 farkı `0`, `200/200` WAV ses kaydı, `vosk-model-en-us-0.22-lgraph` ve `SimConnect.dll` tam; yalıtılmış `--data-dir` ile `Normal` ve `Tandır + Ayarlar` açılışları `exit=0` ile tamamlandı (`docs/kanit/0.5.2/`).
  - Gerçek MSFS `EXE.xml` (`14BB7E44083C6DA6CC12F7AF47003FFE1CCD11951FA56E58250FB3F2AF29C78B`, Eren'in `00:59`'daki `0.5.1` açılışıyla güncellenen hali) korundu. Yedekler: `docs/yedek/interkom-oncesi-20261201/`, `docs/yedek/0.5.2-oncesi-20261201/`.

## 01.12.2026 · 0.6.0 (ATC otomatik dinleme, 4 yeni uçak profili, Telefon/Tablet QR Dizlik, SimBrief OFP ve PMDG INI kontrolü + Paket) · Bitti

- **`PilotPing` altyapı incelemesi ve yeniden kullanımı (salt-okunur):** `F:\Codex\ChatGPT\PilotPing\src\PilotPing` altındaki `FlightServices.cs` (`SimBrief` `userid/username` JSON uç noktası), `VatsimSupport.cs` (`vPilot`, `xPilot`, `swift*`), `IvaoDetection.cs` (`PilotUI`, `Altitude`, `pilot_core_*`) ve `Models.cs` (`SimBriefId`) hiçbir `PilotPing` dosyasına dokunulmadan incelenip `CheckerenList` mimarisine uyarlandı.
- **Eklenen 5 ana özellik:**
  1. **#8 Otomatik ATC Ses Dinleme (`AtcMonitor.cs`, `AtcAudioService.cs`, `CopilotSession.SetAtcAudio`):** Varsayılan `AtcListenMode.AutoResume` ile WASAPI ses oturumlarında telsiz/ATC istemcisi (`vPilot`, `xPilot`, `TrackAudio`, `PilotUI`, `Altitude`, `BeyondATC`, `SayIntentions`, `FSHud`, `Pilot2ATC` + ek CSV listesi) ses ürettiğinde açık checklist sessizce `Bekle`'ye alınır; `2,2 sn` sessizlik sonrasında `"Resuming."` ile otomatik sürdürülür. Pilotun kendi `Radio PTT` mandalı veya elle `Bekle` seçimi otomatik devamı ezer.
  2. **#3 Dört Yeni Uçak Profili (`12` toplam profil):**
     - `pmdg-777.json` + `checklists/b777.json` + `Pmdg777X.cs`: kurulu `PMDG_777X_SDK.h` üzerinden (`PMDG_NG3_SDK.h` ile bayt bayt çapraz doğrulanarak, `Size=684`, `AircraftModel=542`) salt-okunur `PMDG_777X_Data` istemci verisi bağlandı.
     - `a32x-fslabs.json`: `RAPOR_FSLabs_2026-11-28.md` uzlaşısına birebir uygun (`TriggerOverrides` / `TimingOverrides` eklendi; `after_start` cümleyle, `taxi` cümle veya 600 sn yedekle, `landing` tam takım + 10 sn, `parking` beacon kapanışıyla; flap ve park freni yanlış `Negative` üretmez).
     - `inibuilds-a350.json`: kurulu `inibuilds-aircraft-a350\Data\PanelStates` (`cold_and_dark.ini` ↔ `ready_for_takeoff.ini`) resmi `INI_*` değişkenleriyle bağlandı.
     - `fbw-a380x.json`: kurulu `flybywire-aircraft-a380-842` resmi `aircraft_preset_procedures.xml` değişkenleri ve 4 motor `parking.engines_off` doğrulamasıyla bağlandı.
  3. **#4 Telefon / Tablet QR Dizlik (`QrCode.cs`, `KneeboardServer.cs`):** Yönetici izni gerektirmeyen `TcpListener` yerel HTTP sunucusu, sıfır bağımlılıklı çevrimdışı ISO 18004 QR kod üreteci (Version 1–5, Reed-Solomon ECC-L), sabit zamanlı `?k=` anahtar doğrulaması ve kilitlenmesiz (`volatile` JSON anlık görüntü) mobil EFB arayüzü eklendi.
  4. **#5 Şifresiz SimBrief OFP (`SimBrief.cs`, `Telemetry.cs`, `MsfsSource.cs`):** `PilotPing` ayarından otomatik `SimBriefId` aktarımı, `lbs/kgs` birim dönüşümü, `FUEL TOTAL QUANTITY WEIGHT` (`std.fuelKg`) ve `KOHLSMAN SETTING MB:1` (`std.qnhHpa`) okumalarıyla blok yakıt, kalkış flapı, `V1/VR/V2` ve `TA/TL` karşılaştırması eklendi.
  5. **#13 PMDG `EnableDataBroadcast` Kontrolcüsü (`PmdgOptionsCheck.cs`):** MSFS 2020/2024 WASM `work` klasörlerindeki `737_Options.ini` ve `777_Options.ini` dosyalarını salt-okunur tarar; eksik kurulumda (bu bilgisayarda `pmdg-aircraft-77w-2024\work\777_Options.ini` yakalandı) uyarı şeridi ve tek tıkla dosya gösterme düğmesi sunar.
- **Derleme, çapraz kontrol ve paket (`0.6.0`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **192/192 geçti** (6 yeni kapsamlı birim ve yerel soket testi dâhil).
  - Paket: `release/CheckerenList-0.6.0.rar` (`198,22 MB`) · SHA-256 `F3893FA73D2AE74AA3A01AB3A51D70C4E5AA00DEF964DC22139F06546C330196`.
  - `Rar.exe t` -> `All OK`. Arşivden çıkarılan `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.6.0`, `17/17` profil/checklist/örnek JSON SHA-256 farkı `0`, `200/200` WAV ses kaydı, `vosk-model-en-us-0.22-lgraph` ve `SimConnect.dll` tam; yalıtılmış `--data-dir` ile `Normal` ve `Tandır + Ayarlar` açılışları `exit=0` ile tamamlandı (`docs/kanit/0.6.0/`).
  - Gerçek MSFS `EXE.xml` (`DC8A3BBCB89F962335766877450387DC2903953D93CB119EE44B1181A54B0EF9`) ve `PilotPing` dosyalarına dokunulmadı. Yedek: `docs/yedek/0.6.0-oncesi-20261201/`.

## 01.12.2026 · 0.6.1 (PilotPing İniş Raporu & Uçuş Kayıtları + Onaysız Taslak Profillerin Gizlenmesi + Paket) · Bitti

- **Kullanıcı geri bildirimi doğrultusunda kapsam düzeltmesi:**
  1. Henüz Eren tarafından onaylanmış resmi checklist belgesi bulunmayan `pmdg-777.json`, `b777.json`, `inibuilds-a350.json` ve `fbw-a380x.json` dosyaları aktif `profiles/` klasöründen çıkarılıp `docs/taslak-profiller/` altına gizlendi; pakette yalnız onaylı **Airbus A320 ailesi** (`a32x.json`: Fenix, iniBuilds, FlyByWire, FSLabs, ToLiss, generic) ve **Boeing 737 ailesi** (`b737.json`: PMDG 737, iFly 737 MAX) ile `generic-manual.json` (`9` aktif profil) bırakıldı.
  2. `F:\Codex\ChatGPT\PilotPing` altındaki iniş analizi ve uçuş kayıtları mimarisi (`Msfs.Landing.cs`, `LandingAnalysis.cs`, `LandingReport.cs`, `FlightJournal.cs`, `FlightJournalStore.cs`, `JournalStatistics.cs`, `MainForm.Logbook*.cs` — `PilotPing`'e tek bayt yazmadan salt-okunur okunarak) `CheckerenList` içine taşındı:
     - `src/CheckerenList.Sim/MsfsSource.Landing.cs`: SimConnect yüksek hızlı yaklaşma/teker koyma örneklemesi (`LandingSampleId = 91`) + Facility pist geometrisi (`RunwayDefinitionId = 92`, `AirportListId = 93`).
     - `src/CheckerenList.Core/LandingReport.cs`: 7 bileşenli `/100` TouchdownFX iniş puanlayıcısı (`VS 30`, `G 15`, `TDZ 15`, `Centerline 10`, `Alignment 10`, `Bank 10`, `Pitch 10`, rüzgâr bonusu ve güvenlik çarpanı) + **CheckerenList Checklist Karnesi** (`ChecklistsDone/Total`, `VerifiedItems`, `Mismatches`) + paylaşılabilir metin formatlayıcısı.
     - `src/CheckerenList.Core/FlightJournal.cs`: Canlı kalkış → seyir → yaklaşma → teker koyma → park uçuş izleyicisi (`FlightJournalTracker`), `PilotPing` ile birebir uyumlu iki satırlı `flights-v1/*.flight` kayıt deposu (`FlightJournalStore`), tek tıkla salt-okunur **`PilotPing'den içe aktar`** ve CSV dışa aktarma.
     - `src/CheckerenList.App/MainWindow.Logbook.cs` + `MainWindow.xaml`: Yeni **`Uçuş kayıtları`** sekmesi (`Uçuş listesi`, `İniş & checklist karnesi` 8 metrik kartı + 7 bileşen çubuğu + WPF palye `AGL/IAS` grafiği + GPS rota izi, `İstatistikler`), iniş sonrası otomatik özet bandı (`LandingBanner`) ve telefon/tablet `KneeboardServer` iniş özeti.
- **Derleme, test ve paket (`0.6.1`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **194/194 geçti**.
  - Paket: `release/CheckerenList-0.6.1.rar` (`198,26 MB`) · SHA-256 `958ECBBDC60E29C71D67C8CF218B503EE7FB6CBBE9EDC5D3C91A3198E4FD1292`.
  - `Rar.exe t` -> `All OK`. Arşivden çıkarılan `CheckerenList.exe` ve `CheckerenList.dll` sürümü `0.6.1`, `11/11` profil/checklist JSON SHA-256 farkı `0`, `200/200` WAV ses kaydı tam; yalıtılmış `--tab logbook-demo` ve `Tandır + Ayarlar` açılışları `exit=0` ile doğrulandı.
  - Gerçek MSFS `EXE.xml` (`DC8A3BBCB89F962335766877450387DC2903953D93CB119EE44B1181A54B0EF9`) ve `PilotPing` dosyalarına dokunulmadı.

## 01.12.2026 · 0.6.2 ("Mobil Checklist" Adlandırması + Tam Sohbet Devir Raporu + Son Paket) · Bitti

- **Değişenler:** `src/CheckerenList.App/MainWindow.Extensions.cs`, `src/CheckerenList.App/KneeboardServer.cs`, `src/CheckerenList.App/CheckerenList.App.csproj`, `tests/CheckerenList.Tests/Program.cs`, `tools/yayinla.ps1`, `tools/paket/BENI OKU.txt`, `README.md`, `docs/ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md`.
- **İçerik:**
  - Eren'in kararıyla üst çubuktaki düğme, QR penceresi, Ayarlar bölümü ve mobil web sayfasındaki `"Telefon / Tablet Dizlik (EFB)"` adlandırması **`📱 Mobil Checklist`** olarak güncellendi (`settings.json` içindeki `KneeboardEnabled` ve `KneeboardPort` anahtarları geriye dönük uyumluluk için korundu).
  - Diğer yapay zekâ ajanlarının (`Claude Code`, `Codex`, `GPT`) tüm konuşma akışını, kararları, ertelenen fikirleri (`#12 QRH` ve taslak profiller) ve 12 maddelik beyin fırtınasını eksiksiz görebilmesi için [ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md](ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md) oluşturuldu.
  - `tools/yayinla.ps1` yalnız hedef yayın klasöründeki (`$out`) `CheckerenList.exe` çalışıyorsa duracak şekilde iyileştirildi.
- **Derleme, test ve paket (`0.6.2`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **194/194 geçti**.
  - Paket: `release/CheckerenList-0.6.2.rar` (`198,26 MB`) · SHA-256 `E2135420F03C557B5DA6C315517F261BF0E113856377692E4D1614293405BB2F`.
  - `Rar.exe t` -> `All OK`. `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.6.2`, `11/11` JSON özeti `0` fark, `200/200` WAV tam. Yedek: `docs/yedek/0.6.2-oncesi-20261201/`.

## 01.12.2026 · 0.6.3 (SimBrief 10 dk Otomatik Yenileme, Sıfırdan ID Kurulumu ve Pilot ID Gizliliği + Paket) · Bitti

- **Değişenler:** `src/CheckerenList.Core/SimBrief.cs`, `src/CheckerenList.App/Settings.cs`, `src/CheckerenList.App/MainWindow.xaml`, `src/CheckerenList.App/MainWindow.Extensions.cs`, `src/CheckerenList.App/MainWindow.Views.cs`, `src/CheckerenList.App/CheckerenList.App.csproj`, `tests/CheckerenList.Tests/Program.cs`, `tools/paket/BENI OKU.txt`, `README.md`, `docs/ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md`.
- **İçerik:**
  - `SimBriefClient.ShouldAutoRefresh` ile açılışta, yeni canlı simülatör uçuşunda, `Yeni bacak` (`Turnaround`) başlatıldığında ve **her 10 dakikada bir** sessiz arka plan OFP yenilemesi eklendi.
  - `PilotPing`'i olmayan kullanıcılar için ana ekranda kapatılabilir `Pilot ID gir` kurulum şeridi + hızlı pencere (`OpenSimBriefDialog`) ve `Ayarlar > SimBrief OFP` altında sıfırdan `Enter` / `Kaydet & OFP getir` / `Sil` akışı eklendi (`PilotPing'den al` yalnız yerel `PilotPing` ID'si varsa gösterilir).
  - Yayın ve ekran görüntüsü gizliliği için `Settings.HideSimBriefId` varsayılan `true` yapıldı (`••••••` maskeli `PasswordBox` + `Göster / Gizle` düğmesi + hata/günlük mesajlarında ID sızdırmama koruması).
- **Derleme, test ve paket (`0.6.3`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **195/195 geçti**.
  - Paket: `release/CheckerenList-0.6.3.rar` (`198,26 MB`) · SHA-256 `959E7AE95918F7E18D593F056D8DA03028C2311710D0A84101BA4BBD3E60111C`.
  - `Rar.exe t` -> `All OK`. `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.6.3`, `11/11` JSON özeti `0` fark, `200/200` WAV tam. Yedek: `docs/yedek/0.6.3-oncesi-20261201/`.

## 01.12.2026 · 0.6.4 (Otomatik Yeni Bacak / Turnaround Algılama + Paket) · Bitti

- **Değişenler:** `src/CheckerenList.Core/AutoTurnaround.cs`, `src/CheckerenList.Core/Scheduler.cs`, `src/CheckerenList.Core/CopilotSession.cs`, `src/CheckerenList.App/Settings.cs`, `src/CheckerenList.App/MainWindow.xaml.cs`, `src/CheckerenList.App/MainWindow.Views.cs`, `src/CheckerenList.App/MainWindow.Extensions.cs`, `src/CheckerenList.App/CheckerenList.App.csproj`, `tests/CheckerenList.Tests/Program.cs`, `tools/paket/BENI OKU.txt`, `README.md`, `docs/ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md`.
- **İçerik:**
  - İniş ve parktan sonra (`Arrived == true`), açık olan `Parking` / `Shutdown` checklistini yarıda kesmeden ve normal `Securing` / `Secure` kapanışında yanlış tetiklemeden **yakıt ikmali (`+300 kg`)**, **kalkış meydanı inilen meydan olan yeni SimBrief OFP'si** veya **kapıda en az 25–30 sn kapalı kaldıktan sonra yeniden açılan kemer / beacon ya da başlayan Pushback** sinyallerinden ilkiyle ikinci bacağı (`StartNewLeg(preserveSeenOff: true)`) kendiliğinden kuran `AutoTurnaroundDetector` eklendi (varsayılan `Settings.AutoTurnaround = true`).
- **Derleme, test ve paket (`0.6.4`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **196/196 geçti**.
  - Paket: `release/CheckerenList-0.6.4.rar` (`198,26 MB`) · SHA-256 `16D1AE1931F8AF097FDD52D42FB859166DFD6925566764FDBD5E371D1D2C29AB`.
  - `Rar.exe t` -> `All OK`. `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.6.4`, `11/11` JSON özeti `0` fark, `200/200` WAV tam. Yedek: `docs/yedek/0.6.4-oncesi-20261201/`.

## 01.12.2026 · 0.6.5 (PMDG 777 + iniBuilds A350 + Elektronik Checklist Sesli Takibi + 22 Yeni Eren WAV Kaydı + Paket) · Bitti

- **Değişenler:** `src/CheckerenList.Sim/Pmdg777X.cs`, `src/CheckerenList.Core/Profile.cs`, `src/CheckerenList.Core/Engine.cs`, `src/CheckerenList.Core/CopilotSession.cs`, `src/CheckerenList.Core/RecordingList.cs`, `src/CheckerenList.Core/AutoTurnaround.cs`, `src/CheckerenList.Core/AircraftCatalog.cs`, `src/CheckerenList.App/Settings.cs`, `src/CheckerenList.App/MainWindow.xaml.cs`, `src/CheckerenList.App/MainWindow.Views.cs`, `src/CheckerenList.App/MainWindow.Extensions.cs`, `src/CheckerenList.App/CheckerenList.App.csproj`, `profiles/pmdg-777.json`, `profiles/checklists/b777.json`, `profiles/inibuilds-a350.json`, `profiles/checklists/a350.json`, `recordings/*.wav` (+22 yeni kayıt), `tests/CheckerenList.Tests/Program.cs`, `docs/CheckerenList_777_A350_ECL_Ses_Kayit_Rehberi.docx`.
- **İçerik:**
  1. **PMDG 777 (`pmdg-777.json` + `b777.json`):** Kurulu `B777_Checklist.xml` ve `PMDG_777X_SDK.h` kaynaklarından 10 normal checklist + `EFIS_Display[0..5] == 7` (`CHKL` ekranı), `ECL_ChecklistComplete[0..9]` (her bir listenin yeşile dönme durumu), kokpit kapısı, kemer, yakıt pompaları, anti-ice ve acil ışık sinyalleri bağlandı.
  2. **iniBuilds A350 v1.2.8 (`inibuilds-a350.json` + `a350.json`):** PDF kılavuz ve kurulu v1.2.8 `inibuilds-A350.wasm` (`FMC_CHECKLIST_PAGE`) incelenerek güncel Airbus 2021 SOP MFD `C/L MENU` 10 checklist dizilimi ve tüm `L:INI_*` sistem/ekran sinyalleri bağlandı.
  3. **Akıllı Elektronik Checklist Asistanı (`AnnounceElectronicChecklist = true`):** Başlarken `CHKL` / `C/L MENU` kapalıysa *"Open the aircraft electronic checklist."*, eski yarım kalmış sayfadaysa *"Select the active page on the electronic checklist."*, doğru sayfadaysa *"Tick items on the electronic checklist."* der; liste bittiğinde uçak ekranı yeşilse susar, eksikse *"Complete the aircraft electronic checklist."* uyarısını verir.
  4. **22 Yeni Eren Ses Kaydı (`222/222` WAV):** Eren'in kaydettiği 22 yeni cümle `48.000 Hz, 16-bit Mono PCM` stüdyo seviyesiyle kesilip `recordings/` içine eklendi (`0` eksik ses).
- **Derleme, test ve paket (`0.6.5`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **197/197 geçti**.
  - Paket: `release/CheckerenList-0.6.5.rar` (`200,12 MB`) · SHA-256 `9DFC6C49E3BC73E4CCE2B37790A80B28D40ED55E6EDBED7C99BB6AE77570A961`.
  - `Rar.exe t` -> `All OK`. `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.6.5`, `15/15` JSON özeti `0` fark, `222/222` WAV tam, yalıtılmış açılış `exit=0`. Yedek: `docs/yedek/2026-12-01_ecl_777_a350_oncesi/`.

## 02.12.2026 · 0.6.6 (MSFS 2024 Canlı 777/A350 Test Bulguları + PMDG Tek Tık Otomatik Aç + A350 Sayfa 89 + Paket) · Bitti

- **Canlı Kayıt Kanıtı:** `docs/simtest/kayitlar/kayit_2026-12-01_205301.csv` (`tools/SimKayit` üzerine `PMDG_777X_Data` 684 bayt çözücü ve `inibuilds-a350` ek MFD sayfa izleyicileri eklendi).
- **Değişenler:** `src/CheckerenList.Core/Profile.cs` (`MsfsSignal.MapDefault`), `src/CheckerenList.Sim/PmdgOptionsCheck.cs` (`EnableBroadcast`, `.bak` yedeği, `FilterByInstalledPackages`), `src/CheckerenList.App/MainWindow.xaml`, `src/CheckerenList.App/MainWindow.Extensions.cs` (`HasLivePmdgSignals`, `Otomatik Aç`), `profiles/checklists/b777.json`, `profiles/inibuilds-a350.json`, `tests/CheckerenList.Tests/Program.cs`.
- **Derleme, test ve paket (`0.6.6`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **198/198 geçti**.
  - Paket: `release/CheckerenList-0.6.6.rar` (`200,09 MB`) · SHA-256 `9484ECFD7B880ED67D3A62B22685B68DA49605992B61572ED5ADAB9BDE93D1F0` (`WinRAR All OK`, `15/15` JSON `0` fark, `222/222` WAV). Yedek: `docs/yedek/2026-12-01_pmdg_otomatik_ac_oncesi/`.

## 02.12.2026 · 0.6.7 (Kişisel Ses Profilleri + Uygulama İçi Stüdyo Kaydedici + iniBuilds/Headwind A330 Profilleri + Paket) · Bitti

- **Değişenler:** `src/CheckerenList.App/VoiceStudio.cs` (yeni), `src/CheckerenList.App/Settings.cs`, `src/CheckerenList.App/Speech.cs`, `src/CheckerenList.App/MainWindow.xaml`, `src/CheckerenList.App/MainWindow.xaml.cs`, `src/CheckerenList.App/MainWindow.Views.cs`, `src/CheckerenList.Core/AircraftCatalog.cs`, `profiles/a330-inibuilds.json` (yeni), `profiles/a330-headwind.json` (yeni), `tests/CheckerenList.Tests/Program.cs`, `tools/paket/BENI OKU.txt`, `README.md`, `docs/CheckerenList_Ortak_Durum_Raporu.md`, `docs/ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md`, `docs/UYUMLULUK.md`.
- **İçerik:**
  1. **Airbus A330 Profilleri (`a330-inibuilds` & `a330-headwind`):** Normal Airbus A320 (`a32x.json`) 11 checklisti ve Tandır zamanlamasıyla MSFS 2024 `microsoft-a330` (THY boyamaları dahil, `L:INI_*`) ve `Headwind_A330neo` (`L:A32NX_*`) profilleri eklendi (`13` aktif uçak profili).
  2. **Çoklu Ses Profilleri ve Uygulama İçi Stüdyo Kaydedici (`VoiceStudio.cs`):** Varsayılan `Eren Çevik` seslerine dokunmayan `voice-profiles/<İsim>` yapısı, `ZIP dışa/içe aktar` paylaşımı, eksik cümlelerde Eren/Windows sesi yedekleme ve Audacity gerektirmeyen `48 kHz` otomatik sessizlik kırpmalı / stüdyo seviyelemeli `🎙 Stüdyo kaydı` + satır içi `● Kaydet` eklendi.
- **Derleme, test ve paket (`0.6.7`):**
  - Release derlemesi **0 uyarı / 0 hata**, birim testleri **200/200 geçti**.
  - Paket: `release/CheckerenList-0.6.7.rar` (`200,11 MB`) · SHA-256 `3E743CDAAB833A25BD8D01AD30BE2AF75C05B2DC320B8B9C1BD9FC3E37F53891`.
  - `WinRAR.exe t` -> `All OK`. `CheckerenList.exe` ve `CheckerenList.dll` ürün sürümü `0.6.7`, `17/17` JSON özeti `0` fark, `222/222` WAV tam, yalıtılmış `--tab sounds` ekran görüntüsü ve açılış `exit=0`. Yedek: `docs/yedek/2026-12-02_a330_ve_ses_profilleri_oncesi/`.
