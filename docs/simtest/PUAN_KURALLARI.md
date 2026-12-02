# Test pilotunun uyacağı puan kuralları (29.11.2026'da yerel kayıtlardan çıkarıldı)

## ACARS (vmsACARS, thyva.com)
Kaynak: bu bilgisayardaki `logbook.db` > `violation` tablosu (geçmiş uçuşlarda **uygulanmış** kesintiler). Hiç
çiğnenmemiş bir kural burada görünmez; tam ve güncel kural listesi sunucudadır ve okunmadı. Lisans, tercih, ayar ve
oturum dosyaları açılmadı.

| Kural (kayıttaki adı) | Puan | Test pilotu için hedef |
|---|---:|---|
| Speed under 10k exceeds 260 | -2 | 10.000 altında en çok 245 kt |
| Landing lights must be on below 10000 | -5 | Uçarken 10.000 altında açık |
| Landing lights must be off above 10000 | -4 kez -5 | Üstünde kapalı |
| Landing lights must be off during pushback or taxi | -2 | Yerde kapalı (kalkış/iniş koşusu dışında) |
| Beacon Lights On | -2 | Motor çalışırken hep açık |
| Strobes must be off during pushback or taxi | -2 | Pushback ve takside kapalı |
| Strobe lights on (must be on while in flight) | -5 | Havada açık |
| Taxi speed exceeded limit | -5 | Sınır kayıtta yazmıyor; en çok 20 kt, dönüşte 10 |
| Approach is not stabilized | -10 | Alçak irtifaya takım ve flap ayarlı, sabit hız ve alçalma ile (tanım kayıtta yok) |
| Pitch exceeded limit | -10 | Sınır yazmıyor; burun en çok 12° |
| Bank angle exceeded limit | -10 | Sınır yazmıyor; yatış en çok 25° |
| GForce exceeded limit | -10 | Yumuşak manevra ve iniş |
| Hard Landing | -20 | Kayıtta hız -3,3 ve -4,1 olan inişlerde |
| Firm Landing | +5 | Kayıtta -1,0 ile -2,0 arasında (birim yazmıyor; m/s olması olası) |
| Sim rate changed | -100 | Sim hızı hep 1x |

## TouchdownFX
Puanı `TouchdownFX.exe` hesaplıyor (oyun içi panel yalnız gösteriyor); formül okunmadı. Geçmiş 128 puanlı yolcu uçağı
inişinden: **100 puan alan tek iniş** -20 ft/dk, 0,97 G, yatış -0,2°, yan açı 0,0°, rüzgâr 2 kt (Fenix A320). 97-99
alanlar -60 ile -185 ft/dk arasında, yatış 0,7°'den küçük. Pist ortası ve konma noktasının etkisi bu özetten
ayrılamadı.

Hedef: -40 ile -90 ft/dk, yatış < 0,3°, yan açı < 0,5°, pist ortası, konma bölgesi. **100 puan garanti edilemez.**

## Durum
Kurallar çıkarıldı; test pilotuna **henüz işlenmedi.** vmsACARS ve TouchdownFX ile hiçbir uçuş yapılmadı.
