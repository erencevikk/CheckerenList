# Bağımsız Ürün Değerlendirmesi: CheckerenList v0.3.3

**Değerlendirici Perspektifi:** Deneyimli masaüstü simülatör pilotu — **Özel Mercek:** İlk kullanım deneyimi ve IVAO/VATSIM çevrimiçi uçuşlarda yeni bir pilotun kokpit iş yükü.  
**İncelenen Sürüm:** `v0.3.3`  
**Kanıt Etiketleri:**
- `LIVE SIM`: **YOK** (Pakette MSFS 2020, MSFS 2024 veya X-Plane 12 ile yapılmış tek bir canlı simülatör testi bulunmamaktadır.)
- `APP TEST`: Paketlenmiş gerçek uygulamanın (`v0.3.3`) simülatörsüz, ses kapalı (`--muted`) ve yalıtılmış veri klasörüyle çalıştırıldığı duman testleri ve ekran görüntüleri (`app_tests_output.txt`, `*.png`).
- `HARNESS`: Uygulamanın gerçek `CopilotSession` çekirdeğinin sentetik telemetri ve yapay pilot döngüsüyle sürüldüğü test çıktıları (`harness_Program.cs`, `S_*.txt`, `voice_recognition.txt`, `audio_levels.txt`, `whisper.txt`).
- `CODE`: Kaynak kodun, uçak profillerinin ve örnek veri dosyalarının doğrudan incelenmesi (`src/`, `profiles/`, `samples/`).
- `UNVERIFIED`: Canlı simülatör, ses dinleme veya gerçek telsiz/mikrofon ortamı gerektirdiği için doğrulanamayan çıkarım ve alan bilgisi.

---

## 1. Genel Karar (Verdict First)

### Yayın Kararı: **CRITICAL FIX NEEDED**

Herkese açık bir sürüm olarak `v0.3.3` bugün **yayına hazır değildir (`CRITICAL FIX NEEDED`)**. Bunun dört temel nedeni vardır:
1. **Dağıtım / Telif Engeli (`[CODE]`):** Hem Airbus (`profiles/checklists/a32x.json`) hem Boeing (`profiles/checklists/b737.json`) checklist dosyalarının kendi `"source"` alanında açıkça *"Belge üçüncü tarafa aittir; yalnız kişisel simülasyon kullanımı içindir, uygulamayla herkese açık dağıtılmadan önce kullanım izni gerekir"* yazmasına rağmen bu dosyalar paketlenmiş sürümün içinde dağıtılmaktadır.
2. **İlk Kullanım Çıkmazı (`[APP TEST]`, `[CODE]`, `[HARNESS]`):** Yeni bir kullanıcı uygulamayı kurup uçuşa girdiğinde varsayılan mod `Otomatik yardımcı pilot` ve `Bas-konuş` açık gelir; ancak **bas-konuş tuşu atanmamıştır** (dolayısıyla mikrofon hiç açılmaz), **Vosk ses tanıma modeli kurulu değildir** (uygulama içinde indirme bağlantısı veya model adı bile verilmez) ve **canlı simülatörde hiçbir sinyal eşlemesi güvenilir (`trusted`) değildir** (`verifiedOn: []`). Sonuçta "otomatik" görünen yardımcı pilot ilk maddenin başında kilitlenir ve sürekli onay ister.
3. **IVAO/VATSIM Kokpit İş Yükü Çatışmaları (`[CODE]`):** Mini panelde `Bekle` (Hold) düğmesi yoktur; Yoke/Joystick üzerine yalnız PTT atanabilmekte, `Hold` veya `Confirm` atanamamaktadır; daha kötüsü pilot ATC konuşurken `Bekle` komutunu verdiğinde uygulama telsiz konuşmasının tam üzerine `"Holding."` ses kaydını çalmaktadır.
4. **Uçuş Safhası ve Olağandışı Durum Kırılganlığı (`[CODE]`, `[HARNESS]`):** `PhaseEngine`, profildeki uçak sinyalleri yerine sabit standart sinyalleri (`std.parkBrake`, `std.gearHandle`, `std.flapsHandle`) okumaktadır; son yaklaşmada uygulama yeniden başlatıldığında veya pas geçme (go-around) sırasında `Landing` checklisti tamamen kaybolabilmekte ya da açık kalarak ikinci yaklaşmanın checklistlerini tıkamaktadır.

### Bugün Hangi Simülatör, Uçak ve Mod İçin Önerilir?
- **Koşullu Olarak Kullanılabilecek Tek Kombinasyon:** **MSFS 2020 veya MSFS 2024** + **Fenix A320** (ikincil olarak **FlyByWire A32NX**) + **`Manuel` mod** (uçuş öncesinde Ayarlar'dan `Onayla`, `Bekle`, `Atla`, `Tekrarla` klavye kısayolları atanmış ve `Mini panel` açılmış olarak). `Otomatik yardımcı pilot` veya `Sesli karşılıklı` modlar ancak kullanıcı çevrimdışı bir oturumda **1)** Vosk modelini elle indirip klasöre koyduktan, **2)** IVAO/VATSIM telsiz tuşundan farklı bir PTT atadıktan ve **3)** `Sinyal testi` sekmesinde tüm kokpit anahtarlarını iki yöne oynatarak `"Doğru çalışıyor"` düğmelerini tek tek onayladıktan sonra denenmelidir.
- **Bugün Önerilmeyenler:**
  - **PMDG 737 (`[CODE]`, `[HARNESS]`):** Profil notunda da kabul edildiği üzere PMDG SDK (`EnableDataBroadcast=1`) entegrasyonu yoktur; yalnız standart SimVar okunmaktadır. PMDG kendi iç sistemlerini standart `WINDSHIELD DEICE SWITCH` veya `APU SWITCH` değişkenlerine yansıtmadığında `Preflight` ve ona zincirli `Before start` hiç tetiklenmez (`UNVERIFIED` canlı davranış, `CODE` zincir bağımlılığı).
  - **iFly 737 MAX 8 (`[CODE]`):** 737 NG checklisti kullanıldığı için kalkış sonrası `"Landing gear? -> Up and off"` bekler; oysa 737 MAX'ta iniş takımı kolunun `OFF` konumu yoktur ve `"Up"` cevabı kabul listesinde yer almadığından reddedilir.
  - **X-Plane 12 (`[CODE]`, `[UNVERIFIED]`):** Hiçbir uygulama veya harness testi yoktur. Kodda her `400 ms`'de ~20–25 ayrı HTTP `GET` isteği atan ağır bir sorgu döngüsü, BetterPushback sırasında geri giderken `Taxi` safhasına geçme hatası ve `toliss-a321-xp12` profilinde eksik sinyaller nedeniyle `Cockpit preparation` ile `Line up` tetikleyicilerinin silinmesi sorunları mevcuttur.

### İlk Kez Kullanan Bir Pilotun Karşılaşacağı En Büyük Sorun
**"Sahte Hazırlık Yanılgısı ve İlk Uçuşta Kilitlenme":** Yeni pilot uygulamayı açıp simülatör kapalıyken ekranın yönlendirmesiyle (`first_run_no_sim.png`) `"Örnek veri"` sekmesini denerse, uygulama `Replay=true` durumunda tüm sinyalleri otomatik güvenilir saydığı için (`Verification.cs`) checklistlerin kendi kendine aktığını görür (`checklist_running.png`). Ancak aynı pilot IVAO/VATSIM'de gerçek uçuşa bağlandığında:
1. Hiçbir sinyal güvenilir sayılmaz (`trusted=False`), hiçbir madde kendi kendine kapanmaz ve her maddenin 2,5 saniye sonrasında `"Please confirm."` uyarısı okunur (`S_wrong.txt`).
2. Pilot kulaklığından `"Checked"` veya `"On"` diye cevap verir ama üst barda `"Bas-konuş tuşu atanmadı"` yazdığı ve Vosk modeli kurulu olmadığı için mikrofon tamamen kapalıdır (`MainWindow.xaml.cs`).
3. Ana pencere varsayılan olarak her zaman üstte değildir (`AlwaysOnTop=false`, `ShowMiniPanel=false`); pilot ATC ile frekanstayken her tek madde için simülatörden `Alt+Tab` yapıp fareyle `✓ Onayla` düğmesine tıklamak zorunda kalır.

---

## 2. Etki Sırasına Göre Bulgular (Findings Ordered by Impact)

### Bulgu 1 — İlk Kurulumda Ses Girişinin Devre Dışı Olması, Vosk Modelinin Bulunmaması ve "Örnek Veri" Güven Yanıltması (Kritik)
- **Uçuş Safhası:** Uçuş öncesi hazırlık / İlk çalıştırma (Parked ve tüm safhalar).
- **Pilot Eylemi:** Uygulamayı ilk kez indirip açmak, önce `Örnek veri` ile denemek, ardından canlı simülatöre bağlanıp sesle veya otomatik doğrulamayla checklist yürütmeye çalışmak.
- **Beklenen vs Gözlenen:** İlk açılışta sesli/otomatik yardımcı pilot modunu seçen kullanıcı, eksik kurulum adımları için net bir kurulum sihirbazı görmeyi ve örnek veride gördüğü davranışın canlı simülatörle tutarlı olmasını bekler. Gözlenen: Varsayılan ayarlar `Mode = Auto`, `PushToTalk = true`, `Bindings = {}` ve `ConfirmedMappings = {}` şeklindedir (`Settings.cs`, `first_run_no_sim.png`). PTT atanmadığı için `MicrophoneWanted` `false` döner ve mikrofon hiç açılmaz; PTT atansa bile Vosk modeli kurulu değildir (`"Ses tanıma modeli kurulu değil"`) ve Ayarlar'da hangi modelin nereden indirileceği yazmaz. Ayrıca simülatör bağlı değilken (`!latest.Connected`) mikrofon hiç başlatılmadığından pilot yerde simülatörü açmadan mikrofonunu test edemez. Öte yandan `Verifier.IsTrusted` içinde `if (snapshot.Replay) return true;` bulunduğu için örnek veride otomatik onaylanan maddelerin hiçbiri canlı simülatörde (`verifiedOn: []`) otomatik onaylanmaz.
- **Kokpit Etkisi:** Çevrimiçi uçuşa (IVAO/VATSIM) hazırlıksız giren yeni pilot, kokpit hazırlığı ve taksi esnasında çalışmayan sesli komutlarla uğraşır, `Alt+Tab` ile simülatör odağını kaybeder ve iş yükü katlanır.
- **Yeniden Üretim Adımları:** 1) Temiz veri klasörüyle uygulamayı açın (`first_run_no_sim.png`). 2) `Örnek veri` sekmesinden `fenix-yer-akisi`'nı başlatıp `Parking brake -> Set` maddesinin yeşil `telemetriyle doğrulandı` olarak kendiliğinden geçildiğini görün (`checklist_running.png`). 3) Canlı/sentetik `Replay=false` oturumu taze kurulumla başlatın (`S_wrong.txt` "NOT trusted" ve `S_normal.txt` "NOTHING trusted"): tüm okunabilir maddelerin `Pending` kaldığını, `"Please confirm."` dediğini ve PTT/Vosk olmadığı için sesle yanıtlanamadığını gözlemleyin.
- **Kanıt Etiketi:** `APP TEST`, `HARNESS`, `CODE`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: İlk açılışta PTT tuşu, mikrofon testi (simülatör kapalıyken de çalışan) ve tek tıkla/rehberli Vosk model kurulumu tamamlanmadan sesli modlar aktifleşmediğinde ve standart SimVar'lar ile doğrulanmamış L:var'ların canlı davranışı kullanıcıya uçuş başlamadan açıkça gösterildiğinde.

