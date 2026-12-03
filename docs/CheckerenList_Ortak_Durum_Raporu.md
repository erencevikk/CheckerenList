# CheckerenList ortak durum ve devir raporu

> **2 Aralık 2026 güncel devir.** GitHub ana dalı denetim sırasında 0.6.9 kaynak geçmişindeydi. GitHub deposu özeldi ve sürüm varlığı doğrulanamadı. 0.6.10 yerel tester değişiklikleri, 737 geri bildirimi ve belge düzeni [ilerleme kaydında](CODEX_ILERLEME.md). Ayrı baz çizgisi [0.6.9 bağımsız denetiminde](incelemeler/CheckerenList_0.6.9_Bagimsiz_Denetim_2026-12-02.md). Antigravity/Gemini kaydı 0.6.7’ye kadar olan kararları aşağıda ve [oturum özetinde](ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md) korur.

> **⚡ GÜNCEL DURUM (`2 Aralık 2026 · v0.6.7`):** Aşağıdaki ilk bölümler 29–30 Kasım tarihli geçmiş kayıtları korur; **en güncel sürüm zinciri (`0.4.6` → `0.6.7`), `200/200` test durumu, `222/222` WAV kaydı, son paket (`release/CheckerenList-0.6.7.rar`), Ses Profilleri & Stüdyo Kaydedici ve canlı MSFS 2024 777/A350 doğrulamaları bu dosyanın en altındaki bölümde**, tüm sohbet/karar/beyin fırtınası dökümü ise [ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md](ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md) içindedir.

**29 Kasım 2026 · Claude Code kayıtları, Codex doğrulaması ve GPT-6.2 Astra incelemesi**

CheckerenList, uçuş simülatöründen telemetri okuyarak uçağa ve uçuş evresine göre checklist sunan ücretsiz Windows uygulaması. **Son yerel paket 0.4.4. Bu paket, iFly için sonradan yapılan üç sinyal düzeltmesini içermiyor.** Güncel kaynakta 127 otomatik test geçti. En son iFly canlı denemesi kalkış ve tırmanışa ulaştı. İniş ve park kanıtı olmadan bu deneme açık kalıyor.

## 1. Projenin mevcut durumu

| Alan | Durum ve kanıt |
| --- | --- |
| Uygulama | .NET 8 / WPF. `Core` uçuş evresi, tetik kuyruğu, checklist oturumu ve doğrulama. `Sim` SimConnect, X-Plane Web API ve örnek veri. `App` ses, kısayol, joystick, kart, mini panel ve bildirim. |
| İçerik ve ses | Ortak A32X kartında 11 liste ve 40 madde. B737 kartında 12 liste ve 72 madde. `recordings` altında Eren'in 199 WAV kaydı var. Yerel TTS ve İngilizce Vosk kullanılıyor. |
| Ürün sınırı | Ürün simülatörü okuyor. Simülatör kumandalarını kullanan deneme araçları `tools` altında ayrı. Fenix test pilotunun sonraki geliştirmesi `F:\Claude\SolKoltuk` projesine geçti. |
| Sürüm | `release/CheckerenList-0.4.4.rar` mevcut. RAR bütünlük testi başarılı. Arşivde SimConnect, Vosk modeli, kılavuz ve lisans notları var. Dist ve açılmış sürüm klasöründeki ana EXE özdeş. |
| Kaynak ve paket farkı | Paket ve dist iFly profilinde eski standart SimVar eşlemeleri var. Güncel kaynakta beacon, fasten belts ve sol landing light iFly L:Var eşlemelerine geçti. Eşleme değişiklikleri `Profile.cs` ve `MsfsSource.cs` değişiklikleriyle paket sonrasında geldi. |
| Sürüm geçmişi | Bu çalışma klasöründe Git deposu bulunmadı. Gelişim sırası için sürüm arşivleri, değişiklik öncesi yedekler, iki proje oturum kaydı ve Claude'un proje hafızası kullanıldı. Yerel kökte CLAUDE.md veya AGENTS.md bulunmadı. Oturumla sağlanan AGENTS.md bağlamı uygulandı. |

## 2. Claude'un çalışmaları ve teknik kararları

- PilotPing'den SimConnect ve duraklatma yaklaşımını uyarladı. Checklist için ayrı uçuş evresi ve kuyruk modeli kurdu. Uçak kimliğini boyamadan bağımsız seçmeye öncelik verdi. A32X ve B737 checklist tanımlarını uçakların sinyal eşlemelerinden ayırdı.
- Bilinmeyen, eski ve kararsız veriye karşı doğrulama kuralları ekledi. Simülatör, profil ve sinyal bazında güven kaydı, elle veya sesle onay, otomatik mod ve yalnız okuma modu oluşturdu. Birden çok doğru cevabı olan maddelerde pilotun gerçek konumu söylemesi veya onaylaması gerekiyor.
- Önceki çoklu model incelemesinden sonra bekleyen Taxi listesinin kaybolması, pas geçme ve yeniden açılışta liste kaybı, sessiz Bekle, elle evre düzeltme ve onay kaynağını görünür kılma üzerinde çalıştı. Checklist kartı 0.4.0'da geldi. 0.4.1, penceredeki Çıkış düğmesine varsayılanı Hayır olan onay ekledi.
- 0.4.2'de PMDG client-data yayını ile dört window heat, APU, kemer, IRS, autobrake ve iniş takımı okumaları geliştirildi. Alçak B737 uçuşunda Descent ve Approach sırası, canlıda görülen ters sıralamadan sonra otomatik senaryoyla sınanan bir düzeltme aldı.
- 0.4.3, pist başı kuralı, MSFS yükleme ve Ready to fly ekranı filtresi ile takım açıklığı birimi düzeltmesini getirdi. Fenix canlı turunda düzeltme sonrası yükleme ekranında liste açılmadı. Kalkıştan sonra ilk liste Approach oldu. Pas geçişte Approach ve Landing tekrar geldi.
- 0.4.4, odak almayan sağ üst bildirim ile aynı uygulamada seçilebilen Tandır düzenini getirdi. Claude'un seçtiği yedekler Taxi için 10 dakika, Approach için 4.000 ft AGL ve Landing için 700 ft AGL. T.O CONFIG ve baro eşlemeleri Fenix'e özgü. İki yeniliğin sim üstünde canlı doğrulaması açık.

## 3. Canlı test durumu

| Simülatör ve uçak | Kanıt | Kalan |
| --- | --- | --- |
| MSFS 2024 · PMDG 737-800 | Önceki geliştirme kopyasında 12 listenin tümünün tetiklendiği kayda geçti. İlk listeler ayrı yer denemelerinden, uçuş bölümü kesintisiz bir turdan. Bazı anahtar durumları ayrı ayrı sınandı. | Güncel paketle pilot temposu, uçuşta madde madde doğrulama, ses ve mikrofon. Alçak uçuşta Descent sırası düzeltmesinin canlı tekrarı. Diğer PMDG varyantları. |
| MSFS 2024 · Fenix A320 | 0.4.2'de iki denemede bütün otomatik listeler görüldü. 0.4.3 koduyla pist başı, pas geçme ve takım hareketi doğrulandı. | 0.4.4'te soğuk başlangıçtan parka tek kesintisiz uçuş, iki zamanlama düzeni, gerçek cevaplar ve sim üstünde bildirim. |
| MSFS 2024 · iFly 737 MAX 8 | İlk yer denemesinde Preflight ve Before start geçti. Son oturum güncel geliştirme derlemesiyle geri itme, taksi, Before takeoff ve kalkış kaydetti. Telemetri son durumda yaklaşık 3.700 ft gösteriyor, sonra sim kapandı. | Aynı derleme ile uçuşun kalan kısmı ve park kapanışı, yeni üç eşlemenin konum ve checklist düzeyinde tekrar sınanması, sürümlenmiş paket. |
| MSFS 2024 · iniBuilds A320neo V2 / FlyByWire A320neo | Eren'in sıraya koyduğu iki ayrı parktan parka deneme. | Canlı senaryo ve her adımın paket kanıtı. |
| MSFS 2024 · FSLabs A321neo | Kullanıcı günlüğünde park freni 0 kaldı. Park freni, flap, strobe ve T.O CONFIG için hedef uçakta ölçüm gerekiyor. | Tandır düzenini gerçek FSLabs telemetrisiyle ölçmek. Beacon alternatifinin Parking'i açması ve Securing zinciri, canlı doğrulama bekliyor. |
| MSFS 2020 / X-Plane 12 | Kod ve örnek veri var. X-Plane adaptörü yerel sahte HTTP sunucusunda geçti. | Kurulu simülatörde uçak tanıma, canlı telemetri, yeniden bağlanma ve en az bir uçtan uca senaryo. |

PMDG ve Fenix kanıtı ağırlıkla tetik zamanlamasını ölçüyor. `Yalnız oku` ile alınan sonuç, bir maddenin doğru cevaplandığını, otomatik doğrulandığını veya sesin duyulduğunu kanıtlamıyor. Kokpit komutlarıyla alınan sonuçları gerçek fare, joystick ve mikrofon sonuçlarından ayrı kaydetmek gerekiyor.

## 4. Claude'un son değerlendirmesi ve koordinasyon durumu

Claude Code'un CheckerenList oturumuna erişildi. Son görev listesinde **sağ üst bildirim, Tandır düzeni ve 0.4.4 paketleme tamamlandı**. **iFly parktan parka devam ediyor**, ardından iFly paketi, iniBuilds V2 uçuşu/paketi ve FlyByWire uçuşu/paketi geliyor. Claude'un son yanıtı iFly'ın kalkışını ve LTFM'ye dönmekte olduğunu kaydediyor. Beş saatlik kullanım sınırı oturumu durdurmuştu. Yeni yanıt veya görev teyidi alınamadı. Bu bölüm Claude'un kaydedilmiş görüşünü ve mevcut iş sırasını yansıtıyor. Son durum, ana oturum ile Claude'un proje hafızasında kalan eski plan karşılaştırılarak çıkarıldı.

