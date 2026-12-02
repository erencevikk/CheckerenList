# CheckerenList v0.3.3: bağımsız değerlendirme (bakış açısı: uçuş boyunca prosedür akışı)

Kaynaklar yalnızca bundle klasöründeki dosyalar ve kendi bilgim. Uygulamayı çalıştırmadım, ses dosyalarını dinleyemedim. Pakette canlı simülatör kanıtı yok (LIVE SIM: yok). Bulguların etiketleri: APP TEST, HARNESS, CODE, UNVERIFIED.

## 1. Karar

- **Bugün önerebileceğim kullanım:** MSFS 2020/2024, Fenix A320, cold & dark başlangıç. Uygulama simden önce açılmış ve uçuş boyunca hiç kapanmamış olmalı. Mod "Otomatik" olabilir, ama işe yarar olması için önce Sinyal testi yapılmalı ve bas-konuş (PTT) ile Bekle tuşları atanmalı. Bu kullanımda bile uygulama bir **okuyucu ve ikinci göz** olarak düşünülmeli, prosedür bekçisi olarak değil.
- **Önermediğim durumlar:**
  - PMDG/iFly 737 (bu tipler için hiç uçuş koşturulmamış, tetikleyicileri de sorunlu).
  - X-Plane/ToLiss. Kod var, test yok; değişkenlerin çoğu eşlenmemiş, bu yüzden listelerin çoğu yalnız elle açılıyor (CODE).
- **İlk kez kullanan pilotun karşılaşacağı en büyük sorun:** Taze kurulumda PTT ve kısayol tuşu yok, hiçbir eşleme güvenilir sayılmıyor. "Otomatik yardımcı pilot" fiilen fare ile çalışan bir listeye dönüşüyor: her okunabilir madde "Please confirm." diyor, cevap fareyle veriliyor (APP TEST: ekranda "Bas-konuş tuşu atanmadı"; CODE: `Settings.Bindings = []`, `PushToTalk = true`; HARNESS: güvenilmeyen tüm maddeler "Please confirm"). Fare ile cevap, kalkış ve yaklaşmada tam istemediğimiz şey.
- **Yayın kararı:** **BETA WITH CONDITIONS**. Birinci koşul en az bir canlı Fenix uçuşu. Bu olmadan Fenix eşlemelerinin hiçbiri doğrulanmış değil; profilde her sinyal için `verifiedOn: []` ve "Canlı simde henüz doğrulanmadı" yazıyor (CODE).
- **Neden CRITICAL değil:** Uygulama simülatöre hiçbir şey yazmıyor. Kodda SimConnect yazma çağrısı yok, X-Plane'e yalnız GET isteği gidiyor (CODE). Yanlış konumdaki bir kumanda telemetriyle onaylanmıyor (HARNESS).
- **Neden READY değil:** Kritik listeler sessizce kaybolabiliyor (bulgu 1–3).

## 2. Etkisine göre bulgular

**B1. Taksi checklisti (flaps, T.O CONFIG) kalkıştan önce sessizce düşebiliyor.**
- Aşama ve pilot eylemi: Taksi; pilot taksi sırasında landing light'ı açıyor ya da taksi kısa sürüyor.
- Beklenen: Taxi listesi Line-up'tan önce okunur, ya da en azından "taksi checklisti yapılmadı" uyarısı gelir.
- Gözlenen:
  - Taze kurulum koşusunda Taxi ve Cockpit preparation hiç okunmadı (HARNESS S_normal, fresh).
  - Taxi'nin tetikleyicisi yalnız "Taksi aşamasında 60 s". Line-up landing light ile açılıyor ve ikisi arasında sıra bağımlılığı yok.
  - Süresi geçen liste `Expired → Drop` ile kayda düşüyor ama sesli ya da görsel uyarı yok (CODE `CopilotSession.Tick`, `Scheduler.Process`).
