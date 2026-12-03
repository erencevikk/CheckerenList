# Checklist soruları ve sesli yanıtlar

## 0.6.17 ile eklenen yanıtlar

- PMDG 777 kalkış hızları, `one three five, one four zero, one four five` gibi sırasıyla etiketsiz de okunabilir. Altimetreler için `captain one zero one three h p a, first officer one zero one three h p a` de. Söylenen iki değer farklıysa madde açık kalır.
- Airbus kalkış yanıtında FLEX veya TOGA hızların önünde de söylenebilir. Pist ve kavşağı birlikte söylemek için `runway two seven left, intersection Bravo Two` de. Önceden bildirilmiş pist veya giriş değiştiğinde kalkış verisini tekrar kontrol et ve yanıtın sonuna `takeoff data rechecked` ekle.
- İlgili CAT III yaklaşmasında `CAT three, no D H` yanıtı pilot onayıdır. A350’de `CONF three` ile `FULL` ayrı flap seçenekleridir.
- FlyByWire A32NX Taxi ve Landing listelerine `Cabin ready`, Parking listesine `Yellow electric pump off` eklendi. Taxi radar yanıtı `Radar on and predictive windshear auto` oldu.

After Landing, pist çıkışı güncel veriden doğrulanırsa açılır. Bu veri yoksa teker koyduktan 90 saniye sonra yerde açılır.

## 0.6.16 ile eklenen yanıtlar

| Profil | Soru | İngilizce yanıt örneği |
| --- | --- | --- |
| PMDG 777 | Flight instruments? | `heading two seven zero, altimeter one zero one three` |
| PMDG 777 | MCP? | `V2 one four five, heading two seven zero, altitude five thousand` |
| PMDG 777 | Takeoff speeds? | `V1 one three five, V rotate one four zero, V2 one four five` |
| PMDG 777 | Trim? | `five point two units` veya `stabilizer green band, rudder zero, aileron zero` |
| PMDG 777 | Landing data? | `V ref twenty five slash one four five, radio minimums two hundred` |
| PMDG 777 | Altimeters? | `twenty nine point nine two both set` |
| PMDG 777 | Flaps? / Autobrake? | `thirty thirty thirty green light`, `rejected takeoff` veya alçalışta seçime göre `one`–`four` |
| A320 ailesi, A330, A350 | Fuel quantity? / Baro ref? | `seven thousand five hundred kilograms checked` / `one zero one three both set` |
| A320 ailesi, A330, A350 | Takeoff speeds and thrust? | `V1 one three five, V rotate one four zero, V2 one four five, flex fifty two`. FLEX yerine seçiliyse `TOGA` da geçer. |
| A320 ailesi, A330, A350 | Pitch trim? / FCU altitude? | `zero point five percent nose up` / `altitude five thousand feet` |
| A320 ailesi, A330, A350 | Runway and SID? / Takeoff runway? | `runway two seven left, SID tango echo tango sierra india one alpha` / `runway two seven left` |
| A320 ailesi, A330, A350 | Minimum? | `radio minimums two hundred feet` veya `decision altitude five hundred` |
| iniBuilds A350 | Runway condition? / Auto brake? | `runway condition code five`, `braking action good to medium` / `brake to vacate` veya `B T V contaminated` |

`Checked` ve `confirmed` genel pilot onayıdır. Güvenilir telemetriyle uyuşmazlık varsa sesli onay maddeyi kapatmaz. Sayılı çağrılar pilot onayı olarak işlenir. 777’de CHKL, A350’de C/L MENU pilot kutucukları kokpitte elle işaretlenir.

## A32X checklist sırası

Aşağıdaki “Fenix okuyor mu” sütunu Fenix profilini esas alır. ⚠ işareti önceki sentetik ses denemesinde en az bir tanıma hatasını gösterir.

## Cockpit preparation (Kokpit hazırlığı)

