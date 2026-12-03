# B737 checklist: sorular ve kabul edilen cevaplar

0.6.17, `thirteen thousand five hundred pounds, pumps on` gibi pound yanıtlarını ve brifing gözden geçirmesinde `TO two, assumed temperature forty` gibi kalkış itişi yanıtlarını kabul eder. Okunabilen değerler aynı birime çevrilerek karşılaştırılır. Sayılı yanıt pilot onayı olarak kaydedilir.

Uygulamanın kullandığı dosyadan üretildi. "Okuyor" sütunu iFly ve PMDG profillerini ayrı gösterir.

`Checked` ve `confirmed` seçenekli maddelerde de genel pilot onayıdır. Konumu bildirmek için gördüğün seçeneğin adını söyle. Güvenilir veriyle uyuşmazlıkta sesli onay maddeyi kapatmaz. ⚠ işareti önceki sentetik ses denemesinde en az bir tanıma hatasını gösterir.

## 0.6.15 ile eklenen yanıtlar

| Checklist | Soru | İngilizce yanıt örneği |
| --- | --- | --- |
| Preflight | Flight instruments? | `heading two seven zero, altimeter one zero one three` |
| Before start | Fuel? | `six thousand kilograms, pumps on` |
| Before start | MCP? | `V2 one four five, heading two seven zero, altitude five thousand` |
| Before start | Takeoff speeds? | `V1 one three five, V rotate one four zero, V2 one four five`. `V R` da kullanılabilir. |
| Before taxi | Autobrake? | `reject takeoff` veya `rejected takeoff` |
| Before takeoff | Flaps? | `five five five green light` veya `five slash five slash five green light` |
| Before takeoff | Stabilizer trim? | `five point two units` |
| Descent | Pressurization? | `landing altitude set` veya `landing altitude five hundred` |
| Descent | Autobrake? | Seçili konuma göre `one`, `two` veya `three` |
| Descent | Landing data? | `V ref thirty slash one four five, minimums two hundred`. `Minimum` da kullanılabilir. |
| Approach | Altimeters? | `one zero one three` veya `twenty nine point nine two` |
| Landing | Flaps? | `thirty thirty thirty green light` veya `thirty slash thirty slash thirty green light` |

PMDG veri yayını etkin ve veri güncelse, MCP’de seçili IAS, heading ve altitude ile FMC’nin V1/VR/V2 ve iniş flapı/VREF değerleri ilgili maddede ekrana gelir. Sayılı yanıt pilot onayı olarak işlenir.

## Preflight (Uçuş öncesi)

Başlama: Parkta dört window heat ON yapıldıktan 7 dakika sonra

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 1 | Voice recorder?<br><sub>(C)</sub> | On | on, checked, confirmed | Hayır, onayın |
| 2 | Oxygen?<br><sub>(ALL)</sub> | Tested one hundred percent | tested one hundred percent, tested, tested one hundred, one hundred percent, checked, confirmed | Hayır, onayın |
| 3 | Navigation transfer and display switches?<br><sub>(C)</sub> | Normal and auto | normal and auto, normal auto, checked, confirmed | Hayır, onayın |
| 4 | Window heat?<br><sub>(C)</sub> | On | on, checked, confirmed | Hayır, onayın |
| 5 | Pressurization panel?<br><sub>(C)</sub> | Set mode selector auto | set mode selector auto, set, set auto, mode selector auto, checked, confirmed | Hayır, onayın |
| 6 | Flight instruments?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. Heading, altimeter (ALL)</sub> | Checked | checked, set, heading and altimeter set, cross checked, confirmed | Hayır, onayın |
| 7 | Parking brake?<br><sub>(C)</sub> | Set | set, parking brake set, checked, confirmed | Evet |
| 8 | Engine start levers?<br><sub>(C)</sub> | Cut off | cut off, cutoff, checked, confirmed | Hayır, onayın |
| 9 | Taxi and takeoff briefing?<br><sub>Brifing: teknik durum · hava ve NOTAM · operasyonel hususlar · performans · pushback, start ve taksi · NADP · SID ve seyrüsefer · RTO, EOSID, kabin irtifa uyarısı, tail strike · tehditler (C)</sub> | Completed | completed, complete, checked, confirmed | Hayır, onayın |

## Before start (Motor çalıştırma öncesi)