Daha önce Claude'un notlarında açık olan ürün kararları: tek cevaplı maddelerde genel “checked” kabulü, Fenix radar ve predictive windshear için birlikte ölçüm ve checklist kartından doğrudan başlatma. Kullanıcı tercihleri ve mevcut iş sırası karar verilinceye kadar esas alınmalı.

## 5. Astra'nın yeni bağımsız görüşü

| Öncelik | Bulgu | Etki ve öneri |
| --- | --- | --- |
| Yüksek | `src/CheckerenList.Sim/MsfsSource.cs:475` ham değeri dönüştürüyor. `src/CheckerenList.Core/Verification.cs:45` L:Var'ın varlığına dönüştürülmüş değerle karar veriyor. | Hiç okunamayan Fenix iniş ışığı 0 → −1 ile çekili görünebilir. Gerçek OFF, 1 → 0 ile başlangıçta bilinmiyor görünebilir. Paketteki A32X pozitif koşulunda yanlış olumsuzluk veya uyarı riski var. Negatif konum bekleyen özel profilde yanlış onay mümkün. Varlık kanıtı ham okumadan üretilmeli. |
| Yüksek | `src/CheckerenList.Core/Phase.cs:390` ve `src/CheckerenList.Core/CopilotSession.cs:296` boylamları doğrudan çıkarıyor. | Ekvator üzerinde +179,999° → −179,999° yaklaşık 0,12 NM iken kod 21.599,88 NM hesaplıyor. Uçuş evresi ve checklist sıfırlanabilir, kayıtlı ilerleme geri yüklenmeyebilir. İki yerde ortak kısa mesafe hesabı ve iki yön testi. |
| Orta | `src/CheckerenList.Core/Profile.cs:226` güven anahtarı `Map` ve `Momentary` davranışını kapsamıyor. | Kullanıcının doğruladığı iFly eşlemesinin anlamı değiştiğinde eski güven kaydı korunabilir. Kararlı ve tüm dönüşüm kurallarını içeren bir anahtar kullanıp etkilenen eşlemeler yeniden doğrulanmalı. |
| Orta | `src/CheckerenList.Core/Profile.cs:44`, `src/CheckerenList.Core/Profile.cs:138` ve `src/CheckerenList.App/Settings.cs:98` açık JSON null değerlerini ayıklamıyor. | Özel profil veya ayardaki null, açılışta sorun çıkarabilir. Ayrıştırma sınırında doğrula, dosyayı ve alanı göster. |
| Orta | `src/CheckerenList.App/App.xaml.cs:28` tanınmayan `--msfs-startup` değerini kapatma gibi işliyor ve yalıtılmış veri klasörü seçilmeden gerçek EXE.xml'e ulaşabiliyor. | `on/off` girdisini dosyaları keşfetmeden doğrula. Yalıtılmış çalıştırmanın davranışını belirle ve test et. |
| Orta | `src/CheckerenList.Sim/XPlaneSource.cs:98` telemetriyle birlikte kimliği sık okuyor. Eksik bir isteğe bağlı DataRef geniş yeniden çözümlemeyi tetikleyebiliyor. | Kimlik ve telemetri sıklığını ayırmadan önce canlı istek sayısı ve gecikmeyi ölç. Eksik kimlikleri ayrı yeniden denemeyi değerlendir. |
| Düşük | `src/CheckerenList.App/MainWindow.Views.cs:717` DLL seçimini kaydediyor, `src/CheckerenList.Sim/MsfsSource.cs:95` süreçte yüklü DLL'i kullanıyor. | Ayarlarda etkin DLL ile yeniden başlatınca kullanılacak DLL'i ayırarak göster. |

Astra bu turda kaynak kodu salt okunur inceledi. Boylam örneğini hesapladı. Canlı sim, paketli arayüz ve sorgu gecikmesi ölçümü bu görüşün dışında.

## 6. Codex'in doğrulaması ve teknik değerlendirmesi

- **Derleme ve regresyon.** Windows Release uygulaması ve Debug test projesi ayrı ayrı, sıfır hata ve sıfır uyarıyla derlendi. **127/127 geçti.** İlk paralel çözüm derlemesi hata metni vermeden başarısız döndü, tek iş parçacıklı hedef derlemeleri başarılı oldu. Test kapsamı pist başı, go-around, kısa B737 uçuşu, iFly dönüşümü, Tandır ve bildirim modelini içeriyor.
- **Paket ve çalıştırma.** RAR bütünlük testi başarılı. Açılmış 0.4.4 kopyası yalıtılmış ayar dizininde, sessiz Fenix yer akışı örneğiyle açıldı, ekran çıktısı üretti ve çıkış kodu 0 oldu. Bu kısa test gerçek mikrofon, sim üstü bildirim, FPS veya VRAM ölçümü içermiyor. Arşiv SHA-256 `CBFCBE7DC9A1E596B75D241569D56448E2207DCB302082FF378CDF3B7D2491B0`.
- **Aynı sürüm etiketiyle farklı davranış en yakın risk.** Paket ile güncel kaynak iFly profilinin SHA-256 değerleri farklı. Metin farkı üç eski standart sinyalin yeni iFly L:Var eşlemelerine geçtiğini gösteriyor. Son canlı uçuş geliştirme derlemesine ait. Bir sonraki pakette sürüm etiketi, profil özeti ve test edilen ikili dosyanın kimliği beraber kaydedilmeli.
- **Core/Sim/App ayrımı yerinde.** Astra'nın ham veri ve güven anahtarı bulguları aynı doğrulama sözleşmesinde ele alınmalı. Ham sıfır, dönüştürülmüş sıfır, tanımsız konum ve eski okuma birbirinden bağımsız test edilmeli. Uçuş mesafesinin iki kopyası birleştirilerek oturum sürekliliği düzeltilmeli.
- **Performans ve UX.** Ana sim döngüsü arka planda. Canlı veride 400 ms, bağlantı yokken 2 sn bekleme var. Kaynakta global düşük seviyeli klavye/fare kancası kullanılmıyor. Bu, PilotPing ve Guardian ile beraber kullanımda giriş gecikmesinin veya 4K'da FPS/VRAM etkisinin ölçüldüğü anlamına gelmiyor. Bildirim konumu WPF `SystemParameters.WorkArea` ile hesaplanıyor. 4K ve farklı DPI'da simin ana ekran dışındaki monitörde olduğu senaryo ayrıca denenmeli.
- **Doküman sürüklenmesi.** README 0.4.1'i ve canlı test yok bilgisini taşıyor, ayrıca Vosk modelinin pakette bulunmadığını söylüyor. Uyumluluk belgesinin üst bölümleri yeni canlı kayıtlarla çelişiyor. Paket notları bunlardan daha güncel. Her yayın için tek güncel uyumluluk tablosu ve kısa değişiklik listesi tutulmalı.
- **Herkese açık sürüm.** Paket notuna göre A32X ve B737 checklist metinlerinin dağıtımı kısıtlı. Açık yayından önce içerik ve ses hakları ile pakete giren bileşenler gözden geçirilmeli. İzin kapsamı bu çalışmada doğrulanmadı.

## 7. Çalışma planı ve görev sahipleri

Aşağıdaki sıra Eren'in ve Claude'un kayıtlardaki sırasını esas alıyor. Astra'nın bulguları yeni ve teknik kararlar Claude ile henüz birlikte kesinleştirilmedi.

| Sıra | Sahip | İş | Tamamlanma ölçütü |
| --- | --- | --- | --- |
| 1 | Claude · canlı koordinasyon, Codex · kanıt | iFly MAX parktan parka denemesini kapat. | Başlangıçtan park ve güç kesmeye kadar uçuş kaydı. Üç yeni eşlemenin karşılığı, AUTO davranışı ve ilgili madde sonuçları. |
| 2 | Codex · paket, Claude · sürüm kararı | iFly düzeltmelerini içeren sonraki sürümü üret. | Yeni sürüm etiketi, paket-kaynak profil özeti eşleşmesi, arşiv kontrolü, test çıktısı ve kısa açılış testi. |
| 3 | Claude · uçuş, Codex · kayıt/rapor | iniBuilds A320neo V2, ardından paket. | Parktan parka, eşleme ve tetik kanıtı. Her uçuş, test edilen uygulama sürümüyle bağlı. |
| 4 | Claude · uçuş, Codex · kayıt/rapor | FlyByWire A320neo, ardından paket. | Aynı kanıt standardı. iniBuilds sonuçları FlyByWire'a genellenmez. |
| 5 | Codex · uygulama ve test, Astra · yeniden inceleme, Claude · teknik karar | Ham L:Var varlığı, güven anahtarı, kısa mesafe hesabı. Ardından JSON ve başlangıç komutu dayanıklılığı. | Her hatayı üreten hedef test, uygulama derlemesi ve bütün regresyon seti. İki zamanlama düzeninde etkiler kontrol edilir. |
| 6 | Claude · sim koordinasyonu, Codex · ölçüm | FSLabs Tandır düzeni, gerçek mikrofon/joystick, sim üstü bildirim ve performans. Ardından MSFS 2020 ve X-Plane. | Uçak/sim sürümü, donanım, seçilen mod ve okunan ham değer kayıtlı. OBS/PilotPing/Guardian ile ve tek başına karşılaştırmalı ölçüm. |
| 7 | Claude · sürüm kararı, Codex · yayın kanıtı, Astra · bağımsız denetim | Ürün seviyesi sürüm hazırlığı. | Kanıt matrisine göre uyumluluk, içerik izinleri, kaynak/paket uyumu, açık sorunlar ve geri dönüş noktası. Git sürümleme kararı Claude ile netleşir. |

Codex'in üstleneceği ilk işler iFly test kayıtlarının karşılaştırılması, doğru kaynakla paket üretilmesi, regresyon senaryoları, sürüm notları ve uyumluluk tablosu. Astra, düzeltme sonrasında kod ve test tasarımını yeniden inceler. Claude, canlı uçuş sırasını ve kullanıcı akışına dokunan kritik kararları yürütür.

## 8. Ortak proje hafızası

