# CheckerenList — Üç Şapkayla Derinlemesine Değerlendirme Raporu
*(Havayolu Pilotu · Sıkı Simülatör Oyuncusu · Kıdemli Yazılım Mühendisi)*

Bu rapor, `0.4.6-preview.3` durumundaki **CheckerenList** projesini kaynak kodu, checklist/profil JSON sözleşmeleri, ses tanıma ve seslendirme katmanı, donanım girdileri ve gerçek kokpit operasyonları üzerinden üç ayrı uzman gözüyle değerlendirir.

---

## 1. Genel Karne ve Pazar Konumu

| Perspektif | Puan | Kısa Hüküm |
| :--- | :---: | :--- |
| **Kıdemli Yazılım Mühendisi** | **8.4 / 10** | Salt-okur güvenlik sınırı, `L:` değişkeni varlık kanıtı, sıfır global kanca (`no-hook`) ve 171 senaryoluk çekirdek doğrulama çok olgun; ancak Git yokluğu, üçlü zamanlama katmanı ve prosedürel WPF arayüzü teknik borç biriktiriyor. |
| **Sıkı Simülatör Oyuncusu** | **7.6 / 10** | Ücretsiz, çevrimdışı, odak çalmayan köşe bildirimi ve kendi sesinle çalışma harika; fakat küçük Vosk modelinin `"config"`, `"rto"`, `"detent"` kelimelerine sağır olması, VATSIM/IVAO telsiz susturma eksikliği ve 32-düğme joystick sınırı canlı uçuşta sürtünme yaratır. |
| **Havayolu Pilotu (CRM / SOP)** | **7.2 / 10** | Kağıt kart sadakati ve yanlış şalterde uyaran PM (Pilot Monitoring) mantığı çok doğru; ancak varsayılan otomatik tetiklerin pilotun iş yükü en yüksek anlarda kendiliğinden konuşmaya başlaması, tek motor taksinin kilitlenmesi ve 737 NG/MAX farkları gerçek hat operasyonuna ters düşüyor. |

> [!TIP]
> **Stratejik Boşluk:** Piyasada **FS2Crew** (€30–35, uçak başına ayrı satılır ve şalterlere müdahale edip eklenti güncellemelerinde sık bozulur), **Multi Crew Experience** (ağır ve eski arayüzlü) ve **SayIntentions** (aylık abonelikli, bulut/internet bağımlı) arasında; **ücretsiz, çevrimdışı, uçağa dokunmayan ama kokpiti gerçekten okuyan modern bir PM (Pilot Monitoring) aracı** boşluğu var. CheckerenList tam bu boşluğa oturuyor.

---

## 2. Neleri Gerçekten Çok Güzel? *(Kesinlikle Korunması Gerekenler)*

