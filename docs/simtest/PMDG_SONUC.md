# PMDG 737-800: tam test sonucu (29.11.2026, MSFS 2024, LTFM D1)

Test edilen: düzeltilmiş geliştirme kopyası (derleme klasörü, `pmdg-737.json` 1.1). **Henüz paketlenmedi**; 0.4.1'de bu
düzeltmeler yok. Düğmeler PMDG'nin SDK komutlarıyla oynatıldı (gerçek fare tıklamasıyla karşılaştırılmadı), maddeler
ekrandaki **Onayla** ile geçildi. Ses, mikrofon ve sesli okumanın duyulması **denenmedi**.

## Listelerin kendiliğinden gelişi: 12 listenin 12'si canlıda geldi
| # | Liste | Canlı (saat, ne zaman geldi) |
|---:|---|---|
| 1 | Preflight | Dördüncü window heat'ten sonra (01:20); üçte gelmedi |
| 2 | Before start | Preflight tamam + APU (01:23) |
| 3 | Before taxi | İki motor, duruyorken flap 1 (01:36, 02:42) |
| 4 | Before takeoff | Taksi algılandıktan 2 sn sonra (02:47:57, 9,5 kt) |
| 5 | After takeoff | Tırmanışta flap UP'tan 5 sn sonra (03:02:09) |
| 6 | Approach | 03:07:01, **Descent'ten önce** (aşağıdaki bulgu) |
| 7 | Descent | Approach'tan sonra sırasını bekleyip (03:07:26) |
| 8 | Landing | Takım indirildikten hemen sonra (03:18:37) |
| 9 | After landing | Teker koyduktan 61 sn sonra (03:22:47) |
| 10 | Shutdown | Uçuş sonrası iki motor durunca (03:25:24) |
| 11 | Secure | Shutdown tamamlanınca, IRS'ler OFF iken (03:26:20); NAV'da ve tek IRS OFF'ta gelmediği 01:52'de görüldü |
| 12 | Electrical power down | Secure tamamlanınca (03:26:42) |

1-3 parkta ve pist üzerinde ayrı oturumlarda; 5-12 **tek, kesintisiz uçuşta** geldi. Uçuşta uygulama **"Yalnız oku"**
modundaydı (listeler pilot onayı beklemeden okunup kapandı); bu uçuşta madde cevapları sınanmadı. Uçuştan sonra mod
Manuel'e döndürüldü. Ses, mikrofon ve sesli okumanın duyulması denenmedi.

### Uçuş
`tools\SimPilot` (yalnız bu test için yazılan kaba bir test pilotu; kumandaları SimConnect olaylarıyla oynatır) LTFM
pistinden kalktı, yaklaşık 11.500 ft'e çıktı, dönüp aynı piste indi ve merkez hattında durdu. Takım ve flap
anahtarları PMDG komutlarıyla oynatıldı. Gerçek bir pilotun uçuş temposu ya da yöntemi değildir. Tırmanışta ilk
yazdığım burun kontrolü salındı; havada yenisiyle değiştirildi. Takım kolu yönü ilk denemede tersti; düzeltildi.
Uçuş kayıtları: `docs\simtest\kayitlar\ucus_*.csv`.

### Bulgu: alçak seyirde Approach, Descent'ten önce okunuyor
Seyir 11.500 ft idi. Alçalma evresi ancak 10.000 ft'in altında algılandı (yüksekten inişte 30 sn'lik onay), böylece
Approach'un şartı (alçalırken 10.000 altı, 5 sn) Descent'inkinden (10 sn) önce doldu. Yüksek seyirden (ör. FL350)
alçalmada Descent evresi 10.000'in çok üstünde algılanacağı için sıranın doğru olması beklenir; canlıda yalnız bu
alçak uçuş denendi. Değiştirilmedi (tetik değişikliği onay ister).