Bu dosya proje klasöründeki ortak devir kaydıdır. `docs/EKIP.md` buraya bağlanır. Her önemli çalışma sonunda sürüm, iş sahibi, sonuç, kanıt yolu, bekleyen karar ve sıradaki iş burada güncellenir. Ham kayıtlar ve ayrıntılı föyler `docs/simtest` altında kalır. İlk eşitlemede Claude'un sonraki yanıtı ve iFly tamamlanma durumu eklenecek.

**Bu turda** proje kaynak kodu, checklist tanımları ve sürüm paketi değiştirilmedi. Derlemeler ve paket açılış denemesi yapıldı. Yeni canlı sim uçuşu başlatılmadı.

## 9. İkinci inceleme · yeni bulgular

29 Kasım 2026. Codex, güncel Core derlemesine karşı sentetik telemetriyle yedi senaryo çalıştırdı. Astra ses katmanı ve SimConnect adaptörünü bağımsız olarak kaynak koddan izledi. Bu turda canlı simülatör ve fiziksel ses aygıtı denenmedi.

### Testte yeniden üretilenler

| Öncelik | Bulgu | Kanıt ve düzeltme hedefi |
| --- | --- | --- |
| Yüksek | **Tandır düzeninde strobe, Taxi'nin koşulunu atlıyor.** | Fenix'te T.O CONFIG 0 iken strobe açıldı. A32X genel profiline aynı senaryo, sesli komut vermeden ve 10 dakika dolmadan uygulandı. İkisinde de strobe açıldıktan 2 saniye sonra Taxi ve Line up birlikte hazırlandı. `Scheduler.cs:269`, normal düzenin sıra garantisini uygularken Taxi'nin `When` şartını ve bekleme süresini atlıyor. Tandır düzeninde Taxi kendi koşulunu sağlamalı, Line up sırası ayrı korunmalı. |
| Yüksek | **Bağlantı kesildiğinde Yalnız oku listesi ilerliyor.** | Tek maddelik liste okunmaya başladı. Sonraki üç telemetri paketi bağlantısızdı. Sonuç `Completed / ReadAloud` oldu. `CopilotSession.cs:84` bağlantı yokken de motoru çağırıyor. `Engine.cs:215` kullanılamayan veriyi yalnız Auto modunda durduruyor. Canlı veri kaybında otomatik açılan listenin donması ve geri dönünce devam etmesi sınanmalı. |
| Yüksek | **Geri Al, tamamlanma kaydını temizlemiyor.** | Havada önce son madde onaylandı, bir oturum turu beklenip Geri Al verildi. Madde `Pending` oldu. Yeniden açılış için üretilen kayıt aynı listeyi hem `Open` hem `Completed` gösterdi. `Engine.cs:339`, `CopilotSession.cs:195,280,318–332`. Açılışta tamamlananlar listesine güvenildiği için geri alınan madde kapalı kalabilir. Tamamlanma durumu geri alma ve yeniden başlatma akışıyla eşzamanlı değişmeli. |
| Orta | **Alternatif doğrulamada eski dal, taze kanıtı kilitliyor.** | Özel profil için `any` koşuluna bir taze ve doğru, bir 120 saniyelik eski ölçüm verildi. `Met / Trusted` sonucu taze daldan geldi, ancak `SampleTime` 120 saniye eski kaldı. `Verification.cs:80,104–110,145–155` nedeniyle aynı eski dal otomatik onayın kararlılık sayacını ilerletmeyebilir. Zaman damgası kararı veren daldan gelmeli. |
| Orta | **Döngüsel özel profil bağımlılıkları sessizce kabul ediliyor.** | A, B'yi bekliyor. B, A'yı bekliyor. Profil doğrulayıcısından hata çıkmadı ve Taxi aşamasında hazır liste sayısı 0 kaldı. `Profile.cs:185` yalnız hedefin varlığını doğruluyor. Döngüyü profil yükleme sırasında, ilgili kimliklerle bildirmek gerekiyor. |
| Davranış kararı | **Sim duraklatılmışken manuel onay listeyi ilerletiyor.** | Madde okunduktan sonra duraklatıldı ve manuel onay kabul edildi. `Engine.cs:215` okuma akışını durduruyor, `Engine.cs:279` manuel onayda duraklama aramıyor. Çevrimdışı elle kullanım da desteklendiği için bunu genel bir engelle kapatmak yerine canlı duraklatma ve bağımsız elle kullanım davranışları ayrı tanımlanmalı. |

### Astra'nın kaynak kodda doğruladıkları

| Öncelik | Bulgu | Etki ve düzeltme hedefi |
| --- | --- | --- |
| Yüksek | **PMDG geçersiz veri bloğundan sonra eski anahtar değerleri taze görünebiliyor.** | `MsfsSource.cs:406–413` geçersiz bloğu görünce önceki geçerli bloğu koruyor. `MsfsSource.cs:305–311` eski değerleri yeni genel telemetri zamanıyla yayımlıyor. Güvenilmiş okumada eski konumla yanlış onay mümkün. Geçerli → geçersiz → yeni genel telemetri senaryosu adaptör düzeyinde sınanmalı ve açık geçersizlikte eski ölçümler kaldırılmalı. Değişim temelli yayında anahtarın sabit kalması ayrı bir durum. |
| Yüksek | **Ses komutunun güven puanı başka bir cümleye ait olabiliyor.** | `Input.cs:166,195` cümleyi kendi güven puanı olmadan gönderiyor. `MainWindow.xaml.cs:61,304,318` arayüz kuyruğu daha sonra ortak son puanı okuyor. Örneğin 0,65'lik bir akış veya yeniden başlatma komutu, hemen ardından gelen 0,95'lik cümlenin puanıyla 0,80 eşiğini aşabilir. Metin, bağlam ve puan tek olayda taşınmalı. Listeyi adıyla değiştirmenin güven eşiği ayrıca gözden geçirilmeli. |
| Yüksek | **Ses çıkışı başarısızken liste okundu kaydı oluşabiliyor.** | `Speech.cs:106–120,164–170` oynatma olayındaki hatayı ve bekleme zaman aşımını işlemiyor. `Engine.cs:224–237` oynatıcının boşta kalmasını yeterli sayıyor. Ses donanımı olmadan ilerleme testte görüldü, gerçek aygıt arızası bu turda denenmedi. Başarılı oynatma, bilinçli kesme ve hata ayrı sonuç dönmeli. |
| Orta | **Mikrofon hatası sonrasında tekrar başlatma ve hata bildirimi eksik.** | `Input.cs:84–105` asenkron kayıt durmasını izlemiyor. Eski mikrofon nesnesi yeniden başlatmayı engelleyebilir. `MainWindow.xaml.cs:262–263` boşta mesajını gerçek hatadan önce gösterir. `Input.cs:114–122,206–215` gramer oluşturulmadan anahtarı kaydeder ve durdurmada yarım konuşmayı korur. Aygıt kopması, başlangıç hatası ve cümle ortasında aygıt değişimi ayrı sınanmalı. |

**Düzeltme sırası önerisi.** Önce Tandır Taxi koşulu, PMDG veri geçersizliği, ses komutu güveni ve Geri Al kaydı. Ardından bağlantı kaybında ve ses çıkış hatasında Yalnız oku ilerlemesi, mikrofon toparlanması ve özel profil doğrulaması. Geri Al ve bağlantı senaryolarını mevcut regresyon setine eklemek, ses ve PMDG için uyarlanabilir aygıt/adapter testleri yazmak gerekiyor. Bu sıra Codex ve Astra bulgularına dayanıyor. Yeni Claude teyidi alınmadı.

Bu incelemede kaynak kod, profil ve paket değişikliği yapılmadı.

## Kanıt dosyaları

- [Ekip ve önceki incelemeler](EKIP.md), [mimari](MIMARI.md), [önceki profesyonel inceleme](../CheckerenList_Profesyonel_Degerlendirme.md)
- [PMDG canlı test raporu](simtest/PMDG_SONUC.md), [iFly test föyü](simtest/2_IFLY_737MAX.md), [iFly son telemetri](simtest/kayitlar/kayit_2026-11-29_141235.csv), [Fenix test föyü](simtest/3_FENIX_A320.md)
- [FSLabs ortak raporu](RAPOR_FSLabs_2026-11-28.md), [önceki Astra sim test görüşü](inceleme_2026-11-29_simtest/gorus_astra.md), [0.4.4 paket notu](../tools/paket/BENI%20OKU.txt)

## Claude Teknik İncelemesi ve Codex’e Devir (29.11.2026, 19:30)

Bu turda uygulama kodu, profil, araç ve paket değiştirilmedi; yalnız bu bölüm ve `EKIP.md` notu yazıldı. Sim açılmadı.
Doğrulama: güncel kaynakta **127/127 test geçti**; kritik bulgular, proje dışında geçici bir programla güncel `Core`
üzerinde yeniden üretildi (aşağıda “deneme A–F”; sentetik telemetri, canlı sim değil).

### A. Güncel durumda değişenler

**Sürümler**
| Ne | Durum |
|---|---|
| En yeni kaynak | 13:34 (`Profile.cs`, `MsfsSource.cs`, `ifly-737max.json`, test). Sürüm etiketi hâlâ **0.4.4** |
| En yeni derleme | `src\CheckerenList.App\bin\Release\net8.0-windows` (13:54). iFly canlı denemesi bununla yapıldı; profilleri depo kökünden okur. Günlükte “0.4.4” yazar ama paketle aynı davranış değildir |
| En yeni paket | `release\CheckerenList-0.4.4.rar` (13:31, SHA-256 `CBFCBE7D…91B2491B0`; `dist` ile aynı sürüm). **iFly’ın üç sinyal düzeltmesini ve `map` kodunu içermiyor** (tek profil farkı: `ifly-737max.json`) |
| MSFS ile otomatik açılan | `EXE.xml` → **0.4.3** (`release\CheckerenList-0.4.3`) |

**Rapor yazıldıktan sonra / raporda olmayanlar**
- 17:17–18:25 arasında uygulama günlüğünde **0.4.3** ile oturumlar var (generic-manual ve `fenix-a320`: pist başı
  `RunwayStart` 17:56 ve 18:13, havadan başlangıç, pas geçme, Approach/Landing, 18:21 After landing). **Bu oturumları ben
  yürütmedim; kimin, hangi amaçla yaptığı doğrulanmadı.** Kanıt sayılmadan önce sahibi sorulmalı.