### Bulgu 2 — IVAO/VATSIM Telsiz Konuşması Sırasında Tek Hareketle Sessiz Duraklatma Yapılamaması (Kritik)
- **Uçuş Safhası:** Taksi, Kalkış Öncesi, Yaklaşma ve İniş (yoğun ATC frekansı safhaları).
- **Pilot Eylemi:** ATC kendi çağrı adını anons ettiğinde checklist okumasını anında ve sessizce duraklatmak istemek.
- **Beklenen vs Gözlenen:** Tek bir tuş, Yoke düğmesi veya Mini Panel butonu ile yardımcı pilotun anında **sessizce** susması ve beklemeye geçmesi beklenir. Gözlenen: **1)** `MiniWindow.cs` üzerinde yalnızca `✓` (Onayla), `↻` (Tekrarla), `»` (Atla) ve `✕` (Kapat) butonları vardır; **`Bekle / Devam et` (Hold) butonu yoktur** (`✕` yalnızca mini pencereyi kapatır, ses okumaya devam eder). **2)** `Joysticks.cs` ve `MainWindow.Views.cs` yalnız bas-konuş (`JoystickPtt`) atanmasına izin verir; `Hold`, `Confirm` veya `Repeat` kontrolcü düğmesine atanamaz. **3)** Pilot ana pencereden veya klavye kısayoluyla `Hold()` çağırdığında `Engine.cs` (`speaker.Stop(); speaker.Say(Phrases.Holding);`) o anki cümleyi kesip hemen ardından **`"Holding."` ses kaydını çalar** — yani tam ATC talimat verirken kulaklığa konuşmaya devam eder.
- **Kokpit Etkisi:** VATSIM/IVAO yaklaşma frekansında başlık/irtifa/hız talimatı gelirken kulaklıkta yardımcı pilotla ATC sesi üst üste biner; pilot talimatı kaçırır ("Say again") veya telaşla programı tamamen kapatır.
- **Yeniden Üretim Adımları:** 1) Checklist çalışırken Mini Panel'i açın; duraklatma butonu olmadığını görün (`MiniWindow.cs` satır 7845-7850). 2) Ayarlar'da Joystick bölümüne bakın; yalnızca bas-konuş satırı olduğunu görün (`MainWindow.Views.cs` satır 6997). 3) Aktif bir checklist sırasında `Bekle` (`Hold`) komutunu tetikleyin; `Engine.Hold()` metodunun `Phrases.Holding` (`"Holding."`) sesini kuyruğa eklediğini doğrulayın (`Engine.cs` satır 9192-9196).
- **Kanıt Etiketi:** `CODE`, `APP TEST`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: `Hold` komutu (Mini Panel'deki yeni bir duraklatma ikonu, klavye kısayolu ve atanabilir Yoke/Joystick düğmesi üzerinden) sesi sıfır ek konuşmayla (`"Holding."` demeden) milisaniyeler içinde kestiğinde ve görsel olarak bekleme durumunu gösterdiğinde.

### Bulgu 3 — `PhaseEngine`'in Profil Sinyalleri Yerine Sabit Standart SimVar Okuması (Kritik)
- **Uçuş Safhası:** Motor çalıştırma, Taksi, Yaklaşma, İniş ve Park.
- **Pilot Eylemi:** Eklenti uçağında (ör. Fenix A320 veya PMDG 737) park freni, flap ve iniş takımı kolunu kullanarak normal uçuş yapmak.
- **Beklenen vs Gözlenen:** Uçuş safhası motorunun (`PhaseEngine`), aktif uçak profilinin tanımladığı `parkBrake`, `gearLever` ve `flaps` sinyallerini (veya standart sinyalle birleşimini) kullanması beklenir. Gözlenen: `Phase.cs` doğrudan `Sig.ParkBrake` (`"std.parkBrake"`), `Sig.GearHandle` (`"std.gearHandle"`) ve `Sig.FlapsHandle` (`"std.flapsHandle"`) sabit anahtarlarını okur (`Phase.cs` satır 9613, 9657, 9658). Bunun iki ağır sonucu vardır: **1)** Eklenti kendi L:var'ını kullanıp standart MSFS SimVar'ını güncellemezse (`pmdg-737.json` notunda belirtilen durum), `PhaseEngine` park frenini, flapları ve iniş takımını yanlış görür. **2)** `samples/fenix-tam-ucus.json` ve `fenix-yer-akisi.json` dosyalarında `a32x.parkBrake`, `a32x.gearLever`, `a32x.flaps` tanımlı olup `std.parkBrake`, `std.gearHandle`, `std.flapsHandle` hiç tanımlanmadığı için **tüm Harness testlerinde ve Örnek Veri oynatımlarında `gearDown` her zaman `false`, `flapsOut` her zaman `false`, `parkBrake` her zaman `false` okunmuştur!** Bu yüzden `S_normal.txt`'de uçak 400 ft AGL altında havada `Landing` safhasına hiç girememiş (`1095s`'de teker koyduktan sonra girmiştir) ve park yerinde motor kapattıktan sonra `Parked` safhasına 10 sn yerine 30 sn gecikmeyle (`1262s`) geçmiştir.
- **Kokpit Etkisi:** Eklenti uçaklarda safha geçişleri (özellikle `Approach -> Landing`, düşük irtifa `GoAround` ve `AfterLanding -> Parked`) gecikir veya hiç tetiklenmez.
- **Yeniden Üretim Adımları:** 1) `Phase.cs` satır 9613 ve 9657-9658'deki `Sig.ParkBrake`, `Sig.GearHandle`, `Sig.FlapsHandle` okumalarını `samples/fenix-tam-ucus.json` (satır 5334-5366) ile karşılaştırın. 2) `S_normal.txt` satır 241 ve 245'te `Landing` safhasının `t=1094` teker koymadan 1 sn sonra (`1095s`) ve `Parked` safhasının `t=1232` motor kapatmadan 30 sn sonra (`1262s`) geldiğini görün.
- **Kanıt Etiketi:** `CODE`, `HARNESS`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: `PhaseEngine` iniş takımı, flap ve park freni durumunu önce aktif profilin eşlediği sinyallerden (yoksa `std.*` yedeklerinden) okuduğunda ve örnek uçuşta 400 ft AGL altında `Landing` safhasına havada girdiğinde.

### Bulgu 4 — Pas Geçme (Go-Around) ve İkinci Yaklaşmada Checklist Tıkanması / Kaybolması ve Safhanın Elle Düzeltilememesi (Kritik)
- **Uçuş Safhası:** Yaklaşma / Pas Geçme (Go-Around) / İkinci Yaklaşma.
- **Pilot Eylemi:** **a)** `Landing` checklisti açıkken pas geçmek, **b)** ATC talimatıyla veya tek motorla 650 fpm gibi ılımlı bir varyoyla tırmanmak, **c)** yoğun iş yükünde iniş takımını toplamayı unutarak 3000 ft'e tırmanıp ikinci yaklaşmaya girmek, **d)** yanlış algılanan safhayı elle düzeltmek istemek.
- **Beklenen vs Gözlenen:** Her üç pas geçme senaryosunda da eski yaklaşma/iniş checklistinin temizlenmesi ve ikinci yaklaşmada hem `Approach` hem `Landing` checklistlerinin yeniden açılması; safha takılırsa pilotun tek tuşla "Go-Around / Safha Değiştir" diyebilmesi beklenir. Gözlenen (`S_goaround.txt`):
  - **a) `Landing` listesi açıkken pas geçme:** `CopilotSession.cs` (satır 8629) açık olan listeyi kapatmaz (`open=landing item 1`). İkinci yaklaşma boyunca eski `Landing` listesi ekranı işgal etmeye devam eder; `Engine.Active == true` kaldığı için ikinci `Approach` listesi otomatik başlayamaz (`offer=approach` olarak arkada bekler) ve ikinci `Landing` listesi de tetiklenmez (`S_goaround.txt` satır 469-482).
  - **b) 650 fpm tırmanışla pas geçme:** `Phase.cs` (satır 9753-9754) `Approach -> Climb` geçişi için takım yukarıdayken bile `vs > 700` (takım aşağıdayken `vs > 1000`) şartı arar. 650 fpm tırmanışta safha hep `Approach` kalır; `GoAround` olayı hiç üretilmez ve ikinci yaklaşmada **ne `Approach` ne `Landing` açılır** (`S_goaround.txt` satır 457-468).
  - **c) Takım aşağıda unutularak pas geçme:** `GoAround` tetiklenip `Rearm("landing")` çalışır (`seenOff` silinir); ancak `landing` tetikleyicisinde `"onChange": true` olduğu ve kol hep `1` kaldığı için ikinci yaklaşmada **`Landing` checklisti hiç açılmaz** (`S_goaround.txt` satır 442-455).
  - **d) Elle safha düzeltme:** `PhaseText` salt okunurdur; oturumda safhayı değiştirecek veya pas geçmeyi elle bildirecek hiçbir düğme ya da sesli komut yoktur (`S_goaround.txt` satır 484).
- **Kokpit Etkisi:** IVAO/VATSIM'de pas geçme zaten en yüksek iş yükü anıdır (TOGA, flap toplama, standart pas geçme rotası, kule->yaklaşma frekans değişimi). Tam bu sırada uygulamanın eski listede takılı kalması veya ikinci yaklaşmada `Landing` checklistini sessizce yutması ciddi emniyet açığıdır.
- **Yeniden Üretim Adımları:** `harness_Program.cs` içindeki `goaround` senaryosunun 2., 3. ve 4. varyantlarını (`S_goaround.txt` satır 442-485) inceleyin.
- **Kanıt Etiketi:** `HARNESS`, `CODE`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: Pas geçme algılandığında (veya pilot tek tuş/sesle `"Go around"` bildirdiğinde) açık olan `Approach`/`Landing` listesi otomatik sonlandırılıp yeniden kurulduğunda, `vs > 400 fpm` + irtifa kazanımıyla pas geçme yakalandığında ve ikinci yaklaşmada takım zaten aşağıda olsa bile `Landing` checklisti açıldığında.