## Uygulamanın kokpitten kontrol ettiği maddeler (listeler elle açılarak)
| Madde | Doğru konumda | Yanlış konumda |
|---|---|---|
| Parking brake (Preflight, Shutdown) | Uygun gösterdi | Fren bırakılamadığı için denenmedi |
| Passenger signs ON (Before start) | Tek onayla geçti | – |
| Passenger signs OFF (Shutdown) | – | Kemer açıkken uyardı |
| Anti collision OFF (Shutdown) | – | Açıkken uyardı |
| Autobrake RTO (Before taxi) | İkinci onayla geçti* | OFF'ta uyardı |
| Flaps up (After takeoff) | – | Flap 1'de uyardı |
| Autobrake seçimi (Descent) | Konumu okudu (30 = "2"), cevabı bekledi | – |
| Landing gear down (Landing) | "Uygun" dedi (kol 1, takım 1), tek onayla geçti | Takım yerde kaldırılamaz |
| All landing lights OFF (Shutdown) | – | Biri açıkken uyardı |
| IRS (Shutdown, Secure) | İki seçiciyi de okudu (20/20, sonra 0/0) | – |

\* 02:43'te ayrıca denendi: RTO doğruyken ilk onayda "okunan değer uygun" gösterdi ve geçti.
"Anti collision ON" (Before start) maddesine kadar gidilmedi.

## Okumalar: konum konum canlı
| Bilgi | Kaynak | Denenen | Sonuç |
|---|---|---|---|
| Window heat 1–4 | PMDG yayını | kapalı/açık, ayrı ayrı | Geçti |
| APU anahtarı | PMDG yayını | OFF, ON (START dönüşü) | Geçti |
| Fasten belts | PMDG yayını | OFF, AUTO, ON | Geçti (AUTO bilerek okunmuyor) |
| Auto brake | PMDG yayını (yeni) | RTO, OFF, 1, 2, 3, MAX | Geçti |
| IRS 1 / IRS 2 | PMDG yayını (yeni) | IRS1: 4 konum; IRS2: OFF–NAV | Geçti |
| İniş takımı | PMDG yayını (üç yeşil) | yerde, güç varken | Geçti; takım kapalı ve hareket halinde yalnız otomatik test |
| Flap | standart | UP,1,2,5,10,15,25,30,40 | Geçti |
| Motorlar | standart | çalıştırma, kapatma | Geçti. Not: yakıt kolundan ~10 sn sonra, ateş alınca "çalışıyor" sayılıyor |
| Anti collision | standart | açık/kapalı | Geçti |
| İniş ışıkları | standart | sabit L/R, sol katlanır | Geçti |
| Park freni | standart | yalnız "çekili" | Bırakılmış hâli denenmedi |
| İniş takımı kolu | standart | yalnız "aşağı" | Yukarı hâli uçuşta |
| APU devri | standart | – | PMDG'de hep 0; zararsız (anahtar yeterli) |

## Bu testte bulunup düzeltilenler
1. Window heat standart değerden okunmuyordu → Preflight hiç gelmiyordu.
2. APU standart değerden okunmuyordu → Before start gelmiyordu.
3. Kemer ikazı hep "kapalı" okunuyordu → yanlış uyarı.
4. İniş takımı 0,01 okunuyordu → "takım aşağı" uyuşmuyordu.
5. Auto brake hiç okunmuyordu → RTO ve iniş auto brake'i kontrol edilemiyordu.
6. IRS hiç okunmuyordu → Secure 30 sn ile geliyordu. **Davranış değişti:** artık iFly'daki gibi iki IRS OFF olunca gelir.
   IRS'ler NAV'da bırakılırsa Secure kendiliğinden gelmez; adıyla açılır.

## Bilinen sınırlar
- Veri yayını gerekir: `737_Options.ini` → `[SDK] EnableDataBroadcast=1`.
- Kemer AUTO'da karşılaştırılmaz (kapanışta AUTO kalırsa uyarmaz).
- Uygulamanın kontrol etmediği maddeler (oksijen, hidrolik paneli, paketler vb.) pilot onayında; bunlar bu çalışmada
  eklenmedi.
- 737-600/700/900 denenmedi.

