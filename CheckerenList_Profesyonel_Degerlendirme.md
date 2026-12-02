# CheckerenList v0.3.3: Profesyonel Değerlendirme

Tarih: 27.11.2026 · Koordinatör: Claude Sonnet 5.5 · Bağımsız incelemeler: Claude Opus, Gemini 4 Carbon, GPT 6.2 Astra
Bu bir incelemedir. **Kaynak kod ve checklist içerikleri değiştirilmedi** (inceleme öncesi ve sonrası 23 çekirdek ve profil dosyasının özeti aynı).

## 1. Karar

**Yayın kararı: KRİTİK DÜZELTME GEREKLİ.** v0.3.3'ü yeni kişilere ya da herkese açık dağıtmayın. En ağır sorun, **checklistlerin pilot fark etmeden kaybolabilmesi.** Bunlardan biri v0.3.3'te benim eklediğim bir hata: sırada bekleyen **Taxi** checklist'i, landing light yakılınca hiçbir uyarı vermeden siliniyor. İniş takımı inikken yeniden açılışta ve bazı pas geçmelerde de **Landing** gelmiyor. **Bugün kullanılacaksa:** yalnız Fenix A320, MSFS (2020 ve 2024 ayrı ayrı, ikisi de canlıda denenmedi), **Manuel mod**, uygulama soğuk uçaktan önce açılmış, PTT, Onayla, Bekle ve Tekrarla tuşları atanmış olsun. Uygulama okuyucu olarak kullanılsın; **sessizliği "eksik yok" sayılmasın**, Taxi ve Landing gerekirse elle açılsın. PMDG/iFly 737 ve X-Plane için bugün tavsiye yok. İlk kez deneyen pilotun en büyük sorunu: "Otomatik yardımcı pilot" açık görünür ama bas-konuş tuşu atanmamıştır ve canlıda hiçbir veri eşlemesi doğrulanmış sayılmaz. Bu yüzden hiçbir madde kendiliğinden kapanmaz ve tuş atanmadıysa her madde fare ister.

