# CheckerenList: checklistler neden erken geliyor? (27.11.2026, v0.3.3)

## Kısa sonuç
Tandır'ın şikâyetinde iki ayrı sorun var:

1. **Hata:** Eklenti pushback'i uygulamaya "taksi" gibi görünebiliyordu. Düzeltildi.
2. **Tasarım:** Bazı listeler akışın **ilk hareketine** bağlı (After start = APU bleed off). Doğru yerde algılasak da liste akış bitmeden okunur. Bunu değiştirmek senin kararın.

## Arızayı nasıl ürettim
Uygulamanın kendi oturum koduyla, FSLabs'in kullandığı genel A32X profilinde:

- Eklenti pushback'i simin pushback bilgisini vermiyor (varsayım), 6 kt itiş, motorlar itiş sırasında çalışıyor.
- Eski sürüm itişin 15. saniyesinde **Taxi** evresine geçti ve push bitip fren çekilince de geri dönmedi.
- After start okunur okunmaz Taxi checklisti de okundu.
- 3,5 kt itişte ve simin kendi pushback'inde bu olmadı.

**Üretemediğim:** "After start pushback sürerken geliyor." Büyük olasılıkla APU bleed itiş sürerken kapatılıyor (kod buna izin veriyor). FSLabs'in APU bleed değerini farklı vermesi de mümkün. İkisi de canlı günlük olmadan kanıtlanamaz.

## Konsorsiyum
| Kim | Durum |
|---|---|
| Claude Opus | İnceleme verdi |
| GPT 6.2 Astra (Codex) | İnceleme verdi |
| Gemini 4 Carbon (Antigravity) | İnceleme verdi |
| Gemini 3 Flash Preview (komut satırı) | Kısa inceleme verdi |
| Gemini 3.1 Pro (komut satırı) | Cevap veremedi (kota, 429) |

Onlara yalnız kod, tetikler ve deneme çıktısı gitti. İsim, havayolu belgesi, FCOM, ses kaydı gitmedi.

**Ortak görüş:** (1) pushback ayrımı hatalı; (2) sıradaki liste öncekinin hemen arkasından okunmamalı; (3) erken harekete bağlı listelerde varsayılan "hazır" deyip pilotu beklemek daha doğru (GPT ve Opus: net; Gemini Flash: After start ve Taxi için; Gemini 4: "akıllı otomatik" kalsın ama 12 sn ara ve sakinlik penceresi eklensin).

**Denetim turu:** Opus düzeltmelerimin farkını ayrıca inceledi ve kendi yazdığım iki hatayı yakaladı: (1) ileri hız verisi hep 0 gelseydi taksi hiç algılanmayacaktı; (2) kuyruktan düşürülen After landing, Parking ve Securing'i de yok edebiliyordu. İkisi ve birkaç küçük bulgu paketten önce düzeltildi. Bu son düzeltmeler testlerden geçti; ayrıca Opus'a geri gönderilmedi.

**Kabul etmediğim bir iddia:** Gemini 4, "whenOptional hiç okunmuyor" dedi. Yanlış; bunu profil yükleyici yapıyor. O dosyayı pakete koymamıştım.

