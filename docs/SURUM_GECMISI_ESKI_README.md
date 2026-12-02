# CheckerenList

Sanal pilotun yanında oturan, uçağa özel checklisti doğru zamanda okuyan ücretsiz yardımcı pilot.
Uçuş sırasında internet, hesap veya API anahtarı gerekmez. Simülatöre **hiçbir şey yazmaz**.

**Detaylı kılavuz:** [CheckerenList_Kilavuz.pdf](docs/CheckerenList_Kilavuz.pdf)

**0.6.9**, x64 SimConnect.dll dosyasını pakete ekler. Sağ üst checklist bildirimi ve mini panel seçilen monitörü hatırlar. Paket .NET 10 LTS çalışma zamanını, A320, A330, A350, 737 ve 777 profillerini ve 222 Eren ses kaydını içerir. Test sonuçları ve canlı uçuş kapsamı [uyumluluk matrisinde](docs/UYUMLULUK.md).

Özel kuralları düzenlemek için **Ayarlar → Checklist profilleri → Özel profil düzenleyicisi** yolunu izle.
Uçağı ve hazır zamanlamayı seç, profiline ad ver, istediğin checklistin kuralını düzenle ve **Kaydet ve etkinleştir**.
Kuralda uçuş safhası, telemetri, bekleme, sıra ve sesli başlatma seçilebilir. Sesli başlatma için bas-konuş açık ve
atanmış olmalı. Yalnız gecikmeyi düzenlemek, hazır akış komutlarını ve geçerli safhalarını korur. Canlı kontrol
ön koşulu ve temastan sonra kalan süreyi gösterir. Örnek uçuşu **Uçuş kaydında dene** ile önizleyebilirsin.
Kullanıcı profilleri yerel ayarlarda saklanır. **Tek motor taksiye izin ver** ayarı (varsayılan kapalı) açıldığında Airbus
After start ve Boeing Before taxi tek çalışan motorla ilerleyebilir; **Yeni bacak** düğmesi iniş/park sonrasında bekleyen
kapanış tekliflerini temizleyerek ikinci bacağı güç kesmeden hazırlar.

## Aç
[CheckerenList-0.6.9.rar](release/CheckerenList-0.6.9.rar) arşivini tamamen çıkar.
`CheckerenList-0.6.9\CheckerenList.exe` dosyasını çalıştır ve klasörün içeriğini birlikte tut.

Sim olmadan denemek için: **Örnek veri** sekmesi ▸ `fenix-yer-akisi` ▸ Başlat. Teklif çıkınca **Başlat**.

## Açılış, güncelleme, MSFS
- Her açılışta geliştirici kartı çıkar. MSFS başlattığında küçük hâli sağ altta, odağı almadan 12 sn görünür ve
  ana pencere küçültülmüş açılır.
- Açılışta `github.com/erencevikk/CheckerenList` sürümleri denetlenir (yalnız bilgi; indirme yok). Depo henüz
  yok, bu yüzden “yayımlanmış sürüm yok” yazar. Checklist akışı internete bağlı değildir.
- **MSFS ile başlatma:** Ayarlar ▸ Başlangıç. Yalnız `CheckerenList` kaydı yönetilir, değişiklikten önce yedek alınır.
- **MSFS bağlantısı** için paketli `SimConnect.dll` kullanılır. Daha önce başka bir yol seçtiysen **Ayarlar → Simülatör → Sonraki açılış seçimi** altında otomatik seçime dön ve CheckerenList'i yeniden başlat.
- Eski bir kopya açılırsa (MSFS eskisini gösterse bile) bilinen en yeni kopya açılır; MSFS kaydı ona yönlendirilir.
- Tuşlar klavyeden atanır; bas-konuş, telsiz PTT (sustur), Onayla ve Bekle ayrıca joystick/throttle düğmesine (128 düğmeye kadar) verilebilir.

## Uçak tanıma
Uçak klasöründen tanınır (boyama adı önemli değil): Fenix A319/A320/A321, PMDG 737/777, iFly 737 MAX 8/8200,
FlyByWire A320neo/A380X, FSLabs A319/A320/A321neo, microsoft-a320neo/a321/a330, iniBuilds A350/A340/A300, A400M, Headwind A330neo,
HorizonSim 787-9, ToLiss A321/A339, Laminar 737-800. Özel profiller: Fenix A320 ailesi, iniBuilds A320neo/A321, FlyByWire A32NX, FSLabs A321neo, ToLiss A321, iniBuilds A350-900/1000, PMDG 737 NG, iFly 737 MAX ve PMDG 777 ailesi. Diğerlerinde genel (yalnız pilot onaylı) checklist kendiliğinden seçilir.