- **Kayıtlı uygulama modu “Yalnız oku” (Mode=3) olarak kaldı.** iFly testi için ben değiştirdim ve oturum kesildiği için
  geri almadım. Eren’in normal ayarı Manuel idi. `settings.json` içinde artık `CornerNotice` ve `Timing` anahtarları yok;
  büyük olasılıkla sonraki 0.4.3 çalıştırmaları tanımadığı alanları silerek kaydetti (yeni bulgu Y1).
- İnceleme anında benim çalışan sürecim yok (sim, CheckerenList, test araçları kapalı). **Codex süreçleri açık.**
- Rapor 3. bölümündeki “alçak uçuşta Descent sırası canlı tekrarı” iFly’da (ortak `b737.json`) görüldü: Descent
  15:00:44, Approach sırasını bekleyip 15:01:25. PMDG’de tekrar edilmedi.
- Rapor 3. bölümündeki “sim üstünde bildirim açık” kısmen kapandı: sağ üst bildirim 14:03–14:04’te iFly Preflight
  sırasında canlı sim üstünde ekran görüntüsüyle görüldü (geliştirme derlemesi, 4K, ana monitör). Paketli ikili, başka
  monitör/DPI, tam ekran türleri ve FPS etkisi açık. **Tandır düzeni canlıda hiç denenmedi.**

**iFly 737 MAX 8: son doğrulanan nokta (uçuş yarım)**
- Kayıtlar: `docs\simtest\kayitlar\kayit_2026-11-29_141235.csv` (14:12–15:05), ondan önce `…_140110`, `…_140324`;
  pilot: `F:\Claude\SolKoltuk\kayitlar\ifly_145116.csv`; uygulama günlüğü `%LOCALAPPDATA%\CheckerenList\ucus-gunlugu.txt`.
- Kendiliğinden gelen 7 liste (**yalnız tetik; mod “Yalnız oku”**): Preflight 14:03:55, Before start 14:04:41,
  Before taxi 14:17:36, Before takeoff 14:43:51 (taksi evresinden 2 sn sonra), After takeoff 14:52:34, Descent
  15:00:44, Approach 15:01:25. **Gelmeyen/ulaşılmayan:** Landing, After landing, Shutdown, Secure, Electrical power down.
- Uçuş: GSX geri itme, otomatik taksi, 06L kalkış, 7000 ft, LTFM yaklaşması. Yaklaşmada deneme pilotu yavaşlayamadı
  (≈270 kt, 10.000 ft altında), flap ve takımı seçemedi; 15:03:48’de stabil olmadığı için **pas geçti** (uygulama
  GoAround’u 15:03:57’de gördü). Kalkışta burun 18,5°, pas geçmede G 2,08.
- Son geçerli telemetri 15:05:03: 41.3288 / 28.7288, ≈3700 ft, tırmanışta ≈198 kt, eşiğin ≈4 NM ilerisinde, takım
  yukarıda. Sim 15:05:17’de kapandı. Pilot CSV’sinin 15:05:50’ye kadar süren satırları donmuş veridir; pilot çıkış kodu
  4’tür (anlamı doğrulanmadı). Windows olaylarında sim çökme kaydı görmedim; 15:05:16’da `VolantaPlugin_x64` .NET hatası
  var. **Kapanma nedeni bilinmiyor.** İniş ve park kanıtı yok.
- Üç yeni iFly okuması bu uçuşta: beacon 0→1 (14:06:23), landing light 0→1 (14:50:15). **Kemer anahtarı hiç
  oynatılmadı** (AUTO/ON davranışı canlıda yeni derlemeyle sınanmadı). Takım okuması toplanırken 1→0 düzgün.
- **Yeniden başlatma ortamı (tam parktan parka):** MSFS 2024, iFly 737-MAX8 (178), LTFJ park 804, GSX; güncel kaynak
  derlemesi; tetik testi için “Yalnız oku” (sonunda Manuel’e dön); `tools\SimKayit` (**önce yeniden derle**, eski ikili
  yeni profil alanlarını okuyamaz). Yakıt yüklemesi 1,1 t’dir: `SimKumanda FUEL:0.55`. Motor çalıştırma sırası:
  APU anahtarı iki kez `IF_Engine_APU:8` (devir 100); `IF_Electrical:26,28`; yakıt pompaları `IF_Fuel:3,5,7,9`; iki pack
  OFF (`IF_Air_Systems:24,26`); izolasyon OPEN (`:29` iki kez); APU bleed ON (`:37`); start GRD (motor 2 `IF_Engine_APU:5`,
  motor 1 `:3`); **MOTORING yazısı kaybolup N2 ≥ 25 olmadan** kolu açma (motor 2 `:14`, motor 1 `:12`; kapatma `:13/:11`).
  Park freni `IF_Gear:8` çek, `:7` bırak (rölantide yürür). GSX geri itme **motorlar çalışmadan önce** istenir
  (Ctrl+Shift+F12 → Prepare for pushback → “Nose Left/Tail Right” → freni bırak → istenince çek → motorlar → onay).
  Taksi: `SimTaksi drive LTFJ 1005,143`, sonra `-1296,-703`, pist başı `-1043,-484`. Kalkış/uçuş:
  `SolKoltuk.iFly737 fly 41.26199 28.72527 359.0 325 7000 1 40.89855 29.30923 64.11`.
- **Kalan 5 listeyi kapatmanın kısa yolu:** önce deneme pilotunda yavaşlama düzeltilir; sonra LTFM 35L pist başından tur
  atılır. Bu, “parktan parka” ölçütünü karşılamaz; ayrı kanıt olarak kaydedilir. “Bırak” dosyası:
  `SolKoltuk\kayitlar\birak`; bu dosya programı bırakırken gazı keser, havada dikkat.

**Kanıt matrisi (tetik / madde doğrulaması / ses)**
| Uçak | Canlı tetik | Canlı madde doğrulaması | Ses/mikrofon | Yalnız otomatik testte |
|---|---|---|---|---|
| PMDG 737-800 | 12/12, 0.4.2 öncesi geliştirme kopyası; yer denemeleri + bir tur (`simtest\PMDG_SONUC.md`) | Yerde uygulamanın denetlediği maddeler ve anahtar konumları; **uçuşta madde cevapları yok** | Yok | Approach’tan önce Descent (PMDG’de), PMDG blok ayrıştırma |
| Fenix A320 | Bütün otomatik listeler, 0.4.2’de iki ayrı denemede; 0.4.3 koduyla pist başı, yükleme ekranı, pas geçme, takım birimi (`simtest\3_FENIX_A320.md`). Tek kesintisiz parktan parka yok | Yalnız Cockpit preparation’daki kemer ve ADIRS; diğerleri yok | Yok | Tandır düzeni, 0.4.4 |
| iFly MAX 8 | 7/12 (yukarıda) | Yeni üç eşleme için madde düzeyi yok (0.4.1 yer denemesinde bazı maddeler Onayla ile geçildi) | Yok | `map` dönüşümü, AUTO “okunmadı” |

**Açık/kısmi dosyalar ve geri dönüş.** Yarım bırakılmış bir düzenleme yok; Git yok. Paket sonrası değişenler:
`src\CheckerenList.Core\Profile.cs`, `src\CheckerenList.Sim\MsfsSource.cs`, `profiles\ifly-737max.json`,
`tests\…\Program.cs` (geri dönüş: `docs\simtest\yedek_2026-11-29_ifly-oncesi`; **testin yedeği yok**),
`docs\simtest\2_IFLY_737MAX.md`, `tools\SimKumanda|SimKayit|SimTaksi\Program.cs` (**yedeksiz**). Önceki dönüş noktaları:
`yedek_…_tandir-oncesi`, `…_bildirim-oncesi`, `…_043-oncesi`, `…_pistbasi-oncesi`. `F:\Claude\SolKoltuk` bu depodaki
`src` projelerine bağlıdır; `Core/Sim` arayüz değişikliği onu da etkiler (`ucaklar\iFly737` yeni, hiç iniş yapmadı;
Fenix’in yumuşatılan flare’i uçurulmadı). **İşe başlamadan `src`, `tests`, `profiles`, `tools` klasörlerinin yedeğini al.**

### B. Codex’in ilk görevi: G1 — Geri Al, tamamlanma kaydını da geri almalı
- **Öncelik / sorumlu:** Yüksek / Codex.
- **Şimdi:** Tamamlanan listede Geri Al maddeyi `Pending` yapıyor, liste `Scheduler.CompletedIds` içinde kalıyor
  (deneme F: `state=Running completedAfterUndo=True`). Kaydedilen uçuşta liste hem açık hem tamamlanmış; uygulama
  yeniden açılınca geri alınan madde bir daha sorulmayabilir.
- **Beklenen:** Geri alınan liste hemen tamamlanmamış sayılır ve kayıtta yalnız `Open` olur; yeniden tamamlanınca yine
  tamamlanır. Ona bağlı liste (After landing→Parking→Securing; `AfterCompleted`) yeniden tamamlanmadan yeni başlamaz;
  zaten açılmış bağlı listeyi Geri Al kapatmaz.
- **Dosyalar / sınır:** `Core\Engine.cs` (`Undo`, 339–357), `Core\CopilotSession.cs` (195, `Capture`/`Resume`),
  `Core\Scheduler.cs` (`MarkCompleted` 125 yanına tek bir geri alma yolu), test dosyası. Tetik zamanlaması, ses, arayüz
  metni ve profiller değişmez.
- **Yeniden üretme:** Before start’ı bitir → bir tur bekle → Geri Al → `Capture()` çıktısında `Completed` ve `Open`.
- **Kabul:** (1) o senaryoda liste `Completed` içinde yok; (2) kayıttan yeni oturum geri yüklenince geri alınan madde
  okunabiliyor, diğer tamamlananlar kapalı kalıyor; (3) yeniden tamamlama kaydı geri getiriyor; (4) `AfterCompleted`
  zinciri için hedef test; (5) 127 mevcut test ve uygulama derlemesi 0 hata/0 uyarı.