Başlama: Preflight bittikten sonra APU ON/START yapılınca (önceden açıldıysa Preflight biter bitmez)

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 10 | All doors and windows?<br><sub>(ALL)</sub> | Closed and locked | closed and locked, closed, checked, confirmed | Hayır, onayın |
| 11 | Fuel?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. KGS, pumps ON (C)</sub> | Checked pumps on | checked pumps on, pumps on, kilos pumps on, checked, confirmed | Hayır, onayın |
| 12 | Passenger signs?<br><sub>(C) · Uygulama yalnız seat belts anahtarını okur; levhaları sen kontrol edip onayla.</sub> | On | on, checked, confirmed | Yalnız uyarır, onay sende |
| 13 | Hydraulic panel?<br><sub>(C)</sub> | Set | set, checked, confirmed | Hayır, onayın |
| 14 | MCP?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. V2, heading, altitude (C)</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 15 | Takeoff speeds?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. V1, VR, V2 (ALL)</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 16 | CDU preflight?<br><sub>(ALL)</sub> | Completed | completed, complete, checked, confirmed | Hayır, onayın |
| 17 | Rudder and aileron trim?<br><sub>(C)</sub> | Free and zero | free and zero, zero, checked, confirmed | Hayır, onayın |
| 18 | Takeoff briefing review?<br><sub>Brifing gözden geçirme: CDU RWY/SID, takeoff thrust/assumed temp, flaps/V1/VR/V2 · MCP flight directors ON, V2, LNAV, ilk tırmanış irtifası · XPDR kodu (C)</sub> | Completed | completed, complete, checked, confirmed | Hayır, onayın |
| 19 | Anti collision light?<br><sub>(C)</sub> | On | on, checked, confirmed | Evet |

## Before taxi (Taksi öncesi)

Başlama: İki motor çalışıyor ve uçak duruyorken flap indirilince

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 20 | Generators?<br><sub>(C)</sub> | On | on, checked, confirmed | Hayır, onayın |
| 21 | Probe heat?<br><sub>(C)</sub> | On | on, checked, confirmed | Hayır, onayın |
| 22 | Anti ice?<br><sub>As needed (C)</sub> | Off / On | **Off:** off, all off<br>**On:** on, engine anti ice on | Hayır, onayın |
| 23 | Hydraulic panel?<br><sub>(C)</sub> | Set | set, checked, confirmed | Hayır, onayın |
| 24 | Packs?<br><sub>(C)</sub> | Auto | auto, packs auto, checked, confirmed | Hayır, onayın |
| 25 | Isolation valve?<br><sub>(C)</sub> | Auto | auto, checked, confirmed | Hayır, onayın |
| 26 | Engine start switches?<br><sub>AUTO/CONT (C) · AUTO konumu olmayan uçakta (bazı NG’ler ve MAX; konumlar GRD / OFF / CONT / FLT) karşılığı CONT’tur: “continuous” de.</sub> | Auto / Continuous | **Auto:** auto<br>**Continuous:** continuous | Hayır, onayın |
| 27 | Recall?<br><sub>(ALL)</sub> | Checked | checked, confirmed | Hayır, onayın |
| 28 | Autobrake?<br><sub>(C)</sub> | R T O | r t o, rto, checked, confirmed | iFly: Evet · PMDG: Hayır, onayın |
| 29 | Engine start levers?<br><sub>(C)</sub> | Idle detent | idle detent ⚠, idle, checked, confirmed | Hayır, onayın |
| 30 | Flight controls?<br><sub>(C)</sub> | Checked | checked, confirmed | Hayır, onayın |
| 31 | Ground equipment?<br><sub>(ALL)</sub> | Clear | clear, removed, checked, confirmed | Hayır, onayın |

## Before takeoff (Kalkış öncesi)

Başlama: Taksi başlayınca

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 32 | Cabin report?<br><sub>(C)</sub> | Received | received, checked, confirmed | Hayır, onayın |
| 33 | Flaps?<br><sub>___ / ___ / ___, green light (C)</sub> | Flaps one / Flaps five / Flaps ten / Flaps fifteen / Flaps twenty five | **Flaps one:** flaps one, flaps one green light<br>**Flaps five:** flaps five, flaps five green light<br>**Flaps ten:** flaps ten, flaps ten green light<br>**Flaps fifteen:** flaps fifteen, flaps fifteen green light<br>**Flaps twenty five:** flaps twenty five, flaps twenty five green light | Hayır, onayın |
| 34 | Stabilizer trim?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. Units (C)</sub> | Checked | checked, set, units set, confirmed | Hayır, onayın |