Başlama: “departure briefing completed” deyince. Söylemezsen seat belts ON'dan 7 dakika sonra “ready” der

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 1 | Gear pins and covers? | Removed | removed, on board, stowed, on board and stowed, checked, confirmed | Hayır, onayın |
| 2 | Fuel quantity?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar. (kg/lb)</sub> | Checked | checked, checked balanced, confirmed | Hayır, onayın |
| 3 | Seat belts? | On | on, checked, confirmed | Evet |
| 4 | ADIRS? | Nav | nav ⚠, navigation, checked, confirmed | Evet |
| 5 | Baro ref?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar. (BOTH: iki pilot)</sub> | Checked | checked, set, set and cross checked, cross checked, standard, standard cross checked, q n h set, confirmed | Hayır, onayın |

## Before start (Motor çalıştırma öncesi)

Başlama: Beacon açılınca

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 6 | Parking brake? | Set / Released | **Set:** set, on, parking brake on<br>**Released:** released, off, parking brake off | Evet, gördüğü cevabı söyler |
| 7 | Takeoff speeds and thrust?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar. (BOTH: iki pilot)</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 8 | Windows?<br><sub>(BOTH: iki pilot)</sub> | Closed | closed, closed and locked, checked, confirmed | Hayır, onayın |
| 9 | Beacon? | On | on, checked, confirmed | Evet |

## After start (Motor çalıştırma sonrası)

Başlama: APU bleed kapatılınca (ya da “hand signal received”)

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 10 | Anti ice? | Off / On | **Off:** off, all off<br>**On:** on, engine anti ice on | Hayır, onayın |
| 11 | ECAM status? | Checked | checked, confirmed | Hayır, onayın |
| 12 | Pitch trim?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar. (%)</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 13 | Rudder trim? | Neutral | neutral, zero, checked, confirmed | Hayır, onayın |

## Taxi (Taksi)

Başlama: “cabin report received” deyince. Söylemezsen taksi başladıktan 1 dakika sonra “ready” der

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 14 | Flight controls?<br><sub>(BOTH: iki pilot)</sub> | Checked | checked, confirmed | Hayır, onayın |
| 15 | Flaps setting?<br><sub>(BOTH: iki pilot)</sub> | Config one plus F / Config two / Config three | **Config one plus F:** config one plus f ⚠, flaps one, flaps one plus f, one plus f, conf one ⚠<br>**Config two:** config two ⚠, flaps two, conf two ⚠<br>**Config three:** config three ⚠, flaps three, conf three ⚠ | Evet, gördüğü cevabı söyler |
| 16 | Radar and predictive windshear system? | On | on, on and auto, checked, confirmed | Evet |
| 17 | Engine mode selector? | Normal / Ignition start | **Normal:** normal, norm<br>**Ignition start:** ignition start, ignition, ign start ⚠, start | Evet, gördüğü cevabı söyler |
| 18 | ECAM memo?<br><sub>AUTO BRK MAX · SIGNS ON · CABIN READY · SPLRS ARM · FLAPS T.O · T.O CONFIG NORM</sub> | Takeoff no blue | takeoff no blue, no blue, t o no blue, takeoff memo no blue, checked, confirmed | Hayır, onayın |

## Departure change (Kalkış değişikliği (elle))

Başlama: İsteğe bağlı, elle

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 19 | Runway and SID?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar.</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 20 | Flaps setting?<br><sub>(BOTH: iki pilot)</sub> | Config one plus F / Config two / Config three | **Config one plus F:** config one plus f ⚠, flaps one, flaps one plus f, one plus f, conf one ⚠<br>**Config two:** config two ⚠, flaps two, conf two ⚠<br>**Config three:** config three ⚠, flaps three, conf three ⚠ | Evet, gördüğü cevabı söyler |
| 21 | Takeoff speeds and thrust?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar. (BOTH: iki pilot)</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 22 | FCU altitude?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar.</sub> | Checked | checked, set, confirmed | Hayır, onayın |

## Line up (Pist başı)

