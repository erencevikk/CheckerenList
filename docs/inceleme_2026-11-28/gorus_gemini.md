Değerlendirme raporu aşağıdadır. Bu analiz; uçuş günlüğü (`ucus-gunlugu.txt`), uçak profilleri, checklist tanımları ve kaynak kodun (`Verifier.cs`, `CopilotEngine.cs`, `Scheduler.cs`) çapraz incelenmesiyle hazırlanmıştır.

# CheckerenList - FSLabs A321neo Geri Bildirim Değerlendirme Raporu (28.11.2026)

## 1. Pilot Şikayetlerinin Analizi ve Teşhis

### 1.1. After Start Checklist Erken Tetiklenmesi
*   **Teşhis:** Katılıyorum.
*   **Kanıt:** `a32x.json:201` satırındaki tetik şartı `apuBleed == 0` ile birlikte `eng1Running` ve `eng2Running` sinyallerinin `1` olmasını bekliyor. Ancak `a32x-generic.json:173` içinde bu sinyaller MSFS standart `GENERAL ENG COMBUSTION` değişkenine bağlı.
*   **Kök Neden:** FSLabs ve bazı gelişmiş eklentilerde "Combustion" değişkeni, motor henüz rölanti devrine (idle) ulaşmadan, ateşleme başladığı anda `1` değerini alabilmektedir. Pilotun "2. motoru çalıştırmamışken" demesi, muhtemelen motorun start çevriminde (N2 artışı) olduğunu ancak henüz stabilize olmadığını gösteriyor.
*   **Öneri:** (Seçenek B+) Motorun sadece yanma durumuna değil, N2 devrine de bakılmalı (örn: N2 > %15). `a32x-generic` profiline `a32x.n2_2` gibi bir sinyal eklenmeli veya tetikleyiciye 10-15 saniyelik bir `holdSeconds` eklenerek motorun stabilize olması beklenmelidir.
*   **Güven Düzeyi:** Yüksek (%90).
*   **Risk:** Her add-on için farklı N2 idle değerleri olabilir.

### 1.2. Taxi Checklist Zamanlaması ve Flap Hatası
*   **Teşhis:** Kısmen katılıyorum.
*   **Kanıt:** `a32x.json:262` içinde `holdSeconds: 60` tanımlı. Günlükte (`05:08:44` -> `05:09:45`) tam 61 saniye sonra tetiklenmiş. Pilotun "15 saniye sonra geldi" demesi, uçağın Taxi fazına (GS > 2-5 knot) geçmesinden sonraki süreyi kastettiğini gösteriyor.
*   **Flap Hatası Kök Nedeni:** `a32x-generic.json:115` içinde flaplar `FLAPS HANDLE INDEX` (0, 1, 2, 3) olarak okunuyor. Airbus'ta "Config 1+F" genellikle index 1'dir. FSLabs'te bu index değerleri farklı olabilir veya pilot flapları henüz set etmeden 60 saniyelik süre dolmuş olabilir.
*   **Öneri:** (Seçenek A) `holdSeconds` 60 saniyeden 120 saniyeye çıkarılmalı veya tamamen kaldırılmalıdır. Pilotun "Cabin report received" cümlesi ana tetikleyici olmalı. Flap hatası için FSLabs'in flap index değerleri canlı simde doğrulanmalıdır.
*   **Güven Düzeyi:** Orta (%70).

### 1.3. Line Up Checklist Gecikmesi
*   **Teşhis:** Katılıyorum.
*   **Kanıt:** `a32x.json:442` tetiği iniş ışıklarına (`a32x.landingL/R`) bağlı.
*   **Kök Neden:** Pilotlar iniş ışıklarını bazen pist içine girdikten sonra açar, bu da checklistin Flex/TOGA basıldığı ana sarkmasına neden olur.
*   **Öneri:** (Seçenek A) Strobe ışığı (`LIGHT STROBE`) ana tetikleyici yapılmalı, iniş ışıkları yedek (OR) olarak kalmalıdır.
*   **Güven Düzeyi:** Yüksek (%95).