1. **"Asla Kokpite Yazmaz" Prensibi ([Engine.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.Core/Engine.cs#L48-L50)):**
   Gerçek havayolunda da checklist bir *yapılacaklar listesi (do-list)* değil, yapılmış akışın *doğrulama listesidir (check-list)*. Uygulamanın şalter oynatmaya çalışmak yerine yanlış konumda *"Negative"* diyerek pilotu uyarması hem CRM ruhuna %100 uygun hem de uçak güncellemelerine karşı kırılmaz bir mimari sağlıyor.
2. **Üç Kademeli Telemetri Güvenliği ([Verification.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.Core/Verification.cs#L31-L94), [Verification.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.Core/Verification.cs#L148-L169)):**
   MSFS SimConnect'in var olmayan `L:` değişkenleri için `0` döndürmesi tuzağını `SignalMemory` (sıfır dışı ham kanıt görmeden `0`'a inanmama), `ITrustStore` (simülatör + uçak + dönüşüm bazlı kullanıcı onayı) ve `StabilityGate` (anlık sıçramalara karşı kararlılık kapısı) ile çözmek çok üst düzey bir mühendislik.
3. **Kısıtlı Vosk Grameri + Akustik Çeldiriciler ([Support.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.Core/Support.cs#L75-L83)):**
   Kısıtlı kelime havuzunda `"off"` kelimesinin zorla `"on"` olarak eşleşmesini önlemek için `Decoys` dizisine zıt kelimelerin ve telsiz ifadelerinin (`"taxi"`, `"via"`, `"alpha"`, `"bravo"`) eklenmesi çok zekice bir çözüm.
4. **Sıfır Kanca (`No Low-Level Hook`) ve Odak Çalmayan Katmanlar ([Input.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/Input.cs#L277-L280), [NoticeWindow.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/NoticeWindow.cs)):**
   `WH_KEYBOARD_LL` kancası kurmamak ve `WS_EX_NOACTIVATE | WS_EX_TRANSPARENT` kullanmak, simülatörde kamera takılması ve odak kaybı yaşanmaması için en doğru karar.
5. **Lamine Kağıt Kart Görünümü ([MainWindow.Card.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/MainWindow.Card.cs#L69-L80)):**
   İki sütunlu noktalı kağıt kart düzeni, rol etiketleri (`(C)`, `(F/O)`, `(PM)`, `(PF)`, `(BOTH)`) ve canlı durum rozetleri gerçek kokpit hissini doğrudan veriyor.
6. **Duraklatma, Slew, Sim Hızı ve Yarıda Kesilen Uçuş Kurtarma ([Phase.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.Core/Phase.cs#L116-L150), [FlightStore.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/FlightStore.cs)):**
   Simülatör çökmeleri veya uygulama yeniden başlatmalarında uçuşun havada/yerde kaldığı yeri hatırlaması ve `SimRate != 1` iken otomatik onayı kapatması çok sağlam düşünülmüş.

---

## 3. Havayolu Pilotu Gözüyle: Neler Yanlış veya Eksik?

### 3.1. "Checklist'i Uçak Değil, Pilot Flying İster" — Erken Otomatik Başlatma Sorunu
Gerçek kokpitte hiçbir checklist bir şalter kapandıktan 2 saniye sonra kendi kendine okunmaya başlamaz; PF önce akışı (*flow*) bitirir, ATC trafiğini dinler ve uygun anda checklist'i çağırır. Şu an tüm listelerde `autoStart: true` açık olduğu için şu dört noktada gerçek operasyonla çatışma yaşanıyor:

- **B737 `Before Takeoff` ([b737.json](file:///f:/Claude/CheckerenList/profiles/checklists/b737.json#L592-L595)):** `Taxi` evresi algılandıktan **2 saniye sonra** okumaya başlıyor. Aprondan ilk çıkış anı yer kontrol frekansı, taksi yolu teyidi ve kanat ucu kontrolüyle en yoğun andır. Gerçekte bu liste kabin raporu alındıktan ve kalkış pistine yaklaşırken okunur.
- **A320 `Cockpit Preparation` ([a32x.json](file:///f:/Claude/CheckerenList/profiles/checklists/a32x.json#L30-L53)):** Kemer `ON` yapıldıktan 180 sn sonra kendiliğinden başlıyor. Yakıt alımı biter bitmez kemeri kapatan bir ekip o sırada hâlâ MCDU `INIT B` / `PERF`, brifing veya ATC kliransı ortasındadır.
- **A320 `Approach` İrtifa Referansı Tutarsızlığı ([a32x.json](file:///f:/Claude/CheckerenList/profiles/checklists/a32x.json#L954-L958) vs [b737.json](file:///f:/Claude/CheckerenList/profiles/checklists/b737.json#L934-L938)):** B737 normal düzende `alt < 10000` (**MSL**) kullanırken, A320 normal düzende `agl < 10000` (**AGL**) kullanıyor. Erzurum (`LTCE`, rakım 5.760 ft) veya Van gibi yüksek meydanlara alçalırken `10.000 ft AGL` deniz seviyesinden **15.760 ft (FL160)** demektir — geçiş irtifası (Transition Level) geçilmeden ve QNH bağlanmadan *"Baro ref?"* sorulmasına yol açar.
- **A320 & B737 `Landing` Checklist ([a32x.json](file:///f:/Claude/CheckerenList/profiles/checklists/a32x.json#L1170-L1183), [b737.json](file:///f:/Claude/CheckerenList/profiles/checklists/b737.json#L971-L983)):** İniş takımı kolu indirildikten **2 saniye sonra** başlıyor. Oysa takımın kilitlenmesi 10–12 sn sürer ve iniş flapları (`Flaps 30/40` veya `CONF 3/FULL`) çoğu zaman kol indirildikten 20–45 sn sonra seçilir.

### 3.2. Tek Motor Taksi (Single-Engine Taxi) Tamamen Kilitli
> [!WARNING]
> Hem Airbus A320 ([a32x.json](file:///f:/Claude/CheckerenList/profiles/checklists/a32x.json#L294-L305) — `After start`) hem Boeing 737 ([b737.json](file:///f:/Claude/CheckerenList/profiles/checklists/b737.json#L403-L420) — `Before taxi`) `requires` bloğunda **`eng1Running == 1 VE eng2Running == 1`** şartı arıyor. Gerçek havayollarında yakıt tasarrufu için çok sık uygulanan **Single-Engine Taxi Out** (ör. A320'de Eng 1 ile çıkıp kalkıştan 3 dk önce Eng 2 çalıştırma) yapıldığında checklistler ne kendiliğinden ne de akış cümlesiyle (`FlowValid` de `Requires`'a bakar!) tetiklenebilir.

### 3.3. B737 NG ile B737 MAX 8 Kokpit Farklarının Tek Dosyada Ezilmesi
[ifly-737max.json](file:///f:/Claude/CheckerenList/profiles/ifly-737max.json#L9) doğrudan `b737.json` (737 NG kağıdı) kullanıyor; bu da MAX kokpitinde iki somut uyumsuzluk üretiyor:
1. **İniş Takımı Kolu:** 737 NG'de `UP / OFF / DN` üç konum vardır; **737 MAX'ta `OFF` konumu kaldırılmıştır** (`UP / DN`). Ama `After takeoff` listesi ([b737.json](file:///f:/Claude/CheckerenList/profiles/checklists/b737.json#L760-L762)) MAX uçarken de *"Landing gear? → Up and off"* diye okuyor.
2. **Motor Çalıştırma Anahtarları:** `Before taxi`, `After takeoff` ve `Landing` listelerinde MAX'ta var olmayan `"Auto"` seçeneği kartta ve ses seçeneklerinde duruyor (`GRD / OFF / CONT / FLT`). Küçük bir `variantOverrides` alanı ile NG ve MAX metinleri ayrılmalı.

### 3.4. "Kâğıtta Boş" Maddelerde Gerçek Değer Doğrulaması Eksikliği
Gerçek kokpitte *"Altimeters?"*, *"Stabilizer trim?"* veya *"Fuel?"* sorulduğunda `"Checked"` denmez; **"One zero one six set"**, **"Five point four units"**, **"Six point two tons pumps on"** denir. Standart SimConnect değişkenleriyle (`KOHLSMAN SETTING MB`, `ELEVATOR TRIM INDICATOR`, `FUEL TOTAL QUANTITY WEIGHT`, `AUTOPILOT ALTITUDE LOCK VAR`) en azından ekranda okunan canlı değer gösterilebilir ve sayısal cevap/aralık kontrolü eklenebilir.

### 3.5. Genel `"Checked"` Onayının CRM Zafiyeti ([Support.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.Core/Support.cs#L24))
Cevabı açıkça `"On"`, `"Off"`, `"Cut off"`, `"Armed"` veya `"Nav"` olan tek seçenekli kritik maddelerde pilotun dalgınlıkla `"Checked"` demesi maddeyi geçiriyor (`UniversalConfirms`). Mevcut varsayılan korunmak isteniyorsa bile Ayarlar'a **"Sıkı Havayolu Modu (Strict SOP)"** eklenerek konum belirten maddelerde gerçek cevabın söylenmesi zorunlu tutulabilmeli.

---

## 4. Sıkı Flight Simulator Oyuncusu Gözüyle: Kokpit ve Ekosistem Sürtünmeleri

### 4.1. Küçük Vosk Modelinin 4 Kritik Havacılık Kelimesine Sağır Olması
> [!CAUTION]
> [MainWindow.Card.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/MainWindow.Card.cs#L22) satır 22'de açıkça görüldüğü üzere paketlenen `vosk-model-small-en-us-0.15` sözlüğünde **`"config"`, `"chocks"`, `"rto"` ve `"detent"` kelimeleri bulunmuyor!**
> Bu yüzden Airbus'ta kağıtta yazan **"Config two"** / **"Config one plus F"** veya Boeing'de **"RTO"** / **"Idle detent"** diyen bir pilotun sesi Vosk tarafından `[unk]` olarak yutuluyor. Pilot kağıttaki resmi cevabı söylediği halde neden algılanmadığını anlayamaz (kartta `"Sesle söylenebilecek sözleri göster"` açılmadıkça gizli kalıyor).

**Çözüm:** Ya sözlüğü genişletilebilir `vosk-model-en-us-0.22-lgraph` modeline geçilmeli (veya isteğe bağlı tek tık indirme sunulmalı) ya da `a32x.json` / `b737.json` fonetik eşleşmeleri ve ses rehberi ilk kurulumda açıkça gösterilmeli.

### 4.2. VATSIM / IVAO Telsiz Çakışması (`Radio PTT` Susturma Yok)
Online uçan simülatör oyuncularının neredeyse tamamı vPilot (VATSIM) veya Altitude (IVAO) kullanır:
- Yaklaşmada CheckerenList tam *"Landing checklist..."* okurken ATC çağrı yaptığında pilot telsiz mandalına (`Radio PTT`) basar; ama CheckerenList konuşmaya devam edip ATC'nin sesini bastırır!
- **Olması gereken:** Ayarlar'a **"Telsiz Bas-Konuş (ATC PTT — Sustur)"** tuşu/joystick düğmesi eklenmeli. Pilot telsize bastığı sürece CheckerenList anında susmalı (`Hold`/duraklatma) ve bırakıldıktan 2 sn sonra kaldığı maddeden devam etmeli.

### 4.3. Joystick'te 32-Düğme Duvarı ([Joysticks.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/Joysticks.cs#L98-L114))
`winmm.dll` (`joyGetPosEx`) yapısı `uint Buttons` (32 bit) döndürdüğü için cihaz başına **yalnız 1–32 arası düğmeleri** görebilir. WinWing, Virpil, VKB ve Thrustmaster TCA Quadrant + Add-On gibi modern donanımlarda mandalların büyük kısmı **33–128. düğmeler** arasındadır ve şu an tamamen görünmezdir. `DirectInput` veya `Windows.Gaming.Input.RawGameController` API'sine geçilerek 128 düğme desteği ve `Akış Tamam (Flow)` / `Tekrarla` atamaları açılmalı.

### 4.4. Seslendirme Kalitesi: İlk Hece Yutulması ve TTS Uçurumu ([Speech.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/Speech.cs#L169-L187))
- Her cümlede yeni bir `WaveOutEvent` yaratılıp kapatılıyor (`Play`). Kablosuz/USB oyuncu kulaklıklarında ve HDMI/DP ses çıkışlarında ses kartı uyku modundan uyanırken cümlenin ilk 100 ms'si kesilir (*"Flaps?"* → *"...aps?"*). Checklist aktifken açık tutulan tek bir sürekli ses mikseri (veya cümle başına 80 ms sessizlik tamponu) bu sorunu tamamen çözer.
- Kayıtlı 199 WAV dosyası doğal insan sesiyken, özel bir profilde olmayan tek bir cümle araya girdiğinde Windows'un 2006 kalması `System.Speech` sesi devreye girip atmosferi bozuyor. İsteğe bağlı hafif bir **Kokpit İnterkom / Kulaklık Ses Filtresi (Bandpass EQ + hafif kompresyon)** hem sesleri bütünleştirir hem de gerçek kulaklık hissi verir.

### 4.5. Çok Bacaklı Sefer (Turnaround), VR ve Yeni Uçaklar
- **Turnaround (Sefer Arası):** A320 veya B737 ile simi kapatmadan LTFM → LTAI → LTFM uçarken sefer arasında `Securing` / `Electrical power down` yapılmaz (GPU veya APU açık kalır). `Parking` / `Shutdown` bittikten sonra tek tuşla veya yeni kemer/beacon döngüsüyle çalışan net bir **"Yeni Bacak (Turnaround)"** geçişi olmalı.
- **VR ve Tek Ekran:** VR kaskında veya özel tam ekranda köşe bildirimi görünmez; teklif (`Offer`) geldiğinde isteğe bağlı kısa bir sesli anons (*"Before taxi checklist ready"*) eklenmeli.
- **Popüler Eklenti Uçaklar:** MSFS 2024'te çok uçulan **PMDG 777-300ER/F**, **iniBuilds A350 / A300 / A330**, **FBW A380** ve **ATR 72-600** için hazır profil paketi genişletilmeli.

---

## 5. Kıdemli Yazılımcı Gözüyle: Mimari ve Mühendislik Eleştirisi

### 5.1. Git Yokluğu ve `docs/yedek/` Klasör Şişkinliği
Projede Git kullanılmadığı için `docs/yedek/` altında her görev öncesi alınmış tam kaynak kodu kopyaları birikiyor. Bu yöntem hem hataya açık hem de geçmiş takibini zorlaştırıyor. Yerel bir `.git` deposuna geçilip (uzak sunucuya göndermeden de tamamen yerel çalışır!) `docs/yedek/` kopya yığını kaldırılmalı.

### 5.2. Üçlü Zamanlama Katmanı Karmaşası
Şu an zamanlama davranışı üç ayrı mekanizmaya bölünmüş durumda:
1. JSON içindeki sabit `"timings": { "tandir": ... }` alanı ve Ayarlar'daki Airbus'a özel Tandır seçici,
2. Sol paneldeki `Choices.AutoStart` kutuları,
3. Yeni `CustomTiming` (`TimingPreset`) motoru.

> [!IMPORTANT]
> Bunun somut yan etkisi şu an kodda bile görülüyor: [MainWindow.Timing.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/MainWindow.Timing.cs#L38) içinde PMDG 737 veya iFly MAX düzenlenirken bile temel düzen açılır kutusunda Boeing'de hiç var olmayan **"Tandır"** seçeneği çıkıyor! Mimari olarak **"Normal"** ve **"Tandır"** yalnızca uçak profiliyle birlikte gelen salt-okunur yerleşik `TimingPreset`'ler olmalı; `Scheduler` tek bir birleşik tetik modeli çalıştırmalı.

### 5.3. Prosedürel WPF Arayüzü ve Tek Dosyalı Test Koşucusu
- `MainWindow.*.cs` dosyalarında ~2.500 satır prosedürel C# UI kodu (`new StackPanel`, `new ComboBox`) bulunuyor. Özellikle `EditTimingRule` penceresinde çoklu safha seçimi (`SelectionMode.Multiple` `ListBox`) onay kutusu olmadan çizildiği için kullanıcının hangi safhaların seçili olduğunu anlaması zor; `CheckBox` listesine çevrilmeli.
- [Program.cs](file:///f:/Claude/CheckerenList/tests/CheckerenList.Tests/Program.cs) içindeki 171 test çok değerli ama tek dosyada özel koşucuyla duruyor; standart **xUnit** yapısına bölünürse (`PhaseTests`, `SchedulerTests`, `CustomTimingTests`, `VoiceTests`, `SimAdapterTests`) hem bakım hızlanır hem de tekil test koşturulabilir.

### 5.4. Telif ve Açık Kaynak Dağıtım Ayrımı
[a32x.json](file:///f:/Claude/CheckerenList/profiles/checklists/a32x.json#L2) ve [b737.json](file:///f:/Claude/CheckerenList/profiles/checklists/b737.json#L2) doğrudan üçüncü taraf havayolu belgesine referans veriyor. Uygulama ileride herkese açık yayımlanacağında sorun yaşamamak için:
- Uygulama çekirdeğinde **telifsiz jenerik SOP checklistleri** gömülü gelmeli,
- Havayolu özel kartları + ses kayıtları tek dosyalık **`.clpack` (Checklist & Voice Pack)** biçiminde dışarıdan tek tıkla içe aktarılabilmeli.

---

## 6. Karar Matrisi: Neler Kalsın, Değişsin, Çıkarılsın, Eklensin?

| Kategori | Madde | Neden / Etki |
| :--- | :--- | :--- |
| **KALSIN** | Salt-okur kokpit felsefesi, `SignalMemory` + `ITrustStore`, kısıtlı Vosk + `Decoys`, kağıt kart sekmesi, kancasız giriş | Ürünü rakiplerinden ayıran en sağlam teknik ve operasyonel temeller. |
| **ÇIKARILSIN** | `docs/yedek/` tam klasör yedekleme düzeni | Yerel `git` + etiketleme (`tag`) ile değiştirilmeli; disk ve sürüm karmaşasını bitirir. |
| **ÇIKARILSIN** | Boeing profillerinde görünen `"Tandır"` temel düzen seçeneği ([MainWindow.Timing.cs](file:///f:/Claude/CheckerenList/src/CheckerenList.App/MainWindow.Timing.cs#L38)) | Yalnız ilgili profilde tanımlıysa görünmeli; uzun vadede yerleşik `TimingPreset`'e dönüşmeli. |
| **ÇIKARILSIN** | Kritik şalter konumu maddelerinde koşulsuz `"Checked"` kabulü *(isteğe bağlı Sıkı Modda)* | `"On"` / `"Off"` / `"Cut off"` bekleyen maddede `"Checked"` gerçek kokpit güvenliğini deler. |
| **DEĞİŞSİN** | Vosk küçük model (`0.15`) → geniş sözlüklü model (`lgraph`) veya fonetik eşleme | `"config"`, `"rto"`, `"detent"`, `"chocks"` kelimelerinin yutulmasını çözer. |
| **DEĞİŞSİN** | `winmm.dll` (`joyGetPosEx`) → 128 düğmeli oyun kontrolcüsü API'si | WinWing, Virpil ve TCA Quadrant üzerindeki 32+ numaralı düğmeleri görünür yapar. |
| **DEĞİŞSİN** | A320 `Approach` tetiği (`agl < 10000` → `alt < 10000` + yüksek meydan AGL yedeği) ve `Before Takeoff` / `Landing` varsayılanları | Yüksek rakımlı meydanlarda ve taksi başlangıcında zamansız okuma baskısını kaldırır. |
| **DEĞİŞSİN** | `SpeechService` her satırda yeni `WaveOutEvent` açma → sürekli mikser / başlangıç tamponu | USB ve kablosuz kulaklıklarda ilk hecenin kesilmesini önler. |
| **EKLENSİN** | **VATSIM / IVAO Telsiz PTT Susturma (`Radio Mute`)** tuşu | Online uçuşta ATC konuşurken yardımcı pilotun üstüne konuşmasını engeller. |
| **EKLENSİN** | **Tek Motor Taksi (Single-Engine Taxi)** desteği + **Yeni Bacak (Turnaround)** düğmesi | Gerçek havayolu prosedürünü ve peş peşe çok bacaklı sim uçuşlarını açar. |
| **EKLENSİN** | **737 NG / 737 MAX varyant ayrımı** ve **PMDG 777 / A350 / A330** profilleri | MAX kokpitindeki `Gear OFF` / `Start AUTO` uyumsuzluğunu giderir, kullanıcı kitlesini büyütür. |
| **EKLENSİN** | **Dinamik Değer Okuma** (`QNH`, `Stab Trim`, `Yakıt`) + **Sesli "Checklist Ready" Anonsu** + **`.clpack` Paket İçe Aktarma** | Hem gerçekçiliği ve VR uyumluluğunu artırır hem de telifsiz genel dağıtımın önünü açar. |

---

## 7. Önerilen Yol Haritası (`v0.5` → `v1.0`)

```mermaid
flowchart LR
    A["v0.4.6 Kararlı\nCanlı Sim & Mikrofon Kanıtı\niFly / Fenix / FSLabs"] --> B["v0.5 Kokpit Konforu\n• Vosk lgraph (config/rto/detent)\n• VATSIM/IVAO Radio PTT Mute\n• 128-Düğme Joystick + Ses Tamponu"]
    B --> C["v0.6 Gerçek Havayolu SOP\n• Tek Motor Taksi & Turnaround\n• A320 MSL/AGL & NG/MAX Ayrımı\n• QNH / Trim Canlı Okuma & Sıkı Mod"]
    C --> D["v0.8 Mimari Sadeleşme\n• Yerel Git + xUnit Testleri\n• Tekil TimingPreset Motoru\n• Sesli 'Ready' Anonsu & İnterkom EQ"]
    D --> E["v1.0 Genel Yayın\n• Telifsiz Jenerik SOP + .clpack\n• PMDG 777 / A350 Profilleri\n• MSFS Oyun İçi Panel (VR)"]
```