- **Canlı gereksinim:** Yok. **Paket:** Tek başına paketleme yok; G9 ile gider. **Astra:** Evet, oturum kaydı/geri
  yükleme kritik yol.
- **Neden ilk:** Her uçak ve her mod için geçerli, kararlı biçimde üretiliyor, kullanıcı kararı ve sim istemiyor.
  Raporun önerdiği sırada ilk olan Tandır hatası da kesin, ama yalnız seçmeli düzeni etkiliyor ve doğru davranışı için
  Eren’in kararı (K1) gerekiyor.

### C. Kalan görevler (öncelik ve bağımlılık sırasıyla)
Ortak kabul: hedef test önce kırmızı sonra yeşil, bütün testler, uygulama derlemesi. Normal düzenin mevcut tetik akışı
değişmez.

**G2 — Yalnız oku, bağlantı ve ses hatasında “okundu” yazmasın.** Yüksek · Codex · Astra: evet.
Şimdi: bağlantısız paketlerle liste 4/4 tamamlanıyor (deneme B); `Speech.cs:106–121,164–170` oynatma hatasını ve zaman
aşımını yutuyor, motor yalnız `Busy`’ye bakıyor (`Engine.cs:222–238`). Beklenen: canlı oturumda veri kaybında liste
donar ve dönünce aynı maddeden sürer; başarılı, bilinçli kesilmiş ve hatalı seslendirme ayrı sonuçtur, hata “okundu”
üretmez ve ekranda görünür. Sınır: `Engine.cs`, `Speech.cs`, `ISpeaker`. Hiç sim bağlanmadan elle kullanım korunur (K3).
Test: kopma→dönüş; hata veren sahte konuşucu; bilinçli `Stop`. Gerçek aygıt çekme testi Eren’le; beklerken sahte aygıtla.

**G3 — Tandır: Line up, Taxi’nin kendi koşulunu atlamasın.** Yüksek (seçmeli düzen) · Codex · K1 bekler · Astra: evet.
Şimdi: T.O CONFIG 0 iken, taksinin 10. saniyesinde strobe → 2 sn sonra Taxi ve Line up birlikte (deneme A, Fenix ve
genel profil). Neden: `Scheduler.cs:269–276` `ReadFirst`, öncekinin `When` ve bekleme süresine bakmıyor. Normal düzende
Taxi’nin `When` şartı yok; oradaki “Taxi, Line up’tan önce” davranışı aynen kalmalı. Sınır: `Scheduler.cs`, gerekirse
`a32x.json` `timings`. Test: iki profilde strobe tek başına Taxi’yi okutmaz; T.O CONFIG sonrası ve 600 sn sonrası gelir;
normal düzen testleri aynen geçer; düzen uçuş ortasında değiştirilince davranış (bugün test yok). K1 beklerken kırmızı
test yazılabilir. Canlı: Fenix’te T.O CONFIG’in anlık okunuşu doğrulanmadı.

**G4 — Ham L:Var varlığı ve güven anahtarı (tek doğrulama sözleşmesi).** Yüksek/Orta · Codex · Astra: evet.
Şimdi: Fenix iniş ışığında hiç okunmamış ham 0 → −1 “Met”; gerçek OFF (ham 1 → 0) “bilinmiyor” (deneme D);
`map`/`momentary` değişince güven anahtarı aynı (deneme E; `Verification.cs:48,60–61,115`, `Profile.cs:226–230`).
Beklenen: varlık kanıtı dönüşümden önceki ham değerden; anahtar `offset`, `map`, `momentary` kurallarını kararlı
biçimde içerir. Yalnız dönüşümlü eşlemelerin eski onayı düşer; düz eşlemelerin onayı korunur (anahtar biçimi onlar için
aynı kalmalı). Sınır: `Core\Profile.cs`, `Verification.cs`, `Sim\MsfsSource.cs`. Test: ham 0, dönüşmüş 0, tanımsız
konum, eski okuma, kayıtlı onayın korunması/düşmesi. Canlı sonradan: Fenix iniş ışığı, iFly kemer.

**G5 — PMDG geçersiz bloktan sonra eski değeri taze saymasın.** Orta · Codex · Astra: evet.
`MsfsSource.cs:412` geçersiz bloğu atıp öncekini tutuyor; `StampPmdg` (305–312) yeni zaman damgası veriyor. Beklenen:
açıkça yazılmamış blok gelirse PMDG sinyalleri kaldırılır; değişmediği için yeni blok gelmemesi geçerli sayılmaya devam
eder. Test: geçerli → sıfır model → çekirdek paket. Canlı: PMDG, sonradan.

**G6 — Sesli komutun güveni cümleyle taşınsın; mikrofon toparlansın.** Orta · Codex · Astra: evet.
`Input.cs:166,170,195` ve `MainWindow.xaml.cs:304,318`; `Input.cs:82–123,206–216`; `MainWindow.xaml.cs:257–263`.
Beklenen: metin, bağlam, güven tek olayda; kayıt kendiliğinden durunca hata görünür ve yeniden denenir; gramer
kurulamazsa aynı gramer yeniden denenir; durdurmada yarım cümle atılır. Test: arayüz işlemeden art arda iki sonuç;
sahte kayıt durması. Gerçek mikrofon çekme Eren’le. Adla liste değiştirmenin eşiği ayrı karar (K4).

**G7 — Küçük çekirdek düzeltmeleri.** Orta · Codex · Astra: hayır (tek tek test yeter).
(a) 180° boylam: `Phase.cs:388–391`, `CopilotSession.cs:296` → ortak mesafe işlevi, iki yön testi (kod 0,12 NM’yi
21.599,9 NM hesaplıyor). (b) `Verification.cs:80–81`: örnek zamanı sonucu belirleyen daldan; test: taze doğru + 120 sn
eski dal. (c) `Profile.cs:186` çevresi: `AfterChecklist` döngüsü kimlikleriyle yükleme hatası.

**G8 — Açılış dayanıklılığı.** Orta · Codex · Astra: hayır.
`settings.json`/profilde açık `null` (ör. `Settings.cs:100`, yakalanmayan hata) ve `App.xaml.cs:28–33` (`on` dışındaki
her değer “off” sayılıp gerçek EXE.xml değişiyor, `--data-dir`’den önce). Beklenen: dosya ve alan adıyla hata, güvenli
varsayılan; yalnız `on|off` kabul, yalıtılmış çalıştırma gerçek dosyaya dokunmaz. Test yalıtılmış klasörde.
**Yeni Y1 buna dâhil:** eski sürüm, yeni sürümün ayar alanlarını silerek kaydediyor. Yeni sürümde bilinmeyen alanlar
korunmalı (eski paketler için geriye dönük çözüm yok; MSFS başlatma kaydının yeni sürümü göstermesi gerekir, K5).

**G9 — Sürüm kimliği ve 0.4.5 paketi.** Orta · Codex (paket), K5 · Bağımlılık: G1; iFly eşlemeleri için L1 kanıtı
(beklemeden paketlenirse “canlıda kısmi” yazılır). Yeni etiket, derleme kimliği + profil özeti kaydı, RAR bütünlüğü,
paket–kaynak özet eşleşmesi, iki zamanlama düzeninde yalıtılmış açılış. README/uyumluluk tablosu güncellenir.
Paketlenmiş ikili ayrıca denenmeli; `--data-dir` kullanmadan çalıştırmak MSFS başlatma kaydını değiştirebilir.

**Canlı işler (sıra: iFly → iniBuilds A320neo V2 → FlyByWire; sırayı değiştirecek bulgum yok).**
Kokpite yazan araçlar ve GSX gerektirir. Eren’in “her şeyi sen yapacaksın” izni Claude’a verilmişti; **Codex’in sime
yazması ve simi açması için Eren’in Codex’e ayrıca izin vermesi gerekir.** ACARS’a kayıt yapılmaz.
- **L1 iFly kapat:** parktan parka; kalan 5 liste; kemer OFF/AUTO/ON; madde düzeyi sonuç. Önce deneme pilotu düzelir
  (erken yavaşlama, flap/takım programı, burun ≤ hedef). Beklerken: pilotun kayıttan geriye dönük analizi.
- **L2 iniBuilds A320neo V2 → paket.** Hazır kumanda/pilot desteği yok: `SimKumanda` uçak korumaları bu uçağı
  reddeder; eşlemeler ve komutlar sim dışında hazırlanabilir, adları tahmin edilmez.
- **L3 FlyByWire A320neo → paket.** Aynı ölçüt; iniBuilds sonucu genellenmez.
- Sonra: Fenix 0.4.5 tek kesintisiz uçuş + iki zamanlama düzeni + bildirim; FSLabs ölçümü; gerçek mikrofon/joystick;
  FPS/VRAM karşılaştırması; MSFS 2020 ve X-Plane.
- **D1 belge sürüklenmesi** (README/uyumluluk) G9 ile; sim gerektirmez.