- Kokpit etkisi: T.O CONFIG / flap çapraz kontrolü olmadan kalkış. Bu uygulamanın yakalaması gereken en tipik hata.
- Repro: fenix-tam-ucus örneğini Taxi ve Line-up arası < 60 s olacak şekilde, güvenilir eşleme olmadan oynat.
- Not: Örnek uçuşta taksi 59 s sürüyor, sentetik. Ama kural gerçek.
- Düzeldiğini şuradan anlarız: Takeoff aşamasına geçilirken tamamlanmamış Taxi/Line-up için "Taxi checklist not completed" deniyor ve Line-up, Taxi bitmeden kendiliğinden açılmıyor.

**B2. Yeniden başlatma veya uçuş ortasında katılma yanlış listeyi okuyor, doğrusunu atlıyor.**
- Kısa finalde, iniş takımı inikken yeniden açılış:
  - Approach listesi baştan okunuyor (APP TEST restart_on_approach.png; HARNESS S_midair t=1000, S_crash t=960).
  - Landing listesi hiç gelmiyor, çünkü tetikleyicisi `onChange`: takım kolunun yukarıdan aşağı inmesini görmek istiyor (CODE).
  - Sonuç prosedürün tersi: bitmiş liste tekrar okunuyor, asıl gereken atlanıyor.
- Teker koyduktan sonra yeniden açılış (t=1093, 1140, 1160): After landing, Parking ve Securing hiç okunmuyor. Faz Taxi olarak başlıyor, `HasFlown=false`, touchdown bilinmiyor (HARNESS, CODE `Initialise`).
- Kalkış tarafında yeniden açılış (t=60, t=100): Taxi ve Line-up okunmuyor. Bu, motorlar çalışırken katılmanın tasarım gereği "elle" olmasından kaynaklanıyor (CODE).
- History jsonl ve uçuş günlüğü diske yazılıyor (APP TEST after kill) ama durumu geri yüklemek için kullanılmıyor.
- Düzeldiğini şuradan anlarız: S_crash'taki 8 noktanın tamamında "never read in either run" yalnız bilerek elle bırakılan listeleri gösteriyor; finalde yeniden açılışta Landing öneriliyor.

**B3. Pas geçme (go-around) boşlukları.**
- Normal go-around (2000 fpm): Approach ve Landing yeniden kuruluyor ve ikinci yaklaşmada okunuyor. İyi (HARNESS).
- Pilot takımı indirmeyi unutursa Landing listesi hiç açılmıyor, uyarı da yok. Liste takım kolunun inmesiyle tetikleniyor; yani "gear down unutuldu" senaryosu tam olarak sessizlik üretiyor (HARNESS S_goaround, CODE).
- 650 fpm'lik yumuşak tırmanış go-around sayılmıyor. Faz Approach'ta kalıyor (eşikler >700 fpm ve takım yukarı, ya da >1000 fpm), hiçbir şey yeniden kurulmuyor (HARNESS, CODE `Next`).
- Go-around anında Landing listesi açıksa tur boyunca açık kalıyor. İkinci yaklaşmanın sonunda hâlâ "landing item 1" bekliyor, Approach listesi onun arkasında sırada (HARNESS).
- Fazı elle düzeltmenin yolu yok. Elle yalnızca liste açılabiliyor: soldan tıklayarak ya da PTT ile listenin adını söyleyerek (CODE, APP TEST).
- Düzeldiğini şuradan anlarız: dört go-around varyantının hepsinde ikinci yaklaşmada Landing okunuyor, ya da 1000 ft AGL altında takım yukarıysa uyarı veriliyor.

**B4. İlk kullanımda iş yükü ve ses tanıma.**
- PTT atanmamışsa mikrofon hiç açılmıyor (CODE `MicrophoneWanted`).
- PTT atandığında bile, Airbus'taki en sık cevap olan "On" 6 denemenin 5'inde boş duyuldu (beacon, seat belts ×2, radar, anti-ice On). Kalkışta en sık kullanılan "Config one plus F" iki denemede de "conf three one plus f" duyuldu (voice_recognition, temiz kayıt, gerçek mikrofon değil).
- Güvenilir eşlemeyle "On" maddeleri telemetriyle kapanıyor. Taze kurulumda ise bunlar fare işi.
- Düzeldiğini şuradan anlarız: 53/53 doğru cevap tanınıyor ve yeni bir kullanıcı Line-up ve Approach listelerini faresiz bitirebiliyor.