## Uçuş Kayıtları, İniş Karnesi, ATC Dinleme, Mobil Checklist ve SimBrief OFP
- **Uçuş Kayıtları & İniş Karnesi (`Uçuş kayıtları` sekmesi):** SimConnect yüksek hızlı yaklaşma/teker koyma ölçümü ve pist geometrisi eşleşmesiyle 7 bileşenli `/100` iniş puanı (`Dikey hız`, `G`, `Touchdown bölgesi`, `Merkez hattı`, `Burun hizası`, `Yatış`, `Yunuslama`), son yaklaşma palye grafiği (`ft AGL` & `kt IAS`), GPS rota izi ve **Checklist Karnesi** üretir. `PilotPing` kayıtlarını tek tıkla salt-okunur içe aktarabilir ve CSV dışa aktarabilirsin.
- **ATC otomatik dinleme (`Ayarlar → Telsiz / ATC otomatik dinleme`):** `vPilot`, `xPilot`, `TrackAudio`, `Altitude` (`PilotUI`), `BeyondATC`, `SayIntentions`, `FSHud` veya `Pilot2ATC` ses ürettiği anda açık checklisti sessizce bekletir; konuşma bitince kaldığı maddeden devam eder.
- **Mobil Checklist (`📱 Mobil Checklist`):** Üst çubuktaki düğmeden açılan QR kodu aynı Wi-Fi ağındaki telefon veya tabletle okutarak canlı checklist ve kart ekranını dokunmatik olarak kullanabilirsin.
- **SimBrief OFP (`Ayarlar → SimBrief OFP` veya üstteki `Pilot ID` düğmesi):** Şifre veya ek program gerekmeden rakam Pilot ID veya kullanıcı adını sıfırdan girebilirsin (yayın/ekran görüntüsü gizliliği için varsayılan olarak `••••••` şeklinde gizlenir). Açılışta, yeni uçuşta, `Yeni bacak` başlatıldığında ve her 10 dakikada bir son OFP'yi kendiliğinden yeniler; blok yakıt, kalkış flapı, `V1/VR/V2` ve geçiş irtifasını (`TA/TL`) kokpit telemetrisiyle karşılaştırır.
- **PMDG SDK kontrolü:** PMDG 737 veya 777'de veri yayını kapalıysa **Otomatik Aç** ilgili ayarı `.bak` yedeğiyle etkinleştirir. A350 hatırlatıcısı MFD checklist menüsünün açılmasını izler. 777 ECL, SDK'nın bildirdiği liste tamamlanma durumunu da kullanır.

## Başlangıç
Ana akış **park alanında cold & dark** içindir. **Pistte** başlarsan (motorların durumu ne olursa olsun) veya
motorlar çalışırken başlarsan kalkış öncesi checklistler kendiliğinden gelmez; ilk gelen kalkıştan sonrakidir
(737'de After takeoff; A320'de ayrı bir After takeoff listesi olmadığından Approach). İptal edilen kalkıştan sonra da
gelmezler. Soldaki listeden istediğini elle başlatabilirsin. Pist bilgisi yalnız MSFS'ten okunur; X-Plane'de yalnız
motor durumuna bakılır.

## Bildirim modu ve Tandır düzeni

**Ayarlar → Bildirim modu → Kartı göster ve taşı** seçeneğiyle örnek kartı diğer monitöre sürükle. **Bildirim ekranı** listesinden de seçim yapabilirsin. CheckerenList tercihi hemen kaydeder. Ekran geçici olarak bağlı değilse kart ana ekranda görünür ve seçili ekran geri geldiğinde ona döner.
Canlı bildirim tıklamaları arkasına geçirir ve odak almaz. Özel tam ekran ve VR'da görünmez. **Mini paneli** başlığından sürüklediğinde kendi konumunu ayrıca saklar.