## After takeoff (Kalkış sonrası)

Başlama: Tırmanışta flap UP yapılınca

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 35 | Engine start switches?<br><sub>As required (PM) · Konumlar GRD / OFF / CONT / FLT olan uçakta (bazı NG’ler ve MAX) AUTO yoktur.</sub> | Off / Auto / Continuous | **Off:** off<br>**Auto:** auto<br>**Continuous:** continuous | Hayır, onayın |
| 36 | Engine bleeds?<br><sub>(PM)</sub> | On | on, checked, confirmed | Hayır, onayın |
| 37 | Packs?<br><sub>(PM)</sub> | Auto | auto, packs auto, checked, confirmed | Hayır, onayın |
| 38 | Landing gear?<br><sub>Kolun OFF konumu okunamaz; pilot onaylar. (PM)</sub> | Up and off | up and off, checked, confirmed | Hayır, onayın |
| 39 | Flaps?<br><sub>(PM) · Uygulama yalnız flap kolunu okur; ışıkları sen kontrol edip onayla.</sub> | Up no lights | up no lights, up, checked, confirmed | Yalnız uyarır, onay sende |

## Descent (Alçalma)

Başlama: Alçalmada yalnız “hazır” der

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 40 | Pressurization?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. LAND ALT (PM)</sub> | Checked | checked, set, land altitude set, confirmed | Hayır, onayın |
| 41 | Recall?<br><sub>(PM)</sub> | Checked | checked, confirmed | Hayır, onayın |
| 42 | Autobrake?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. (PM)</sub> | Auto brake off / Auto brake one / Auto brake two / Auto brake three / Max | **Auto brake off:** auto brake off, off<br>**Auto brake one:** auto brake one<br>**Auto brake two:** auto brake two<br>**Auto brake three:** auto brake three<br>**Max:** max, auto brake max | Hayır, onayın |
| 43 | Landing data?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. VREF, minimums (ALL)</sub> | Checked | checked, set, confirmed | Hayır, onayın |
| 44 | Approach briefing?<br><sub>Brifing: teknik durum · hava ve NOTAM · operasyonel hususlar · yakıt · performans (flaps 30, idle reverse) · varış ve yaklaşma · stabil yaklaşma kriterleri · pas geçme · EOSID · taksi ve park · tehditler (PM)</sub> | Completed | completed, complete, checked, confirmed | Hayır, onayın |

## Approach (Yaklaşma)

Başlama: Alçalırken 10.000 ft altında

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 45 | Altimeters?<br><sub>Değer kâğıtta boş: kendi değerini kontrol edip onayla. (ALL)</sub> | Checked | checked, set, set and cross checked, cross checked, standard, q n h set, confirmed | Hayır, onayın |

## Landing (İniş)

Başlama: İniş takımı indirilince

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 46 | Engine start switches?<br><sub>AUTO/CONT (PF) · AUTO konumu olmayan uçakta (bazı NG’ler ve MAX; konumlar GRD / OFF / CONT / FLT) karşılığı CONT’tur: “continuous” de.</sub> | Auto / Continuous | **Auto:** auto<br>**Continuous:** continuous | Hayır, onayın |
| 47 | Speed brake?<br><sub>(PF)</sub> | Armed | armed, checked, confirmed | Hayır, onayın |
| 48 | Landing gear?<br><sub>(PF)</sub> | Down | down, down three green, checked, confirmed | Evet |
| 49 | Flaps?<br><sub>___ / ___ / ___, green light (PF)</sub> | Flaps fifteen / Flaps thirty / Flaps forty | **Flaps fifteen:** flaps fifteen, flaps fifteen green light<br>**Flaps thirty:** flaps thirty, flaps thirty green light<br>**Flaps forty:** flaps forty, flaps forty green light | Hayır, onayın |

## After landing (İniş sonrası)

Başlama pist çıkışı güncel veriden doğrulandığında olur. Güvenilir pist verisi yoksa, uçak yerdeyken temastan 90 saniye sonra açılır.

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 50 | Weather radar?<br><sub>(F/O)</sub> | Off | off, radar off, checked, confirmed | Hayır, onayın |
| 51 | Flaps?<br><sub>As needed (F/O)</sub> | Checked | checked, as needed, up, confirmed | Hayır, onayın |