### 1.4. Approach Checklist İrtifa Sorunu
*   **Teşhis:** Katılıyorum (Hata Uygulamada).
*   **Kanıt:** `a32x.json:488` tetiği `agl < 10000` (yere göre yükseklik) kullanıyor. Günlükte `agl=8327` iken tetiklenmiş.
*   **Kök Neden:** Havacılık prosedürlerinde Approach checklist "10.000 feet MSL" (deniz seviyesi/irtifa) altında okunur. Eğer meydan rakımı yüksekse (örn: 2000ft), 8327 AGL aslında 10.327 MSL demektir. Pilotun "12.000'de geldi" demesi, muhtemelen standart basınç (QNE) ile barometrik irtifa (QNH) arasındaki farktan ve AGL kullanımından kaynaklanıyor.
*   **Öneri:** `agl` yerine `altitude` (MSL) < 10000 kullanılmalı ve pilotun QNH set etmesi için `a32x.baroStandard == 0` (veya ilgili L-Var) şartı eklenmelidir.
*   **Güven Düzeyi:** Tam (%100).

### 1.5. Landing Checklist ve "Landing No Blue" Hatası
*   **Teşhis:** Kritik Hata Tespit Edildi.
*   **Kanıt:** `a32x.json:572` içindeki `ecam_ldg` maddesinde bir `guard` (koruma) var: `std.gearExtended > 0.98`.
*   **Kök Neden:** `CopilotEngine.cs:159` (`LooksDifferent` fonksiyonu) ve `173` (`Contradicts`), bir madde doğrulanırken `guard` şartının sağlanıp sağlanmadığına bakar. Eğer tekerlekler henüz %98 açılmadıysa, pilot "Landing no blue" dese bile sistem "Negative" der. Pilot "takım koyunca geldi" diyor, yani takımlar hareket halindeyken liste başlamış, ancak tam kilitlenmeden (down & locked) cevap verildiği için sistem reddetmiş.
*   **Öneri:** (Seçenek B) `Landing` checklist tetiği `a32x.flaps >= 3` (Conf 3 veya Full) yapılmalı. `ecam_ldg` üzerindeki `guard` şartı esnetilmeli (örn: `> 0.5` veya sadece `gearLever == 1`) veya tamamen kaldırılmalıdır.
*   **Güven Düzeyi:** Çok Yüksek (%98).

### 1.6. Parking ve Securing Gelmemesi
*   **Teşhis:** Teknik Eksiklik.
*   **Parking Nedeni:** Günlükte uçağın durduğu anda `std.parkBrake=0` görünüyor. FSLabs standart SimVar yerine kendi değişkenini kullanıyor olabilir.
*   **Securing Nedeni:** `a32x-generic.json` içinde `a32x.bat1` sinyali tanımlanmamış. `Scheduler.cs` bu sinyali okuyamadığı için tetiği hiç ateşlemiyor.
*   **Öneri:** FSLabs için özel L-Var eşleşmeleri (örn: `L:A32X_PARK_BRAKE_POS`) eklenmeli. `a32x.bat1` sinyali standart `ELECTRICAL MASTER BATTERY:1` olarak profile eklenmelidir.

---

## 2. Açık İşler İçin Tavsiyeler (a-i)

*   **a. "Checked" Kabulü:** Evet, tek cevaplı (statik) maddelerde "Checked" her zaman geçerli bir `accept` alternatifi olmalı. Pilotun iş yükünü azaltır.
*   **b. Fenix PWS:** İkisi birlikte okunmalı. Airbus felsefesinde "Radar & PWS" tek bir sistem bütünüdür.
*   **c. Checklist Kartı Düğmesi:** Kesinlikle gerekli. Otomasyonun şaşırdığı anlarda pilotun manuel müdahale edebileceği bir "zorla başlat" (Force Start) düğmesi UX açısından kritiktir.
*   **e. Vosk "On" Sorunu:** `accept` listesine "ahn", "un", "arm" gibi fonetik benzerler eklenmeli. "Config" kelimesi için ise modelin tanıyabileceği "Configuration" veya "Conf" gibi alternatifler denenmelidir.
*   **h. Canlı Sim Doğrulaması:** Eren; FSLabs'te `GEAR TOTAL PCT EXTENDED`, `FLAPS HANDLE INDEX` ve `BRAKE PARKING POSITION` değişkenlerinin 0/1/kademeli değerlerini `tools/sim-monitor` benzeri bir araçla (varsa) uçuşun kritik anlarında not etmelidir.

## Risk Özeti
En büyük risk, `a32x-generic` profilinin çok geniş bir yelpazeyi (FSLabs, Default, INI) hedeflemesidir. FSLabs gibi karmaşık uçaklar için **`profiles\a32x-fslabs.json`** şeklinde ayrı bir profil oluşturulması, değişken çakışmalarını önlemek için en güvenli yoldur.

**Rapor Sonu.**