**Ayarlar > Airbus checklist zamanlaması:** “Tandır düzeni”, A320 ailesinin MSFS profillerinde ikinci bir tetik takımıdır
(`profiles/checklists/a32x.json` içindeki `timings.tandir`). Normal düzen aynen kalır. Bir uçağın okuyamadığı koşul
düşer; geriye koşul kalmazsa liste uzun yedek süreyi bekler. T.O CONFIG ve QNH/STD Fenix, iniBuilds ve FlyByWire profillerinde tanımlıdır.
Line up sırası önce gelirse Taxi hazır teklifi gösterilir. Taxi kendi koşuluyla veya pilotun seçimiyle açılıp
tamamlanınca hâlâ geçerli olan Line up gelir.

## Airbus A320 ailesi
A319/A320/A321 (ceo ve neo) için eklenti fark etmeden **aynı checklist** kullanılır: Fenix, FlyByWire,
microsoft/iniBuilds, FSLabs, ToLiss ve diğer A320 ailesi. İçerik `profiles\checklists32f.json` içindedir
(kaynak: kullanıcının `A32F Turkish.pdf` belgesi; 11 liste, 40 madde). Her profil yalnız hangi değeri nereden
okuduğunu söyler; okuyamadığı madde pilot onayı bekler. Kâğıtta boş bırakılan satırlarda (park freni, flap,
TCAS…) uygulama, doğrulanmış okumada kokpitte gördüğü cevabı söyler. **Departure change** elle başlatılır.
Belge üçüncü tarafa aittir: herkese açık dağıtımdan önce kullanım izni gerekir.
Yüklü uçaklar: [envanter](docs/ENVANTER.md).

**Pencerenin çarpısı** programı saatin yanındaki tepsiye indirir; kapatmak için tepsi simgesi ▸ Çıkış ya da penceredeki **Çıkış**.

## Checklistler ne zaman başlar
Güncel tablolar: [A32X tetikleri ve akış cümleleri](docs/A32X_TETIKLER.md) · [737 tetikleri](docs/B737_TETIK_ONERISI.md).

## Sesle checklist başlatma
Her modda, her aşamada: **konuşma tuşunu basılı tut, checklistin adını + “checklist” söyle, bırak.**
`cockpit preparation checklist` · `before start checklist` · `after start checklist` · `taxi checklist` ·
`departure change checklist` · `line up checklist` · `approach checklist` · `landing checklist` ·
`after landing checklist` · `parking checklist` · `securing checklist`

- Başka bir checklist açıksa o bırakılır, söylediğin başlar. Açık olanın adını söylersen ilerleme silinmez, soru tekrarlanır.
- Tuşa basınca yardımcı pilot susar. Aynı tuşla her modda cevap ve komutlar da söylenebilir.
- Yalnız tam ad sayılır. Mikrofon sim bağlıyken açık tutulur, ses yalnız tuş basılıyken işlenir; ses kaydedilmez.
- Bas-konuş kapalıysa (açık mikrofon) sesli komutlar yalnız “Sesli karşılıklı” modda çalışır.

## Sesli cevap kuralları
- Birden çok cevabı olan maddelerde (park freni, anti ice, flap, engine mode, TCAS, packs, auto brake) **cevabın
  kendisi** söylenir; “checked” geçmez. Her söz tek bir cevaba bağlıdır.
- Tek cevaplı maddelerde listedeki sözler ve “checked / confirmed” geçer.
- Liste bitince adıyla anons edilir (“Before start checklist complete.”). Tüm maddeler atlanırsa ayrı durum
  gösterilir ve tamamlanma bekleyen sonraki liste otomatik açılmaz.
- Güncel liste: [Cevap listesi](docs/CEVAP_LISTESI.md) · [Word](docs/CheckerenList_A32X_Cevaplar.docx).

## Mikrofonsuz kullanım
Ekrandaki ✓, mini panel veya **Ayarlar**'da atadığın “Onayla” tuşuyla ilerleyebilirsin. İstersen
**Tuş/düğmeyle onayda cevap** ayarını aç: onayladığında cevap senin kaydınla ya da bilgisayar sesiyle söylenir.
Sesle verdiğin cevap tekrar edilmez. Okuması doğrulanmamış çok cevaplı maddede uygulama konum uydurmaz, “Checked” der.

## Boeing 737
PMDG 737 (600/700/800/900) ve iFly 737 MAX aynı checklisti kullanır: `profiles\checklists737.json`
(kaynak: THY B737 NG Normal Checklist, LS.73.004 Rev 25 — üçüncü taraf belgesi, dağıtım için izin gerekir).
12 bölüm, 72 madde. `ifly-737max` profilinde MAX kokpitine özgü iniş takımı kolu (`Up`) ve AUTO konumu olmayan motor
başlatma anahtarları (`Continuous` / `Off`) ayrılmıştır; `pmdg-737` NG cevaplarını (`Up and off`, `Auto / Continuous`) korur.