## Shutdown (Motor kapatma)

Başlama: Uçuştan sonra parkta iki motor da durunca

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 52 | Parking brake?<br><sub>(C)</sub> | Set | set, parking brake set, checked, confirmed | Evet |
| 53 | Engine start levers?<br><sub>(C)</sub> | Cut off | cut off, cutoff, checked, confirmed | Hayır, onayın |
| 54 | Passenger signs?<br><sub>(C) · Uygulama yalnız seat belts anahtarını okur; levhaları sen kontrol edip onayla.</sub> | Off | off, checked, confirmed | Yalnız uyarır, onay sende |
| 55 | Hydraulic panel?<br><sub>(C)</sub> | Set | set, checked, confirmed | Hayır, onayın |
| 56 | Anti ice?<br><sub>(C)</sub> | Off | off, all off, checked, confirmed | Hayır, onayın |
| 57 | Probe heat?<br><sub>OFF/AUTO (C)</sub> | Off / Auto | **Off:** off<br>**Auto:** auto | Hayır, onayın |
| 58 | Window heat?<br><sub>(C)</sub> | Off | off, checked, confirmed | Hayır, onayın |
| 59 | IRSs?<br><sub>As needed (C)</sub> | Nav / Off | **Nav:** nav ⚠, navigation<br>**Off:** off | iFly: Evet, gördüğü cevabı söyler · PMDG: Hayır, onayın |
| 60 | Fuel pumps?<br><sub>(C)</sub> | Off | off, pumps off, checked, confirmed | Hayır, onayın |
| 61 | All landing lights?<br><sub>(C) · Uygulama tek bir iniş ışığı değeri okur; bütün anahtarları sen kontrol edip onayla.</sub> | Off | off, checked, confirmed | Yalnız uyarır, onay sende |
| 62 | Anti collision light?<br><sub>(C)</sub> | Off | off, checked, confirmed | Evet |
| 63 | Transponder?<br><sub>(C)</sub> | Standby | standby, stand by, checked, confirmed | Hayır, onayın |
| 64 | Packs?<br><sub>(C)</sub> | Auto | auto, packs auto, checked, confirmed | Hayır, onayın |

## Secure (Güvenceye alma)

Başlama: Shutdown tamamlanınca: iFly’da IRS OFF olunca; PMDG’de yalnız “hazır”

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 65 | IRSs?<br><sub>(F/O)</sub> | Off | off, checked, confirmed | iFly: Evet · PMDG: Hayır, onayın |
| 66 | Emergency exit lights?<br><sub>(F/O)</sub> | Off | off, checked, confirmed | Hayır, onayın |
| 67 | Exterior lighting?<br><sub>(F/O)</sub> | Off | off, checked, confirmed | Hayır, onayın |
| 68 | Packs?<br><sub>(F/O)</sub> | Off | off, packs off, checked, confirmed | Hayır, onayın |

## Electrical power down (Elektriği kesme)

Başlama: Secure tamamlanınca yalnız “hazır”

| # | Uygulama sorar | Uygulama cevabı | Kabul edilen sözler | Uygulama okuyor mu |
|---:|---|---|---|---|
| 69 | APU switch?<br><sub>(F/O)</sub> | Off | off, checked, confirmed | Hayır, onayın |
| 70 | Ground power switch?<br><sub>(F/O)</sub> | Off | off, checked, confirmed | Hayır, onayın |
| 71 | Ground service switch?<br><sub>As needed (F/O)</sub> | Off / On | **Off:** off<br>**On:** on | Hayır, onayın |
| 72 | Battery switch?<br><sub>APU çalıştıysa: APU GEN OFF BUS ışığı söndükten yaklaşık 2 dakika sonra bataryayı kapat. (F/O)</sub> | Off | off, checked, confirmed | Hayır, onayın |

## Komutlar

- **Tekrar okut:** repeat, say again
- **Beklet:** hold, hold checklist, stand by
- **Devam et:** continue, resume, resume checklist
- **Geri al:** undo, go back
- **Atla:** skip, skip item
- **Baştan başlat:** restart checklist
- **Hazır olanı başlat:** start checklist
- **Adıyla başlat:** preflight checklist, before start checklist, before taxi checklist, before takeoff checklist, after takeoff checklist, descent checklist, approach checklist, landing checklist, after landing checklist, shutdown checklist, secure checklist, electrical power down checklist