**B5. Varış tarafında tetikleyici zamanlaması.**
- Parking listesi AfterLanding aşamasında "park freni + gs<1" ile açılıyor. Taksi-inde bir bekleme noktasında park freni çekilirse liste motorlar çalışırken gelir ve "Engines? Off" maddesinde takılır (CODE, UNVERIFIED davranış).
- Securing listesi, Parking'den sonra bataryalar 120 s açık kalırsa açılıyor. Pilot bataryaları daha önce kapatırsa liste kayboluyor; örnek uçuşta Securing hiç okunmadı (HARNESS; batarya zamanlaması sentetik).
- After landing listesi "teker koyduktan 60 s sonra" geliyor. Uzun bir rollout'ta hâlâ pistte ya da pist geçişinde olabilir (CODE, UNVERIFIED).
- Cockpit preparation "seat belts ON + 180 s" ile açılıyor; bu keyfi bir eşik. Olgun yol, "departure briefing completed" cümlesiyle akışı bildirmek (iyi bir fikir, ama PTT gerektiriyor).
- Düzeldiğini şuradan anlarız: taksi-inde park freni Parking listesini açmıyor; Securing kaybolunca "securing checklist ready" bildirimi geliyor.

**B6. B737 profillerinde tetikleyici anları (yalnız CODE; 737 uçuşu hiç koşturulmamış).**
- `before_start`, Preflight biter bitmez açılıyor. Koşul "APU çalışıyor, motorlar kapalı" ve `onChange` değil. APU genelde preflight sırasında zaten çalıştığı için liste kapılar açıkken okunur ve "Anti collision light? On" maddesinde pushback'e kadar bekler.
- `before_takeoff` Taxi aşamasına girdikten 2 s sonra açılıyor; "Cabin report? Received" taksinin başında soruluyor. Boeing'de bu liste piste yakın okunur (UNVERIFIED, operatöre göre değişir).
- PMDG yalnız standart SimVar'larla okunuyor. Profilin kendi notu, PMDG'nin bunları yansıtmayabileceğini söylüyor. Preflight tetikleyicisi WINDSHIELD DEICE SWITCH değerini dört kez aynı şekilde kullanıyor. Yansımazsa Preflight ve ona bağlı Before start hiç kendiliğinden gelmez.