## v0.3.3'te düzeltilenler (tetik anları ve tikler aynı)
| Sorun | Düzeltme |
|---|---|
| Eklenti pushback'i taksi sanılıyor | MSFS'te geri hareket okunuyor (`VELOCITY BODY Z`, SDK'da belgeli). Pushback'ten sonra normalde bir duruş gerekiyor. Durmadan devam edilirse: ileri yönde 3 kt üstü 20 sn, yön verisi yoksa 12 kt üstü 10 sn. Veri hep 0 gelirse yok sayılıyor |
| Yanlışlıkla taksiye geçince geri dönüş yok | Geri hareket görülürse Pushback'e dönülüyor |
| Taxi, After start'ın hemen arkasından okunuyor | Evre ya da süreye bağlı bekleyen liste kendi süresi kadar (en az 20 sn) sessizlik bekliyor. Akış cümlesi ve Akış tamam tuşu beklemiyor |
| Sırada beklerken anı geçen liste yine okunuyor | Okumadan önce yeniden bakılıyor; sonraki listenin anı geldiyse eskisi okunmuyor |
| Pas geçmeden sonra eski Landing okunabiliyor | Kuyruktan siliniyor |
| İkinci bacakta 10.000 ft altında kalınca Approach hiç gelmiyor | Düzeltildi (Gemini 4 buldu, testle doğruladım) |
| Tek motor verisi okunamazsa "motorlar kapalı" sayılıyor | İki motor da okunmadan sayılmıyor |
| Akış tuşu, motorlar kapalıyken After start'ı açabiliyor | Açmıyor |
| After landing teker koymadan istenebiliyor | İstenemiyor |
| İki akış cümlesi ters sırayla okunuyor; reddedilen liste kilitleniyor | Düzeltildi |
| "Yanlış zamanda geldi" deyince kanıt yok | **Uçuş günlüğü:** her liste neden ve hangi değerlerle geldi (Ayarlar > Uçuş günlüğünü göster) |

## FS2Crew ile karşılaştırma
Kaynak: FS2Crew'un Fenix kılavuzu ve ürün sayfaları. FSLabs kılavuzunu okuyamadım.

| Konu | FS2Crew | CheckerenList |
|---|---|---|
| Checklisti kim başlatır | Pilot: sesle ya da düğmeyle, akış bitince. Kılavuzda kendiliğinden başlayan checklist yok | Çoğu kendiliğinden; sesle ve tuşla da açılır |
| After start | FO akışı: iki motor anonsu + engine mode NORM. Checklisti pilot akıştan sonra ister | APU bleed off olunca okunur |
| Sıra | Aktif mod sırayla ilerler, elle de seçilir | Her listenin ayrı tetiği var |
| Kokpite dokunma | FO akışları kendisi yapar | Yalnız okur (bilerek) |
| Mikrofonsuz | Düğme modu | Tuşlar ve düğmeler |
| Ses | Eski Fenix sürümünde US, UK, German/EU sesleri | Senin sesin + Windows sesi |
| Fiyat | €29,99 / €34,99 | Ücretsiz |

Gönderdiğin A320 SOP belgesi (bir havayoluna ait) de aynı şeyi söylüyor: checklisti uçan pilot ister, diğeri okur. After start "hand signal received"den, Taxi "cabin ready"den sonra istenir.

## Senin kararın
**1. Erken harekete bağlı listeler ne yapsın? (en önemlisi)**
Önerim: şu listelerin tiki varsayılan olarak **kapalı** olsun. Uygulama "After start checklist ready" der; sen akış cümlesi, bas-konuşla "start checklist" ya da Onayla tuşuyla başlatırsın.

- Airbus: **After start, Taxi, Landing**
- Boeing: **Before start, Before taxi, Before takeoff**

Bu, "tikler açık gelsin" isteğinin bu altı liste için geri alınması demek. Kutuyu kendisi değiştirmiş kullanıcının seçimi korunur. Bugün de listenin kutusunu kaldırarak aynı sonuç alınır.

**2. Parking taksi yolunda gelebiliyor** (dördü de buldu). Pist geçişinde beklerken park freni çekersen "Engines off" sorulur. Önerim: "motorlar kapalı" şartı eklensin.

**3. Boeing Before takeoff, Before taxi'den önce gelebiliyor.** Önerim: Before taxi bitmeden gelmesin.

**4. Daha sonra konuşulacaklar:** A32X Securing bataryalar açıkken geliyor, sefer arasında erken olabilir. Approach Airbus'ta yerden, Boeing'de deniz seviyesinden 10.000 ft'e bakıyor. Landing gear iner inmez okunuyor.

## Doğukan'ın önerileri
- **FCOM sırası:** Bizde 11 liste var. Elindeki A320 SOP de "on uçuş aşaması + Departure change" diyor, yani sayı uyuyor. Belgelerden çıkan metinde madde sırasını gösteren basılı kart bulamadım (resim olabilir). Bu yüzden **madde sırasını karşılaştıramadım.** Hangi maddenin yerini farklı bulduğunu ya da kartın fotoğrafını isteyelim. Elimizdeki sıra senin verdiğin THY kartı; önerim varsayılan o kalsın, FCOM sırası istenirse ayrı seçenek olsun. Üretici metnini pakette dağıtmak hak sorunu.
- **Robotik İngiliz sesi:** İyi bir seçenek, ama varsayılan senin sesin kalsın. Ucuz yol: Ayarlar'da "Ses: benim kayıtlarım / bilgisayar sesi" seçimi. İngiliz aksanı için bilgisayarda en-GB Windows sesinin kurulu olması gerekir. Her bilgisayarda aynı ses için ücretsiz lisanslı bir sesle 199 cümle önceden üretilebilir; lisansı önce denetlemek gerekir. İkisi de bu sürümde yok.
- **IVAO düşünce yeniden bağlanma:** CheckerenList'e değil PilotPing'e ait bir fikir. PilotPing'e dokunmadım.

## Ne test edildi
- 84 otomatik testin 84'ü geçiyor; yeni olanlar eklenti pushback'i (yön verili ve verisiz), bekleme, kuyruk, ikinci bacak.
- v0.3.3 paketi temiz klasöre çıkarılıp örnek pushback verisiyle çalıştırıldı: evreler doğru, günlük yazıldı, hata günlüğü oluşmadı.
- Örnek veride maddeleri cevaplayan olmadığı için bu uygulama denemesinde listelerin sırayla okunması yalnız otomatik testlerde sınandı.

## Canlı testte bakılacaklar (hiçbiri yapılmadı)
- FSLabs/Fenix'te eklenti ve GSX pushback'iyle `VELOCITY BODY Z` gerçekten eksi oluyor mu. Araç uçağı "ışınlayarak" itiyorsa 0 kalabilir. O durumda "durmadan taksi yok" kuralı korur, ama push dur-devam yapılırsa 4 kt üstü devam yine taksi sanılabilir.
- X-Plane'de yön bilgisi okunmuyor; aynı sınır geçerli.
- FSLabs'in APU bleed değeri.

**Tandır için en kısa test:** v0.3.3 ile soğuk uçaktan kalk, her zamanki gibi push yap, taksiye çık. Yanlış zamanda gelen olursa `ucus-gunlugu.txt` dosyasını göndersin.