### D. Bulgu kararları
| Bulgu | Karar | Kanıt ve görüş |
|---|---|---|
| Tandır’da strobe Taxi’yi atlatıyor | **Doğrulandı** | Deneme A, `Scheduler.cs:269–276` → G3 |
| Geri Al, tamamlanma kaydını bırakıyor | **Doğrulandı** | Deneme F, `CopilotSession.cs:195` → G1 |
| Yalnız oku, bağlantı kopunca ilerliyor | **Doğrulandı** | Deneme B, `Engine.cs:215,235–238` → G2 |
| Ses çıkışı hatasında “okundu” | **Doğrulandı (kod)**; gerçek aygıtla açık | `Speech.cs:106–121,164–170` → G2 |
| PMDG eski değer taze görünüyor | **Doğrulandı (kod)**; canlı sıklığı bilinmiyor | `MsfsSource.cs:412, 305–312`. Görüş farkı: önceliği Orta; uçuş yeniden yüklenince blok siliniyor (`:329`), risk yalnız aynı kayıt içinde yazılmamış blok gelirse. Ayırt edici test G5’te; canlı kayıtta böyle blok hiç gelmiyorsa pratik risk düşer |
| Sesli komut başka cümlenin puanını alabiliyor | **Kısmen doğrulandı** | Ortak `LastConfidence` kodda kesin. Görüş farkı: yanlış kabul için ikinci sonucun, arayüz ilkini işlemeden gelmesi gerekiyor; sıklığı ölçülmedi → Orta. Ayırt edici test: arayüz kuyruğunu bekletip iki sonuç ver |
| Mikrofon kesintisi sonrası toparlanma | **Doğrulandı (kod)** | `RecordingStopped` işlenmiyor; gramer kurulmadan saklanıyor (`Input.cs:94–96,111–122`) → G6 |
| Fenix L:Var varlığı dönüşmüş değerden | **Doğrulandı** | Deneme D. Not: güvenilmemiş eşleme maddeyi kendiliğinden kapatamaz; pakette beklenen pratik etki yanlış uyarı/bilinmezlik |
| Güven anahtarı `map`/`momentary` içermiyor | **Doğrulandı** | Deneme E. `momentary` değeri anlamı değil okuma biçimini değiştirir; yine de anahtara girmeli |
| 180° boylam | **Doğrulandı (kod + hesap)** | Etki yalnız o bölgede → Orta |
| `any` dalında eski örnek zamanı | **Doğrulandı (kod)**; Codex’in senaryosu yeniden koşulmadı | `Verification.cs:80–81` |
| Döngüsel `AfterChecklist` | **Doğrulandı (kod)** | Yalnız hedef varlığı denetleniyor |
| Açık JSON null | **Doğrulandı (kod)**; açılış çökmesi çalıştırılmadı | `Settings.cs:98–106` yalnız IO/Json/erişim hatası yakalıyor |
| `--msfs-startup` bilinmeyen değer | **Doğrulandı (kod)**; bilerek çalıştırılmadı | `App.xaml.cs:28–33` |
| Duraklatmada elle onay | **Doğrulandı (kod), karar K2** | `Confirm` duraklamaya bakmıyor (`Engine.cs:279`) |
| X-Plane kimlik sorgu yükü | **Açık** | Ölçüm yapılmadı; kod iddiasını ayrıca incelemedim |
| Ayarlarda etkin DLL gösterimi | **Açık** | Bu turda incelemedim |
| Paket iFly düzeltmesini içermiyor | **Doğrulandı** | Profil özeti farkı → G9 |
| Belge sürüklenmesi | **Açık** | README’de bu turda bütün iddiaları denetlemedim |
| Y1 (yeni): eski sürüm yeni ayar alanlarını siliyor | **Kısmen doğrulandı** | Alanların yokluğu gözlendi; nedenin 0.4.3 kaydı olduğu koddan çıkarım. MSFS hâlâ 0.4.3’ü açıyor → G8, K5 |
| Y2 (yeni): iFly deneme pilotu yaklaşmada yavaşlayamıyor | **Doğrulandı (canlı)** | Uygulama değil, `SolKoltuk\ucaklar\iFly737`; L1’in ön koşulu |

Önceki kararlara etkisi: 0.4.4’teki Tandır düzeni, G3 kapanmadan Tandır’a “istediği gibi” diye verilmemeli. Normal
düzen bu hatadan etkilenmiyor.

### E. Eren’in vereceği kararlar
- **K1 (G3):** Tandır düzeninde Line up anı gelmiş, Taxi’nin koşulu oluşmamışsa: (a) Line up tek başına gelir, Taxi
  beklemede kalır ve kalkışta düşer: yanlış zamanda okuma olmaz, Taxi atlanabilir; (b) Taxi yalnız “hazır” diye
  bildirilir, Line up sırasını bekler: sıra korunur, pilot dokunmazsa Line up kendiliğinden gelmez; (c) bugünkü gibi
  ikisi birden: Tandır’ın T.O CONFIG isteği boşa çıkar. Önerim (a) ve ekranda “Taxi okunmadı” uyarısı.
- **K2:** Canlı sim duraklatılmışken elle onay kabul edilsin mi? Engellemek yanlış ilerlemeyi önler; serbest bırakmak
  bugünkü esnekliği korur. Önerim: yalnız canlı bağlantı duraklatılmışsa reddet, sim yokken elle kullanım aynen.
- **K3 (G2):** Yalnız oku’da sim bağlantısı kopunca: dondur (öneri) ya da elle başlatılan listede devam et.
- **K4:** Adla liste değiştirme, akış cümleleri gibi daha yüksek güven istesin mi? Yanlış geçiş azalır, tekrar artar.
- **K5:** 0.4.5 ne zaman ve MSFS ile hangi sürüm açılsın? iFly kanıtını beklemek ya da “canlıda kısmi” notuyla çıkarmak.
- Daha önce açık kalanlar aynen: tek cevaplı maddede “checked”, Fenix radar/windshear, karttan başlatma.

### F. Eren’in kararları (29.11.2026 akşamı)
E bölümündeki K1–K3 karara bağlandı. K1: Taxi yalnız “hazır” bildirilir, Line up sırasını bekler (Claude’un önerisi değil). K2: canlı bağlantı duraklatılmışken elle onay reddedilir. K3: kopmada liste donar. Ayrıca Codex’e sim ve kokpit kullanma izni verildi (ACARS, hesap, mağaza, ayar işleri hariç). K4 ve K5 sorulmadı. Üç günlük sıralı görev listesi: `docs\CODEX_GOREV_SIRASI.md`.

Ek kararlar (29.11.2026): “checked” aynen kalır; Fenix windshear’da radar ve PWS birlikte okunur; karta “Başlat” düğmesi ve uzun eş ses cevapları eklenir; `a32x-fslabs` profili FSLabs ölçümünden sonra yapılır; FSLabs flap karşılaştırmasına ölçüm karar verir. Görevler (G13–G15, L5, F1, P4) görev sırası dosyasındadır.

## 30 Kasım 2026 · 0.4.5 yerel deneme paketi

G10–G15 tamamlandı. Etkin ve sonraki SimConnect DLL seçimi ayrı görünüyor, sahte X-Plane API'sinde isteğe bağlı eksik DataRef ayrı aranıyor, yerel uçuş günlüğüne teşhis satırları eklendi. Uzun eş ses cevapları, Fenix radar/PWS ve etkin uçak için karttan Başlat hazır. 153 Release testi geçti. NuGet güvenlik denetimi çevrimdışı olduğundan NU1900 bildirdi.

0.4.5 arşivi `release/CheckerenList-0.4.5.rar`. SHA-256 `0E7B2FB1BA7D99D5B4AA3FD82F319E669EDAA3636E01A15A555029F21F862C47`. RAR bütünlük testi, arşivdeki 12 profil ve örneğin kaynakla eşleşmesi, Normal ve Tandır ayarlarıyla yalıtılmış açılış doğrulandı. 0.4.4'ün canlı kanıtları önceki sürümlere ait.

iFly pilotundaki flap 10 eşlemesi çalışma kopyasında düzeltildi. SolKoltuk ana kaynak yolu dışarıda kaldı. Eski pilot kaydı yaklaşma ve pas geçme gösteriyor, parkla bitmiyor. MSFS 2024 penceresine erişilemedi ve yeni canlı ölçüm alınmadı. Sonraki iş iFly parktan parka doğrulaması. Ardından iniBuilds V2, FlyByWire, Fenix ve FSLabs canlı sırası geliyor. FSLabs profili ölçüm bekliyor. Gerçek mikrofon, joystick, FPS/VRAM, MSFS 2020 ve X-Plane hâlâ açık. Bu turda Astra incelemesi alınmadı.

Ayrıntılar [ilerleme kaydında](CODEX_ILERLEME.md), [uyumluluk tablosunda](UYUMLULUK.md) ve [iFly föyünde](simtest/2_IFLY_737MAX.md).

---

## 1 Aralık 2026 · 0.4.6 → 0.5.0 → 0.5.1 → 0.5.2 → 0.6.0 → 0.6.1 → 0.6.2 → 0.6.3 → 0.6.4 → 0.6.5 Ortak Devir ve Son Durum Raporu (GPT / Codex ve Claude için)

Bu bölüm `0.4.5` sonrasında tamamlanan tüm çekirdek özellikleri, paketleri, kapsam düzeltmelerini ve MSFS 2024 canlı doğrulamalarını tek yerde özetler; devralacak herhangi bir model (`GPT/Codex`, `Claude` veya `Gemini`) buradan doğrudan devam edebilir.

### 1. Biten Özellikler ve Paket Zinciri (`0.4.6` → `0.6.5`)

