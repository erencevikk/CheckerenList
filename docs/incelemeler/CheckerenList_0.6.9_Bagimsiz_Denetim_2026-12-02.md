# CheckerenList 0.6.9 bağımsız ürün denetimi

**2 Aralık 2026 · Ağırlıklı ürün puanı 69,6/100 · Kapalı beta önerilir**

CheckerenList’in asıl ürünü, uçuş evresini izleyen, checklisti sesli okuyan ve doğrulama kaynağını ayırabilen yerel yardımcı pilottur. MSFS 2024 kullanıcıları için somut bir değer sunuyor. Herkese açık sürüm için iki temel engel var. Mevcut paket bazı üçüncü taraf checklist içeriklerini taşıyor ve proje belgeleri paylaşım sınırı koyuyor. Ayrıca uygulama eski bir uçuş planından yeni bacak başlatabiliyor ve mobil ekran bağlantısını kaybettiği hâlde canlı durum gösterebiliyor.

## 1. İncelenen sürüm, geçmiş ve kanıt düzeyi

Denetim 0.6.9 kaynaklarını ve RAR paketini kapsar. Sonradan istenen değişiklikler 0.6.10 yerel sürümüne aittir ve bu puana dahil değildir. Denetimde 57 ürün C# dosyasının envanteri çıkarıldı (15.962 satır). Çekirdek, simülatör bağdaştırıcıları, mobil panel, ses, ayarlar, uçuş kaydı, dağıtım, testler ve son eklenen özellikler risk bazlı incelendi. Tüm dosyalarda satır satır tam kapsama ölçülmedi.