**PMDG 737:** window heat, APU anahtarı, fasten belts, IRS, auto brake ve iniş takımı PMDG’nin veri yayınından okunur (yalnız okuma);
`737_Options.ini` içinde `[SDK] EnableDataBroadcast=1` gerekir. Fasten belts AUTO konumunda okunmaz.
[Cevap listesi](docs/CEVAP_LISTESI_B737.md) · [Word](docs/CheckerenList_B737_Cevaplar.docx) · [kayıt listesi](docs/KAYIT_LISTESI_B737.md) · [tetikler](docs/B737_TETIK_ONERISI.md) · [A32X tetikleri ve akış cümleleri](docs/A32X_TETIKLER.md)

**v0.3.1:** doğrulanmamış bir okuma cevaptan farklı görünürse uygulama bir kez “Negative. Please check.” der; ikinci cevap kabul edilir.

**v0.3.2:** bas-konuş isteğe bağlı olarak joystick / yoke / throttle düğmesine de atanabilir (Ayarlar ▸ Joystick bas-konuş; cihaz başına ilk 32 düğme).

**v0.3.3:** eklenti pushback’i artık taksi sanılmıyor (MSFS `VELOCITY BODY Z` ile geri hareket; veri yoksa pushback’ten sonra bir duruş ya da 12 kt üstü hız gerekir). Sırada bekleyen evre/süre tabanlı liste öncekinin hemen arkasından okunmuyor, anı geçen okunmuyor. Pas geçmede bayat liste siliniyor; ikinci bacakta Approach artık kilitlenmiyor. Her kararın nedeni `ucus-gunlugu.txt` dosyasına yazılıyor. Tetik anları ve işaretler değişmedi.

**v0.3.4:** v0.3.3’te sırada bekleyen bir liste (ör. Taxi), sonraki listenin anı gelince (iniş ışığı → Line up) uyarısız siliniyordu. Artık silinmiyor: beklemesi biter, önce o, ardından sonraki okunur.

**v0.3.5:** Landing artık pas geçmede ve yeniden açılışta kaybolmuyor: takım inik kalmışsa yaklaşmada Approach’tan sonra gelir; pas geçmede açık kalan yaklaşma/iniş listesi kapatılıp yeniden kurulur; yumuşak pas geçme (en alçak noktadan 500 ft tırmanış) de algılanır.

**v0.3.6:** uçuştan sonra yerde yeniden açılan uygulama varışı sürdürür (After landing, Parking, Securing). Süren uçuş `ucus-durumu.json` dosyasına yazılır; yalnız yerde, 20 dakika ve 5 NM içinde, aynı uçak ve profilde kullanılır.

**v0.3.7:** “Bekle” artık sessiz (ATC konuşurken “Holding.” demiyor); mini panelde ⏸ / ▶ düğmesi var.

**v0.3.8:** birden fazla doğru konumu olan maddeler pilotun cevabını bekler; veri yokken verilen onay işaretlenir; Line up okunmamış Taxi’den önce gelmez; A32X Parking iki motor durunca gelir; joystick’e Onayla ve Bekle; uçuş evresi tıklanarak düzeltilir / pas geçme bildirilir; havada yeniden açılışta bitmiş liste tekrarlanmaz; ilk kurulum uyarısı.

**v0.3.9:** tanıyıcı emin olamadığında ne duyduğunu gösterir (kabul etmez, günlüğe yazar); flap cevaplarında “flap one …” da kabul edilir. Küçük Vosk modelinde “config” sözcüğü yoktur: “flaps …” denir.

**v0.4.0:** “Checklist kartı” sekmesi: bütün listeler ve cevaplar kâğıt kart gibi, isteğe bağlı olarak söylenebilecek sözlerle; salt okunur.

**v0.4.1:** penceredeki “Çıkış” düğmesi kapatmadan önce soruyor (varsayılan Hayır).

**v0.4.5:** Checklist kartından etkin uçağın listesi başlatılabilir. Açık listeyi değiştirmeden önce sorulur.
Kopma ve ses çıkışı hatasında Yalnız oku bekler. Yerel uçuş günlüğü cümle, güven puanı, onay, ret ve tetik bilgisi yazar.