Başlama: Taksi aşamasında landing light açılınca (ya da “line up flow completed”)

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 23 | Takeoff runway?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar. (BOTH: iki pilot)</sub> | Checked | checked, confirmed | Hayır, onayın |
| 24 | TCAS? | T A R A / T A | **T A R A:** t a r a, tara, ta ra ⚠<br>**T A:** t a, ta, t a only | Evet, gördüğü cevabı söyler |
| 25 | Packs one and two? | On / Off | **On:** on, packs on, both on<br>**Off:** off, packs off, both off | Hayır, onayın |

## Approach (Yaklaşma)

Başlama: “below ten thousand” deyince. Söylemezsen yerden yaklaşık 10.000 ft altında “ready” der

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 26 | Baro ref?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar. (BOTH: iki pilot)</sub> | Checked | checked, set, set and cross checked, cross checked, standard, standard cross checked, q n h set, confirmed | Hayır, onayın |
| 27 | Seat belts? | On | on, checked, confirmed | Evet |
| 28 | Minimum?<br><sub>Değer kâğıtta boş: pilot kendi değerini kontrol edip onaylar.</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 29 | Auto brake? | Auto brake off / Low / Medium / Max | **Auto brake off:** auto brake off, off, manual braking<br>**Low:** low, auto brake low, brake low<br>**Medium:** medium, auto brake medium, brake medium<br>**Max:** max | Hayır, onayın |
| 30 | Engine mode selector? | Normal / Ignition start | **Normal:** normal, norm<br>**Ignition start:** ignition start, ignition, ign start ⚠, start | Evet, gördüğü cevabı söyler |

## Landing (İniş)

Başlama: İniş takımı indirilince (ya da havada “cabin report received”)

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 31 | ECAM memo?<br><sub>LDG GEAR DN · SIGNS ON · CABIN READY · SPLRS ARM · FLAPS SET</sub> | Landing no blue | landing no blue, no blue, landing memo no blue, checked, confirmed | Yalnız uyarı (takım inmediyse) |

## After landing (İniş sonrası)

Başlama: Teker koyduktan 1 dakika sonra (ya da “after landing flow completed”)

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 32 | Radar and predictive windshear system? | Off | off, radar off, checked, confirmed | Evet |

## Parking (Park)

Başlama: After landing sonrası durunca park freni çekilince (ya da “parking flow completed”)

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 33 | Parking brake or chocks? | Set | set, chocks ⚠, checked, confirmed | Evet |
| 34 | Engines? | Off | off, engines off, checked, confirmed | Evet |
| 35 | Wing lights? | Off | off, checked, confirmed | Evet |
| 36 | Fuel pumps? | Off | off, pumps off, checked, confirmed | Hayır, onayın |

## Securing the aircraft (Uçağı güvenceye alma)

Başlama: “last passenger left” deyince. Söylemezsen Parking bittikten 2 dakika sonra, bataryalar açıksa “ready” der

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Fenix okuyor mu |
|---:|---|---|---|---|
| 37 | Oxygen? | Off | off, checked, confirmed | Hayır, onayın |
| 38 | Emergency exit light? | Off | off, checked, confirmed | Evet |
| 39 | EFBs? | Off | off, switched off, checked, confirmed | Hayır, onayın |
| 40 | Batteries? | Off | off, checked, confirmed | Evet |

## Komutlar

- **Tekrar okut:** repeat, say again
- **Beklet:** hold, hold checklist, stand by
- **Devam et:** continue, resume, resume checklist
- **Geri al:** undo, go back
- **Atla:** skip, skip item
- **Baştan başlat:** restart checklist
- **Hazır olanı başlat:** start checklist
- **Akış cümlesi (bas-konuş):** departure briefing completed, hand signal received, cabin report received, line up flow completed, below ten thousand, after landing flow completed, parking flow completed, last passenger left
- **Adıyla başlat:** cockpit preparation checklist, before start checklist, after start checklist, taxi checklist, departure change checklist, line up checklist, approach checklist, landing checklist, after landing checklist, parking checklist, securing checklist