## Park frenini programla bırakma denemeleri (02:00–02:23): başarılamadı
| Yol | Sonuç |
|---|---|
| Pedal ekseni komutu, sürekli ve "önce bırak sonra bas" | Pedallar sim'de gerçekten oynadı (0,06 ↔ 1,00); fren bırakılmadı |
| PMDG kol olayı: tek basış, sol tık, parametre 0/1; pedallar basılıyken | Bırakılmadı |
| Aynı komut kokpit tıklaması kodu ve PMDG kumanda alanı ile | Bırakılmadı |
| Sim'in park freni komutları (aç/kapat, doğrudan ayarla), art arda fren komutu | Bırakılmadı |
| Klavye: sayısal tuş takımı nokta, nokta, Ctrl+nokta | Bırakılmadı |
| Kolun değişkenine (`L:switch_693_73X`) 0 yazmak | Kol değeri 100→0 oldu, **fren çekili kaldı** |
| Uçuşu pistte başlatmak | Yüklenirken fren bırakık ve motorlar çalışır görüldü; "Ready to fly" sonrası PMDG kendi cold & dark durumunu yükleyip freni yeniden çekti |

Gözlemler: park freni çekiliyken sim'de iki fren pedalı da 1,00 okunuyor. Bir denemede (iki motor çalışırken, ikinci
pedala basıldığı anda) park freni ışığı 0,2 sn söndü ve geri yandı; tekrarlanamadı. **Neden bulunamadı.** Fiziksel pedal,
WinWing/TCA donanımı ya da bir köprü programının etkisi **dışlanmadı, kanıtlanmadı** (SimAppPro, SimLogic ve FSUIPC7
çalışıyordu).

## Park freni Eren tarafından bırakıldıktan sonra (02:26–02:49)
- Bırakılınca park freni, iki fren pedalı ve PMDG kol değeri 0 oldu; fren bırakık kaldı.
- Gazla ilk denemede uçak yürümedi (motorlar güç veriyordu): **tekerlek takozları takılıydı** (FMC: `FS ACTIONS >
  GROUND SERVICES > WHEEL CHOCKS SET`). FMC tuşlarıyla kaldırılınca uçak yürüdü ve **Before takeoff geldi.**
- MSFS'in kayıtlı **TCA Q-Eng 1&2** profillerinde `PARKING_BRAKE_SET -> Düğme 20` ve sol/sağ fren eksenleri
  `R eksenleri` atamaları var. Hangi profilin etkin olduğu dosyadan anlaşılmıyor. Programla bırakamamanın nedeni
  **hâlâ kanıtlanmadı**; takoz o denemelerde de takılıydı, onun etkisi de ayrıca sınanmadı. Fren, takozlar
  kaldırıldıktan sonra programla yeniden çekilip bırakılmadı (takılı kalma riski).
- Not: motorlar çalışırken (pist başlangıcı gibi) algılanan bir başlangıçta uygulama yer listelerini kendiliğinden
  okumaz; bu bilinçli kuraldır. Pistte başlayıp PMDG cold & dark'a döndükten sonra da kural, uygulama yeniden
  başlatılana kadar sürdü.

## Park freni: sonuç (03:28-03:30)
TCA park freni kolu **indirilmiş** durumdayken fren programla **çekildi** (pedallar + kol komutu) ve **bırakıldı**
(yalnız pedallara yeni basış). Tekerlek takozları **takılıyken de** aynı sonuç alındı; takoz etkisi elendi. Önceki
başarısız denemelerle bilinen anlamlı fark TCA kolunun konumu (Eren: "TCA park freni kolu ve frene bastım").
**Güçlü sonuç:** kol çekiliyken donanım, programın bıraktığı freni geçersiz kılıyordu. Kol tekrar çekilerek ters yönde
sınanmadı. CheckerenList sime yazmadığı için bu durum uygulamayı etkilemez.

## Kalanlar
- **Paketleme:** düzeltmeler yalnız geliştirme kopyasında; arkadaşlardaki 0.4.1'de yok.
- Ses tanıma, mikrofon ve sesli okumanın duyulması denenmedi.
- Uçuştaki listelerde pilot cevapları sınanmadı ("Yalnız oku").
- Alçak seyirde Approach/Descent sırası (karar bekliyor).
- 737-600/700/900 denenmedi.