| Sürüm | Kapsam | Test / Paket Kanıtı |
|---|---|---|
| **`0.4.6`** | Kullanıcıya özel checklist zamanlama profilleri (`CustomTiming.cs`, `MainWindow.Timing.cs`: otomatik / hazır bildirimi / elle / sesli komut, koşul birleştirme, replay önizleme), çoklu monitörde **Bildirim ekranı** seçimi, tümü atlanan listenin `Line up` ön koşulunu açmaması ve yüklü Vosk sözlüğüne (`FindWord`) göre gramer süzme. | `176/176` Release testi; `release/CheckerenList-0.4.6.rar` (`64E44789C2E940A03BA85A1BC07F4B99C6747521C0640376C8456934E4CF7E9B`). |
| **`0.5.0`** | **1) Pasif Telsiz PTT susturma** (klavye + joystick: aktif checklisti sessizce `Bekle`'ye alır, otomatik okuma/anonsu bekletir, mandal bırakıldığında ATC cevabının üstüne konuşmamak için pilot devam komutu bekler). **2) 128 düğmeli kumanda** (`Windows.Gaming.Input.RawGameController`: 33–128 düğmeler pasif okunur, ilk 32 düğmede WinMM sırası korunur). **3) Geniş Vosk modeli (`vosk-model-en-us-0.22-lgraph`, 128 MB)** varsayılan paket modeli yapıldı (`config`, `detent`, `rto`, `chocks` sözlükte; Eren'in gerçek WAV kayıtlarıyla doğru cevap `132/143 → 139/143`, ters cevap kabulü `0/397`, `200/200` WAV tam — `a_up.wav` eklendi, `a_nav.wav` yenilendi). **4) iFly 737 MAX ayrımı** (`AircraftProfile.ItemOverrides`: `pmdg-737` NG cevapları korunurken `ifly-737max` üzerinde `Landing gear -> Up` ve `Engine start switches -> Continuous / Off` ayrıldı). **5) Yeni bacak (`Turnaround`)** düğmesi/menüsü/kısayolu ve isteğe bağlı **Tek motor taksi** (`SingleEngineTaxi`, varsayılan `false`). | `184/184` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.5.0.rar` (`D46D7E8BD5CFF327F115455B6A34B00EA7F3251768D24374675C7CA8EB3192DD`). |
| **`0.5.1`** | **`iniBuilds A320neo V2` (`a32x-inibuilds` v1.1) ve `FlyByWire A32NX` (`a32x-flybywire` v1.1) tam sinyal güncellemesi:** Resmi `panelstates` (`cold_and_dark.ini` ↔ `ready_for_takeoff.ini`), FBW kaynak dosyaları (`aircraft_preset_procedures.xml`, `index.js`, `sd.js`), `FSUIPC7\events.txt` ve canlı MSFS 2024 `SimKayit` ölçümüyle 24 kokpit sinyali (`Seat belts`, `ADIRS 1–3`, `Batarya 1–2`, `Beacon`, `Strobe`, `Landing L/R`, `Nose/Wing light`, `APU bleed`, `Pack 1–2`, `Emer exit`, `Engine mode`, `Radar/PWS`, `TCAS`, `Autobrake`, `Park freni`, `T.O CONFIG`, `Baro STD`) bağlandı. `tools/SimKayit` uçak değişiminde sinyal önbelleğini yenileyecek şekilde geliştirildi. | `184/184` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.5.1.rar` (`198,18 MB`, SHA-256 `0BC1B21EBB197BB613EDFA328AFA573571C412C07D92F17666A33E93F8CCE770`). |
| **`0.5.2`** | **Varsayılan Kokpit Kulaklık / İnterkom Ses İşlemcisi (`IntercomAudio.cs`):** Ham WAV kayıtlarını değiştirmeden gerçek zamanlı havacılık kulaklığı DSP hattından (`270 Hz–4 kHz` biquad kaskadı, yumuşak mikrofon doygunluğu ve `5/10 ms` VOX açılış/kapanış kliği) geçiren **Kokpit interkom (Bose / modern kulaklık)** modu varsayılan yapıldı (`Doğal ses` ve `Klasik dar bant` seçenekleriyle). `Sesi dene` düğmesi soru+cevabı anlık kesmeyle çalacak şekilde güncellendi; Eren tarafından canlı dinlenip onaylandı. | `186/186` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.5.2.rar` (`198,18 MB`, SHA-256 `582F66C672002B4255DCC6E863211CA844E7EA69DAF6F0E0782287198749B518`). |
| **`0.6.0`** | **1) Otomatik ATC Ses Dinleme (`AtcMonitor.cs`, `AtcAudioService.cs`):** `PilotPing` VATSIM/IVAO süreç listesi + AI ATC istemcilerinde WASAPI ses tepe algılamasıyla otomatik `Bekle` ve 2,2 sn sessizlik sonrası otomatik `Devam`. **2) `FSLabs A321neo` (`a32x-fslabs.json`)** ortak rapor kurallarıyla eklendi (+ taslak geniş gövde profilleri denendi, `0.6.1`'de gizlendi). **3) Telefon/Tablet QR Sunucusu (`QrCode.cs`, `KneeboardServer.cs`):** yönetici izinsiz `TcpListener` sunucusu + çevrimdışı ISO 18004 QR kod + `?k=` anahtarı. **4) Şifresiz SimBrief OFP (`SimBrief.cs`):** blok yakıt / kalkış flapı / `V1-VR-V2` / `TA-TL` kokpit karşılaştırması. **5) PMDG `Options.ini` Kontrolcüsü (`PmdgOptionsCheck.cs`):** salt-okunur `[SDK] EnableDataBroadcast=1` denetimi. | `192/192` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.6.0.rar` (`198,22 MB`, SHA-256 `F3893FA73D2AE74AA3A01AB3A51D70C4E5AA00DEF964DC22139F06546C330196`). |
| **`0.6.1`** | **1) `PilotPing` Uçuş Kayıtları & `/100` İniş ve Checklist Karnesi (`MsfsSource.Landing.cs`, `LandingReport.cs`, `FlightJournal.cs`, `MainWindow.Logbook.cs`):** SimConnect yüksek hızlı yaklaşma/teker koyma paketi + Facility pist geometrisi, 7 bileşenli `/100` TouchdownFX iniş puanı (`VS 30`, `G 15`, `TDZ 15`, `Centerline 10`, `Alignment 10`, `Bank 10`, `Pitch 10` + rüzgâr bonusu + güvenlik çarpanı), son yaklaşma palye grafiği (`ft AGL` / `kt IAS`), GPS rota izi, `ChecklistsDone/Total` + `VerifiedItems` + `Mismatches` karnesi, teker koyma sonrası `LandingBanner`, CSV dışa aktarma ve `PilotPing` `flights-v1/*.flight` kayıtlarını tek tıkla salt-okunur içe aktarma. **2) Kapsam düzeltmesi:** Henüz Eren'den onaylı checklisti gelmeyen `pmdg-777`, `b777`, `inibuilds-a350`, `fbw-a380x` taslakları `docs/taslak-profiller/` altına gizlendi; pakette yalnız onaylı **A320** ve **737** checklistleri (`9` aktif profil) bırakıldı. | `194/194` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.6.1.rar` (`198,26 MB`, SHA-256 `958ECBBDC60E29C71D67C8CF218B503EE7FB6CBBE9EDC5D3C91A3198E4FD1292`). |
| **`0.6.2`** | **`📱 Mobil Checklist` adlandırması & tam sohbet devir raporu:** Telefon/tablet karekod özelliği üst çubukta, QR penceresinde, Ayarlar sekmesinde ve mobil web arayüzünde **`📱 Mobil Checklist`** olarak güncellendi (`settings.json` geriye dönük uyumluluğu korundu); `yayinla.ps1` yalnız hedef klasördeki `.exe` açıksa duracak şekilde iyileştirildi ve tüm sohbet/beyin fırtınası devir raporu yazıldı. | `194/194` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.6.2.rar` (`198,26 MB`, SHA-256 `E2135420F03C557B5DA6C315517F261BF0E113856377692E4D1614293405BB2F`). |
| **`0.6.3`** | **SimBrief 10 dk otomatik yenileme, sıfırdan ID girişi ve Pilot ID gizliliği:** Açılışta, yeni sim uçuşunda, `Yeni bacak` başlatıldığında ve **her 10 dakikada bir** sessiz arka plan OFP yenilemesi (`SimBriefClient.ShouldAutoRefresh`); `PilotPing`'i olmayanlar için ana ekranda kapatılabilir `Pilot ID gir` şeridi/penceresi + `Enter` ile kayıt; yayın/ekran görüntüsü gizliliği için varsayılan `••••••` maskeli `HideSimBriefId` (`Göster / Gizle`) ve hata/log sızıntı koruması. | `195/195` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.6.3.rar` (`198,26 MB`, SHA-256 `959E7AE95918F7E18D593F056D8DA03028C2311710D0A84101BA4BBD3E60111C`). |
| **`0.6.4`** | **3 Kanıtlı Otomatik Yeni Bacak (`AutoTurnaround.cs`):** İniş ve parktan sonra (`Arrived == true`), açık `Parking` / `Shutdown` listesini yarıda kesmeden ve gün sonu `Securing` / `Secure` kapanışında yanlış tetiklemeden **1) Yakıt ikmali (`+300 kg`)**, **2) Yeni SimBrief OFP (`Origin == varış meydanı`)** veya **3) Kemer/Beacon `OFF → ON` / `Pushback`** sinyallerinden ilkiyle 2. bacağı kendiliğinden kurar (`preserveSeenOff` ile `Before start` geçiş kenarını korur). | `196/196` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.6.4.rar` (`198,26 MB`, SHA-256 `16D1AE1931F8AF097FDD52D42FB859166DFD6925566764FDBD5E371D1D2C29AB`). |
| **`0.6.5`** | **PMDG 777 + iniBuilds A350 Profilleri, Akıllı Elektronik Checklist (`ECL` / `C/L MENU`) Sesli Takibi ve 22 Yeni Eren Ses Kaydı (`222/222` WAV):** Resmi `B777_Checklist.xml` + `PMDG_777X_SDK.h` (`EFIS_Display == 7`, `ECL_ChecklistComplete[0..9]`) ve kurulu `inibuilds-A350.wasm` v1.2.8 (`FMC_CHECKLIST_PAGE` Airbus 2021 SOP MFD `C/L MENU` + `L:INI_*`) sinyalleriyle **PMDG 777** ve **iniBuilds A350** aktif profillere (`11` profil) eklendi; uçak içi elektronik checklist kapalı/yanlış sayfada/eksik kaldığında akıllı sesli hatırlatma ve Eren'in stüdyo kaydından kesilen **22 yeni WAV** ile **222/222 tam ses kapsaması** sağlandı. | `197/197` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.6.5.rar` (`200,12 MB`, SHA-256 `9DFC6C49E3BC73E4CCE2B37790A80B28D40ED55E6EDBED7C99BB6AE77570A961`). |
| **`0.6.6`** | **PMDG Tek Tıkla `"Otomatik Aç"`, 777 `Preflight` Zamanlaması ve A350 `INI_FMC_PAGE == 89` Canlı Ekran Düzeltmesi:** Eren'in canlı MSFS 2024 kokpit testinden (`kayit_2026-12-01_205301.csv`) çıkan 3 bulgu kapatıldı: **1)** PMDG `Options.ini` sarı bandına ve Ayarlar'a `.bak` yedekli tek tık **`Otomatik Aç`** düğmesi eklendi + canlı PMDG verisi akarken veya kaldırılmış eski WASM klasörü kalıntısı (`pmdg-aircraft-77w-2024`) varken yanlış uyarı susturuldu; **2)** PMDG 777 `Preflight` tetikleyicisi `Seat Belts` + (`CHKL` açık veya `Autobrake RTO`) koşuluna alınarak overhead ortasında erken girmesi önlendi; **3)** iniBuilds A350 `C/L MENU` açık/kapalı tespiti canlı kayıtta yakalanan gerçek MFD sayfa değişkenine (`L:INI_FMC_PAGE1 == 89` / `L:INI_FMC_PAGE2 == 89`, `MapDefault = 0`) bağlandı. | `198/198` Release testi (`0` uyarı, `0` hata); `release/CheckerenList-0.6.6.rar` (`200,09 MB`, SHA-256 `9484ECFD7B880ED67D3A62B22685B68DA49605992B61572ED5ADAB9BDE93D1F0`). |
| **`0.6.7` (Güncel)** | **Kişisel Ses Profilleri + Uygulama İçi Stüdyo Kaydedici (`VoiceStudio.cs`) ve `iniBuilds A330` / `Headwind A330-900neo` Profilleri (`13` Aktif Profil):** **1)** Standart Airbus A320/A330 `a32x.json` checklistiyle `profiles/a330-inibuilds.json` (`microsoft-a330` / THY boyamaları dahil, `L:INI_*`) ve `profiles/a330-headwind.json` (`Headwind_A330neo`, `L:A32NX_*`) eklendi. **2)** `Ses kayıtları` sekmesi ve `Ayarlar` altına varsayılan `Eren Çevik` seslerine dokunmayan çoklu **Ses Profili** yönetimi (`+ Yeni profil`, `ZIP dışa/içe aktar`, `Profili sil`, eksik cümlelerde Eren veya Windows sesi seçimi) ve `48 kHz` otomatik sessizlik kırpmalı / seviye dengelemeli **`🎙 Stüdyo kaydı` + satır içi `● Kaydet`** eklendi. | `200/200` Release testi (`0` uyarı, `0` hata); **`release/CheckerenList-0.6.7.rar`** (`200,11 MB`, SHA-256 **`3E743CDAAB833A25BD8D01AD30BE2AF75C05B2DC320B8B9C1BD9FC3E37F53891`**, `WinRAR All OK`, `17/17` JSON özeti eşleşti, `222/222` WAV). |