## Modlar
| Mod | Ne yapar |
|---|---|
| Otomatik yardımcı pilot | Soruyu okur; **doğrulanmış** eşlemeden uygun değeri görürse cevabı söyleyip ilerler. Uygun değilse madde açık kalır; okunamıyorsa veya eşleme doğrulanmadıysa onay ister |
| Sesli karşılıklı | Cevabını bekler (bas-konuş). “Set / Checked / On …”, “tekrarla, bekle, devam et, geri al, atla”. Ses modeli gerektirir (aşağıda) |
| Manuel | Ekrandan veya klavye tuşuyla tikle |
| Yalnız oku | Soru + cevap okunur; geçmişe “okundu” yazılır, “doğrulandı” yazılmaz |

Güvenilir telemetri “uymuyor” derken onaylarsan uygulama bir kez uyarır; ikinci onay kabul edilir ve geçmişte
“telemetri uyuşmadı” diye işaretlenir.

## Eşlemeyi doğrulama (Sinyal testi)
Her eklenti değişkeni başlangıçta doğrulanmamıştır. Canlı simde **Sinyal testi** sekmesinde kumandayı iki yöne
oynat, değer doğru değişiyorsa **Doğru çalışıyor** de. Onay uçak profili + simülatör + değişken + birim için saklanır.

## Ses
- Yerel Windows sesi (internetsiz) cümleleri bir kez üretip `%LOCALAPPDATA%\CheckerenList\tts` içine alır.
- Senin kaydın `recordings\<ad>.wav` önceliklidir: [ses kayıt akışı](docs/SES_KAYIT.md).
- Ses çıkışı, mikrofon, ses düzeyi, hız ve **Kulaklık / interkom efekti** Ayarlar'da ayrı seçilir; varsayılan olarak **Kokpit interkom (Bose / modern kulaklık)** açık gelir (ham WAV dosyaları değişmez, istersen **Doğal ses** veya **Klasik dar bant** seçebilirsin).
- Yerel deneme paketi Vosk geniş İngilizce dinamik gramer modelini (`vosk-model-en-us-0.22-lgraph`, Apache 2.0) içerir;
  `config`, `detent`, `rto` ve `chocks` doğrudan tanınır. Küçük model (`vosk-model-small-en-us-0.15`) yedek olarak desteklenir.
  Ayarlar'dan farklı bir model klasörü seçilebilir. Açık madde ve checklist kartı, yüklü modelin sözlüğünde
  yer alan söylenebilir karşılıkları gösterir. Özel komutta eksik kelime varsa düzenleyicide belirtilir.
- Sesli mod için Ayarlar'da **bas-konuş tuşu ata** ve **mikrofonu seç**; seviye çubuğu konuşunca oynamalı.
  Şimdilik yalnız İngilizce cevap ve komutlar tanınır ([ölçüm](docs/UYUMLULUK.md)).

## Profiller
`profiles\*.json`: checklist, sinyal eşlemesi, tetikleme koşulu ve kaynak bilgisi. Kendi dosyanı
`%LOCALAPPDATA%\CheckerenList\profiles` içine koy (aynı `id` yerleşiği değiştirir). Bir madde:

```json
{ "id": "beacon", "challenge": "Beacon?", "response": "On",
  "challengeAudio": "q_beacon", "responseAudio": "a_on", "accept": ["on", "açık"],
  "verify": { "signal": "fenix.beacon", "op": "eq", "value": 1 } }
```
`verify` yoksa madde pilot onayı ister. Hatalı profil yüklenmez, nedeni alt çubukta yazar.
PMDG ve genel profillerin metinleri özgün kısa örneklerdir. Yalnız simülasyon içindir.

## Geliştirme

.NET 10 SDK 10.0.115 veya güncel bir .NET 10 SDK gerekir.
```powershell
dotnet run --project F:\Claude\CheckerenList\tests\CheckerenList.Tests
```
```powershell
pwsh F:\Claude\CheckerenList\tools\yayinla.ps1
```
Belgeler: [mimari](docs/MIMARI.md) · [PilotPing incelemesi](docs/PROJE_INCELEMESI.md) ·
[uyumluluk](docs/UYUMLULUK.md) · [ekip ve incelemeler](docs/EKIP.md)
