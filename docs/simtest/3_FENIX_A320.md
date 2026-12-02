# Föy 3: Fenix A320

Amaç: Fenix `L:` değerlerinin anlamını görmek ve tetikleri denemek. Karşılaştırma kaynağı ekrandaki kokpit.
Bu uçakta Tandır'ın FSLabs şikâyetleri **sınanmış sayılmaz**.

## Sonuçlar: 29.11.2026, 03:52–04:07 (LTFJ park 804, MSFS 2024, uygulama **0.4.2**)
Anahtarlar Fenix'in kendi `L:` değişkenlerine yazılarak oynatıldı (`tools\SimKumanda`, `F_` adımları; sime yazar).
ACARS'a kayıt yapılmadı. Ses ve mikrofon denenmedi.

| Konu | Sonuç |
|---|---|
| Dokunmadan liste gelmemesi | **Geçti** |
| Cockpit preparation: kemer ON + 180 sn | **Geçti** (03:54:39 → 03:57:39, tam 180 sn) |
| “Seat belts” ve “ADIRS” maddeleri | **Geçti** (okunan 1 ve 1,1,1; “uygun görünüyor”) |
| Before start: beacon | **Geçti** (beacon'dan 2 sn sonra) |
| After start: ikinci motordan önce gelmemesi | **Geçti** (yalnız motor 2 çalışırken ve bleed açıkken gelmedi; iki motor + bleed OFF sonrası geldi) |
| İniş takımı açıklığı | **Hatalı:** “percent over 100” **0,01**; “percent” **1**; üç tekerlek **1** (PMDG ve iFly ile aynı) |
| Taxi, Line up, Approach, Landing, After landing, Parking, Securing | **Denenmedi** (taksi ve uçuş gerekir) |
| Park freni, flap, radar, TCAS, ışıklar (konum konum) | Yalnız açılış değerleri kaydedildi |

Not: uygulamanın standart park freni okuması (yalnız günlükte) Fenix'te çekiliyken 0 görünebiliyor; profil park
frenini `L:S_MIP_PARKING_BRAKE`'ten okuyor.

### Taksi hazırlığı (04:09–04:22): geri itme başarısız, uçak çimene çıktı
| Konu | Sonuç |
|---|---|
| LTFJ taksi haritasının sim’den okunması (`tools\SimMeydan`) | **Çalışıyor:** 147 park yeri, 3535 nokta, 4035 yol; `docs\simtest\meydan\LTFJ.json` |
| Fenix gaz ve burun tekeri komutları | Duruyorken ve kısa yürümede çalıştı (yol takibi denenmedi) |
| Sim’in geri itme komutu | “Etkin” göründü, uçak kımıldamadı |
| Geriye hız yazarak itme (benim yöntemim) | **Hatalı:** uçak ileri-geri sıçradı, sonra ileri hızlanıp yaklaşık 24 kt ile apronu geçti ve **çimene çıktı** (yaklaşık 365 m). İlk fren komutum gitmedi (araç yalnız PMDG’ye gönderiyordu); Fenix park freniyle durduruldu. Çarpma belirtisi görülmedi. **Bu yöntem bir daha kullanılmayacak** |
| Son durum | Motorlar kapalı, park freni çekili, uçak çimende. Devam için uçuş yeniden yüklenmeli |

Olay sırasında Taxi listesi 04:22:48'de okundu: taksi evresinden 60 sn sonra, o anda uçak durmuş ve motorlar
kapatılmıştı. Bu gerçek bir taksi testi sayılmaz; ama Taxi’nin yalnız süreye bağlı olduğunu gösterir. Aynı anda
uygulamanın standart park freni okuması 0 idi (Fenix’in park freni çekiliyken); uçuş evresi bu standart değeri
kullanıyor.

### İkinci deneme (04:39–05:05): park yeri 804’ten pist 06L bekleme noktasına, **başarılı**
Uygulama 0.4.2, “Yalnız oku” modunda, bugünkü tetikler. Geri itme GSX ile, taksi `tools\SimTaksi drive` ile yapıldı.

| Konu | Sonuç |
|---|---|
| Cockpit preparation: kemer ON + 180 sn | **Geçti** (04:40:31 → 04:43:32) |
| Before start: beacon | **Geçti** (04:44:16 → 04:44:18) |
| Geri itme evresi | **Geçti** (04:47:58’de Parked → Pushback, 04:49:32’de geri) |
| GSX geri itme (“Nose Left / Tail Right”) | **Çalıştı:** burun 65° → 334°. Menü açıldığında GSX’te zaten bekleyen bir geri itme vardı; kimin/neyin başlattığı doğrulanmadı |
| After start | **Geçti** (iki motor çalışıp APU bleed kapandıktan sonra, 04:55:56) |
| Taxi | **Geçti** (taksi evresi 04:58:41, liste 04:59:41, uçak yürürken) |
| Otomatik taksi, yaklaşık 3 km | **Çalıştı** (ilk kez): 200 m deneme + bekleme noktasına; son CSV’de en büyük yanal sapma 4,0 m, en yüksek hız 19,6 kt |
| Line up, Approach, Landing, After landing, Parking, Securing | **Henüz denenmedi** |

Bu denemeden önceki yüklemede uçak motorlar kapalıyken sağa doğru kaydı; kendi programlarım kapalıyken de sürdü
(kullanıcı gözlemi). Nedeni bulunamadı; yeniden başlatınca düzeldi. “Uçak 806’da doğdu” bilgisi yanlıştı: o
koordinat uçak hareket ederken okunmuştu. Her yüklemeden sonra önce durduğu ve en yakın park yeri doğrulanmalı.

### İlk kalkış denemesi (05:11–05:14): **başarısız, uçak pist sonundan çıktı**
| Konu | Sonuç |
|---|---|
| Line up: iniş ışığı ON | **Geçti** (05:11:46 → 05:11:48) |
| Kalkış (`SimAirbus`, ilk kez; araç sonradan `tools\FenixA320AIPilot` oldu) | **Başarısız:** gaz ekseni 0,80 ile N1 yaklaşık %57–66 kaldı; hız 108 kt’de takıldı (Vr 121). Uçak 06L sonundan çıkıp sert biçimde yere indi (en büyük G 4,72). Sim duraklatıldı |
| Hata | Gazın kalkış gücü verdiği yerde sınanmamıştı. N1 ve ivme için iptal koşulu yoktu. 79 kt’de N1 %60 görüldüğü halde kalkış durdurulmadı |
| Sonradan eklenen | N1 %78 altındaysa veya ivme yetersizse kalkış iptali (**canlı simde henüz denenmedi**) |
| Yeniden denemeden önce | Gaz ekseninin Fenix kol konumuna karşılığı yerde, motorlar kapalıyken ölçülecek |

### Pist başından uçuş (05:25–06:06): LTFJ 06R → LTFM 35L → park yeri 21, **tamamlandı**
Uygulama 0.4.2 “Yalnız oku” modunda, bugünkü tetikler. Uçuş kodu: `F:\Claude\SolKoltuk`. ACARS’a kayıt yok.

| Liste | Sonuç |
|---|---|
| Before start | Geldi (05:25:38, pist başı yüklemesi sırasında beacon açıkken) |
| Taxi, Line up | Geldi, ama ancak uçak ilk (iptal edilen) kalkışta yürüyünce. Pist başında hiç taksi yapılmadan Line up gelmiyor; Line up, Taxi okunana kadar sırasını bekledi |
| After start | Geldi (motorlar yeniden çalışıp APU bleed kapanınca) |
| Approach | Geldi (alçalma evresinden 6 sn sonra) |
| Landing | Geldi (takım kolu aşağı inince, 05:52:37) |
| After landing | Geldi (konmadan yaklaşık 60 sn sonra, 05:57:04) |
| Parking | Geldi (06:03:16) |
| Securing | Geldi (06:05:43) |

İki Fenix denemesi birlikte bütün otomatik listeler canlıda görüldü (Cockpit preparation park yerindeki denemede).
Tek kesintisiz uçuş değildir. Madde cevapları uçuşta tek tek denetlenmedi; ses denenmedi.

| Uçuş | Sonuç |
|---|---|
| Gaz | Simin gaz ekseni motorlar kapalıyken Fenix kolunu **oynatmadı**. `L:A_FC_THROTTLE_LEFT/RIGHT_INPUT`: 2 rölanti, 4 MCT, 5 TOGA (ekranda doğrulandı), 3 CLB (doğrulanmadı) |
| İlk kalkış bu yüklemede | Eksenle yapıldı; N1 %59’da kaldı, koruma 24 kt’de iptal etti (**koruma çalıştı**) |
| İkinci kalkış | **Başarılı** (kol değişkeniyle, N1 %84) |
| Düz uçuş | 7000 ft, yaklaşık ±5 ft, 230 kt |
| Yaklaşma | Orta hatta oturdu. Flap/takım hız sınırı temkinli kaldığı için hızlandı; flap 1 ve takım elle indirildi |
| Program hatası | Son yaklaşmada flap 3 ↔ FULL arasında gidip geldi (kodda düzeltildi, **uçuşta denenmedi**) |
| İniş | **Sert: −728 ft/dk**, G 1,21, merkezden 1 m, eşikten 469 m. Flare geç ve zayıf. Puan hedefi tutmadı |
| Taksi | Pistten park yeri 21’e yaklaşık 1,4 km; orta çizgiden en fazla 4,6 m ve 10,8 m (park yerine dönüşlü bölüm) |

**İniş takımı ölçümü (hareket halinde):** `GEAR TOTAL PCT EXTENDED` “percent” birimiyle toplanırken ve inerken 0–1
arasında düzgün ilerledi (…0,85, 0,72, 0,60, 0,47, 0,34…). Uygulamanın kullandığı “percent over 100” en fazla 0,01
okudu. Kayıt: `kayitlar\kayit_2026-11-29_052812.csv`.

### 0.4.3 canlı denemesi (06:18–07:06): LTFM 35L pist başından tur
| Konu | Sonuç |
|---|---|
| Pist başı kuralı, ilk paket | **Başarısız:** Before start yükleme ekranında okundu. `ON ANY RUNWAY`, “Ready to fly”a basılana kadar 0 |
| Ölçüm | `CAMERA STATE`: yükleme 31, “Ready to fly” 16, kokpit 2 |
| Düzeltme | Menü, yükleme ve “Ready to fly” ekranlarında veri geçersiz sayılıyor |
| Düzeltme sonrası | **Geçti:** yükleme ekranında yaklaşık 2,5 dk hiçbir liste yok; kokpitte `RunwayStart`; kalkış ve tırmanışta liste yok; ilk gelen Approach |
| Pas geçme | **Geçti:** Approach ve Landing yeniden hazırlandı, ikinci yaklaşmada tekrar okundu |
| After landing | Geldi (07:06:28) |
| Takım okuma | **Geçti:** uygulamanın değeri inerken 0,08 → 1 |

Denemeler Fenix ve MSFS 2024 ile, “Yalnız oku” modunda yapıldı. Son paket (`CheckerenList-0.4.3.rar`) aynı koddan
sonradan üretildi; paketlenmiş hali simde ayrıca denenmedi.

## Bölüm A: yerde, motorlar kapalı
| # | Yapılacak | Okunan | Beklenen / not edilecek | Sonuç |
|---|---|---|---|---|
| A0 | Fenix A320, park yeri, cold & dark | profil `fenix-a320` | Dokunmadan liste gelmemeli. Başlangıç ham değerleri (hiç değişmemiş `L:` değerinde 0 "bilinmiyor" sayılır) | |
| A1 | Bataryalar ve elektrik | `a32x.bat1`, `a32x.bat2` | | |
| A2 | ADIRS 1-3 NAV | `a32x.adirs1..3` | NAV = 1 mi | |
| A3 | Kemer ikazı ON, **180 sn** bekle | `a32x.seatBelts` | Cockpit preparation 180 sn dolunca gelmeli, önce değil | |
| A4 | Park freni | `a32x.parkBrake` | İki yönde | |
| A5 | Beacon ON | `a32x.beacon` | Before start gelmeli | |
| A6 | Wing light, nose light | `a32x.wingLight`, `a32x.noseLight` | | |
| A7 | Landing ışıkları: retract / off / on | `a32x.landingL`, `a32x.landingR` | Beklenen -1 / 0 / 1 | |
| A8 | Flap 0 → FULL → 0 | `a32x.flaps` | Her kademe | |
| A9 | Radar, engine mode, TCAS, emergency exit light | `a32x.radar`, `a32x.engMode`, `a32x.tcas`, `a32x.emerExit` | Her konumun ham değeri | |

## Bölüm B: motorlar
| # | Yapılacak | Beklenen | Sonuç |
|---|---|---|---|
| B1 | APU ve APU bleed ON | `a32x.apuBleed` = 1 | |
| B2 | Motorları sırayla çalıştır | `eng*Running` hangi anda 1 oluyor (FSLabs'teki erken After start sorusu) | |
| B3 | İki motor oturunca APU bleed OFF | After start gelmeli; ikinci motordan önce gelmemeli | |

## Bölüm C: uçuş parçaları (ayrı oturum)
| Liste | Bugünkü şart |
|---|---|
| Taxi | Taksi başlayınca 60 sn sonra |
| Line up | İniş ışığı ON (önce Taxi okunur) |
| Approach | Yerden 10.000 ft altı |
| Landing | Takım kolu aşağı |
| After landing | Temastan 60 sn sonra |
| Parking | After landing sonrası; motorlar kapalı, park freni çekili, duruyor |
| Securing | Parking tamamlanınca; batarya açıkken 120 sn |

FSLabs raporundaki 1–7 önerileri **uygulanmadı**; bu test bugünkü davranışı ölçer.