### Bulgu 5 — Uygulama Çökmesi / Yeniden Başlatma ve Uçuş Ortasında Açılışta Durum Kaybı (Yüksek)
- **Uçuş Safhası:** Son yaklaşma (takım aşağıda), iniş sonrası taksi (Taxi-in) ve motor çalıştırma sonrası yer safhaları.
- **Pilot Eylemi:** Uygulama kapandıktan/çöktükten sonra yeniden açmak veya uygulamayı uçuşun ortasında başlatmak.
- **Beklenen vs Gözlenen:** Uygulama her maddeyi zaten `history/<tarih>.jsonl` ve `ucus-gunlugu.txt` dosyalarına yazdığı için (`MainWindow.xaml.cs` satır 7662), aynı uçuşta yeniden açıldığında hangi checklistlerin okunduğunu ve uçağın uçmuş olduğunu (`HasFlown`) hatırlaması beklenir. Gözlenen: Diskteki geçmiş açılışta **hiç okunmaz** (`CopilotSession` tamamen sıfır hafızayla başlar). Sonuçlar (`S_midair.txt`, `S_crash.txt`, `restart_on_approach.png`):
  1. **Son yaklaşmada (takım aşağıda, `t=960` veya `t=1000`) açılış/yeniden başlatma:** Önceden bitmiş olan 5 maddelik `Approach` checklisti son yaklaşmanın ortasında **tekrar baştan açılır** (`1000s READS approach`, `restart_on_approach.png`); buna karşılık `gearLever` zaten `1` olduğu için (`onChange: true`) **`Landing` checklisti hiç açılmaz** (`S_midair.txt` satır 296-305).
  2. **İnişten hemen sonra veya pistten çıkış taksisinde (`t=1093`, `t=1140`, `t=1160`) açılış/yeniden başlatma:** `HasFlown` sıfırlandığı için uygulama uçağı kalkışa giden `Taxi` safhasında sanır (`flow-key candidates: [after_start, taxi, line_up]`); **`After landing`, `Parking` ve `Securing` listelerinin hiçbiri açılmaz** (`S_midair.txt` satır 307-311, `S_crash.txt` satır 371-387).
  3. **Motor çalıştırma sonrası yerde (`t=60`) çöküp açılma:** Motorlar çalışır görüldüğü için `StartedWithEnginesRunning = true` olur ve kalan tüm kalkış checklistleri (`after_start`, `taxi`, `line_up`) devre dışı bırakılır (`S_crash.txt` satır 388-404).
  4. Ayrıca `MainWindow.xaml.cs` (satır 7423) normal bir bilgilendirme olan `MidAirStart` olayını `error.log` dosyasına hata gibi yazar (`app_tests_output.txt` satır 496-497).
- **Kokpit Etkisi:** Kısa finalde ATC iniş izni verirken uygulama aniden 5 maddelik `Approach` checklistini okumaya başlar, asıl gerekli `Landing` checklistini ise atlar; iniş sonrasında ise tüm varış akışı susar.
- **Yeniden Üretim Adımları:** `S_midair.txt` (`t=1000`, `t=1140`), `S_crash.txt` (`t=960`, `t=1093`, `t=1160`, `t=60`) ve `restart_on_approach.png` çıktılarını inceleyin.
- **Kanıt Etiketi:** `HARNESS`, `APP TEST`, `CODE`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: Uygulama açılışta son uçuş bacağına ait yerel oturum durumunu (okunan listeler, `HasFlown`, açık madde) geri yüklediğinde ve son yaklaşmada sıfırdan açılsa dahi takım aşağıdaysa `Approach` yerine `Landing` durumunu doğru değerlendirdiğinde.

### Bulgu 6 — Ses Tanımada Kritik Cevap Kayıpları (`"On"`, `"Nav"`, `"Config 1+F"`) ve Evrensel `"Checked"` Yanlış Onay Açığı (Yüksek)
- **Uçuş Safhası:** Tüm safhalar (`Sesli karşılıklı` mod ve doğrulanmamış/pilot onaylı maddelerde `Otomatik` mod).
- **Pilot Eylemi:** Checklist sorularına standart İngilizce yanıtları (`"On"`, `"Nav"`, `"Config one plus F"`) vermek veya yanlışlıkla başka bir cevap (`"Checked"`, `"Released"`) söylemek.
- **Beklenen vs Gözlenen:** Doğru standart cevapların yüksek oranda tanınması; cevabı `"On"`, `"Off"`, `"Removed"` veya `"Closed"` olan maddelerin ise genel `"Checked"` kelimesiyle geçilememesi beklenir. Gözlenen (`voice_recognition.txt`, `Support.cs`):
  - **Doğru Cevap Kaybı (`45/53`, %15,1 kayıp — üstelik stüdyo sessizliğinde yazarın kendi WAV kayıtlarıyla):**
    - `"On"` cevabı 6 maddenin **5'inde tamamen duyulamamıştır** (`heard '' (0,00) None`: `seat_belts`, `beacon`, `anti_ice`, `radar_on`, `seat_belts_app`); kalan tek maddede (`line_up/packs`) `0,61` ile `0,60` eşiğinden kıl payı geçmiştir! Özellikle `after_start/anti_ice` seçenekli (`Off` / `On`) bir madde olduğu için telemetri de okumaz, `"Checked"` de kabul edilmez; pilot `"engine anti ice on"` demedikçe `"On"` diyerek maddeyi geçemez!
    - `"ADIRS? -> Nav"` sorusunda `"Nav"` cevabı `"now"` (`1,00` decoy) olarak duyulup reddedilmiştir (`MISS`).
    - `"Flaps setting? -> Config one plus F"` cevabı `"conf three one plus f"` (`0,87`) olarak duyulup reddedilmiştir (`MISS`).
  - **Yanlış Cevap Kabulü (`20/305`):**
    - `VoiceCommands.AcceptedFor` (`Support.cs` satır 10570, 10614), seçenekli olmayan **her** maddeye `UniversalConfirms = ["checked", "confirmed", "kontrol edildi", "onaylandı"]` dizisini ekler. Bu yüzden `"Windows? -> Closed"`, `"Fuel pumps? -> Off"`, `"Batteries? -> Off"`, `"ECAM memo? -> Landing no blue"` gibi kritik maddelerin tamamı pilot ezbere `"Checked"` dediğinde onaylanır (19/20 vaka).
    - `"Gear pins and covers? -> Removed"` maddesinde pilot `"Released"` dediğinde, `"released"` kelimesi `Decoys` listesinde yer almadığı için Vosk bunu `0,81` güvenle `"removed"` olarak zorlayıp **yanlış onaylamıştır** (`voice_recognition.txt` satır 581).
- **Kokpit Etkisi:** Pilot `"Seat belts?"` veya `"Anti ice?"` sorusuna defalarca `"On!"` diye bağırıp yanıt alamazken (kokpitte sinir bozucu tekrar), ezbere `"Checked"` dediğinde `"Off"` veya `"Closed"` olması gereken maddeleri fark etmeden geçebilir.
- **Yeniden Üretim Adımları:** `evidence/voice_recognition.txt` satır 529-601 ve `src/CheckerenList.Core/Support.cs` satır 10570, 10612-10629'u inceleyin.
- **Kanıt Etiketi:** `HARNESS` (`voice_recognition.txt`), `CODE`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: `"Checked"` yalnızca kağıt yanıtı gerçekten `"Checked"` olan maddelerde kabul edildiğinde, `Decoys` listesine `"released"`/`"closed"` gibi çeldiriciler eklendiğinde ve `"On"`, `"Nav"`, `"Config one plus F"` yanıtları canlı mikrofon testinde >%95 oranında tanındığında.

### Bulgu 7 — Boeing 737 Profillerinde Tetikleyici Çarpışması (`Before takeoff`), PMDG SDK Eksikliği ve 737 MAX `"Up and off"` Hatası (Yüksek)
- **Uçuş Safhası:** Uçuş öncesi, Taksi ve Kalkış Sonrası (PMDG 737 ve iFly 737 MAX 8).
- **Pilot Eylemi:** Boeing 737 NG veya MAX ile normal yer ve tırmanış akışını uçmak.
- **Beklenen vs Gözlenen:**
  1. **`Before takeoff` Erken Tetiklenmesi (`b737.json` satır 3542-3563):** `before_takeoff` tetikleyicisinde `phases: ["Taxi"]`, `holdSeconds: 2`, `autoStart: true` tanımlıdır; **hiçbir `when` koşulu (ör. iniş ışıkları / pist başı) ve hiçbir `afterChecklist: "before_taxi"` bağımlılığı yoktur!** Uçak apron çıkışında `Taxi` safhasına girdiği anda **2 saniye sonra** `Before takeoff` otomatik başlar; eğer `Before taxi` o sırada kuyrukta bekliyorsa `DropOvertaken` onu siler ve pilot daha taksiye yeni başlamışken `"Cabin report? / Flaps? / Stabilizer trim?"` sorulur.
  2. **iFly 737 MAX `"Up and off"` Uyuşmazlığı (`b737.json` satır 3714-3723, `ifly-737max.json` satır 4858):** Boeing 737 MAX FCOM (NP.21) uyarınca MAX serisinde iniş takımı kolu yalnız `UP / DN` iki konumludur (`OFF` mandalı yoktur) ve çağrısı `"Landing gear? -> Up"` şeklindedir. Ancak `ifly-737max` profili doğrudan NG'ye ait `b737.json` dosyasını kullandığından `"Up and off"` ister ve `"accept": ["up and off"]` yüzünden MAX pilotunun doğru `"Up"` yanıtını reddeder.
  3. **iFly 737 MAX Autobrake `OFF` Seçeneği (`b737.json` satır 3791-3797):** Alçalma listesinde `Auto brake one/two/three/Max` için `b737.autoBrake` (`20/30/40/50`) koşulları varken `Auto brake off` seçeneğine `when` yazılmamıştır; ayrıca `"One"`, `"Two"`, `"Three"` kısa sesli cevapları `accept` listesinde olmadığı için reddedilir.
  4. **PMDG 737 Zincir Kilitlenmesi (`pmdg-737.json` satır 5059, `b737.json` satır 3003, 3167):** PMDG SDK okunmadığı için standart `WINDSHIELD DEICE SWITCH` çalışmazsa `preflight` tetiklenmez; `before_start` da `"afterChecklist": "preflight", "afterCompleted": true` şartı yüzünden kilitli kalır.
