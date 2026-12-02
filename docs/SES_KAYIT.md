# Eren'in sesi — Audacity akışı

## Tek kayıt (26.11.2026, tercih edilen yol)
Okuma metni: [CheckerenList_Ses_Kayit_Metni.docx](CheckerenList_Ses_Kayit_Metni.docx) / [PDF](CheckerenList_Ses_Kayit_Metni.pdf): 198 cümle, tamamı.
Eren tek dosya kaydeder; kesme, adlandırma ve yerleştirmeyi geliştirici yapar. Eşleme: `kayit_sirasi.json` (199 dosya adı).
Aşağıdaki elle yöntem yalnız istenirse kullanılır.

26.11.2026: "MACTEN GELENLER/Untitled.wav" kesildi (tekrar edilen cümlede son okuma kullanıldı); 197 dosya `recordings` klasöründe. Eksik kalan iki cümle "Untitled 2.wav" kaydından eklendi: 199 dosyanın tamamı yerinde.

Kayıt beklemek gerekmiyor: eksik her cümleyi yerel Windows sesi okur. Bir kayıt klasöre girdiği anda o cümlede
senin sesin kullanılır.

- **Liste:** [KAYIT_LISTESI_FENIX.md](KAYIT_LISTESI_FENIX.md) (uygulamada “Ses kayıtları” sekmesinde de aynı sırayla).
- **Hedef klasör:** `F:\Claude\CheckerenList\recordings`
- Aynı “Set”, “On”, “Checklist complete” kaydını bütün profiller ortak kullanır.

> Bu bilgisayarda Audacity'yi kurulu bulamadım; menü adları Audacity 3.x içindir ve burada denenmedi.

## Mikrofon kullanmayanlar için cevap sesi
Ayarlar ▸ **Tuş/düğmeyle onayda cevap**: *Sessiz* (varsayılan), *Eren'in sesi* ya da *Bilgisayar sesi*.
*Eren'in sesi* seçiliyken kaydı olan cevap senin sesinle, olmayan bilgisayar sesiyle çalar. Bunun için ayrı kayıt
gerekmez: listedeki **cevap** türündeki satırlar kullanılır.

## Tek oturumda kayıt
1. Mono iz, 48000 Hz. Sessiz oda; mikrofona uzaklık hep aynı.
2. Listeyi **sırayla** oku. Cümleler arasında en az **2 saniye** sus. Soru satırlarını soru tonuyla söyle.
3. Yanlış okursan devam et, cümleyi tekrar söyle; kayıttan sonra bozuk olanı seçip sil.
4. Tümünü seç → **Analyze ▸ Label Sounds**: eşik yaklaşık −30 dB, en kısa sessizlik 1 sn, bölge etiketi
   (sesin başına/sonuna 0,1 sn pay), etiket metni yalnız numara (`##1`).
5. Etiket sayısı listedeki satır sayısına eşit olmalı. Eşit değilse eşiği ayarla veya etiketi elle düzelt.
6. **File ▸ Export ▸ Export Multiple** (yeni sürümlerde Export Audio ▸ Multiple Files): WAV, 16-bit PCM,
   *Labels*'a göre böl, dosya adı etiket adı. Boş bir klasöre aktar.
7. CheckerenList ▸ **Ses kayıtları** ▸ kapsam “Fenix A320” ▸ **Numaralı dosyaları içe aktar** ▸ bütün dosyaları seç.
   Sayı ve numaralar eksiksiz değilse hiçbir şey kopyalanmaz. Eski kayıtlar `.eski` olarak saklanır.

Tek bir cümleyi yenilemek için dosyayı listedeki adla (`q_park_brake.wav` gibi) doğrudan klasöre koyman yeter.

## Kısa ilk tur (istersen)
Yalnız Before start: listedeki `list_before_start`, `q_parking_brake`, `q_takeoff_speeds_and_thrust`, `q_windows`,
`q_beacon`, `a_set`, `a_released`, `a_checked`, `a_closed`, `a_on`, `list_before_start.complete` satırlarını tek tek kaydedip
dosya adıyla klasöre koyabilirsin.