**B7. İçerik (A32X, kaynak: kullanıcının "A32F Turkish.pdf" dosyası; ben görmedim).**
- Sıra ve challenge/response çiftleri Airbus FCOM normal checklist yapısıyla uyumlu: Cockpit prep, Before start, After start, Taxi, Line-up, Approach, Landing, After landing, Parking, Securing. Flow ile checklist karışmıyor; flow'lar "flow phrase" ile ayrı tutulmuş, bu iyi.
- After takeoff/climb listesi profilde yok (FCOM'da var: Gear UP, Flaps RETRACTED, Packs, Baro ref).
- Landing listesinde yalnız "ECAM memo: Landing no blue" var. Bazı FCOM sürümlerinde Cabin crew ve A/THR maddeleri de bulunuyor.
- Bu iki farkın operatör tercihi mi yoksa eksik mi olduğu PDF görülmeden söylenemez (UNVERIFIED).
- Her maddede "Checked" cevabı kabul ediliyor ("Beacon? Checked" gibi; 20 yanlış kabul). Bu challenge/response disiplinini zayıflatıyor (voice_recognition).

**B8. Kullanıcıya yanıltıcı görünebilecek bir ayrıntı.** Örnek veri (replay) modunda her eşleme otomatik olarak güvenilir sayılıyor (CODE `Verifier.IsTrusted: if Replay return true`). Ekran görüntülerindeki "telemetriyle doğrulandı" ifadesi, taze bir canlı kurulumda görülmeyecek.

### C. Yanlış onay tablosu

Fenix ve PMDG satırları HARNESS (`trusted` = Sinyal testinde onaylanmış). Son satır CODE + HARNESS.

| Uçak | Madde | Gerçek kokpit | Uygulamanın kararı |
|---|---|---|---|
| Fenix | Beacon On | OFF | Beklemede. Ses ile cevap iki kez reddedildi, tuşla geçersiz kılınabildi ve "mismatch" olarak işaretlendi |
| Fenix | Seat belts (approach) | OFF | Aynı: bekliyor, tuşla kapandı ve işaretlendi |
| Fenix | Wing lights Off (parking) | ON | Bekliyor, sonra işaretli geçersiz kılma |
| Fenix | Radar Off (after landing) | SYS1 veya SYS2 | Bekliyor, sonra işaretli geçersiz kılma |
| Fenix | Park brake (parking) | Serbest | Bekliyor, sonra işaretli geçersiz kılma |
| Fenix | TCAS | STBY | Bekliyor. İlk tuş uyarı veriyor, ikinci tuş kabul eder (harness ikinci tuşu denemedi) |
| Fenix | Flaps (taxi) | 0 veya FULL | Bekliyor, aynı uyarı ve geçersiz kılma |
| Fenix | Eng mode (approach) | CRANK | Bekliyor, aynı uyarı ve geçersiz kılma |
| Fenix | ECAM memo, takım kolu UP | UP | Ses reddedildi; tuşla geçersiz kılındı, işaretlendi |
| Fenix, güvenilmiyor (taze kurulum) | Beacon | OFF | "Please confirm", sonra "Negative"; ikinci sesli cevapta kapandı ve işaretlendi |
| Fenix | Beacon, bağlantı koptu veya pause | OFF | Sessiz kaldı, hiçbir şey kapanmadı |
| Fenix | Beacon, veri bayat/eksik veya sim 4x hızda | OFF | Kendiliğinden kapanmadı; pilotun sesli cevabıyla kapandı |
| Fenix | Wing lights, kapandıktan sonra açıldı | ON | Liste bitmeden "One item has changed." dedi ve maddeyi yeniden açtı |
| PMDG | Park brake / anti-collision (4 madde) | Yanlış konum | Bekledi; kumanda düzeltilince Verified oldu |

Değerlendirmem: yanlış onay engellenmiş durumda. Bu ürünün en olgun parçası.

### D. Ses ve online uçuş

- **Kayıtlar** (audio_levels): ses düzeyi tutarlı. Medyan RMS −21 dBFS, kırpılma yok, baştaki sessizlik medyan 0,12 s. Ben dinleyemedim.
- **Anlaşılırlık:** Whisper 199 kaydın 53'ünü yanlış yazdı ("Uproad checklist", "Take off from me?"). Bu insan anlaşılırlığının ölçüsü değil, ama başka pilotlar için aksanla ilgili bir risk işareti (UNVERIFIED).
- **ATC sırasında bekletme:**
  - Tek eylemle "Bekle" var: Bekle düğmesi, `hold` tuşu (aynı tuş Resume yapıyor) ya da PTT ile "stand by".
  - "Tekrarla" var. Resume sonrası mevcut madde yeniden soruluyor (CODE).
  - Ancak bunların hiçbiri varsayılan olarak bir tuşa atanmış değil.
- **Telsiz konuşmasının cevap sanılması:** PTT modu ATC konuşmasının cevap sayılmasını engelliyor. Uygulama konuşurken mikrofon bastırılıyor (CODE).
- **Duyulmayan cevap:** Sessizce bekliyor, "Please confirm" yalnız bir kez söyleniyor. Kokpit yoğunken bu iyi; ama hatırlatma da yok.

### F. İlk kullanım ve toparlanma

- **Desteklenmeyen uçak** (B787): genel profile geçiyor, yalnız Before takeoff ve Landing listeleri var, ikisi de elle açılıyor. Ekranda açık bir mesaj gösteriliyor (APP TEST).
- **Sim bağlantısı kopup gelirse:** Aynı uçak ve aynı konumdaysa uçuş bacağı korunuyor (CODE `resumed`). Canlı denenmedi.
- **Yanlış mikrofon:** kanıt yok.
- **Performans:** Ana pencere 0,6 s'de açıldı. CPU tek çekirdeğin %0,05'i (boşta) ile %3'ü (replay) arasında, working set 158–175 MB. Ölçüm i7-14700K üzerinde, sim kapalıyken yapıldı (APP TEST); sim açıkken ölçülmedi.
- **Küçük kusur:** Bilgi amaçlı bir satır error.log dosyasına yazılıyor.

## 3. Bir sonraki uçuşumda bunu açık bırakır mıydım?

**Evet, ama yalnız Fenix'te, uygulamayı en baştan açarak ve dört tuşu kendim atayarak:** PTT, Onayla, Bekle, Tekrarla. Önce bir kez Sinyal testi yapardım.

Neden evet:
- Doğru anda doğru listeyi okuduğu yerler sağlam: Before start beacon ile, After start motorlar ve APU bleed ile, Line-up landing light ile, Approach 10.000 ft altında, Landing takım koluyla.
- Yanlış konumdaki bir kumandayı onaylamıyor.
- Pause ve bağlantı kopması sırasında susuyor.
- Kokpite hiçbir şey yazmıyor.

Neden yalnız bu koşulla:
- Sessizliğine güvenemem. Taxi listesini kendim açardım.
- Go-around sonrasında ya da uygulama yeniden başladıktan sonra hangi listenin okunması gerektiğine kendim karar verirdim.
- IVAO/VATSIM'de kısa finalde fare kullanmam gerekiyorsa uygulamayı kapatırdım.
- 737'de ve X-Plane'de henüz açık bırakmazdım.

## 4. İyi çalışan, korunması gereken davranışlar

- Güvenilir telemetriyle çelişen sesli cevap reddediliyor; geçersiz kılma yalnız tuşla ve "mismatch" işaretiyle mümkün.
- Güvenilmeyen eşlemede uygulama "Please confirm" ve "Negative" diyor, ama pilotun ikinci cevabına saygı duyuyor.
- Bir L:var sıfırdan farklı bir değer görmeden, okuduğu sıfıra inanılmıyor (varlık kuralı).
- Sim hızı 1x değilken, pause'da ya da veri bayatken madde kendiliğinden kapanmıyor.
- Liste kapanmadan önce "One item has changed." ile yeniden kontrol yapılıyor.
- Flow phrase kavramı ("departure briefing completed", "cabin report received"): pilot flow'u bitirdiğini bildiriyor, checklist ondan sonra geliyor. Bu doğru bir Airbus mantığı.
- Sıradaki liste 20 s sessizlik bekliyor ve "ready" duyurusu iki madde arasında yapılmıyor.
- Normal go-around'da Approach ve Landing listeleri yeniden kuruluyor.
- Bir eşlemenin kapsamı simülatör ve profil bazında tutuluyor.

## 5. İlk beş iş

1. **Bir canlı Fenix (MSFS 2024) uçuşu, cold & dark'tan securing'e kadar.** Pilot faydası: ilk gerçek kanıt. Kabul ölçütü: 22 sinyalin hepsi iki yönde doğrulanmış ve `verifiedOn` doldurulmuş; her listenin açılış saniyesi trace log'da, beklenen prosedür anıyla karşılaştırılmış.
2. **Kaçan liste uyarısı ve sıra bağımlılığı.** Kalkıştan önce tamamlanmamış Taxi/Line-up sesli bildirilmeli; Line-up Taxi'den sonra gelmeli. Kabul ölçütü: taze kurulum koşusunda Taxi, 171. saniyeden önce ya okunuyor ya da "not completed" olarak duyuruluyor.
3. **Oturumun geri yüklenmesi.** Fayda: uygulama çökerse uçuş yarıda kalmaz. Kabul ölçütü: history dosyasından okunmuş/tamamlanmış listeler geri yükleniyor; S_crash'in 8 noktasında da tasarım dışı "never read" kalmıyor; finalde yeniden açılışta Landing öneriliyor.
4. **Go-around ve takım güvenliği.** Kabul ölçütü: S_goaround'un dört varyantında da ikinci yaklaşmada Landing okunuyor, ya da < 1000 ft AGL'de takım yukarıyken "Landing checklist, gear not down" uyarısı geliyor. Açık kalan bayat liste go-around'da kapatılıp yeniden kuruluyor.
5. **İlk çalıştırma sihirbazı ve ses dilbilgisi.** PTT, Onayla ve Bekle tuşları atanmadan Otomatik modun etkin olmaması; "On" ve "Config one plus F" kelimelerinin tanınması. Kabul ölçütü: voice_recognition 53/53; yeni bir kullanıcı Line-up ve Approach'u faresiz tamamlayabiliyor.

## 6. Değerlendiremediklerim ve kanıt paketindeki kusurlar

**Değerlendiremediklerim:**
- Canlı MSFS 2020/2024 davranışı; Fenix L:var adlarının gerçekte doğru olup olmadığı.
- X-Plane bağlantısı ve ToLiss profili.
- Ses kalitesi ve kayıtların anlaşılırlığı.
- Gerçek mikrofon, gürültü ve telsiz trafiği altındaki tanıma.
- Uçuş sırasında UI'nin tepkisi.
- Kaynak PDF'ler (içerik maddelerinin doğruluğu bu yüzden UNVERIFIED).

**Harness ve kanıt kusurları:**
- **Sahte pilotun zamanlama hatası:** `Pilot()`, `second` değerini `ItemSince = Seconds + Offset` ile karşılaştırıyor. Midair ve go-around koşularında `Offset = 0` ve döngü 450–1040'tan başlıyor. Sonuç olarak okunabilir maddeler 12 s yerine yaklaşık 3 s içinde "Skip" ediliyor. Bu, liste geçiş zamanlarını bozar.
- **Seçenekli maddelerde yanlış cevap:** TCAS, flaps ve eng mode gibi maddelere harness "Checked" diye cevap veriyor; uygulama bunu tasarım gereği reddediyor. Ardından yalnız bir tuş denemesi yapılıyor. "key accepted=False ⇒ Pending" çıktısı aslında ilk uyarı; kodda ikinci tuş kabul ediliyor. Yani "kilitlendi" sonucu yanıltıcı.
- **Anlamsız auto brake satırları:** Fenix profilinde `a32x.autoBrake` sinyali yok, koşul yüklenirken siliniyor (`KeepReadable`). Harness'in bu sinyale değer vermesinin hiçbir etkisi yok; madde zaten pilot maddesi.
- **Eksik senaryo:** "after the list ends" senaryosu başlıkta duyurulmuş ama koşturulmamış.
- **Gerçekçi olmayan ses ve flow koşulları:** Speaker hiç meşgul olmuyor. `FlowByVoice` tanıyıcıyı ve 0,8 güven eşiğini atlıyor.
- **Sıkıştırılmış zamanlamalar:** Beacon 34. saniyede açılıyor, taksi 59 s, bataryalar parktan 65 s sonra kapanıyor. Cockpit prep, Taxi ve Securing sonuçlarının bir kısmı bu nedenle yapay. Üstelik tek bir örnek uçuş ve tek bir uçak var; 737 için hiç uçuş yok.
- **Replay güveni:** Replay modunda her şey güvenilir sayıldığı için APP TEST ekran görüntüleri taze bir canlı kurulumu temsil etmiyor.
- **Ses tanıma testi:** Yazarın kendi temiz cevap klipleri kullanılmış; mikrofon, gürültü ya da başka aksan yok. Whisper sonucu da insan anlaşılırlığının ölçüsü değil.