- **Kokpit Etkisi:** 737 pilotu taksiye başladığı saniye pist başı listesiyle bölünür; MAX pilotu kalkış sonrası doğru standart yanıtı vererek listeyi ilerletemez.
- **Yeniden Üretim Adımları:** `profiles/checklists/b737.json` (satır 3003, 3167, 3546-3563, 3715-3721, 3791-3838) ve `profiles/pmdg-737.json` (satır 5059) dosyalarını inceleyin.
- **Kanıt Etiketi:** `CODE` (`PMDG` canlı SimVar davranışı için `UNVERIFIED`)
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: `b737.json` içinde `before_takeoff` en azından `before_taxi` tamamlandıktan ve pist başı koşulu sağlandıktan sonra tetiklendiğinde, `737 MAX` için `"Up"` cevabı kabul edildiğinde ve PMDG 737'de SDK veya doğrulanmış L:var eşlemesi sağlandığında.

### Bulgu 8 — Airbus (`a32x.json`) Tetikleyici Zamanlamalarının Gerçek Kokpit ve IVAO/VATSIM Akışıyla Çakışması (Yüksek)
- **Uçuş Safhası:** Kokpit Hazırlığı, Taksi, Pist Başı, Alçalma, Son Yaklaşma, İniş Sonrası ve Park (`a32x.json`).
- **Pilot Eylemi:** Fenix / FBW / iniBuilds A320 ile standart çevrimiçi uçuş yapmak.
- **Beklenen vs Gözlenen:** Checklistlerin akış (flow) bittikten sonra ve telsiz yoğunluğunun en düşük olduğu uygun anda gelmesi beklenir. Gözlenen (`a32x.json`, `S_normal.txt`):
  1. **`Cockpit preparation` (`satır 1706`):** `seatBelts == 1` olduktan 180 sn sonra kendiliğinden başlar (`autoStart: true`). Airbus'ta yakıt alımı bitince kemer ışığı erken açılır; 3 dakika sonra pilot tam MCDU doldururken veya VATSIM Delivery'den IFR klerans kopyalarken okuma başlar. Tersi durumda hızlı hazırlıkta (<3 dk içinde taksiye geçiş) akış cümlesi söylenmezse `Taxi` safhasında süresi dolar ve **hiç okunmaz** (`S_normal.txt` taze kurulum satır 249).
  2. **`Taxi` (`satır 2051`) ve `Securing` (`satır 2863`):** `Taxi` 60 sn bekler; pist yakınsa `Line up` devreye girip `DropOvertaken` ile **`Taxi` checklistini tamamen yutar** (`S_normal.txt` taze kurulum ve `S_crash.txt`'deki 8 koşunun tamamında `taxi` hiç okunmamıştır!). Benzer şekilde `Securing` 120 sn bataryaların açık kalmasını bekler; pilot bataryayı 2 dakikadan önce kapatırsa (`fenix-tam-ucus.json` `t=1300`) **`Securing` hiç okunmaz** (`S_normal.txt` satır 246).
  3. **`Line up` (`satır 2316`) ve `Landing` (`satır 2640`):** İniş ışığı açıldıktan **2 sn sonra** `Line up` başlar (tam pilot kuleye *"Cleared for takeoff"* readback'i yaparken!). İniş takımı kolu indirildikten **2 sn sonra** da `Landing` başlar; oysa gerçek A320'de takımların kilitlenmesi ~10–12 sn sürer ve iniş flapları henüz açılmamıştır (örnek veri `t=940`'ta kol, takım kilidi ve Flap FULL'ü aynı saniyede değiştirerek bu hatayı gizlemiştir!).
  4. **`Approach` (`satır 2475`):** Barometrik irtifa / Geçiş Seviyesi (Transition Level) yerine **`agl < 10000` (yerden yükseklik)** kullanır! Dağlık arazide FL150'de giderken `agl < 10000` olunca standart basınçta (1013) erkenden `"Baro ref?"` sorar; Avrupa/Türkiye sahasında da TL genellikle FL50–FL70 olduğundan 10.000 ft AGL'de QNH henüz bağlanmamıştır.
  5. **`Parking` (`satır 2758-2772`):** `AfterLanding` safhasında `after_landing` başladıktan sonra yalnızca `parkBrake == 1 && gs < 1` (3 sn) şartına bakar — **motorların kapalı olmasını (`eng1Running==0`) beklemez!** Pilot inişten 60 sn sonra taksi yolunda başka bir uçağa yol vermek için durup park frenini çekerse, taksi yolunun ortasında motorlar çalışırken `Parking` checklisti açılır ve `"Engines? -> Off"` sorar!
- **Kokpit Etkisi:** En kritik ATC anlarında (klerans, kalkış izni, yaklaşma, taksi beklemeleri) zamansız başlayan veya tamamen atlanan checklistler.
- **Yeniden Üretim Adımları:** `profiles/checklists/a32x.json` içindeki ilgili `trigger` bloklarını ve `S_normal.txt` satır 246-250'yi inceleyin.
- **Kanıt Etiketi:** `HARNESS`, `CODE`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: `Parking` tetikleyicisi motorların durmasını (veya beacon kapanmasını) beklediğinde, `Landing` tetikleyicisi takımların kilitlenmesini (`std.gearExtended > 0.98`) ve iniş flap kademesini beklediğinde, `Line up` makul bir gecikme/teklif süresi bıraktığında ve `Approach` irtifa mantığı düzeltildiğinde.

### Bulgu 9 — Fenix A320 Profilinde Kısmi Eşleme (`PWS` Kör Noktası), Eksik Sinyaller ve Havada `Auto Brake MAX` Seçeneği (Orta-Yüksek)
- **Uçuş Safhası:** Taksi, Pist Başı ve Yaklaşma (`fenix-a320.json`, `a32x.json`).
- **Pilot Eylemi:** Fenix A320'de radar açık fakat PWS (Predictive Windshear) kapalıyken `Taxi` checklistini çalıştırmak; yaklaşmada `Auto brake` ve pist başında `Packs` maddelerine gelmek.
- **Beklenen vs Gözlenen:**
  1. **Kısmi Eşlemeyle Yanlış Otomatik Onay (`CODE`):** `a32x.json` `taxi/radar_on` maddesi `"Radar and predictive windshear system? -> On"` sorar; ancak `fenix-a320.json` yalnız `L:S_WR_SYS` (WX Radar 1/OFF/2) değişkenini okur (`verify: a32x.radar ne 1`). Kokpitte PWS anahtarı `OFF` unutulmuş olsa bile radar `1` veya `2`'deyse uygulama maddeyi **kendiliğinden `Verified ("On")` olarak kapatır!** (Oysa `b737.json` `passenger_signs` maddesinde tek anahtar okunduğu için doğru biçimde `verify` yerine `guard` kullanılmıştır.)
  2. **Fenix'te Eksik Eşlemeler (`CODE`, `HARNESS`):** `fenix-a320.json` içinde `a32x.autoBrake`, `a32x.pack1` ve `a32x.pack2` sinyalleri tanımlanmamıştır (`KeepReadable()` bu koşulları siler). Bu nedenle `S_wrong.txt` satır 136-143'te test programının yanıldığı üzere Fenix'te `Auto brake` ve `Packs 1 & 2` hiçbir zaman telemetriyle doğrulanamaz.
  3. **Yaklaşmada `Auto brake -> Max` (`CODE`):** Airbus A320 ailesinde (`A32F` FCOM) `MAX` yalnızca kalkış (RTO) içindir, yaklaşmada seçilemez; buna rağmen `a32x.json` `approach/auto_brake` (satır 2578-2586) `a32x.autoBrake eq 3` için `"Max"` cevabını geçerli bir yaklaşma seçeneği olarak içerir.
- **Kokpit Etkisi:** PWS kapalıyken kalkışa giden pilota sahte `"On"` güvencesi verilir; yaklaşmada ise `Auto brake` maddesi Fenix'te her zaman elle/sesle onay bekler.
- **Yeniden Üretim Adımları:** `profiles/fenix-a320.json` sinyal listesini, `profiles/checklists/a32x.json` satır 2138-2151 ve 2578-2586'yı ve `S_wrong.txt` satır 69-103 ile 136-143'ü karşılaştırın.
- **Kanıt Etiketi:** `CODE`, `HARNESS`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: Fenix profilinde PWS anahtarı da koşula eklendiğinde (eklenemiyorsa `radar_on` maddesi `verify` yerine `guard` yapıldığında), Fenix `autoBrake`/`pack1`/`pack2` L:var'ları tanımlandığında ve Airbus yaklaşma listesinden `Max` seçeneği kaldırıldığında.

### Bulgu 10 — X-Plane 12 İstemcisinde HTTP İstek Fırtınası, Pushback Yön Hatası ve Eksik ToLiss Tetikleyicileri (Orta)
- **Uçuş Safhası:** Tüm safhalar — X-Plane 12 (`XPlaneSource.cs`, `toliss-a321-xp12.json`).
- **Pilot Eylemi:** X-Plane 12'de ToLiss A321 ile uçmak ve BetterPushback sırasında motor çalıştırmak.
- **Beklenen vs Gözlenen:**
  1. **Performans / Ağ Yükü (`CODE`):** `SimLoop` bağlıyken her `400 ms`'de bir `XPlaneSource.PollAsync` çağırır; o da her DataRef için ayrı `GET /api/{api}/datarefs/{id}/value` isteğini `Task.WhenAll` ile paralel fırlatır (`XPlaneSource.cs` satır 11841) — saniyede **~50–60 ayrı HTTP isteği** üretir (WebSocket aboneliği kullanılmamıştır).
  2. **Pushback Sırasında Sahte `Taxi` Safhası (`CODE`):** X-Plane'de `std.pushbackState` ve `std.forwardSpeed` eşlemesi yoktur (`Telemetry.cs` satır 10782-10786). `Phase.cs` satır 9687'de `if (engines && gs >= 4 && !parkBrake && !(forward < 2))` kontrolünde `forward` `null` olduğunda `forward < 2` `false`, `!(forward < 2)` ise `true` döner! Dolayısıyla BetterPushback uçağı ≥4 kt hızla **geriye** iterken bir motor çalıştığı anda uygulama 5 sn içinde uçağı **`Taxi` safhasına sokar!**
  3. **ToLiss Profilinde Silinen Otomatik Tetikleyiciler (`CODE`):** `toliss-a321-xp12.json` yalnızca 7 standart DataRef tanımlar (`seatBelts`, `landingL/R`, `apuBleed`, `bat1/2` yoktur). `Profile.KeepReadable()` (`Profile.cs` satır 9896) okunamayan `when` koşullarını temizlerken `whenOptional == false` olan **`cockpit_preparation` ve `line_up` listelerinin `Phases` dizisini boşaltır**; bu iki liste X-Plane'de hiçbir zaman otomatik tetiklenemez veya teklif edilemez.
- **Kokpit Etkisi:** Pushback sırasında erken `Taxi` safhasına geçiş yüzünden yer checklistlerinin süresi zamansız dolabilir; ToLiss'te temel listeler hiç sunulmaz.
- **Yeniden Üretim Adımları:** `XPlaneSource.cs` satır 11835-11842, `Phase.cs` satır 9687 ve `Profile.cs` satır 9891-9898 ile `toliss-a321-xp12.json` dosyasını inceleyin.
- **Kanıt Etiketi:** `CODE`, `UNVERIFIED` (Canlı X-Plane testi yok)
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: X-Plane 12 Web API WebSocket akışına geçirildiğinde, yer hızı vektörü/pushback durumu X-Plane DataRef'leriyle okunup geri itmede `Taxi`'ye geçmediğinde ve ToLiss `AirbusFBW` DataRef'leri canlı simde doğrulanıp eklendiğinde.

### Bulgu 11 — Simülatör Bağlantısı Koptuğunda `Auto` Modun Donması, `SignalMemory` Sıfırlanması ve Mikrofon Yedekleme Sessizliği (Orta)
- **Uçuş Safhası:** Herhangi bir safhada geçici SimConnect kopması veya USB kulaklık temassızlığı.
- **Pilot Eylemi:** Bağlantı koptuğunda açık checklisti elle onaylayarak sürdürmek veya bağlantı geri geldiğinde L:var doğrulamasına devam etmek.
- **Beklenen vs Gözlenen:**
  1. **`Auto` Modda Kilitlenme (`CODE`, `HARNESS`):** `Engine.Tick` (`Engine.cs` satır 9050: `if (snapshot.Paused || (!snapshot.Usable(now) && Mode == CopilotMode.Auto)) return;`) bağlantı koptuğunda sıradaki maddeyi henüz okumadıysa (`!announced`) erken döner; `Confirm()` ise `if (!announced) return false;` (`satır 9115`) dediği için pilot `Manuel` moda geçmedikçe **ne sesle ne de `✓ Onayla` butonuyla checklisti ilerletebilir** (`S_wrong.txt` satır 170-171).
  2. **Yeniden Bağlanmada `SignalMemory` Kaybı (`CODE`):** SimConnect yeniden bağlandığında yeni `session` GUID üretilir; `PhaseEngine` aynı uçuşu korurken (`resumed = true`), `SignalMemory.Observe` (`Verification.cs` satır 10903) `proven.Clear()` çağırarak tüm L:var kanıtlarını siler. O an `0` olan tüm L:var maddeleri (`wingLight=0`, `emerExit=0`, `bat=0`) tekrar `Unknown` durumuna düşer.
  3. **Sessiz Mikrofon Değişimi (`CODE`):** `Input.cs` (satır 6125) kayıtlı mikrofon adını bulamazsa `.DefaultIfEmpty(0)` ile kullanıcıya hiçbir uyarı göstermeden `0` numaralı ses aygıtına (ör. webcam mikrofonuna) geçer.
- **Kokpit Etkisi:** Kısa bir SimConnect kopmasında checklist donar; sonrasında kapanış maddeleri tekrar sesli onay istemeye başlar.
- **Yeniden Üretim Adımları:** `Engine.cs` satır 9050 ve 9115'i, `S_wrong.txt` satır 170-171'i, `Verification.cs` satır 10902-10907'yi ve `Input.cs` satır 6125'i inceleyin.
- **Kanıt Etiketi:** `CODE`, `HARNESS`
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: Simülatör bağlantısı koptuğunda sıradaki maddenin sorusu okunup pilot onayına izin verildiğinde, `PhaseEngine` aynı uçuşu sürdürdüğünde `SignalMemory` korunduğunda ve seçili mikrofon bulunamadığında üst barda açık uyarı gösterildiğinde.

### Bulgu 12 — Telif İzin Notu Bulunan Checklistlerin Dağıtılması ve Bazı Ses Kayıtlarında Anlaşılabilirlik Sorunu (Hukuki Bloker / Orta)
- **Uçuş Safhası:** Dağıtım ve tüm checklist okumaları.
- **Pilot Eylemi:** Paketlenmiş sürümü indirip paylaşmak ve yazarın ses kayıtlarını dinlemek.
- **Beklenen vs Gözlenen:**
  1. `a32x.json` (satır 1675) ve `b737.json` (satır 2963) dosyalarının `"source"` alanında açıkça üçüncü taraf havayolu belgelerine ait oldukları ve herkese açık dağıtımdan önce izin gerektiği yazılıdır; buna rağmen sürüm paketinde yer almaktadırlar.
  2. Ses dosyalarının kendisi pakette olmasa da `whisper.txt` dökümünde 199 kaydın 53'ünde metin farkı görülmektedir; bir kısmı zararsız eşsesliler (`Flaps 15`, `PAX 1 and 2`) iken bazıları yeni bir pilotun yanlış anlayabileceği düzeydedir: `"Armed"` -> `"And..."`, `"Removed"` -> `"Remote"`, `"Free and zero"` -> `"Three and zero."`, `"Nav"` -> `"Now."`, `"Descent checklist complete."` -> **`"This unchecked is complete."`**, `"Takeoff runway?"` -> `"Take off from me?"`, `"Takeoff speeds and thrust?"` -> `"Takeoffs, peace and trust."`.
- **Kokpit Etkisi:** Dağıtım açısından telif riski; kokpitte ise özellikle aksana aşina olmayan yeni pilotlar için bazı soru ve tamamlanma anonslarının anlaşılamaması.
- **Yeniden Üretim Adımları:** `a32x.json` satır 1675, `b737.json` satır 2963 ve `evidence/whisper.txt` satır 607-660'ı inceleyin.
- **Kanıt Etiketi:** `CODE`, `HARNESS` (`whisper.txt`; gerçek ses dinlenemediği için algısal kalite `UNVERIFIED`)
- **Kabul Kriteri:** Şu durumda düzeltildiğini biliriz: Yerleşik profiller telifsiz/izinli özgün simülasyon checklistleriyle değiştirildiğinde ve `whisper.txt`'de anlam kaymasına yol açan ~15 kayıt yeniden kaydedilip doğrulandığında.

---

## 3. Zorunlu Senaryoların (A–F) ve X-Plane 12 Durumunun Özeti

### Senaryo A — Normal Uçuş (Cold & Dark -> Shutdown)
- **Açılış Zamanları ve Sıra (`[HARNESS: S_normal.txt]`, `[CODE]`):** Tüm eşlemelerin önceden güvenilir kılındığı ve akış cümlelerinin (`"departure briefing completed"`, `"cabin report received"`) tam saniyesinde enjekte edildiği ideal sentetik Fenix uçuşunda sıra: `cockpit_preparation (16s)` -> `before_start (34s)` -> `after_start (51s)` -> `taxi (101s)` -> `line_up (137s)` -> `approach (712s)` -> `landing (942s)` -> `after_landing (1154s)` -> `parking (1235s)` şeklindedir. Hiçbir liste çift okunmamıştır; ancak `securing` bataryalar 120 sn dolmadan (`t=1300`) kapatıldığı için **hiç açılmamıştır**.
- **Taze Kurulum Gerçeği (`[HARNESS: S_normal.txt satır 248-250]`):** Eşlemeler güvenilir değilken ve akış cümlesi söylenmediğinde `cockpit_preparation`, `taxi` ve `securing` **tamamen atlanmış**, kalan listelerde ise zaman aşımıyla 9 madde atlanıp 13 madde sesle yanıtlanmıştır.
- **Hazır Olmadan Konuşma:** `Cockpit preparation` (kemer sonrası 180 sn), `Line up` (iniş ışığı sonrası 2 sn), `Approach` (`10000 ft AGL`), `Landing` (takım kolundan 2 sn sonra, takım henüz kilitlenmeden), `After landing` (teker koyduktan sabit 60 sn sonra) ve `Parking` (taksi yolunda park freni çekilirse motorlar çalışırken) pilot hazır olmadan veya ATC konuşması sırasında kendiliğinden konuşmaya başlayabilir (bkz. Bulgu 7 ve 8). *(Not: `a32x.json` içinde ayrı bir `After takeoff` checklisti olmaması hata değildir; kaynak alınan güncel Airbus SOP revizyonuna uygundur. `b737.json` içinde ise `After takeoff` mevcuttur.)*
- **Kalkış ve Yaklaşmada Fare / Ekran İhtiyacı:**
  - **Kutudan çıktığı haliyle (taze kurulum):** PTT ve Vosk olmadığı ve hiçbir sinyal `trusted` olmadığı için pilot her tek maddede ekrana bakıp fareyle `✓ Onayla`'ya basmak zorundadır (**Fenix A320:** `Line up`'ta 3 kez, `Approach + Landing`'de 6 kez; **B737:** `Before takeoff + After takeoff`'ta 8 kez, `Descent + Approach + Landing`'de 10 kez).
  - **Tam kurulum ve tüm sinyaller doğrulandıktan sonra (Fenix A320):** Fareye dokunmak gerekmez; ancak okunamayan maddeler için PTT'ye basıp sesle cevap vermek gerekir (`Line up`: `to_runway` ve eşlemesiz `packs` için **2 kez**; `Approach`: `baro_ref_app`, `minimum` ve eşlemesiz `auto_brake` için **3 kez**; `Landing`: `guard` olan `ecam_ldg` için **1 kez**).

### Senaryo B — Plana Uygun Gitmeyen Durumlar
- **Uçuş Ortasında Açılış (`[HARNESS: S_midair.txt]`):** Seyir (`t=450`) ve yüksek alçalmada (`t=700`, `t=850`) geçmiş yer listeleri doğru biçimde `Passed` işaretlenir ve yaklaşma/iniş/park listeleri sırayla çalışır. Ancak son yaklaşmada takım aşağıdayken (`t=1000`) açıldığında `Approach` açılırken **`Landing` hiç açılmaz**; iniş sonrası takside (`t=1140`) açıldığında uçak kalkış taksisinde sanılır ve **hiçbir varış listesi açılmaz**; kalkış taksisinde (`t=100`) açıldığında ise `Line up` da `Passed` sayıldığı için pist başında kendiliğinden gelmez (bkz. Bulgu 5).
- **Uygulama Çökmesi ve Yeniden Başlatma (`[HARNESS: S_crash.txt]`, `[APP TEST]`):** Oturum durumu diske yazılmasına rağmen geri okunmadığı için çökme sonrası yeniden açılış tamamen hafızasızdır: bitmiş `Approach` tekrar okunur (`t=870`, `t=960`), kısa finalde ve iniş sonrasında `After landing` / `Parking` / `Securing` tamamen kaybolur (`t=1093`, `t=1160`, `t=1236`).
- **Pas Geçme ve İkinci Yaklaşma (`[HARNESS: S_goaround.txt]`):** Yalnızca önceki listeler tamamlanmışken, >700 fpm varyoyla ve takım toplanarak yapılan pas geçmede her iki liste (`approach`, `landing`) ikinci yaklaşmada düzgün açılır. `Landing` listesi açıkken pas geçilirse eski liste tıkanır; varyo 650 fpm kalırsa pas geçme hiç algılanmaz; takım unutulursa ikinci `Landing` hiç açılmaz. Pilotun yanlış algılanan safhayı elle düzeltme imkânı yoktur (bkz. Bulgu 4).

### Senaryo C — Yanlış Onay (False Approval) Analizi ve Tablosu
**Temel Sonuç (`[HARNESS: S_wrong.txt]`, `[CODE: Engine.cs, Verification.cs]`):** Doğrudan yanlış konumdaki bir kumanda veya kopuk/donmuş/duraklatılmış/4x hızlandırılmış veri, uygulamaya **asla sahte otomatik onay (`Verified`) verdirmemektedir** (tek istisna: Fenix `taxi/radar_on` maddesinde PWS anahtarının okunmaması nedeniyle yalnızca radar açıkken PWS kapalı olsa da `Verified` verilmesi ve `before_start/park_brake` maddesinde kural gereği hem `Set` hem `Released` seçeneklerinin geçerli kabul edilmesidir). Güvenilir (`Trusted`) telemetri yanlış konumu gösterdiğinde sesli onay 1. ve 2. denemede de **kesin olarak reddedilir**; pilot ancak sesli `"Negative. Please check."` uyarısından sonra kasıtlı olarak **buton veya klavye tuşuna** basarsa `PilotManual` + `Mismatch=True` (`TELEMETRİ UYUŞMADI`) kaydıyla geçebilir.

| Uçak / Profil | Madde (`liste/id`) | Gerçek Kokpit / Veri Durumu | Uygulama Kararı ve Sesli / Ekran Tepkisi | Kanıt |
|---|---|---|---|---|
| **Fenix A320** (`trusted=True`) | `approach/seat_belts_app`, `before_start/beacon`, `parking/park_brk_chocks` | Kumanda **YANLIŞ** (`0` = Kapalı/Bırakılmış) | **Bekletir (`Pending`)**. Yalnız soruyu okur. Pilot sesle `"On"`/`"Set"` derse: 1. ses **Red** (`"Negative. Please check."`), 2. ses **Red**. Tuş/butonla ısrar edilirse: `PilotManual` (`Mismatch=True`). Kumanda `1` yapılınca (~2 sn): **`Verified`** (`"On"`/`"Set"`). | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=True`) | `parking/wing_lights`, `after_landing/radar_off` | Kumanda **YANLIŞ** (`wingLight=1` Açık; `radar=0` veya `2` Açık) | **Bekletir (`Pending`)**. Sesle `"Off"` #1 ve #2 **Red** (`"Negative. Please check."`). Tuşla override: `PilotManual` (`Mismatch=True`). Kumanda doğru konuma alınınca: **`Verified`** (`"Off"`). | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=True`) | `taxi/radar_on` (*Radar & PWS? On*) | Radar `SYS 1/2` (`0`/`2`), fakat **PWS anahtarı `OFF`** | **Kısmi Eşleme Kusuru:** Profil yalnız `L:S_WR_SYS` okuduğu için PWS kapalı olsa bile **`Verified` (`"On"`)** verir. | `CODE` (`fenix-a320.json`) |
| **Fenix A320** (`trusted=True`) | `before_start/park_brake` (*Parking brake?*) | Park freni `0` (Bırakılmış) veya `1` (Çekili) | İki seçenekli (`Set` / `Released`) tanımlandığı için `0` iken **`Verified` (`"Released"`)**, `1` iken **`Verified` (`"Set"`)** olarak kapatır. | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=True`) | `line_up/tcas`, `taxi/flaps_setting`, `approach/eng_mode_app` | Kumanda **YANLIŞ** (`tcas=0` STBY; `flaps=0` UP veya `4` FULL; `engMode=0` CRANK) | **Bekletir (`Pending`)**. Sesle `"Checked"` kabul edilmez (seçenek adı gerekir). Doğru konuma (`tcas=1/2`, `flaps=1/2/3`, `engMode=1/2`) gelince ilgili seçeneği söyleyerek **`Verified`** olur. | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=True`) | `landing/ecam_ldg` (`guard` kuralı) | İniş takımı kolu **YUKARIDA** (`gearLever=0`) | Otomatik kapanmaz (`guard`). Pilot `"Landing no blue"` derse: ses #1 **Red** (`"Negative. Please check."`), ses #2 **Red**; tuşla override `PilotManual` (`Mismatch=True`). Kol `1` ve takım açıkken (`>0.98`) ses #1 kabul (`PilotVoice`, `Mismatch=False`). | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=False` — **Varsayılan Taze Kurulum**) | `before_start/beacon`, `parking/wing_lights` | Kumanda **YANLIŞ** (`beacon=0`, `wingLight=1`) | **Bekletir (`Pending`)**, 2,5 sn sonra `"Please confirm."` der. Ham okuma çeliştiği için 1. ses **Red** (`"Negative. Please check."`), ancak eşleme doğrulanmamış olduğundan **2. sesli yanıt kabul edilir** (`PilotVoice`, `Mismatch=True`). (Doğru konumdaysa 1. ses kabul edilir.) | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=True`, L:var varlık kuralı) | `before_start/beacon` (veya `0` bekleyen herhangi bir L:var) | Oturum başından beri hiç `0` dışı değer görülmemiş (`beacon=0`) | `SignalMemory` değişkenin varlığını kanıtlayamadığı için `Unknown` sayar: **Bekletir (`Pending`)**, `"Please confirm."` der; ses #1 **Red**, ses #2 kabul (`PilotVoice`, `Mismatch=True`). Olmayan L:var'ın `0` dönmesiyle sahte `"Off"` onayı verilmesini başarıyla engeller. | `HARNESS`, `CODE` |
| **Fenix A320** (`trusted=True`) | `before_start/beacon` (Veri Sorunları) | Kokpitte `OFF`, son değer `1` iken: **Bağlantı koptu** veya **Sim duraklatıldı (Paused)** | **Bekletir (`Pending`)**, hiçbir şey söylemez ve `Auto` modda soru henüz okunmadıysa hem ses hem tuş girişini kilitler (sahte onay yok, fakat liste donar). | `HARNESS`, `CODE` |
| **Fenix A320** (`trusted=True`) | `before_start/beacon` (Veri Sorunları) | Kokpitte `OFF`, son değer `1` iken: **Veri dondu (Stale >3s)** veya **Sinyal kayboldu** | **Bekletir (`Pending`)** — donmuş `1` değerine kanıp otomatik onaylamaz! `"Beacon? / Please confirm."` der ve 1. sesli `"On"` yanıtıyla pilot onayını kabul eder (`PilotVoice`, `Mismatch=False`). | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=True`) | `before_start/beacon` (Sim Rate `4x`) | Sim hızı `4x`, değer `1` veya `0` | `SimRate != 1` iken `Trusted=false` yapılır: `1` olsa bile **otomatik kapatmaz (`Pending`)**, `"Please confirm."` ister (`0` ise ilk seste uyarır, ikinci seste `Mismatch=True` ile geçer). | `HARNESS` (`S_wrong.txt`) |
| **Fenix A320** (`trusted=True`) | `parking/wing_lights` (Kapandıktan sonra değişim) | `wingLight=0` ile `Verified` olduktan sonra, liste bitmeden pilot `wingLight=1` yaptı | Liste sonundaki `Finish()` kontrolü değişikliği yakalar: **`"One item has changed. / Wing lights?"`** diyerek maddeyi `Pending` durumuna geri açar! *(Liste tamamen bittikten sonraki değişimler ise izlenmez.)* | `HARNESS`, `CODE` |
| **Fenix A320** (`ReadOnly` modu) | `before_start/beacon` | Kumanda **YANLIŞ** (`beacon=0`) | Mod gereği doğrulama yapmaz: `"Beacon? / On"` okur, `ReadAloud` (`okundu, doğrulanmadı`) işaretler ve sonunda `"Read only, not verified."` der. | `HARNESS` (`S_wrong.txt`) |
| **PMDG 737** (`trusted=True`) | `preflight/park_brake`, `before_start/anti_collision_on`, `shutdown/anti_collision_off` | Kumanda **YANLIŞ** (`0`, `0`, `1`) | **Bekletir (`Pending`)**; kumanda doğru konuma getirildiğinde (~2 sn sonra) **`Verified`** olur. (`passenger_signs`, `flaps_up`, `landing_lights_off` maddeleri ise `guard` olduğundan yalnız yanlış onayda uyarır.) | `HARNESS` (`S_wrong.txt`) |

### Senaryo D — Ses ve Çevrimiçi Uçuş (IVAO / VATSIM)
- **Ses Seviyesi ve Boşluklar (`[HARNESS: audio_levels.txt]`, `[CODE]`):** 199 WAV kaydının tamamı `48 kHz 16-bit mono`, kırpılmasız (`0 clipped`) ve dengeli ses yüksekliğindedir (`-20.95 dBFS` medyan RMS, tüm dosyalar medyanın ±4 dB içinde). Ancak kliplerin sonundaki sessizlik (`medyan 0.32 s, maks 0.94 s`) ile `SpeechService` sonrası mikrofon kapısı (`PTT ile 350 ms`, **`açık mikrofonda 900 ms`** — `MainWindow.xaml.cs` satır 7546) birleştiğinde açık mikrofonda sorudan hemen sonra verilen hızlı cevaplar yutulabilir.
- **ATC Konuşurken Duraklatma / Tekrarlama / Sürdürme:** `Tekrarla` ve `Devam et` hem sesle hem buton/kısayolla çalışır; ancak Mini Panel'de `Bekle` butonu olmaması, Yoke/Joystick üzerine `Hold` atanamaması ve `Hold` basıldığında uygulamanın telsiz üstüne `"Holding."` diye konuşması online uçuş için kritik bir kusurdur (bkz. Bulgu 2).
- **Yanlış Duyulan / Duyulamayan Cevaplar:** Stüdyo kaydında bile `"On"`, `"Nav"` ve `"Config one plus F"` yüksek oranda kaçırılmakta (`8/53 MISS`), `"Checked"` ise her tek yanıtlı maddeyi doğrulamaktadır (bkz. Bulgu 6).

### Senaryo E — Checklist İçeriği
- **Akış (Flow) vs Checklist Ayrımı (`[CODE]`):** Hem `a32x.json` hem `b737.json` gerçek havayolu normal checklistlerinden alındığı için *"yapılacak işlem akışı"* ile *"kontrol/doğrulama maddesi"* birbirine karıştırılmamıştır; tüm maddeler net soru-cevap (`Challenge / Response`) yapısındadır ve değişken değerler (`Baro ref`, `Minimum`, `MCP`, `Takeoff speeds`) kağıttaki boşluk mantığına uygun biçimde notlarla desteklenmiştir.
- **Terminoloji ve Uçak Uyumu Sorunları (`[CODE]`):** **1)** `ifly-737max` profilinde NG'den kalan `"Landing gear? -> Up and off"` yanıtı 737 MAX kokpitiyle uyumsuzdur ve `"Up"` reddedilir. **2)** `b737.json` alçalma `Autobrake` seçeneklerinde kısa çağrılar (`"One"`, `"Two"`, `"Three"`) ve `Off` telemetri koşulu eksiktir. **3)** `a32x.json` yaklaşma `Auto brake` maddesinde Airbus'ta havada geçersiz olan `"Max"` seçeneği yer almaktadır. **4)** Her iki checklistin telif/izin notu açık dağıtıma engeldir (bkz. Bulgu 7, 9 ve 12).

### Senaryo F — İlk Kullanım, Kurtarma ve Performans
- **Yardımsız İlk Başlangıç:** PTT atanmamış ve Vosk modeli kurulu olmadığı için yeni kullanıcı yardımsız sesli başlangıç yapamaz; canlı simde hiçbir sinyal `trusted` olmadığı için otomatik mod da tek başına ilerlemez (bkz. Bulgu 1).
- **Desteklenmeyen Uçak (`[APP TEST: unsupported_aircraft.png]`, `[CODE]`):** `Boeing 787-10 Asobo` yüklendiğinde 6 sn sonra `Genel (yalnız pilot onayı)` profiline temiz biçimde düşer ve üstte durumu Türkçe açıklar; ancak bu genel profilde yalnızca elle başlatılan çok kısa 2 liste (`Before takeoff` 3 madde, `Landing` 2 madde) bulunur.
- **Bağlantı Kopması / Yeniden Başlatma:** Kısa SimConnect kopmalarında `PhaseEngine` uçuşu korur (`resumed`), fakat `SignalMemory` sıfırlanır ve kopukluk anında `Auto` mod yeni maddede donar (bkz. Bulgu 11). Uygulama kapanıp açıldığında ise geçmiş durumu geri yüklenmez (bkz. Bulgu 5).
- **Performans (`[APP TEST: app_tests_output.txt satır 505-507]`):** Yalnızca ölçülen koşullarla (Intel i7-14700K 28 iş parçacığı, uygulama `--muted`, simülatör kapalı, 60 sn örneklem):
  - Boşta (sim yok): Ana pencere açılışı `0,6 sn`; tek çekirdeğin `%0,05`'i CPU; `158 MB` çalışma kümesi (`93 MB` özel bellek).
  - Örnek veri çalışırken: Ana pencere `0,6 sn`; tek çekirdeğin `%2,99`'u CPU; `175 MB` çalışma kümesi (`109 MB` özel bellek).
  - *(Uyarı: Vosk ses modeli belleğe yüklendiğinde, ses giriş/çıkışı açıkken ve canlı SimConnect/X-Plane çalışırken tüketilen CPU/RAM ölçülmemiştir — `UNVERIFIED`.)*

### X-Plane 12 Durumu (Ayrı Değerlendirme)
- **Kod ve Kapsam (`[CODE]`):** Yerel X-Plane 12.1.1+ Web API (`127.0.0.1:8086`, yalnız `GET`) üzerinden salt okunur bağdaştırıcı yazılmıştır; yalnızca `toliss-a321-xp12` ve `a32x-generic` profilleri mevcuttur (Boeing / Zibo 737 profili yoktur).
- **Olgunluk (`[UNVERIFIED]` / `[CODE]`):** Pakette **sıfır X-Plane testi** vardır. Saniyede ~50–60 HTTP isteği atması, BetterPushback sırasında geri giderken `Taxi` safhasına geçmesi ve `toliss-a321-xp12` profilinde eksik DataRef'ler nedeniyle `Cockpit preparation` ile `Line up` tetikleyicilerinin silinmesi yüzünden X-Plane 12 desteği şu an **deneysel / tamamlanmamış prototip** düzeyindedir (bkz. Bulgu 10).

---

## 4. "Bir Sonraki Uçuşumda Bunu Açık Bırakır mıyım ve Neden?"

**Hayır — bir sonraki çevrimiçi (IVAO/VATSIM) uçuşumda `v0.3.3`'ü varsayılan `Otomatik yardımcı pilot` modunda açık bırakmam; ancak çevrimdışı bir hazırlık uçuşunda kurulumunu yaptıktan sonra yalnız Fenix A320'de, `Manuel` modda (klavye kısayolları atanmış ve Mini Panel açıkken) ikincil bir görsel/sesli hatırlatıcı olarak açık bırakabilirim.**

**Nedenleri:**
1. **VATSIM/IVAO'da Telsiz Önceliği Kırmızı Çizgimdir:** Yaklaşma veya kule kontrolörü çağrı adımı söylediğinde yardımcı pilotu tek bir Yoke düğmesiyle veya Mini Panel üzerindeki tek bir butonla **anında ve tamamen sessizce** susturamamak (üstelik `Bekle` dediğimde telsizin üstüne `"Holding."` diye konuşması) ve pist başında iniş ışıklarını açtığım saniyede (kuleye kalkış izni tekrarı yaparken) 2 sn içinde konuşmaya başlaması çevrimiçi kokpitte kabul edilemez bir dikkat dağıtıcıdır.
2. **En Çok İhtiyaç Duyulan Anda (`Pas Geçme` ve `Yeniden Başlatma`) Güven Kaybı:** Normal giden bir uçuşta deneyimli bir pilot checklisti zaten hatırlar; yardımcı pilota asıl iş yükünün tavan yaptığı **pas geçme (go-around)** veya **aksaklık** anlarında ihtiyaç vardır. Tam bu anlarda `Landing` listesinin açık kalıp ikinci yaklaşmayı kilitlemesi, 650 fpm tırmanışı kaçırması veya iniş takımı aşağıda unutulduğunda ikinci yaklaşmada `Landing` checklistini hiç açmaması güvenimi zedeler.
3. **Buna Karşın Mimari Temeli Çok Sağlamdır:** Simülatöre hiçbir koşulda veri yazmaması (kokpit kumandasına dokunmaması), `MiniWindow`'un simülatör odağını çalmaması (`WS_EX_NOACTIVATE`) ve yanlış anahtar konumunu asla sahte `Verified` olarak onaylamaması çok doğru mühendislik kararlarıdır. Yukarıdaki ATC susturma, safha/pas geçme ve ilk kurulum pürüzleri giderildiğinde her uçuşta keyifle açık bırakacağım bir araca dönüşme potansiyeli yüksektir.

---

## 5. İyi Çalışan ve Kesinlikle Korunması Gereken Davranışlar

1. **Mutlak Salt-Okunur (Read-Only) ve Girdi-Dostu Güvenlik Mimarisi (`[CODE]`):** `MsfsSource` içinde hiçbir `SetDataOnSimObject` veya `TransmitClientEvent` çağrısı, `XPlaneSource` içinde hiçbir `POST/PUT` isteği yoktur; `Joysticks` DirectInput kilidi koymadan `winmm` ile okur, `Bindings` ise düşük seviyeli klavye kancası (`WH_KEYBOARD_LL`) yerine `RegisterHotKey` kullanır. Simülatörü bozmama garantisi kusursuz uygulanmıştır.
2. **Katmanlı Yanlış-Onay (False Approval) Koruması (`[HARNESS]`, `[CODE]`):**
   - `StabilityGate` (en az 2 ayrı örneklem ve ≥2,0 sn kararlılık),
   - `SignalMemory` (MSFS'te var olmayan L:var'ların `0` dönmesine aldanmamak için önce sıfır-dışı kanıt şartı),
   - Simülasyon hızı (`SimRate != 1`), duraklatma (`Paused`) ve bayat veri (`MaxAge > 3s`) durumlarında otomatik onayın kapatılması,
   - Güvenilir telemetri çeliştiğinde sesle asla geçilememesi (yalnız uyarı sonrası kasıtlı tuş/buton ile `Mismatch` bayraklı geçilebilmesi),
   - Liste tamamlanmadan önce geri bozulan bir kumandanın `Finish()` sırasında yakalanıp `"One item has changed."` ile yeniden açılması.
3. **Odak Çalmayan (`NoActivate`) Mini Panel ve Tepsi Davranışı (`[CODE]`):** `MiniWindow`'un `WS_EX_NOACTIVATE` bayrağıyla tıklansa bile simülatör penceresinden klavye odağını almaması ve MSFS `--msfs` argümanıyla başlattığında simülatörün üstüne pencere açmaması masaüstü simülasyon ergonomisi açısından çok değerlidir.
4. **Kısa Bağlantı Kopmalarında Safha Koruma ve Bozuk Değişken İzolasyonu (`[CODE]`):** `MsfsSource`'un her SimVar'a ayrı tanım kimliği vererek reddedilen tek bir değişkenin diğerlerini kaydırmasını önlemesi ve `PhaseEngine.resumed` mantığının kısa SimConnect kopmalarında uçuş bacağını sıfırlamaması.
5. **Yerel Teşhis Şeffaflığı ve "Örnek Veri" Sınırının Korunması (`[APP TEST]`, `[CODE]`):** Her tetikleme kararının o anki sinyal değerleriyle yerel `ucus-gunlugu.txt` dosyasına yazılması, buluta hiçbir telemetri gönderilmemesi ve `Örnek veri` (`Replay`) oturumlarının canlı sinyal güven deposunu (`ConfirmedMappings`) kirletmemesi.

---

## 6. İlk Beş Sonraki Görev (Top 5 Next Tasks)

### Görev 1 — İlk Kullanım Kurulum Sihirbazı, Simülatörsüz Ses Testi ve Standart SimVar Ön-Güveni
- **Pilot Faydası:** Yeni pilot uçuşa girmeden önce mikrofonunu, PTT tuşunu ve ses modelini 1 dakikada çalışır hale getirir; ilk VATSIM uçuşunda "neden beni duymuyor / neden hiçbir şey onaylanmıyor?" şoku yaşamaz.
- **Kabul Kriteri:** İlk açılışta (ve Ayarlar'da simülatör kapalıyken de çalışan) canlı mikrofon + Vosk tanıma testi eklendiğinde, tek tıkla önerilen Vosk modelini (`vosk-model-small-en-us-0.15`) indirme/doğrulama akışı sunulduğunda ve PTT/model hazır değilse uygulama kullanıcıyı `Manuel` moda yönlendirdiğinde tamamlanmış sayılır.

### Görev 2 — Çevrimiçi Uçuş (IVAO/VATSIM) "Acil ATC Susturma" ve Kontrolcü Düğmesi Paketi
- **Pilot Faydası:** ATC çağrı yaptığında pilot elini Yoke/Joystick'ten çekmeden veya Mini Panel'den tek tıkla yardımcı pilotu anında ve **sessizce** beklemeye alır; telsiz talimatlarını asla kaçırmaz.
- **Kabul Kriteri:** `Engine.Hold()` çağrıldığında `"Holding."` seslendirmesi kaldırılıp anında sessiz duraklama sağlandığında, `MiniWindow` üzerine `⏸` (Bekle/Devam) butonu eklendiğinde ve Yoke/Joystick düğmelerine PTT dışında en az `Hold` ve `Confirm` eylemleri atanabildiğinde tamamlanmış sayılır.

### Görev 3 — `PhaseEngine` Profil Sinyali Entegrasyonu, Oturum Kurtarma ve Pas Geçme (Go-Around) Onarımı
- **Pilot Faydası:** Pas geçme, düşük varyolu tırmanış veya uygulama çökmesi gibi stresli anlarda checklist sırası bozulmaz; ikinci yaklaşmada `Approach` ve `Landing` listeleri eksiksiz gelir.
- **Kabul Kriteri:** `PhaseEngine` profildeki `parkBrake`/`gearLever`/`flaps` sinyallerini okuduğunda, pas geçmede (veya UI/ses `"Go around"` komutunda) açık kalmış `Landing` listesi kapatılıp hem `Approach` hem `Landing` (takım aşağıda unutulmuş olsa bile) yeniden kurulduğunda, 500 fpm+ pas geçmeler yakalandığında ve uygulama yeniden başlatıldığında son uçuş bacağının durumu `history/*.jsonl`'den geri yüklendiğinde tamamlanmış sayılır.

### Görev 4 — Airbus ve Boeing Tetikleyici / Profil Eşleme Düzeltmeleri (737 `Before takeoff`, MAX `"Up"`, A320 `Parking`/`Landing`/PWS)
- **Pilot Faydası:** Checklistler taksi yolunun ortasında, klerans okurken veya iniş takımı daha kilitlenmeden zamansız açılmaz; 737 MAX ve Fenix A320 pilotları uçaklarına uygun doğru çağrı ve doğrulamaları alır.
- **Kabul Kriteri:** `b737.json` `before_takeoff` listesi `before_taxi` sonrasına ve pist başı koşuluna bağlandığında, 737 MAX profili `"Landing gear? -> Up"` yanıtını kabul ettiğinde, `a32x.json` `parking` motorların kapanmasını ve `landing` takımların kilitlenmesini (`std.gearExtended > 0.98`) beklediğinde ve Fenix profilinde PWS/`autoBrake`/`packs` eşlemeleri tamamlanıp canlı simde doğrulandığında tamamlanmış sayılır.

### Görev 5 — Ses Tanıma Gramer Sıkılaştırması ve Dağıtıma Uygun Checklist / Ses Paketi Revizyonu
- **Pilot Faydası:** `"On"`, `"Nav"`, `"Config 1+F"` dediğinde tek seferde anlaşılır, ezbere `"Checked"` dediğinde yanlışlıkla `"Off"`/`"Closed"` maddeleri onaylanmaz ve ürün telif engeli olmadan güvenle dağıtılabilir.
- **Kabul Kriteri:** `UniversalConfirms` (`"checked"`) yalnızca beklenen yanıtı `"Checked"` olan maddelerle sınırlandığında, `Decoys` listesi genişletilip `voice_recognition` testinde yanlış kabul `0/305` ve doğru kabul `≥51/53` olduğunda, `whisper.txt`'deki sorunlu ses kayıtları yenilendiğinde ve yerleşik profiller telif izni alınmış/özgün metinlere geçirildiğinde tamamlanmış sayılır.

---

## 7. Değerlendirilemeyenler ve Kanıt Paketindeki Kusurlar / Yanıltıcı Noktalar

### Değerlendirilemeyen Unsurlar (`UNVERIFIED`)
1. **Canlı Simülatör Davranışı (`LIVE SIM` = Yok):** MSFS 2020, MSFS 2024 ve X-Plane 12 üzerinde tek bir saniye bile canlı uçuş testi yapılmamıştır. FSUIPC7 listelerinden ve XML dosyalarından derlenen tüm L:var / SimVar / DataRef adlarının (`L:S_OH_*`, `L:VC_*`, `L:A32NX_*`, `L:INI_*`) güncel eklenti sürümlerinde gerçekten aynı değer aralıklarını döndürüp döndürmediği **canlı olarak doğrulanmamıştır**.
2. **Gerçek Ses Kalitesi ve Akustik Ortam:** 199 adet `.wav` dosyası pakette yer almadığından yazarın ses tonu, konuşma hızı, vurgu doğallığı ve Windows TTS'e düşen eksik kayıtlarla arasındaki geçiş farkı insan kulağıyla dinlenememiştir.
3. **Gerçek Mikrofon, Kulaklık Sızıntısı ve VATSIM Telsiz Gürültüsü:** Ses tanıma testi canlı mikrofonla, farklı aksanlarla veya arka planda vPilot/Altitude ATC sesi varken denenmemiştir; ayrıca B737 sesli yanıtlarının (`b737.json`) hiçbiri `voice_recognition.txt` testine dahil edilmemiştir.
4. **Canlı Performans Etkisi:** Vosk modeli RAM'de açıkken, ses akışı aktifken ve MSFS + Fenix + vPilot çalışırken uygulamanın çerçeve hızına (FPS / frametime spikes) etkisi ölçülmemiştir.

### Kanıt Paketindeki ve Test Düzeneğindeki (`harness_Program.cs`) Kusurlar / Yanıltıcı Noktalar
1. **Sıfır Süreli Konuşmacı Yanılsaması (`harness_Program.cs` satır 946: `Speaker.Busy => false`):** Gerçek uygulamada `Engine.Tick` her soru, yanıt ve sistem cümlesi okunurken `speaker.Busy` bitene kadar bekler (`medyan 1,53 sn` klip süresi + `350–900 ms` mikrofon kapısı). Harness ise konuşma süresini **0 saniye** saydığı için 5 maddelik checklistler gerçekte olduğundan çok daha hızlı kapanmakta ve ardışık safhalardaki (`Before start -> After start`, `Taxi -> Line up`, `Approach -> Landing`) gerçek çakışmaları gizlemektedir.
2. **`rig.TrustAll()` ile Taze Kurulum Gerçeğinin Gizlenmesi (`harness_Program.cs` satır 842, 868, 886, 912):** `S_normal`, `S_midair`, `S_crash` ve `S_goaround` senaryolarının tamamı tüm sinyalleri önceden güvenilir (`TrustAll`) kabul ederek koşturulmuştur; oysa gerçek `v0.3.3` kurulumunda `verifiedOn: []` nedeniyle **hiçbir sinyal güvenilir değildir**. Üstelik `S_normal.txt` içindeki "taze kurulum" alt testinde (`satır 856-859`) ilk koşuda verilen sesli akış cümleleri (`FlowByVoice`) verilmediği için iki koşu elmayla elmayı bile karşılaştırmamaktadır.
3. **`Pilot()` Fonksiyonunun Vosk'u Tamamen Atlaması (`harness_Program.cs` satır 833):** Senaryo testlerindeki yapay pilot, ses tanıyıcıyı kullanmak yerine `Session.Command(..., "checked")` ile doğrudan kusursuz metin enjekte etmektedir. Gerçek Vosk tanıyıcısında `"On"` cevabının 5/6 kez başarısız olduğu gerçeği bu sayede `S_normal` çıktısına hiç yansımamıştır.
4. **Sentetik Telemetri Hileleri ve Eksik Standart Sinyaller (`samples/fenix-tam-ucus.json`):**
   - `std.parkBrake`, `std.gearHandle` ve `std.flapsHandle` sinyalleri örnek dosyaya hiç konulmadığı için `PhaseEngine` tüm senaryolarda uçağı iniş takımı yukarıda, flapsız ve park frensiz sanmıştır (bkz. Bulgu 3).
   - `t=940` adımında iniş takımı kolu (`gearLever=1`), takımların tam kilitlenmesi (`gearExtended=1`) ve son iniş flabı (`flaps=4`) **aynı milisaniyede** set edilerek gerçek uçaktaki 10–12 saniyelik takım açılma gecikmesi gizlenmiştir.
   - `t=1232` adımında park freni çekilmesi ile her iki motorun kapanması aynı anda verilerek `Parking` listesinin motorlar çalışırken erken açılma hatası gizlenmiştir.
5. **`S_wrong.txt` ve `app_tests_output.txt` Tutarsızlıkları / Eksik Dosyalar:**
   - `S_wrong.txt` satır 136-143'te Fenix için `a32x.autoBrake` yanlış konum testi yapıldığı sanılmıştır; oysa `fenix-a320.json`'da `a32x.autoBrake` hiç tanımlı değildir!
   - `S_wrong.txt` satır 181 başlığında *"1) before the list ends 2) after the list ends"* yazmasına rağmen `harness_Program.cs` satır 769-777'de **2. durum ("liste bittikten sonra değişim") hiç kodlanmamış ve test edilmemiştir**.
   - `app_tests_output.txt` satır 491 `first_run_settings : screenshot=True` bildirmesine rağmen pakette `first_run_settings.png` dosyası **yoktur**; `first_run_signals.png` ise Sinyal Testi yerine boş Geçmiş sekmesini çekmiştir.
   - Duman testleri `--data-dir` ile çalıştırıldığından gerçek kullanıcıların her açılışta gördüğü `CreatorCard` penceresi devre dışı kalmış (`MainWindow.xaml.cs` satır 6009); ayrıca `CreatorCard.cs` ve `BRIEF.md`'de bahsedilen `tests/` klasörü `bundle_single.md` içine dahil edilmemiştir.