| Dönem | Yapılan iş ve kanıt |
|---|---|
| Prototip ve Claude | SimConnect ve X-Plane bağdaştırıcıları, faz ve teklif kuyruğu, profil/telemetri ayrımı, tazelik ve güven kuralları, pas geçme, yeniden açılış, Tandır ve mini görünüm. İlk hedef, pilotu kokpitten koparmadan normal checklist yürütmekti. [Ortak devir kaydı](../CheckerenList_Ortak_Durum_Raporu.md) |
| Son Gemini ve Antigravity dönemi | 0.5–0.6.2 arasında geniş Vosk modeli, interkom, ATC dinleme, mobil panel ve PilotPing uçuş karnesi. 0.6.3–0.6.7 arasında SimBrief, otomatik yeni bacak, 777 ECL, A350 MFD, PMDG INI, iniBuilds/Headwind A330 ve kayıt stüdyosu. Bunlar oturum özetindeki ekip atıflarıdır. [Antigravity devir raporu](../ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md) |
| 0.6.8 ve 0.6.9 | Fiziksel ekran kimliğine göre bildirim ve mini panel, .NET 10, ZIP ve LAN davranışı, kayıt hatası geri bildirimi, ardından resmi SDK ile bayt düzeyinde eş x64 SimConnect. Paket kontrolü bütün dosyaların özetini içeriyor. [Uyumluluk matrisi](../UYUMLULUK.md) |
| GitHub | Denetimin başında çalışma alanında Git yoktu. Sonraki kontrolde ilk commit 4f0a308, yerel ve uzak HEAD f128cb8 olarak bulundu. Depo özeldi. 0.6.9 GitHub Release bulunmadı. README, program PDF’leri, GPL metni, değerlendirmeler ve asistan kuralları yüklenmiş. Erken geliştirme geçmişi yedekler ve devir belgelerinden izleniyor. [GitHub depo sayfası](https://github.com/erencevikk/CheckerenList) |

**Doğrudan kanıt.** 0.6.9 paketini proje dışındaki geçici klasöre çıkardım. Uygulama paketli SimConnect’i yükledi ve sıfır çıkış koduyla kapandı. 749 manifest kaydı ve RAR özeti sürüm doğrulamasında eşleşti. Paketle ilişkili 203 test geçti. WPF ana ekran, ayar, ses kayıtları, iniş raporu ve bildirim kartı görüntülendi. Dışarıdan hazırlanan test programı, paketli DLL’ler ile 18.423 sanal telemetri örneği işledi. Mobil sayfanın gerçek JavaScript’i taklit HTTP yanıtlarıyla çalıştırıldı.

**Önceki canlı kanıt.** MSFS 2024’te iFly için eski sürümde tam liste zinciri, PMDG 737 için farklı yer/uçuş oturumları, Fenix ve A320 eklentileri için ayrı faz/sinyal kayıtları var. 777 ve A350 pnellerinde 0.6.6 yer testleri var. iniBuilds A330-300P2F, 0.6.8’de park hâlinde otomatik tanındı ve sinyal verdi. Headwind tam uçuşu, ToLiss canlı doğrulaması ve güncel MSFS 2020 oturumu açık. Tester’ın 737 görüntüleri seyrin öncesine kadar kendi kendine liste geçişini anlatıyor. Uçak varyantı, paket sürümü ve iniş sonrası sonucu henüz teyit edilmedi. [Canlı kanıt matrisi](../UYUMLULUK.md) · [A330 telemetri kaydı](../simtest/kayitlar/kayit_2026-12-02_142141.csv)

**İkinci görüş.** Yerel Antigravity değerlendirmesiyle ürün odağı, test kapsamı ve yayın hazırlığı konusunda aynı sonuca vardım. Oradaki genel “ikinci sesli onay geçer” ifadesinin kapsamı dar. Güncel motor güvenilir bir çelişkiyi sesle geçirmiyor. Tester’ın örneği güvenilirliği doğrulanmamış okuma ile uyumlu, kesin ayrım için sinyal geçmişi gerekir. Hazır Gemini CLI yeni görüş üretemedi. Ortamda API kimliği bulunmadı. Tarihsel Gemini/Claude özetleri kaynak olarak kullanıldı. [Antigravity değerlendirmesi](CheckerenList_0.6.9_Antigravity_Degerlendirmesi.md) · [Onay motoru](../../src/CheckerenList.Core/Engine.cs#L405)

## 2. Teknik bulgular

| Öncelik | Kanıt ve sonuç | Düzeltme |
|---|---|---|
| P0 · Açık dağıtım | Paket notu havayolu belgelerinden alınan içeriğin paylaşımını sınırlıyor. GPL metni bu içerik veya SDK ikilisi için izin kaydı sağlamıyor. EXE imzasız. | Genel yayın için orijinal/izinli örnek set, içerik envanteri, SDK DLL için uygulanabilir dağıtım izninin yazılı teyidi veya kurulu kopyayı kullanan dağıtım yolu. İmzalı EXE ve temiz makine testi. [Paket notu](../../tools/paket/BENI%20OKU.txt) · [MSFS 2024 SDK EULA](https://docs.flightsimulator.com/msfs2024/retail/introduction/sdk-eula/) |
| P1 · Eski OFP yeni bacak başlattı | Mevcut plan baz alındıktan sonra, varış meydanından kalkan dört günlük planı verdim. Gözlenen sonuç SimBriefNewLeg, beklenen sonuç None. İkinci dal yeni üretim zamanı veya farklı varış şartı aramıyor. | OFP kimliğini uçuş bacağı ve hesapla ilişkilendir. Eski veya tarihi bilinmeyen planı teklif olarak göster. Otomatik geçiş için taze zaman ve doğrulanmış kalkış meydanı iste. [AutoTurnaroundDetector.Observe](../../src/CheckerenList.Core/AutoTurnaround.cs#L111) |
| P1 · Telemetri boşluğu süreye sayılıyor | Yakıt eşiği bir örnekte aşıldı, 14 saniye bağlantı kesildi, dönen ilk örnekte Refueling üretildi. Kesinti boyunca artışın devam ettiği ölçülmedi. Yakıt ve hazırlık kenarları için kesintisiz örnek sözleşmesi gerekli. | Kullanılamaz, duraklatılmış veya oturum değiştirmiş örnekte süre tutucularını bırak. Bağlantı sonrası önce yeni baz ve taze örnek zinciri iste. [Yakıt gözlemi](../../src/CheckerenList.Core/AutoTurnaround.cs#L85) |
| P1 · Mobil canlı ekran bayat kalabiliyor | Taklit ağ kesintisinde ve geçersiz eşleştirmede eski “CANLI” ve yeşil durum değişmedi. Eski HTTP cevabı son geldiğinde gösterilen evre İniş’ten Yaklaşma’ya döndü. | Tek uçuşta tek istek, sıra numarası ve son taze güncelleme. Cevap yoksa bağlantı etiketini değiştir ve eski madde için düğmeleri kilitle. QR süresi dolunca yeniden eşleme göster. [Mobil istemci](../../src/CheckerenList.App/KneeboardServer.cs#L403) |
| P1 · ECL iddiası veriyi aşıyor | PMDG 777, CHKL açık ve önceki liste tamamlanmamışken aktif sayfanın hangisi bilinmeden “Select the active page” üretti. A350 eşlemesi menü açık/kapalı bilgisi taşıyor. Menü bir kere görünmüşse tekil tiklerin durumu okunmuyor. | Görünürlük, aktif sayfa ve tamamlanma ayrı yetenekler. Güvenilir sinyal yoksa sonuç “bilinmiyor” ve hatırlatma koşullu olmalı. [Motor](../../src/CheckerenList.Core/Engine.cs#L199) · [A350 profili](../../profiles/inibuilds-a350.json#L217) |
| P1 · SimBrief açıklaması ve eski cevap riski | V1/VR/V2, flap ve TA/TL ekranda OFP referansı. Kod yakıtı kokpit yakıtıyla karşılaştırıyor, ilgili diğer değerler için eşdeğer bir karşılaştırma yapmıyor. İstek beklerken Pilot ID değişirse eski isteğin sonucu koşulsuz plan olarak yazılıyor. Zaman aşımı doğrudan iptal dalına düşebiliyor. | Hangi alanın karşılaştırıldığı açıkça etiketlensin. Hesap değişiminde isteği iptal et. En yeni istek kimliğiyle planı uygula. Eski veya zaman aşımına uğramış planı tarihle ve durumla işaretle. [ItemHint](../../src/CheckerenList.Core/SimBrief.cs#L45) · [RefreshSimBriefAsync](../../src/CheckerenList.App/MainWindow.Extensions.cs#L359) |
| P1 · Ayar ve uçuş durumu yazma hataları sessiz | Ayarlar ve süren uçuş, geçici dosya ve rename ile yazılıyor. Hata günlükte kalabiliyor. Buna karşın iniş karnesi ayrı bir görünür hata ve yeniden deneme yolu kullanıyor. Kapanış UI iş parçacığı bekleyen yazmayı senkron topluyor. | Ortak kalıcılık sonucu, geri yüklenebilir yedek, sınırlı kapanış bekleme süresi, arayüzde “kaydedilemedi” bildirimi. Kilit ve izin kaybı testleri ekle. [Ayarlar](../../src/CheckerenList.App/Settings.cs#L162) · [Uçuş durumu](../../src/CheckerenList.App/FlightStore.cs#L25) · [Kapanış](../../src/CheckerenList.App/MainWindow.Logbook.cs#L126) |
| P1 · PMDG ayarı yerinde yazılıyor | Tek tık fonksiyonu ilk .bak dosyasını saklıyor ve File.WriteAllText ile hedefin üzerine yazıyor. Kesintide kısmi içerik ve eski yedek riski var. Bazı dosyalar güncellenirse arayüz başarı dalı diğer dosyalardaki hatayı örtebiliyor. | Atomik değişim, işlem başına doğrulanmış yedek, dosya bazlı sonuç ve durdurulmuş simde değişiklik. [PMDG yazma akışı](../../src/CheckerenList.Sim/PmdgOptionsCheck.cs#L88) · [Arayüz sonucu](../../src/CheckerenList.App/MainWindow.Extensions.cs#L769) |
| P2 · SimConnect sürüm uyumu | 0.6.9 kendi x64 DLL’sini yükledi. Loader süreç boyunca ilk kabul edilen DLL’i tutuyor. Yüklenecek kitaplığın işlevi ve bağlandığı simülatörle uyumu ayrı. Microsoft’un eski 2020 istemcisinin 2024’te çalışacağı açıklaması, ters yönde tüm davranışın kanıtı sayılmaz. | Sim 2020/2024 bağlanma ve özellik matrisini sürümle kaydet. Uyumsuzlukta okunur teşhis ve doğru kopya seçimi. [DLL yükleme](../../src/CheckerenList.Sim/MsfsSource.cs#L89) · [Microsoft SDK](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/simconnect-sdk/) |
| P2 · LAN gizlilik ve dayanıklılık | Mobil servis kapalı başlar. Yenilenen 128 bit eşleme anahtarı, yerel adres ve limitler var. HTTP URL’sindeki anahtar güvenilen LAN ve QR kapsamını aşıp paylaşılırsa aynı yetkiyi taşır. Durum yanıtları uçuş ve OFP özetleri içerebilir. | Salt okuma ve kontrol erişimini ayır, bağlantı sonu yetkileri geçersizleştir, kullanıcıya aktif bağlantı görünümü ver. Geniş dağıtım öncesi taşıma güvenliğini değerlendir. [Mobil sunucu](../../src/CheckerenList.App/KneeboardServer.cs#L38) |
| P2 · Kaynak ve arayüz ölçeklenmesi | Ana pencerenin çok büyük partial dosyaları telemetri, I/O ve görünümleri birleştiriyor. Ayarlarda PMDG taraması hâlâ UI iş parçacığında. Uçuş listesi dosyaları yeniden okuyor. WASAPI 150 ms döngüde varsayılan ses aygıtlarını yokluyor. Kısa testte bellek ~502 MiB, tek çekirdeğin %3,9’u kadar CPU. FPS, VRAM ve gerçek sızıntı ölçülmedi. | Önce ETW ve WPF dispatcher ölçümü. Dosya ve aygıt keşfini önbelleğe al. Görünümleri olayla güncelle. Ana pencereyi özellik sınırlarında ayır. [Ayar/PMDG](../../src/CheckerenList.App/MainWindow.Extensions.cs#L728) · [WASAPI](../../src/CheckerenList.App/AtcAudioService.cs#L29) |
| P2 · Paket testi üretimden farklı ses klasörü görebiliyor | Çalışma ağacı içindeki paket ses sayfası repo kökündeki kayıtlar dizinini gösterdi. Arşiv dış klasörde kendi dosyalarıyla açıldı. Kaynağın bulunduğu makinede paket duman testi yanlış güven verebilir. | Paket önceliği, açık ayrılmış geliştirme modu ve dış klasörden otomatik varlık testi. [Varlık yolu](../../src/CheckerenList.App/Settings.cs#L101) |
| P2 · İniş puanı açıklaması | Puan yedi bileşen, pist eşlemesi ve ampirik katsayılarla hesaplanıyor. Rüzgâr bonusu skor kutusunda gösterildiği hâlde skor hesabına eklenmiyor. “Mükemmel” etiketi iniş emniyetini çağrıştırabilir. | Puanı simülasyon debrief metriği diye adlandır. Rüzgârın bağımsız gösterge mi puan bileşeni mi olduğunu açıklaştır. Pist güveni ve değerlendirilemeyen bileşenleri göster. [Hesap](../../src/CheckerenList.Core/LandingReport.cs#L67) · [Görünüm](../../src/CheckerenList.App/MainWindow.Logbook.cs#L600) |

## 3. Pilot, simülasyon kullanıcısı ve arayüz değerlendirmesi

- **Uçuş iş yükü.** En etkili akış ikinci ekrana alınan kısa soru/cevap ve bir joystick düğmesi. İlk ayarda PTT ve Onayla atanmamışsa fare ihtiyacı geri geliyor. Destek düzeyi bilinen uçakta her uçuşta kullanmayı düşünürdüm. A350 ve 777 için ayrı ECL ile eşzamanlı yürütme, çift iş yaratabilir.
- **CRM ve SOP.** Uçağı kumanda etmeyen yardım, akıştan sonra kontrol, “bekle/sürdür”, onay kaynağı ve taze sinyal koşulu doğru tercihler. Kemer, beacon, yakıt artışı veya irtifa eşikleri teknik ipuçlarıdır. İşletme SOP’si, checklistin kim tarafından ve ne zaman yapılacağı ile uçak varyantına göre belirlenir. Kritik evrede yardımcı pilot anonsu, ATC ve uçuş yolu yönetimini kesmemeli. FAA ve NASA, checklist zamanlaması, kesinti yönetimi ve doğrulama ayrımını bu bakımdan destekler. [FAA AC 120-71B, bölüm 5](https://www.faa.gov/documentLibrary/media/Advisory_Circular/AC_120-71B.pdf#page=17) · [NASA normal checklist çalışması](https://ntrs.nasa.gov/citations/19910017830)
- **Anormal durumlar.** Pas geçme, reddedilen kalkış, touch-and-go ve bağlantı kaybı senaryoları var. Arıza teşhisi, QRH yürütme, yaklaşmanın emniyetli veya stabil olduğuna karar verme ve PF/PM rol paylaşımı kapsam dışında. CheckerenList ev uygulamasında simülasyon amaçlıdır.
- **VATSIM ve IVAO.** Telsiz PTT ve otomatik durdurma ürünün değerli yanı. WASAPI yalnız varsayılan ses aygıtlarının oturumlarına bakıyor. Özel cihaza yönlenen ATC, bildirim sesi ve birden fazla istemci ihtimalleri var. İstemci işleminin varlığı da ağda gerçekten uçulduğunu göstermez. Hangi aygıtın dinlendiğini gösteren test sayfası ve varsayılan manuel sürdürme seçeneğinin kolay görünmesi yararlı.
- **İlk 30 saniye.** Büyük soru ve turkuaz cevap okunuyor. Sekmelerin ve üst eylemlerin sayısı yüksek. Açık renkli standart açılır menüler koyu tema bütünlüğünü bozuyor. İlk açılışta PTT ve joystick mesajı iki yerde yer kaplıyor. İkonların anlamı ve fokus sırası fiziksel klavye/ekran okuyucuyla henüz sınanmadı. 860×600 DIP minimum genişlik, küçük yan ekranda ve yüksek DPI’da ayrı doğrulama istiyor. Sade düzenin önceliği etkin madde, durum, onay, bekle ve sıradaki liste olmalı. Ayrıntılı sinyal ve ses stüdyosu ayarlar altında açılabilir. İniş karnesinin renkli skorundan önce veri kapsamı ve hesap bağlamı gösterilmeli.
- **Örnek Flightsim.to yorumu.** “Fenix’te listeleri kokpitten çıkmadan takip etmeyi kolaylaştırıyor. Tuşları ayarlayınca özellikle mini panel faydalı. Her uçakta aynı seviyede telemetri beklemeyin. İlk kurulum ve 737’de hangi maddenin sesle, hangisinin telemetriyle geçtiği daha açık olursa her uçuşta kullanırım.”

## 4. Rakipler ve pazar

| Alternatif | Güçlü yanı | CheckerenList’in yanıtı |
|---|---|---|
| FS2Crew, ücretli | Uçağa ve SOP’ye özel ekip rolü. Üretici, Fenix ve 777 ürünlerinde ses/düğme ve bazı paketlerde animasyonlu FO sunuyor. | Kokpit komutu göndermeden yerel checklist ve onay kaynağı. Geniş uçak listesi yerine güvenilir profil derinliğine odaklan. [Fenix ürünü](https://fs2crew.com/product/fs2crew-generation-ai-fenix-a320-edition/) · [777 ürünü](https://fs2crew.com/fs2crew-animated-copilot-pmdg-777-sop1/) |
| SayIntentions.AI, ücretli | Checklist Tuner, sesli yardımcı pilot, düzenlenebilir checklist ve ATC ekosistemi. | Çevrimdışı temel işlev, düşük kurulum maliyeti, pilotun verisi ve konuşma paketi yerelde. ATC’yi baştan geliştirmek yerine mevcut araçla çakışmayan akış. [Üretici bilgi merkezi](https://kb.sayintentions.ai/knowledgebase) |
| Checklist Reader, Flightsim.to | Sesli komut, uçuş evresi, eğitim ve aygıt ayarları. MSFS 2024 için doğrudan rakip. | Temiz mikrofon koçu, karşılaştırılabilir tanıma ölçümü ve daha şeffaf sinyal güveni. Mobil panel ve kişisel ses paketi iki somut fark. [Geliştiricinin yayın sayfası](https://flightsim.to/addon/96054/checklist-reader-voice-controlled-checklist-tool) |
| Xchecklist, ücretsiz | X-Plane çevresinde DataRef kullanan topluluk checklistleri ve uçak bazlı geniş içerik. | ToLiss için canlı matris, daha kolay profil oluşturma ve MSFS ile ortak arayüz. [Kaynak depo](https://github.com/sparker256/xchecklist) · [Topluluk içerikleri](https://forums.x-plane.org/files/category/183-xchecklist-checklists/) |
| Yerleşik MSFS checklist ve web kartları | Yerleşik erişim veya sıfıra yakın kurulum, geniş manuel kapsam. | Bas-konuş, joystick, kayıtlı ses, telemetri ve ikinci ekran bir arada. [MSFS 2024 checklist rehberi](https://docs.flightsimulator.com/msfs2024/flighting/content-configuration/modular-simobjects/aircraft/checklists/checklist-best-practices/) · [FLIGHT Checklist](https://flightchecklist.app/about) |

Toplulukta checklistin sesli okunmasını isteyen kullanıcılar ve VATSIM’i telsiz için tutarken yardımcı pilotu ayrı kullanmak isteyenler var. Bu örnekler ürün yönünü destekler. Pazar büyüklüğü, fiyat talebi veya kullanıcı oranını vermez. Uluslararası başlangıç için İngilizce indirme ve kısa video, doğrulanmış iki uçakla kapalı test, GitHub hata şablonu ve güncel uyumluluk tablosu daha değerli. Flightsim.to keşif, GitHub sürüm/issue, YouTube kurulum ve Discord topluluk geribildirimi için uygun. Henüz bağımsız benimsenme verisi yok. [MSFS forum talebi](https://forums.flightsimulator.com/t/copilot-reading-checklists-bring-back-this-feature/668848) · [VATSIM kullanıcı tartışması](https://www.reddit.com/r/MicrosoftFlightSim/comments/1xnvmbw/sayintentionsai_alongside_vatsim_in_msfs_2024/)

## 5. Puanlama

| Kategori | Ağırlık | Puan | 95+ için gerekli değişiklik |
|---|---:|---:|---|
| Temel işlevler | %15 | 81 | Uçtan uca gerçek kokpit doğrulaması ve otomatik bacak/ECL hataları için regresyon kapısı |
| Havacılık gerçekçiliği | %15 | 65 | Varyant ve SOP sürümlemesi, ECL sınırları, dikkat yönetimi ve pilot gözlemi |
| Mimari ve kod | %15 | 75 | UI, IO ve oturum koordinasyonunu ayırmak, açık sim veri sözleşmeleri |
| Stabilite ve güvenilirlik | %10 | 67 | Kopma, hesap değişimi, hatalı yazma ve imzalı sürüm geri dönüşü |
| Kullanıcı deneyimi | %10 | 65 | İlk uçuş yönlendirmesi, mikrofon provası, görünen bağlantı ve ilerleme durumu |
| Arayüz ve görsel tasarım | %10 | 69 | Dengeli tema, küçük ekran/karma DPI, erişilebilir klavye ve ekran okuyucu |
| Performans | %5 | 66 | Canlı FPS p95/p99, 6 saat çalışma, bellek ve disk baskısı ölçümü |
| Sim ve uçak uyumu | %5 | 62 | A350, 777, A330 ve ToLiss için dürüst yetenek matrisi ve kurulu sürüm kombinasyonları |
| Yenilik | %5 | 78 | Uçuş sonu açıklanabilir karar geçmişi ve güvenilir yerel profil ekosistemi |
| Test kalitesi | %5 | 79 | Otomatik test grupları, paket QA ve sürüme bağlı fiziksel donanım kanıtı |
| Yayına hazır olma | %5 | 42 | İçerik hakları, kurulum, imza, dış makine, destek ve gerçek yayın arşivi |

Ağırlıklı toplam **69,6/100**. Profesyonel sim kullanıcısı **74/100**, pilot iş akışı perspektifi **65/100**, kıdemli mühendis **72/100**. Ölçüm güveni çekirdek ve paket davranışında yüksek, canlı uçak matrisi, mobil cihaz ve fiziksel ses deneyiminde orta-düşük. Pilot perspektifi yayımlanmış insan faktörleri ve SOP rehberine dayanır. Bir havayolu pilotunun bağımsız değerlendirmesi alınmadı.

## 6. Kullanım ve stres senaryoları

| Durum | Sonuç | Kapsam |
|---|---|---|
| Soğuktan kapanışa Fenix örneği | Geçti | Paketli Core/Sim ile sanal 1.340 saniye. 10 beklenen otomatik liste, 10 doğrulama, 6 kasıtlı atlama. |
| Dört saat ek seyir / art arda uçuş | Geçti | Sanal saatle aynı süreçte üç uçuş, 18.423 örnek, üçünde de aynı faz ve on liste dizisi. Yeni uçuş kimliği verildi. Gerçek uçuş ya da otomatik turnaround uçtan uca testi kapsam dışı. |
| Yeniden başlatma, pas geçme, uçak değişimi, eskimiş/yanlış veri ve yanlış onay | Otomatik kapsama geçti | Mevcut motor ve bağdaştırıcı regresyonu. Donanımla yeniden başlatma ve uçuşun ortasında süreç öldürme açık. |
| Sim bağlantı boşluğu ve eski OFP | Başarısız | Yukarıdaki iki turnaround vakası paketli çekirdekte yeniden üretildi. |
| Mobil ağ hatası, QR geçersiz ve sırasız veri | Başarısız | Taklit HTTP ile gerçek mobil istemci kodu. Fiziksel telefon testi açık. |
| Paketli WPF kısa örnek | Geçti | 45 sn çalıştı. 24,1 sn ölçümde 502,4 MiB ortalama, 507,0 MiB örnek tepe, tek çekirdeğin %3,9’u. FPS karşılaştırması ve uzun bellek testi açık. |
| Gerçek internet kesintisi, uzun menzil, iki canlı bacak ve yüksek sistem yükü | Sınanmadı | İşletim sistemi ve ağ değişiklikleri yapılmadı. |
| Güncel pakette canlı tam uçuş | Sınanmadı | Bu turda MSFS ana menüsüne ulaşıldı. Tarihsel yer ve uçuş kayıtlarının kapsamı sürüm matrisinde ayrı. |

## 7. Öncelikli on çalışma

| Öncelik | Yapılacak iş ve fayda | Zorluk, bağımlılık ve risk | Kabul ölçütü |
|---|---|---|---|
| 1 · P0 | Dağıtılabilir içerik seti ve temiz sürüm | Orta. Belge ve kullanım izinleri, imza altyapısı. Profil kapsamı daralabilir. | Her yayın dosyasının kökeni ve izni kayıtlı. Temiz Windows kurulum ve doğrulanmış arşiv. |
| 2 · P1 | Turnaround’ı doğrulanmış bacak ve kesintisiz telemetriye bağla | Orta. SimBrief ve journal kimliği. İkinci bacak geç teklif edebilir. | Eski plan ve 14 sn kopma testleri geçer. Taze ve doğru plan ile gerçek ikmal çalışır. |
| 3 · P1 | Mobil durumu tazelik ve eşleme kaybıyla yönet | Orta. UI ve servis sürüm sözleşmesi. QR uyumluluğu. | Kopma 2 sn içinde görünür. Eski durumla komut yok. Sırasız cevap ekranı geri sarmaz. |
| 4 · P1 | ECL yeteneklerini açık modelle | Orta-yüksek. SDK ve uçak sürüm sinyalleri. Eski ECL anonsu değişir. | 777’de doğrulanan sayfa/tik senaryoları ve A350’de bilinmeyen durum, testle ayrılır. |
| 5 · P1 | Ses onayı ve teşhis koçu | Orta. Mikrofonda gürültü/PTT örnekleri. Yanlış kabul riski. | Temsili 737/320 seslerinde yanlış kabul ve kaçırma oranı raporlanır. Onay kaynağı anlaşılır. |
| 6 · P1 | PMDG yazma ve uçuş durumunu güvenli kaydet | Orta. İzin, kilit, kapanış. Eski kayıt uyumu. | Sim INI yazarken atomik değişim, geri yükleme ve tek dosya hatası görünür. App kapanışı sınırlı bekler. |
| 7 · P1 | Canlı sürüm matrisi | Yüksek. Fiziksel pilot ve cihazlar. Her SU sonrası bakım. | Desteklenen her temel uçak için sürümlü parktan parka kayıt ve bağlantı kesintisi kanıtı. |
| 8 · P2 | Kokpit ve ilk 30 saniye düzeni | Orta. WPF tema ve erişilebilirlik. Tuş akışı korunmalı. | 1366×768, 150% ve iki ekran, klavye ve okunabilirlik senaryoları geçer. |
| 9 · P2 | Performans bütçesi ve ölçüm | Orta. Sabit senaryo, ETW, FPS kaydı. İşlev ve p95 gecikmesi takası. | 6 saat sabit uçuş, normal ve ağır makinelerde sim açık/kapalı A/B, bellek ve FPS p95/p99 izlenir. |
| 10 · P3 / inovasyon | Dışarı paylaşılabilir, kişisel verisi ayıklanmış karar kaydı | Orta. Sinyal güven sözleşmesi, destek şablonu. Kayıt boyutu ve gizlilik. | Kullanıcı hangi sinyalin listeyi başlattığını ve maddeyi kimin onayladığını tek paketle açıklayabilir. |

Kabin ekibi, cloud co-pilot, OBS katmanı ve anormal operasyon otomasyonu bu işler tamamlanana kadar düşük değer taşıyor. Özellikle iniş puanı ile checklist güvenilirliği aynı ürün iddiasında birleşmemeli. Gezinti ve uçuş kayıtlarını ikincil görünümde tutmak ilk uçuşu sadeleştirir.

## 8. Yönetici kararı

1. **Kullanım.** Bilinen bir MSFS uçağında PTT ve mini panel kuruluysa kullanırdım.
2. **Tavsiye.** Teknisyen veya ileri sim kullanıcısına sürümlü kapalı test olarak tavsiye ederim.
3. **Yayın.** Bu paketle genel yayın önerilmez.
4. **Beş güçlü yön.** Yerel ses, açık pilot/telemetri ayrımı, uçuş evresi ve kuyruk, mini panel/ikinci ekran, veri ve profil ayrımı.
5. **Beş ciddi sorun.** İçerik dağıtım durumu, yanlış turnaround, bayat mobil ekran, ECL iddiasının kapsamı ve güncel tam uçuş kanıtı.
6. **Muhtemel şikâyetler.** Uçağa göre değişen otomasyon, bazı ses cevaplarının zor tanınması, yoğun ayarlar, QR kopması ve imzasız ilk açılış.
7. **Atıl potansiyel.** Yerel ve açıklanabilir checklist karar geçmişi, profil doğrulama ve simülatörler arası ortak arayüz.
8. **İlk on iş.** Bir önceki tablonun sırası.
9. **95 koşulu.** Kamuya dağıtılabilir paket, arızada güvenli davranış, fiziksel pilot geri bildirimi, ölçülmüş performans ve sürüm kanıtı.
10. **Sıfırdan tasarım.** Önce iki uçak, sim telemetrisi için kaydedilebilir protokol, ayrı checklist durumu, bir görünür eylem hattı, paketle beraber çalışan entegrasyon testleri.
11. **Uluslararası potansiyel.** İyi. Ücretsiz yerel, okunabilir ve kurulum eşiği düşük checklist yardımcısı olarak. Başarıyı desteklenen uçak sayısından çok yanlış onay ve yanlış zamanda konuşma oranı belirler.
