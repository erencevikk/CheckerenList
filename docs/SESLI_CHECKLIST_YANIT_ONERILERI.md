# CheckerenList — Pilotun söylediği ve Vosk’un yazdığı

Bu liste normal checklist yanıtlarının Vosk tarafından farklı yazıldığı örnekleri kapsar. Pilot her zaman sol sütundaki normal checklist yanıtını söyler.

## Kabul edilen düzeltmeler

| Pilotun söylediği | Vosk’un yazdığı | Düzeltmenin geçerli olduğu yer |
| --- | --- | --- |
| **NAV** | `now` | A32X/A330/A350 Cockpit preparation → ADIRS. 737 Shutdown → IRSs, **NAV seçeneği**. |
| **ARMED** | `arms` | 737/777 Landing → Speed brake. A350 Before start → Slides ve Taxi/Landing → Ground spoilers. `arms` çıktısı önceki 737 WAV deneyinde görüldü. A350 ve 777’de aynı kural geçerli. |
| **IDLE DETENT** | `idle descent` | 737 Before taxi → Engine start levers. Önceki küçük Vosk modeliyle paket WAV’ında görüldü. |

Düzeltme tam metne ve ses alınırken açık olan checklist maddesine bağlı. Vosk’tan `now` gelirse uygulama normal `nav` yanıtını işler. 737’de bu yanıt doğrudan NAV seçeneğine bağlanır. Güvenilir telemetri OFF gösteriyorsa madde açık kalır. İlgili simülatör verisi okunamıyorsa mevcut pilot onayı akışı kullanılır.

`NAV` kaydı 0,53–0,57 güvenle `now` dönebildiğinden yalnız bu eşleşmenin kabul eşiği 0,50. Diğer yanıtlar, checklist açılışları ve komutlar mevcut eşiklerini kullanır. Genel mikrofon modu ve bas-konuş için aynı madde bağlamı uygulanır. Serbest konuşmada gerçekten `now` söylenir ve Vosk bunu tam `now` olarak üretirse aynı akustik düzeltme uygulanabilir. Bunun için NAV bekleyen maddenin açık olması gerekir.

## Duyulan metin doğru yanıta güvenle bağlanamayan örnekler

| Pilotun söylediği | Vosk’un yazdığı | Sonuç |
| --- | --- | --- |
| **NAV** | `no` | `No` normal bir ret ifadesi olduğu için tek başına onay sayılmaz. Küçük modelde daha önce `now` gramerden çıkarılınca NAV kaydı `no` üretti. |
| **ON** | `ah`, boş metin veya güven eşiği altı `on` | `ah` bir dolgu sesidir. Fenix ve 737 denemelerinde örnekleri var. Sesin daha açık karşılığı olarak `probe heat on`, `both generators on` veya ilgili konu adıyla `on` söylenebilir. |
| **CONFIG ONE PLUS F** | `conf three one plus f` | Eski Vosk denemesinde tek ses kaydı iki farklı flap kademesi içeren metne dönüştü. Bu çıktı maddeyi kapatmaz. |
| **UP** benzeri mırıldanma | `up` | Önceki deneyde düşük güvenli bir yanlış pozitif. Bu yüzden `UP` için eşik azaltılmadı. |

## Kanıt

- Yedi profilde **384/403** kayıt beklenen yanıt olarak kabul edildi. **68/68** checklist adı tanındı. `on`, `off`, `nav` ve `armed` ile yapılan **1.136** ters veya ilgisiz yanıt denemesinde **0** yanlış kabul görüldü.
- Beş NAV denemesinin tamamında Vosk `now` yazdı ve NAV kabul edildi. Fenix A320 **0,56**, FlyByWire A32NX **0,55**, iniBuilds A350 **0,55**, iFly 737 MAX **0,56**, PMDG 737 **0,53**.
- Kurulu Vosk `0.22-lgraph` ile Fenix ADIRS paket WAV’ı `now` (0,53) çıktı ve `NAV` olarak kabul edildi.
- Windows ses senteziyle hazırlanan ADIRS örneklerinde `navigation` kabul edildi. `No`, `off`, `negative`, `attitude`, `not nav`, `not now` ve `switch it now` maddeyi onaylamadı. Gerçek `now` için kullanılan tek sentetik kayıt Vosk’ta `no` olarak çıktı. Başka bir sentetik `nav` kaydı `and a the` olarak çıktı ve onaylanmadı. Bu deney Vosk’un aksan ve mikrofona göre ne üreteceğini belirlemez.
- Uçak seti taramasında A32X/A330 ortak yanıtları için Fenix ve FlyByWire, A350 için iniBuilds, 737 için PMDG ve iFly, 777 için PMDG ve genel manuel profil kullanıldı. Diğer A32X/A330 profillerinde aynı checklist metni kullanılır. Fiziksel mikrofon ve canlı simülatör ile uçuş testi yapılmadı.
- FlyByWire Taxi Radar/PWS (`a_radar_on_pws_auto`) ve A350 Landing FULL flap (`a_full`) kayıtları depoda bulunmadığı için sayıya katılmadı.

### Son taramada reddedilen kayıtlar

| Profil | Doğru cevap → Tanıma çıktısı | Madde |
| --- | --- | --- |
| Fenix A320 | ON → `on` (0,53–0,55) | After start Anti ice, Taxi Radar |
| FlyByWire A32NX | ON → `on` (0,50) | After start Anti ice |
| iniBuilds A350 | ON → `on` (0,55–0,57) | After start Anti ice, Taxi Radar, Landing Seat belts |
| iFly 737 MAX | ON → `on` (0,52–0,58) | Preflight Window heat, Before taxi Generators, Probe heat ve Anti ice, After takeoff Engine bleeds |
| iFly 737 MAX | ON → `ah` (0,50) | Electrical power down Ground service |
| PMDG 737 | ON → `ah` (0,46–0,58) | Before taxi Generators ve Probe heat, After takeoff Engine bleeds |
| PMDG 737 | ON → `on` (0,55) | Before taxi Anti ice |
| iFly/MAX ve PMDG 737 | IDLE DETENT → `idle detent` (0,59) | Before taxi Engine start levers |
| PMDG 777 | ON → `on` (0,59) | Before taxi Anti ice |

Önceki ses bulguları ve test kodu. [Tarihsel Vosk denemesi](degerlendirme_2026-11-27/kanit/voice_recognition.txt) · [Önceki paket ses matrisi özeti](CODEX_ILERLEME.md) · [WAV test aracı](../tests/CheckerenList.Tests/VoiceMatrix.cs)