### 2. MSFS 2024 Canlı Simülatör Kanıtları

1. **`L0 + L1` — `iFly 737 MAX 8` (`TC-LCD`, LTFJ `208A → 06L kalkış → Marmara turu → 06R pas geçme ve iniş → tam kapanış`) — TAMAMLANDI (`12/12` liste):**
   - Yerde Cold & Dark'tan `Preflight`, `Before start`, `Before taxi`, GSX geri itme (`Parked → Pushback → Parked`) ve takside `Before takeoff`; `06L` pist başı oturumunda `RunwayStart` bastırması; uçuşta `After takeoff` (MAX `Up` guard ve `Engine start switches`), `7.200 ft` düz uçuştan alçalmada `Descent` ve sırasını bekleyen `Approach`, son yaklaşmada `Landing` (MAX `Continuous` + `std.gearExtended = 1`), ilk kısa son yaklaşmada canlı **`GoAround` (`Approach → Climb`)** ve ikinci turda `rearmOnGoAround` ile yeniden okunan `Approach` + `Landing`, `06R` merkez hattına iniş (`-664 ft/dk`, `G 0,94`, merkezden `10 m`), 60 sn sonra `After landing`, APU devredeyken motor kesmede `AfterLanding → Parked (NewLeg)` ile `Shutdown` (`13/13`), iki IRS `OFF` (`0/0`) yapıldığında `Secure` ve ardından `Electrical power down` eksiksiz kaydedildi (`43/43` uçuş/varış/kapanış maddesinde **`Mismatch = 0`**).
   - Kanıt: [2_IFLY_737MAX.md](simtest/2_IFLY_737MAX.md), `docs/kanit/0.5/canli-ifly-ucus/`, `docs/simtest/kayitlar/kayit_2026-11-30_223857.csv`, `docs/simtest/kayitlar/ifly_224038.csv`.
2. **`L2 + L3` (Yerde Sinyal + Otomatik Tetik Doğrulaması) — `iniBuilds A320neo V2` ve `FlyByWire A32NX` — CANLI DOĞRULANDI:**
   - Eren'in canlı kokpit testinde her iki uçakta `0` reddedilen profil sinyali, sim içinde uçak değiştirildiğinde yeniden başlatmadan otomatik profil geçişi (`a32x-inibuilds → a32x-flybywire`), Batarya 1–2, ADIRS 1–3 (`NAV`), Kemer (`OFF/AUTO/ON`), Emergency exit (`OFF/ARM`), Sol altimetre `STD/QNH` okumaları ve 180 sn sonunda otomatik `Cockpit preparation` tetiklemesi (`5/5` madde `Mismatch = 0`) doğrulandı.
   - Kanıt: [4_INIBUILDS_FLYBYWIRE_A320.md](simtest/4_INIBUILDS_FLYBYWIRE_A320.md), `docs/kanit/0.5/eren-canli-ucus/`, `docs/simtest/kayitlar/kayit_2026-12-01_001306.csv`.
3. **Yerde Canlı Sinyal + Elektronik Checklist (`ECL` / `C/L MENU`) Doğrulaması — `PMDG 777-300ER` ve `iniBuilds A350-900` — CANLI DOĞRULANDI:**
   - **PMDG 777 (`pmdg-aircraft-77w`):** `PMDG_777X_Data` üzerinden `b777.battery`, `b777.adiru`, `b777.emerLights`, `b777.windowHeat1..4`, `b777.seatBelts`, `b777.parkBrake`, `b777.beacon`, `DSP_CHKL_Sw`, `EFIS_Display[3] == 7` (`b777.eclOpen = 1`), `ECL_ChecklistComplete[0] = 1` (`Preflight` yeşil) ve `ECL_ChecklistComplete[1] = 1` (`Before start` yeşil) eksiksiz doğrulandı.
   - **iniBuilds A350 (`inibuilds-aircraft-a350` v1.2.8):** Batarya 1–2 / Emer 1–2, ADIRS 1–3, Crew Oxygen, Seat Belts, Emer Exit, Beacon ve MFD `C/L MENU` gerçek sayfa kodu (`L:INI_FMC_PAGE1 == 89` / `L:INI_FMC_PAGE2 == 89`) canlı doğrulandı ve `0.6.6+` içine işlendi.
   - Kanıt: `docs/simtest/kayitlar/kayit_2026-12-01_205301.csv`.

### 3. Açık Kalan Görevler ve Eren'den Gerekenler

- **Simülatörde Kalan Teknik Görevler:**
  1. **`L5` — `FSLabs A321neo` ham değişken ölçümü:** Ortak rapor tetik kurallarıyla güvenli `profiles/a32x-fslabs.json` profili oluşturuldu ve paketlendi; MSFS 2024'te FSLabs yüklenip park freni, her flap kademesi, ışıklar ve `T.O CONFIG` için özel `L:` değişkenleri canlı ölçülürse otomatik anahtar doğrulamaları da profile eklenebilir.
  2. **`L4` — `Fenix A320` güncel paketle kesintisiz uçuş:** Tandır sırası (`K1`), sağ üst köşe bildirimi, `T.O CONFIG`, `baro STD`, `PWS`, canlı `/100` İniş Karnesi ve otomatik Turnaround'un tek uçuşta doğrulanması.
  3. **`L2 / L3` Tam Uçuş Bacağı:** `iniBuilds A320neo V2` ve `FlyByWire A32NX` profillerinin 24 sinyali ve yer tetiği doğrulandı; tam parktan parka uçuş kaydı isteğe bağlı olarak tamamlanabilir.
- **Eren'in Donanımıyla / Diğer Simülatörlerle Doğrulanacaklar:**
  - Gerçek kulaklık mikrofonuyla uçuş gürültüsünde PTT konuşma, ATC istemcisi konuşurken otomatik `Bekle → Devam`, telefondan `📱 Mobil Checklist` ve (varsa 32+ düğmeli kumandada) fiziksel **Telsiz PTT** mandalıyla sessiz `Bekle` davranışı.
  - MSFS 2020 canlı bağlantı/uçuş ve X-Plane 12 (`ToLiss A321`, Steam normal açılış sonrası `probe xplane`).
  - PilotPing / Guardian / OBS / ATC istemcisiyle eşzamanlı FPS ve VRAM gözlemi.
- **İnceleme ve Bütünlük Durumu:**
  - `0.4.6`–`0.6.4` adımlarında harici Astra incelemesi alınmadı (`CODEX_GOREV_SIRASI.md` Kural 6 uyarınca açıkça not edildi; kendi iç kod ve regresyon çapraz kontrolleri yapıldı).
  - Git kurulmadı (`.git` yok); her adım öncesi yedekler `docs/yedek/` altında tutuldu.
  - Gerçek MSFS `EXE.xml` (`SHA-256: DC8A3BBCB89F962335766877450387DC2903953D93CB119EE44B1181A54B0EF9`), `%LOCALAPPDATA%\CheckerenList` ve `PilotPing` dosyalarına ajan tarafından dokunulmadı.
  - **Son geçerli dağıtım paketi:** `release/CheckerenList-0.6.7.rar` (`SHA-256: 3E743CDAAB833A25BD8D01AD30BE2AF75C05B2DC320B8B9C1BD9FC3E37F53891`, `200/200` test, `13` aktif uçak profili, `222/222` Eren WAV kaydı, Kişisel Ses Profilleri + Uygulama İçi Stüdyo Kaydedici + iniBuilds/Headwind A330 + PMDG tek tık `Otomatik Aç` + PMDG 777 & iniBuilds A350 canlı MSFS 2024 doğrulamaları + akıllı Elektronik Checklist takibi + otomatik yeni bacak algılama + 10 dk SimBrief otomatik yenileme + `📱 Mobil Checklist` + `PilotPing` Uçuş Kayıtları & İniş/Checklist Karnesi).
  - **Tam sohbet, ürün kararları ve 12 maddelik beyin fırtınası devir raporu (diğer yapay zekâlar için):** [ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md](ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md).

