# CheckerenList — mimari kararlar (v0.1)

## Katmanlar
- `src/CheckerenList.Core` (net8.0, UI/sim bağımsız): telemetri modeli, uçuş aşaması, checklist tetikleme,
  doğrulama koşulları, checklist oturumu (durum makinesi), uçak/profil eşleme, sesli komut ayrıştırma.
- `src/CheckerenList.Sim`: `MsfsSource` (yerel x64 SimConnect C ABI, PilotPing'den uyarlanmış),
  `XPlaneSource` (X-Plane 12 yerel Web API), `ReplaySource` (kayıtlı/örnek telemetri).
- `src/CheckerenList.App` (WPF): ana ekran, her zaman üstte mini panel, TTS + Eren kayıtları, ses tanıma, kısayollar.
- `profiles/*.json`: uçağa özel, sürümlü checklist ve sinyal eşlemeleri. Yeni uçak = yeni JSON.

## Sinyal modeli
Her okuma `ad -> (değer, son güncelleme)` olarak tutulur. Standart sinyaller (onGround, gs, agl, vs, motorlar…)
adaptörde sabittir. Eklentiye özgü sinyaller profilde tanımlanır (MSFS: SimVar/LVar adı; X-Plane: DataRef adı).

## Yanlış otomatik onaya karşı kurallar
1. Bir madde yalnız **taze** (≤3 sn) ve **kararlı** (≥2 sn aynı sonuç) veriyle telemetriden onaylanır.
2. MSFS'te olmayan bir LVar hata vermeden 0 döndürebilir. Bu yüzden LVar 0 değeri, aynı oturumda o
   değişken en az bir kez 0'dan farklı görülmeden "okunamıyor" sayılır.
3. Her eşleme simülatör + profil bazında güven durumuna sahiptir. `untested` eşleme maddeyi kendiliğinden
   kapatmaz; okunan değer gösterilir, pilot onayı istenir. Kullanıcı kokpitte kumandayı iki yöne oynatıp
   değerin doğru yönde değiştiğini "Sinyal testi" ekranında onaylayınca eşleme o sim+profil için güvenilir olur.
4. Duraklatma, slew, bağlantı kopması ve oturum/uçak değişimi tüm kararlılık ve aşama sayaçlarını sıfırlar
   (aşamanın kendisi korunur). Sim hızı 1x değilken telemetri maddeyi kapatmaz.
   MSFS verisi "yalnız değişince" bayrağı olmadan her saniye istenir; X-Plane her turda yeniden okunur.
   Yani "taze" gerçekten yeni okunan paket demektir.
5. Uygulama simülatöre hiçbir şey yazmaz (SimConnect client event / DataRef write yok).
6. İnsan değerlendirmesi maddeleri (`verify` alanı yok) yalnız pilot onayıyla kapanır.
7. Onay kaynağı ayrı tutulur: Telemetry / PilotVoice / PilotManual / ReadOnly (yalnız okundu) / Skipped.

8. Onay yalnız okunmuş maddeye gider; art arda gelen ikinci onay (0,8 sn) ve konuşma biter bitmez gelen ses
   reddedilir. Güvenilir telemetriye karşı geçiş yalnız düğme/tuşla yapılır, sesle yapılmaz.

## Uçuş aşaması
Parked, Pushback, EngineStart, Taxi, Takeoff, Climb, Cruise, Descent, Approach, Landing, AfterLanding.
Aday aşama belirli süre korunmadan geçilmez (debounce). İlk bağlantı havadaysa aşama doğrudan havadan
belirlenir ve geçmiş yer checklistleri "geçti" sayılır, okunmaz. Touch-and-go ve pas geçme yaklaşma/iniş
checklistlerini yeniden kurar. Park + motorlar kapalı (park freni setse 10 sn, değilse 30 sn) yeni bacağı başlatır.
Yeniden bağlantıda aynı uçak 5 NM içinde ve aynı yer/hava durumundaysa bacak ve ilerleme korunur.

## Checklist tetikleme
Her checklist aşamadan ayrı bir `trigger` tanımlar (aşama + ek koşul + bekleme süresi). Before Takeoff yerde,
taksi sırasında hazır olur. Kullanıcı checklist bazında "otomatik başlat" veya "hazır olunca sor" seçer.
Bir checklist aynı bacakta ikinci kez kendiliğinden başlamaz.

**Ana senaryo: park alanında cold & dark başlangıç**; otomatik akış buna göre tasarlanır.
Motor durumu okunmadan başlangıç aşaması belirlenmez. Yerde motorlar çalışırken veya **pistte** başlanırsa kalkış
öncesi hiçbir liste kendiliğinden gelmez (iptal edilen kalkıştan sonra da); pilot soldan elle başlatır. Pist başlangıcı
`std.onRunway` (MSFS `ON ANY RUNWAY`) ile ilk 15 saniyede anlaşılır (`RunwayStart` olayı): eklenti motorları yüklemeden
sonra açabildiği için (Fenix) motor durumuna güvenilmez. Elle açılan liste aşama değişince durdurulmaz. İnişten sonra, koşulu hâlâ doğru olan liste (beacon açık) önce koşulun bozulmasını bekler. Teklifler
sıraya girer ve yalnız checklistler arasında seslendirilir.

A32X tetikleyicileri kullanıcının tanımıdır (README'deki tablo). `onChange` koşulu önce sağlanmamış görülmeli
(ham okumayla izlenir; başlatma için yine kanıtlı okuma gerekir). `requires`, `afterChecklist`,
`afterTouchdownSeconds` ek şartlardır. Parking ve Securing zinciri motor kapatınca başlayan yeni bacakta korunur.

## Uçak eşleme
Öncelik: MSFS `AircraftLoaded` aircraft.cfg yolu / X-Plane .acf yolu (boyamadan bağımsız), sonra ATC MODEL /
ICAO, sonra TITLE. Beraberlik veya eşleşme yoksa kullanıcı seçer; seçim uçak anahtarı ile hatırlanır.
MSFS 2020/2024 ayrımı SimConnect OPEN mesajındaki uygulama sürümünden (11 = 2020, 12 = 2024).

## Ses
Öncelik: kullanıcının `recordings/<ses kimliği>.wav` dosyası; yoksa Windows yerel TTS, WAV olarak önbellekte.
Ses tanıma: Vosk (çevrimdışı), yalnız o maddenin kabul ettiği sözcüklerden kurulu kısıtlı gramer + [unk].
Gramere ayrıca zıt ve benzer sesli “tuzak” sözcükler eklenir (yoksa “off”, “on” duyulabiliyor) ve güveni 0,6'nın
altındaki sonuç atılır. Bas-konuş varsayılan; uygulama konuşurken ve hemen sonrasında mikrofon girdisi atılır.

## Kaynak/çevre
Sim yoksa seyrek yeniden bağlanma; sim kapanınca veri isteği durur. Global düşük seviyeli klavye/fare kancası ve
Raw Input yok. Tuşlar klavyeden atanır (`RegisterHotKey`). Eren’in isteğiyle (v0.3.2) yalnız bas-konuş ayrıca isteğe bağlı bir joystick düğmesine verilebilir: `winmm` `joyGetPosEx` ile yalnız durum okunur; cihaz kilitlenmez, hiçbir şey gönderilmez, cihaz başına 32 düğme.
