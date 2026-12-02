# FSLabs geri bildirimi: ortak rapor (28.11.2026)

Görüş verenler: **Claude** (ilk analiz), **Opus** (bağımsız), **GPT** (Codex, bağımsız), **Gemini** (gemini-3-flash-preview) ve internet araştırması.
Ham dosyalar: `docs\inceleme_2026-11-28\` (soru, günlük, GPT ve Gemini cevapları). Opus'un raporu bu belgeye işlendi.
Uygulama kodu ve profiller değiştirilmedi. Canlı simde deneme yapılmadı.

## Kısa özet
- En büyük sorun: FSLabs'in standart sim değerlerini ne kadar doğru verdiği **bilinmiyor**. Park freni uçuş boyunca günlüğün her satırında 0.
- İnternette ve taranan yerel dosyalarda park freni, flap veya T.O CONFIG için **doğrulanmış bir FSLabs değişken adı bulunamadı**.
- Bazı düzeltmeler hemen yapılabilir. Bazıları için senin FSLabs'inde yaklaşık 15 dakikalık ölçüm gerekiyor.

## İlk analizimde düzeltilenler
1. **Securing hakkında yanlış söylemiştim.** Okunamayan batarya şartını uygulama siliyor (`Profile.cs`, `KeepReadable`) ve Securing'i Parking tamamlandıktan 2 dakika sonra getiriyor. Gelmemesinin nedeni Parking'in hiç gelmemesi. Securing'de değişiklik gerekmiyor. (GPT ve Opus buldu; koddan doğruladım. Gemini aynı hatayı yaptı.)
2. **"Landing no blue" için daha güçlü bir açıklama var.** Madde takımın %98'den fazla açılmasını istiyor; liste ise kol iner inmez geliyor. Takım hareket ederken cevap verilirse "Negative" çıkar. Takım okumasının bozuk olması da hâlâ mümkün.
3. **Flap uyarısının üçüncü bir olası nedeni var:** ses tanıma yanlış flap seçeneğini duymuş olabilir. Eski testte "Config one plus F" 2 kez yanlış tanınmış. Günlük hangisi olduğunu göstermiyor.

## Karar tablosu
| # | Konu | Claude (ilk) | Opus | GPT | Gemini | **Ortak öneri** |
|---|---|---|---|---|---|---|
| 1 | After start | cümle | cümle (geçici) | cümle | motor devri | **Cümle (geçici)** |
| 2 | Taxi | cümle | süre çok uzasın | cümle | cümle ya da 120 sn | **Cümle; 10 dk yedek** |
| 3 | Line up | strobe | aynı kalsın | cümle, strobe ölç | strobe | **Aynı kalsın, strobe ölç** |
| 4 | Approach | irtifa + QNH | irtifa (QNH sonra) | cümle, sonra irtifa + QNH | irtifa + QNH | **İrtifa; QNH ölçümden sonra** |
| 5 | Landing | cümle | takım tam insin | cümle | full flap | **Takım tam insin; flap sonra** |
| 6 | Parking | motorlar durunca | beacon kapanınca | doğrulanmış park teyidi | FSLabs değişkeni | **Beacon kapanınca** |
| 7 | "Negative" | karşılaştırma kalksın | geçici kalksın + günlük | flapta kalksın | takım şartı gevşesin | **Flapta kalksın; Landing 5 ile çözülsün** |

## Madde madde: ne olacak
**1. After start.** Yalnız "hand signal received" deyince gelir. Örnek: iki motor oturdu, yer ekibi el işareti verdi, bas-konuşla cümleyi söylüyorsun.
Neden: günlükte push'tan 91 saniye sonra iki motor da "çalışıyor" görünüyor. Opus'un tahmini, bu değerin motor oturmadan açıldığı. Kanıtlı değil.
Risk: motor değeri yanlış 0 okunursa cümle de reddedilir.

**2. Taxi.** "cabin report received" deyince gelir. Cümle unutulursa 10 dakika sonra kendiliğinden gelir; Line up'ın anı daha önce gelirse Taxi yine ondan önce okunur (bugünkü sıra güvencesi korunur).
Not: T.O CONFIG ileride okunabilirse, bu sıra güvencesi o şartı atlamayacak şekilde düzeltilmeli (GPT; koddan doğru).

**3. Line up.** İniş ışığı tetiği kalır. Erken istenirse "line up flow completed". Günlüğe göre liste kalkış koşusu algılanmadan 64 saniye önce gelmiş. Strobe ancak FSLabs'te okunduğu görülürse eklenir; AUTO konumunda değer hiç değişmeyebilir.

**4. Approach.** Deniz seviyesine göre 10.000 ft altı (uygulamanın zaten okuduğu irtifa; göstergedeki değerden biraz farklı olabilir). Yüksek meydanlar için yedek: yerden 4.000 ft altı. QNH şartı, okuması doğrulanınca eklenir; şimdi eklenirse liste hiç gelmeyebilir.

**5. Landing.** Takım kolu aşağı **ve** takımlar tam açık, ardından yaklaşık 10 saniye. Tandır'ın istediği full flap henüz yok: flap okuması doğrulanınca "FULL ya da CONF 3" olarak eklenir. "cabin report received" her zaman çalışır.
Risk: takım okuması bozuksa liste kendiliğinden gelmez (ölçüm 2).

**6. Parking.** İki motor durdu, uçak duruyor ve beacon **kapatıldı** (After landing'den sonra). Park freni şartı bu profilden çıkar. Beacon'ın okunduğu günlükte görülüyor (Before start onunla geldi). "Parking brake or chocks?" maddesini pilot onaylar. Securing bugünkü gibi kalır.

**7. "Negative".** FSLabs'te flap cevabı okumayla karşılaştırılmaz. Landing uyarısı 5 ile büyük olasılıkla kalkar.

**Hepsiyle birlikte:**
- Yalnız FSLabs için ayrı profil (`a32x-fslabs`). Diğer A320'ler etkilenmez.
- Günlüğe şunlar yazılır: duyulan cümle, kabul edilen cevap, "Negative" anındaki ham değer ve değer değişiklikleri. Bu olmadan sonraki şikâyet de kanıtlanamaz.

## Açık işler
| | Konu | Öneri | Görüş birliği |
|---|---|---|---|
| a | "Checked" her tek cevaplı maddede geçiyor | Cevabı "Off", "On" gibi belirli konum olan maddelerde kapat. Cevabı zaten "Checked" olan ve pilot değerlendirmesi isteyen maddelerde kalsın. Eski testte 20 yanlış kabulün 19'u bundan | Opus + GPT evet; Gemini hayır |
| b | Fenix windshear | "On" için radar ve PWS birlikte okunsun. After landing "Off" için radar okunsun, PWS yalnız uyarsın. L: değişkeni bir kez açık okunmadan 0 "bilinmiyor" sayılır | Birlikte okuma: üçü |
| c | Checklist kartı | Aynı sekmeye "Başlat" düğmesi, yalnız aktif uçağın listeleri için. Süren listeyi sormadan kesmesin. Ayrı pencere yok | Üçü düğmeden yana |
| d | Radar + PWS tek okuma | Fenix'te b ile çözülür. Diğer uçaklarda ikinci okuma yoksa pilot onaylasın | Opus + GPT |
| e | Ses tanıma | Daha uzun eş cevaplar ("switch on", "seat belts on"). "ah" ve "arm" **eklenmesin** (Gemini önerdi; yanlış onay riski, "arm" gerçek bir konum). Daha büyük bir Vosk modeli denenebilir (indirme için ayrıca onayını isterim) | Opus + GPT |
| f | Diğer erken tetikler | Sıra güvencesi korunsun; atlanan liste geçmişte görünsün; erken ışık senaryosu test edilsin | Opus + GPT |
| g | T.O CONFIG ve V hızları | Doğrulanmış okuma yok; şimdilik pilot maddesi. Ölçümde denensin | Opus + GPT |
| h | Canlı test | Aşağıdaki sıra | |
| i | THY metni | İzin alınana kadar dağıtım yalnız tanıdık test pilotlarında. Metin, kart ve sesler birlikte düşünülmeli. Hukuki görüş değildir | Opus + GPT |

## Senin yapacağın ölçüm (FSLabs, yaklaşık 15 dk)
MSFS Developer Mode'daki SimVar izleyicisiyle yapılabilir; istersen önce günlüğe değer kaydını eklerim, sen yalnız kumandaları oynatırsın.
1. Cold & dark: park freni aç/kapat; beacon, strobe (AUTO ve ON), iniş ve kanat ışıkları.
2. Yerde `GEAR TOTAL PCT EXTENDED` 1 okuyor mu.
3. Flap kolu 0'dan FULL'e: `FLAPS HANDLE INDEX` her kademede kaç.
4. APU bleed aç/kapat.
5. Motorları sırayla çalıştır: master ON, ateşleme ve oturma anında combustion ve N2.
6. Baro STD ve QNH.
7. T.O CONFIG'e bas: görünen bir değişken değişiyor mu.
8. Cevapları mikrofonla söyle, ne duyulduğunu not et.

## İnternet araştırmasından çıkanlar
- Taranan kaynaklarda güncel ve doğrulanmış FSLabs değişken listesi yok. Eski bir forumda tek kullanıcının andığı park freni adı (`FSLA320_ParkBrake`, 2016, eski sim sürümü) doğrulanmadı, kullanılmamalı.
- [ThresholdX, FSLabs A321ceo güncellemesi](https://www.thresholdx.net/news/fsl292): dış ışıklar ve kemer ikazı standart sim değerlerine bağlanmış. Bu **ceo ve MSFS 2020** notu; neo için kanıt değil, ama beacon ve ışık tetikleri için olumlu.
- [PilotsDeck](https://github.com/Fragtality/PilotsDeck) belgesinin model özetine göre FSLabs değişkenlerinin bir kısmı kullanılamayabiliyor (satır birebir doğrulanamadı).
- Açık kaynak "Copilot for FSLabs" belgelerinden denenen sayfalar açılmadı (404).
- [FS2Crew forum yazıları](https://www.avsim.com/forums/topic/481948-trigger-to-advance-to-after-start-checklist/): After start'ı sesli bir komuta bağlayan kullanım anlatılıyor. Kullanıcı yorumu, resmi belge değil.

## Görüşlerin güvenilirliği
- **Opus ve GPT:** kontrol ettiğim kritik iddia (Securing) doğru çıktı. Her satır başvurusunu tek tek doğrulamadım.
- **Gemini:** satır numaralarında yanlışlar var, olmayan bir dosyaya (`CopilotEngine.cs`) başvuruyor, Securing'de yanılıyor ve kaynağı olmayan bir değişken adı öneriyor. Yalnız yan görüş sayıldı.

## Tandır için şimdilik
Bas-konuşla: "hand signal received", "cabin report received", "below ten thousand", "parking flow completed", "last passenger left". Bunlar ilgili uçuş aşamasında çalışacak şekilde tanımlı; canlı simde denenmedi.
Not: Parking elle ya da cümleyle açılıp bağlantı varken tamamlanırsa, Securing'in 2 dakika sonra gelmesi beklenir.

## Daha önceki bir kararını etkileyen
"Kendiliğinden başlasın işaretleri açık kalsın" demiştin. 1 ve 2, yalnız FSLabs profilinde After start ve Taxi için bunu değiştiriyor.