**Bu bilgisayar için acil not:** MSFS 2020 ve 2024'ün otomatik başlattığı kopya **0.3.2**'dir (`F:\Claude\CheckerenList\release\CheckerenList\CheckerenList.exe`, iki EXE.xml'de de kayıtlı). 0.3.3'ün pushback düzeltmesi MSFS'ten açılışta devrede değil. 0.3.3 olduğu gibi kullanılacaksa `dist\CheckerenList\CheckerenList.exe` MSFS kapalıyken bir kez normal açılmalı; koda göre kayıt yeni kopyaya geçer. Bunu denemedim.

> **Rapordan sonraki güncelleme (v0.3.4, 27.11.2026).** Bu rapor **v0.3.3** içindir. Onayınla B1’in v0.3.3 gerilemesi düzeltildi: sırada bekleyen liste artık silinmiyor; sonraki listenin anı gelince önce o, ardından yenisi okunuyor. `S_extra.txt` X6’nın üç durumu v0.3.4’te Taxi’yi Line up’tan önce okuyor (`kanit\v0.3.4_ek_denetimler.txt`), 87 testin 87’si geçiyor; normal, ara uçuş, çökme, pas geçme ve yanlış konum çıktıları değişmedi. **B1’in öbür iki durumu duruyor:** ışık Taxi hazır olmadan yakılırsa sıra Line up, Taxi oluyor; çok kısa takside Taxi uyarısız hiç okunmuyor. B2–B8 ve canlı test de açık. Yukarıdaki yayın kararını yeniden değerlendirmedim ve modellere yeniden sormadım.

> **İkinci güncelleme (v0.3.5, 27.11.2026).** Onayınla **B2** ve B3’ün **Landing** kısmı düzeltildi. Aynı deneme programında dört pas geçme varyantının hepsinde ikinci yaklaşmada Approach ve Landing okunuyor (Landing açık bırakılıp hiç cevaplanmayan varyantta Landing, Approach süresi dolunca yaklaşık 400 ft’te geliyor). Takım inikken ara uçuşta açılışta ve yaklaşmada yeniden açılışta Approach, ardından Landing geliyor (`kanit\v0.3.5_pas_gecme.txt`, `v0.3.5_cokme.txt`, `v0.3.5_ara_ucus.txt`); 94 testin 94’ü geçiyor. **B3’ün kalanı duruyor:** ilerleme geri yüklenmiyor (bitmiş Approach yine okunuyor), teker koyduktan sonra yeniden açılışta After landing, Parking ve Securing gelmiyor. Evre elle hâlâ düzeltilemiyor. Canlı simde denenmedi.

> **Üçüncü güncelleme (v0.3.6, 27.11.2026).** Onayınla B3’ün **yerde yeniden açılış** kısmı düzeltildi. Süren uçuş diske yazılıyor; uygulama yerde yeniden açılınca bitmiş listeler tekrarlanmıyor ve varış sürüyor. Deneme programında teker koymadan 5 sn önce, iniş taksisinde ve Parking yarımken kapanmada beklenen varış listeleri geliyor (`kanit\v0.3.6_cokme.txt`); Securing ayrı bir otomatik testte doğrulandı; 102 testin 102’si geçiyor. **Sınırlar:** kayıt yalnız uygulama uçuş sırasında zaten açıksa vardır (inişten sonra ilk kez açılırsa değişen bir şey yok); 20 dakikadan eski ya da 5 NM’den uzak kayıt kullanılmaz; havada yeniden açılışta ilerleme hâlâ geri gelmez; kaçıncı maddede kaldığın saklanmaz. Canlı simde denenmedi.

> **Dördüncü güncelleme (v0.3.7, 27.11.2026).** Onayınla **B5**’in iki maddesi düzeltildi: “Bekle” sessiz, mini panelde ⏸ / ▶ düğmesi var (paketlenmemiş derlemede düğmeye basılıp panel görüntüsüyle denendi; sesli deneme ve ATC ile canlı deneme yapılmadı). Joystick’e yine yalnız bas-konuş atanabiliyor; klavye tuşları varsayılan olarak boş. 103 testin 103’ü geçiyor.

> **Beşinci güncelleme (v0.3.8, 27.11.2026).** Kararlarınla: **B4** (seçenekli maddeler cevabını bekliyor; veri yokken onay işaretleniyor), **B1**’in kalan iki durumu (X5/X6’nın tümünde Taxi, Line up’tan önce; çok kısa takside Line up’a zaman kalmayabiliyor), **B8**’den yalnız Parking (iki motor da durunca), **B3**’ün havada tekrar okuma ve evre düzeltme kısmı, **B5/B6**’dan joystick Onayla/Bekle ve ilk kurulum uyarısı yapıldı. Plan gerektiren yarım okuma (radar + PWS tek sinyalden) **duruyor**; B7 (ses tanıma) ve B8’in diğer tetikleri değişmedi. 112 testin 112’si geçiyor. Canlı simde ve gerçek joystick düğmesiyle denenmedi; yayın kararı yeniden değerlendirilmedi.

## 2. Kapsam

| Simülatör | Uçak ve sürüm | Denenen kullanım | Kanıt türü | Sonuç |
|---|---|---|---|---|
| Hiçbiri (canlı) | — | — | **Canlı sim testi yok** | MSFS 2020 ve 2024 kurulu ama kapalıydı; başlatmadım |
| Yok, örnek veri | Fenix A320 profili (uçak sürümü yok) | Paketli 0.3.3: ilk açılış, ayarlar, sinyal testi, checklist, desteklenmeyen uçak, zorla kapatıp yaklaşmada yeniden açma | Uygulama testi | Açıldı, çökmedi. Durum geri yüklenmedi |
| Sentetik, "MSFS 2024" diye beslendi | Fenix A320 | Otomatik; ayrıca Manuel, Sesli, Yalnız oku (yanlış beacon) | Deneme programı (uygulamanın gerçek oturum kodu) | Aşağıdaki dört test |
| Sentetik | PMDG 737 | 4 otomatik madde, yanlış sonra doğru konum | Deneme programı | Dördü de bekledi, düzeltilince doğrulandı |
| — | iFly 737 MAX | Kurallar listelendi, uçuş yok | Kod incelemesi | Davranış **doğrulanmadı** |
| Sentetik | FSLabs (genel A32X) | Önceki turda eklenti pushback'i | Deneme programı ve otomatik testler | Bu turda yeniden denenmedi |
| X-Plane 12 | ToLiss A321, genel A32X | Çalışan sim yok | Kod; sahte sunucuyla otomatik testler | Yalnız okuyan bağdaştırıcı var. **Gerçek X-Plane'de doğrulanmadı.** ToLiss'te okunan veri az, bazı listeler kendiliğinden gelemez |

**Tarifteki özelliklerden hangileri çalışıyor?**

| Özellik | Durum |
|---|---|
| Evre algılayıp listeyi açma | Sentetik uçuşta çalışıyor; kenar durumlarda liste kaçıyor |
| Senin sesinle okuma | 199 WAV pakette, hepsi dolu. **Kulakla dinlenmedi** |
| Sesle cevap | Model pakette. Temiz kayıtlarla kısmen çalışıyor; **canlı mikrofon denenmedi** |
| Elle işaretleme | Deneme programında çalışıyor |
| Simülatör verisiyle otomatik doğrulama | Mantık çalışıyor; **canlıda hiçbir eşleme doğrulanmadı** (yeni kurulumda kapalı) |
| Kokpite dokunmama | Kod incelemesinde yazma çağrısı bulunmadı |

**Kanıtın sınırları (okumadan sonuç çıkarmayın)**
- Deneme programı saniyede bir yapay veri veriyor; konuşma süresi sıfır sayılıyor; sahte pilot ses tanıyıcıyı atlıyor. Örnek uçuşun zamanlamaları yapaydır (ör. bataryalar parktan yaklaşık 65 sn sonra kapanıyor).
- **Düzeneğimde bulunan kusur (Gemini):** örnek uçuşta standart park freni, iniş takımı ve flap sinyalleri yoktu. Canlı MSFS bunları verir. Normal, ara uçuş, çökme ve pas geçme testlerini bu sinyaller eklenmiş olarak **yeniden koştum** (`DUZELTILMIS_...` dosyaları). Aşağıda yalnız düzeltilmiş sonuçlar var.
- **Opus ve Astra'nın buldukları:** sahte pilotun atlama sayacı ara uçuş koşularında kayık (bazı maddeler erken atlanıyor); "liste bittikten sonra değişim" başlıkta yazıyor ama koşulmamış; ilk `S_wrong.txt`'deki seçenekli madde satırları tek tuş denemiş (doğrusu `S_extra.txt` X1); Fenix auto brake satırları anlamsız, çünkü Fenix profili auto brake okumuyor.
- Modeller uygulamayı çalıştırmadı ve ses dinlemedi. Düzeltilmiş koşuları ve `S_extra.txt`'yi **görmediler.**

## 3. Dört kritik testin kanıtı

### 3.1 Yanlış konumdaki kumanda otomatik onay alıyor mu?

**Kısa cevap:** Tek doğru cevabı olan, doğrulanmış (güvenilir) maddelerde denediklerimin hiçbiri yanlış konumda kendiliğinden kapanmadı. Ama **"izin verilen konumlardan biri" ile "istenen konum" aynı şey değil**; orada onay veriyor. Veri yokken de tek tuş maddeyi uyarısız kapatıyor.

Tümü deneme programı sonucudur; "güvenilir" = Sinyal testinde "Doğru çalışıyor" denmiş.

| Uçak | Madde | Kokpitteki gerçek durum | Uygulamanın kararı |
|---|---|---|---|
| Fenix | Beacon On | OFF | **Bekledi.** Sesli "On" iki kez reddedildi. Tuşla geçildi, "uyuşmazlık" işaretlendi. Aynı oturumda ON yapılınca **doğrulandı** |
| Fenix | Seat belts On | OFF | Aynı davranış |
| Fenix | Wing lights Off | ON | Aynı davranış |
| Fenix | Parking brake or chocks: Set | Serbest | Aynı davranış. Takoz okunmuyor |
| Fenix | After landing radar Off | Radar açık | Bekledi, kapatılınca doğrulandı |
| Fenix | Flaps (Taxi) | UP ya da FULL | Bekledi. İlk tuş uyardı, ikinci tuş kabul etti (işaretli) |
| Fenix | TCAS | STBY | Aynı davranış |
| Fenix | Engine mode (Approach) | CRANK | Aynı davranış |
| Fenix | Landing ECAM memo (yalnız uyarı) | Takım kolu yukarıda | Sesli cevap reddedildi, tuşla işaretli geçti |
| Fenix | **Flaps (Taxi)** | Plan CONF 2, kol **1+F** | **Kendiliğinden doğrulandı**, "Config one plus F" dedi. Uygulama planlanan değeri bilmiyor |
| Fenix | **Parking brake** (Before start) | Serbest | **Kendiliğinden doğrulandı** ("Released"). Kart her iki cevaba izin veriyor |
| Fenix | TCAS | TA (TA/RA isteniyor olabilir) | Kendiliğinden doğrulandı ("TA") |
| Fenix | **Radar and predictive windshear: On** | Yalnız radar okunuyor | PWS kapalı olsa da doğrulanır (kod incelemesi; canlıda denenmedi) |
| PMDG | Park freni ve anti-collision (4 madde) | Ters konum | Bekledi, düzeltilince doğrulandı |
| Fenix, **yeni kurulum** | Beacon | OFF | "Please confirm". İlk "On" reddedildi, **ikinci "On" kabul edildi** (işaretli) |

**Veri bozulunca (Fenix beacon, kokpit OFF, güvenilir)**

| Durum | Kendiliğinden | Pilot cevabı | Bağlantı düzelip beacon ON olunca |
|---|---|---|---|
| Bağlantı kopuk | Bekledi | Ses kabul edilmedi. **Tek tuş kapattı; uyarı ve işaret yok** | Madde "pilot elle" olarak kaldı |
| Sim duraklatılmış | Bekledi | Aynı | Aynı |
| Veri donmuş / sinyal kayıp | Bekledi | "Please confirm"; **tek "On" ya da tek tuş kapattı, uyarı yok** | Aynı |
| Sim hızı 4x | Bekledi | Okuma yanlışsa bir uyarı, ikinci cevap kabul (işaretli) | Aynı |

Hiçbirinde sahte "telemetriyle doğrulandı" oluşmadı. Soru henüz okunmadan bağlantı koparsa Otomatik modda tuş da işlemiyor (kod incelemesi).

### 3.2 Uygulamayı uçuşun ortasında açmak

| Açıldığı an | Kendiliğinden okunan | Kaybolan |
|---|---|---|
| Seyir ya da alçalış, takım yukarıda | Approach, Landing, After landing, Parking | Kalkış listeleri (beklenen) |
| **Yaklaşma, takım zaten inik** | Approach, After landing, Parking | **Landing** |
| **İnişten sonra takside** | **Hiçbiri** | After landing, Parking, Securing. Uygulama kendini **kalkış** taksisinde sanıyor; akış tuşu After start, Taxi ve Line up'ı geçerli sayıyor |
| Kalkış taksisi, motorlar çalışıyor | Varışta dört liste | Kalkış listeleri elle (tasarım gereği) |

### 3.3 Program kapanıp uçuş ortasında yeniden başlayınca

**Uygulama testi:** paketli program Before start sırasında zorla kapatıldı. Diskte geçmiş ve uçuş günlüğü kaldı. Aynı veri klasörüyle, yaklaşmadan başlayan örnek veriyle yeniden açıldı: **Approach 1/5'ten baştan** okundu, ilerleme geri gelmedi (`ekranlar/after_kill.png`, `restart_on_approach.png`). Gerçek bir program hatası üretmedim; zorla kapatma kullandım.

**Deneme programı** (ilk oturum, sonra sıfır hafızalı yeni oturum):

| Kapanma anı | Yeniden açılınca | İki oturumda da okunmayan (bizi ilgilendiren) |
|---|---|---|
| Approach yarımken | Approach baştan, sonra Landing, After landing, Parking | — |
| Approach bitmiş, alçalışta | **Bitmiş Approach yine okundu** | — |
| Yaklaşmada, Landing'den sonra | Approach yine okundu; **Landing gelmedi** (ilk oturumda okunmuştu) | — |
| Teker koymadan 5 sn önce | **Hiçbir liste** | After landing, Parking, Securing |
| İniş taksisi | **Hiçbir liste** | Parking, Securing |
| Parking yarımken | **Hiçbir liste**; yarım Parking geri gelmedi | Securing |
| Kapıda motor sonrası | Yalnız varış listeleri | Line up (Taxi elle) |
| Pist başında | Yalnız varış listeleri | — |

Taxi ve Securing bazı koşularda test kurgusu yüzünden de açılmadı (akış cümlesi verilmedi, batarya zamanlaması yapay). Onları bu tablodan hata saymayın.

### 3.4 Pas geçme ve ikinci yaklaşma (standart sinyallerle düzeltilmiş)

| Varyant | İkinci Approach | İkinci Landing | Not |
|---|---|---|---|
| Normal: 2000 fpm, takım yukarı | Okundu | Okundu | **Doğru.** İlk yaklaşmanın maddeleri sıfırdan açılıyor |
| Takım aşağıda unutuldu | Okundu | **Okunmadı**, uyarı yok | Tetik kolun yeniden inmesini bekliyor |
| Yumuşak tırmanış 650 fpm, takım yukarı | **Okunmadı** | **Okunmadı** | Pas geçme algılanmadı; kol yeniden indirildiği hâlde |
| Landing açıkken pas geçme (pilot cevaplamıyor) | **Okunmadı**, kuyrukta da yok | **Okunmadı** | İlk yaklaşmanın Landing'i 1. maddede açık kaldı |

**Yanlış evre elle düzeltilemiyor.** Evre yalnız yazı olarak görünüyor. Liste elle (soldan tıklama) ya da adıyla (bas-konuş) açılabiliyor.

### 3.5 Normal uçuş (Fenix, tüm eşlemeler güvenilir, akış cümleleri verilmiş)

| sn | Liste | Neyle açıldı |
|---|---|---|
| 16 | Cockpit preparation | "departure briefing completed" |
| 34 | Before start | Beacon |
| 51 | After start | APU bleed off (akışın **ilk** hareketi) |
| 101 | Taxi | "cabin report received" |
| 137 | Line up | Landing light |
| 712 | Approach | Yerden 10.000 ft altı |
| 942 | Landing | Takım kolu |
| 1154 | After landing | Teker + 60 sn (pistten çıkış ölçülmüyor) |
| 1235 | Parking | Park freni |
| — | Departure change, Securing | Açılmadı (biri elle; Securing bataryalar 120 sn açık kalmadığı için, yapay zamanlama) |

İki kez okunan ya da ters sırada gelen liste bu koşuda yok. Kalkışta ve yaklaşmada tüm eşlemeler güvenilirse pilot cevabı isteyen maddeler: Line up'ta 2 (pist, packs), Approach'ta 3 (baro, minimum, auto brake), Landing'de 1. Tuş ya da bas-konuş atanmışsa fare gerekmez; atanmamışsa her biri fare ister. **Ekrana bakış sayısı ölçülmedi.** Yeni kurulumda hiçbir madde kendiliğinden kapanmadı.

## 4. Bulgular (etki sırasıyla)

Kanıt kısaltmaları: **UT** uygulama testi · **DP** deneme programı · **KOD** kod incelemesi · **DOĞRULANMADI**

### B1. Taxi checklist uyarısız kayboluyor ya da sırası bozuluyor · DP, KOD · **v0.3.3 gerilemesi**
- **Evre ve işlem:** taksi; After start geç bitiyor, pilot landing light yakıyor.
- **Beklenen:** Line up'tan önce Taxi okunur, ya da "yapılmadı" denir.
- **Gözlenen:**
  - After start bittikten 15 ya da 45 sn sonra ışık yakılınca bekleyen Taxi **silindi**, Line up okundu, kalkışta hiçbir şey söylenmedi. 80 sn sonrasında sorun yok.
  - Çok kısa takside Taxi hiç okunmadı, yine sessizce.
  - Işık Taxi hazır olmadan yakılırsa sıra **Line up, sonra Taxi** oldu.
- **Etki:** flap, kumanda ve T.O memo teyidi olmadan kalkış; ya da pist başında yanlış liste.
- **Üretme:** `S_extra.txt` X5 ve X6.
- **Neden:** v0.3.3'te eklediğim "sessizlik beklemesi" ile "sonraki liste gelince eskisini düşür" kuralı birlikte. Çok kısa taksi ve ters sıra bu ikiliden bağımsız tetik eksikleri. Bu hata önceki turda otomatik testlerden ve Opus'un fark incelemesinden geçmişti.
- **Düzeldiğini şöyle anlarız:** X5 ve X6'nın her durumunda Taxi Line up'tan önce okunur ya da kalkıştan önce "Taxi checklist not completed" denir.

### B2. Pas geçmede Landing ve Approach kaybolabiliyor, eski liste yolu tıkıyor · DP, KOD
- **İşlem ve gözlem:** 3.4'teki dört varyantın üçünde sorun var.
- **Etki:** en yoğun anda yardımcı ya susuyor ya eski finalin sorusunda kalıyor.
- **Üretme:** `DUZELTILMIS_standart_sinyalli_goaround.txt`.
- **Düzeldiğini şöyle anlarız:** dört varyantta da eski liste kapatılır, ikinci Approach ve Landing birer kez sunulur ve pilot tek işlemle "go-around" bildirebilir.

### B3. Yeniden açılışta ve ara uçuşta yanlış liste geliyor, doğrusu kayboluyor · UT, DP, KOD
- **Gözlem:** 3.2 ve 3.3. Geçmiş diske yazılıyor ama açılışta okunmuyor. İniş takım kolunun hareketini beklediği için takım inikken açılınca Landing gelmiyor.
- **Etki:** kısa finalde bitmiş Approach okunuyor, Landing atlanıyor; teker koyduktan sonra tüm varış listeleri susuyor.
- **Düzeldiğini şöyle anlarız:** 3.3'ün her kapanma anında son liste ve madde önerilir; takım inikken Landing, teker sonrası After landing/Parking seçilebilir.

### B4. "Doğrulandı" sorunun tamamını karşılamayabiliyor; veri yokken tek tuş izsiz kapatıyor · DP, KOD
- **Gözlem:** 3.1'in son satırları ve veri tablosu. Kaynak kartta (BOTH) yazan flap gibi satırlarda uygulama kolu okuyup cevabı **kendisi** söylüyor; çapraz kontrol kayboluyor.
- **Etki:** planla uyuşmayan flap "doğrulandı" duyulabilir; kopuk bağlantıda basılan tuş sonradan ayırt edilemiyor.
- **Düzeldiğini şöyle anlarız:** plan gerektiren ve yarısı okunan maddeler okunan değeri söyleyip pilotu bekler; veri yokken onay ekranda ve geçmişte "veri yoktu" diye işaretlenir.
- Çok seçenekli maddede ne isteneceği operatör tercihidir; evrensel hata saymıyorum.

### B5. Çevrimiçi uçuşta susturma zayıf · KOD, UT
- "Bekle" var, ama basınca uygulama **"Holding." diyor** (ATC'nin üstüne).
- Mini panelde Bekle düğmesi **yok** (yalnız ✓ ↻ »).
- Joystick'e yalnız bas-konuş atanabiliyor.
- Klavye tuşları varsayılan olarak boş.
- Bekle, devam ve tekrar komutları kodda var; devam edince geçerli madde yeniden okunuyor. Gerçek ses ve ATC ile **denenmedi**.
- **Düzeldiğini şöyle anlarız:** atanabilir tek bir yoke düğmesi ve mini panel düğmesi sesi hiçbir şey söylemeden keser.

### B6. İlk kullanım "hazır" görünüyor ama değil · UT, KOD
- **Gözlem:** varsayılan mod Otomatik; üstte "Bas-konuş tuşu atanmadı"; tuş yokken mikrofon açılmıyor. Canlı eşlemeler Sinyal testi yapılana kadar güvenilmiyor. **Örnek veride her şey güvenilir sayıldığı için** deneme, canlıdan çok daha akıllı görünüyor. Seçili mikrofon bulunamazsa uygulama **uyarmadan ilk aygıta geçiyor** (KOD).
- **Olumlu:** soldan liste seçip fareyle onaylayarak mikrofonsuz başlanabiliyor. Desteklenmeyen Boeing 787'de durum açıkça yazıldı ve yalnız pilot onaylı genel liste geldi (UT).
- **Bağlantı:** kopup aynı yerde dönerse uçuş evresi korunuyor; ama eklenti değişkeni kanıtları siliniyor, 0 okuyan maddeler yeniden pilot ister (KOD). Canlı kopma **denenmedi**.
- **Yanlış mikrofon:** canlı kurtarma **denenmedi**.
- **Düzeldiğini şöyle anlarız:** yeni bir kullanıcı yardımsız tuş atar, simülatör kapalıyken mikrofonu sınar ve neyin doğrulanmadığını uçuştan önce görür.

### B7. Ses tanıma: bazı doğru cevaplar kaçıyor, genel "Checked" çok şeyi kapatıyor · DP (kayıtlarla), KOD
- **Girdi:** senin temiz **cevap** kayıtların, her cevaptan tek klip. Canlı mikrofon ve telsiz gürültüsü değil.
- **Doğru cevap 45/53.** "On" 6 yerde denendi, **5'inde hiç duyulmadı** (aynı tek kayıt); "Nav" → "now"; "Config one plus F" 2 kez yanlış.
- **Yanlış cevap 20/305 tanıyıcıda kabul:** 19'u bilerek her tek cevaplı maddede kabul edilen "Checked" (ör. "Batteries? Off"), 1'i "Released" → "Removed". Bu, 20 maddenin kokpitte yanlış kapanacağı anlamına gelmez; doğrulanmış ters veri ayrıca engeller.
- Anlaşılmayan cevapta madde bekliyor.
- **Düzeldiğini şöyle anlarız:** canlı mikrofonda hedef cevaplar en az %95 tanınır ve "Checked" yalnız seçtiğin maddelerde kabul edilir.

### B8. Tetik anları pilot hazır olmadan konuşturabiliyor · KOD, DP
- **Airbus:** After start akışın ilk hareketinde. Parking, motor şartı olmadığı için **taksi yolunda park freni çekilince** gelebilir. Line up ve Landing, anahtar hareketinden 2 sn sonra. After landing sabit 60 sn.
- **Airbus Approach** 10.000 ft'e yerden, Boeing deniz seviyesinden bakıyor.
- **Boeing:** Before takeoff taksi başlar başlamaz (2 sn) gelebilir ve bekleyen Before taxi'yi düşürebilir. Uçuşla **denenmedi**.
- APU açıkken Preflight'ın hemen ardından Before start gelmesi **senin onayladığın davranış.**
- **Düzeldiğini şöyle anlarız:** taksi yolunda fren, erken ışık ve Boeing taksi başlangıcında liste ya gelmez ya yalnız "ready" der.

## 5. Checklist içeriği, ses ve performans

**İçerik (A32X).** Projedeki kaynak kartı (`docs\kaynak\A32F Turkish.pdf`, A319/A320/A321) kendim açıp karşılaştırdım: **11 listenin 40 satırında sıra ve soru-cevap uyuşuyor.**
- **Fark:** karttaki "RADAR" satırı uygulamada "Radar and predictive windshear system?" Bu daha önce onayladığın bir değişiklik; B4'teki yarım okumayı da bu doğuruyor.
- Karttaki ECAM memo alt satırları (auto brake, signs, cabin ready, spoilers, flaps, T.O config) uygulamada ayrı kontrol edilmiyor.
- Akış cümleleri listeyi **başlatıyor**, madde teyidinin yerine geçmiyor; ikisi karışmamış.
- Ekrandaki büyük "CHECKED", madde henüz beklerken de görünüyor; hızlı bakışta tamamlandı sanılabilir (Astra).
- Kartta olmayan bir listeyi (ör. After takeoff) hata saymıyorum.

**Boeing 737.** Bu turda kartla yeniden karşılaştırmadım. 12 liste ve 72 satır eşleşmesi otomatik testte denetleniyor. Gemini, 737 MAX'ta "Landing gear: Up and off" cevabının uymayabileceğini söyledi. Bunu elimdeki kaynakla **doğrulamadım**; MAX belgesine bakılmalı.

**Yayın hakkı.** İki checklist dosyasının kendi kaynak notu, belgelerin üçüncü tarafa ait olduğunu ve **herkese açık dağıtımdan önce izin gerektiğini** yazıyor. Paket bunları içeriyor. Bu hukuki bir görüş değil, kendi notunuzdur.

**Ses.** **Kayıtları dinleyemedim.**
- **Ölçüm:** 199 dosya, 48 kHz; konuşma -23 ile -19 dBFS, kırpılma yok; ortanca klip 1,53 sn; baştaki sessizlik ortanca 0,12 sn, en çok 1,16 sn.
- **Maddeler arası bekleme:** uygulama sabit bir ara eklemiyor; gerçek tempo **dinlenmedi.**
- **Otomatik döküm:** yerel Whisper'da 146/199 klip metinle harf harf aynı. Farkların bir kısmı yazım ("15"), bir kısmı kısaltmalar. Bu insan anlaşılırlığının ölçüsü **değildir.**

**Performans** (uygulama testi; i7-14700K, ses kapalı, simülatör yok, birer 60 sn ölçüm):

| Durum | Pencere | CPU (tek çekirdek) | Bellek (çalışma kümesi / özel) |
|---|---|---|---|
| Boşta | 0,6 sn | %0,05 | 158 / 93 MB |
| Örnek veri | 0,6 sn | %2,99 | 175 / 109 MB |

Sim açıkken FPS etkisi ve ses tanıma yükü **ölçülmedi.**

## 6. Modellerin ayrı hükümleri

İlk turda birbirlerinin görüşünü ve benim yorumlarımı görmediler. Aynı paketi aldılar: kaynak kod, profiller ve checklist satırları, ham deneme çıktıları, ekran görüntüleri, ses ölçümleri. Ses dosyaları, FCOM ve kart görüntüleri gönderilmedi; isim ve kullanıcı yolu temizlendi.

| Model | Odak | Karar | "Sonraki uçuşumda açık bırakır mıyım?" |
|---|---|---|---|
| **Claude Opus** | Prosedür akışı | Koşullu beta | **Evet, koşullu:** yalnız Fenix, baştan açık, PTT, Onayla, Bekle ve Tekrarla atanmış, Sinyal testi yapılmış. Doğru anda okuduğu yerler sağlam ve yanlış konumu onaylamıyor. Sessizliğine güvenmem |
| **GPT 6.2 Astra** | Evre ve doğrulama güvenilirliği | Koşullu beta | **Evet, Manuel modda.** Pas geçme, kopma ya da yeniden açılıştan sonra listeye kendim karar veririm |
| **Gemini 4 Carbon** (Antigravity) | İlk kullanım, kokpit yükü | **Kritik düzeltme gerekli** | **Hayır, çevrimiçi uçuşta Otomatik modda bırakmam.** Telsizde sessiz susturulamıyor, pas geçmede güven kayboluyor. Çevrimdışı, Manuel modda yardımcı olarak bırakabilirim |
| **Claude Sonnet** (koordinatör, bağımsız değil) | Testler ve doğrulama | **Kritik düzeltme gerekli** | Test uçuşunda Manuel modda evet; yeni birine verilmez |

**Görüş ayrılığı ve ağır basan kanıt**
- **Karar:** Opus ve Astra koşullu beta dedi. Ortak kararı daha sıkı verdim, çünkü **B1'in kesin kanıtı (X6) onlar rapor verdikten sonra çıktı** ve bu yeni dağıtılacak sürümün gerilemesi. Opus Taxi'nin sessiz düşme riskini koddan görmüştü. Ayrılığı çözecek test: B1 ve B2 düzeldikten sonra aynı denetimler ve bir canlı Fenix uçuşu.
- **Gemini "ses tanıma modeli kurulu değil" dedi: yanlış.** Model 0.3.3 paketinde var. İlk kullanımla ilgili diğer noktaları (tuş yok, eşleme güveni yok) doğru.
- **Gemini standart sinyal eksikliğini evre motorunun hatası saydı.** Örnek veri eksikti ve bu benim düzenek kusurumdu. Eklentinin standart sinyalleri doğru vermemesi riski sürüyor; **canlıda** çözülür.
- **Gemini'nin yeni savları, doğrulanmadı:** X-Plane'de saniyede onlarca HTTP isteği ve bazı pushback durumlarında yine yanlış Taxi; Airbus yaklaşma listesinde "Auto brake Max" seçeneğinin yersizliği (operatör ve FCOM'a göre bakılmalı).
- Üç modelin aynı şeyi söylemesini kanıt saymadım. Bölüm 3'teki sonuçlar testten, "KOD" yazanlar koddan geliyor.

**Bağımsızlık sınırları:** Gemini bugün daha önce, ayrı bir konuşmada uygulamanın eski kodunu incelemişti. Yeni konuşmada ona bakmaması istendi, ama Antigravity'nin geçmişi kullanmadığını doğrulayamam. Antigravity "Turbo" modundaydı; yalnız rapor dosyasını yazması istendi. Astra ilk adımda paket dışında bir üst klasörün adlarını listelediğini ve o çıktıyı kullanmadığını bildirdi. Opus yeni bir alt ajandı. Komut satırındaki Gemini bu turda kullanılmadı.

## 7. Bir sonraki sürümde önce ne yapalım?

1. **Hiçbir checklist sessizce kaybolmasın (B1).**
   - **Fayda:** kalkışa teyitsiz gitmezsin.
   - **Kabul:** X5 ve X6'nın her durumunda Taxi, Line up'tan önce okunur ya da kalkıştan önce "tamamlanmadı" diye duyurulur. Takım inikken gerekli Landing de aynı kurala uyar.
2. **Pas geçme ve toparlanma (B2, B3).**
   - **Fayda:** en yoğun anda ve program kapanınca doğru listeye dönersin.
   - **Kabul:** dört pas geçme varyantında ikinci Approach ve Landing birer kez gelir. Sekiz kapanma anında son liste ve madde ya da doğru varış listesi önerilir. Tek işlemle "go-around" bildirilebilir.
3. **Dürüst doğrulama (B4).**
   - **Fayda:** "doğrulandı" duyunca neye güveneceğini bilirsin.
   - **Kabul:** plan CONF 2 iken 1+F kendiliğinden onaylanmaz; PWS okunmadan birleşik madde tam doğrulanmaz; veri yokken verilen onay işaretlenir.
4. **Çevrimiçi kokpit ve ilk kurulum (B5, B6).**
   - **Fayda:** ATC konuşurken tek düğmeyle susturursun.
   - **Kabul:** Bekle sessiz çalışır, yoke'a ve mini panele atanır. Yeni kullanıcı yardımsız tuş atar ve mikrofonu simülatör kapalıyken sınar.
5. **Canlı Fenix uçuşu (MSFS 2024, sonra 2020 ayrı).**
   - **Fayda:** ilk gerçek kanıt.
   - **Kabul:** her otomatik maddede kokpit konumu, ham okuma ve uygulama kararı yan yana kaydedilir. Pushback, bağlantı kopması ve ikinci yaklaşma da uçulur; `ucus-gunlugu.txt` saklanır.

Tetik anlarını değiştirmek (B8) senin onayını ister. Geçen raporda sorduğum altı listenin tik sorusu da hâlâ açık.

### Korunması gerekenler
- Kokpitten yalnız okuma.
- Doğrulanmış ters veride sesli onayın reddedilmesi; geçişin yalnız bilinçli tuşla olması ve işaretlenmesi.
- Doğrulanmamış eşlemeyle, donmuş ya da kayıp veriyle, duraklatmada ve sim hızı farklıyken kendiliğinden onay verilmemesi.
- Hiç sıfırdan farklı değer vermemiş eklenti değişkenine "kapalı" diye güvenilmemesi.
- Liste bitmeden bozulan maddenin yeniden açılması ("One item has changed").
- Atlanan maddeyle biten listenin bunu söylemesi.
- Normal pas geçmede iki listenin yeniden gelmesi.
- Desteklenmeyen uçakta açık uyarı ve genel liste.
- Örnek verinin belirgin etiketlenmesi.
- Her tetik kararını yazan yerel uçuş günlüğü.

## Kanıt dosyaları
`F:\Claude\CheckerenList\docs\degerlendirme_2026-11-27\`
- `kanit\`: ham çıktılar. Yanlış konum için `S_wrong.txt` ve `S_extra.txt`; normal, ara uçuş, çökme ve pas geçme için `DUZELTILMIS_...` dosyaları. `S_normal`, `S_midair`, `S_crash`, `S_goaround` modellerin gördüğü **düzeltme öncesi** hâllerdir.
- `ekranlar\`: paketli uygulamanın görüntüleri.
- `model_raporlari\`: üç modelin değiştirilmemiş raporları. Doğrulanmamış ve yanlış çıkan savlar içerir; geçerli sonuç bu rapordur.
- `test_programi\`: deneme programları ve modellere verilen görev.
