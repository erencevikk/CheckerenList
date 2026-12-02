# Codex görev sırası (3 günlük çalışma, 29.11.2026'da hazırlandı)

Ayrıntı kaynağı: `docs\CheckerenList_Ortak_Durum_Raporu.md` → “Claude Teknik İncelemesi ve Codex'e Devir”.
Bu dosya sırayı, kuralları ve Eren'in 29.11 akşamı verdiği kararları ekler. Çelişkide bu dosya geçerlidir.
Teknik uygulama kararları Codex'indir.

## Eren'in kararları (29.11.2026 akşamı)
- **Sim izni:** “Evet, sim ve kokpit”. Codex simi açabilir, uçağı yükleyebilir, kokpite yazan **ayrı test araçlarını**
  ve GSX'i kullanabilir. Uygulamanın kendisi sime yazmaz.
- **K1, Tandır:** Line up anı gelmiş, Taxi'nin koşulu oluşmamışsa **Taxi yalnız “hazır” diye bildirilir, Line up sırasını
  bekler.** Taxi kendiliğinden okunmaz; pilot dokunmazsa Line up da kendiliğinden gelmez. (Claude'un önerisi farklıydı;
  geçerli olan bu karardır.)
- **K2, duraklatma:** Canlı sim bağlı ve duraklatılmışken elle onay **reddedilir.** Sim yokken elle kullanım değişmez.
- **K3, kopma:** “Yalnız oku”da canlı bağlantı koparsa liste **donar**, dönünce aynı maddeden sürer. Sim hiç
  bağlanmadan elle kullanım değişmez.
- **K6, “checked”:** **Aynen kalır.** Değiştirme.
- **K7, Fenix windshear:** **İkisi okunur** (G14).
- **K8, checklist kartı:** **“Başlat” düğmesi eklenir** (G15).
- **K9, uzun ses cevapları:** **Eklenir** (G13).
- **K10, FSLabs profili:** **Ölçümden sonra yapılır** (L5 → F1). Ölçüm öneriyle çelişirse yapılmaz, Eren'e yazılır.
- **K11, FSLabs flap karşılaştırması:** **Ölçüm karar verir:** okuma her kademede doğruysa karşılaştırma kalır; yanlış
  veya belirsizse yalnız FSLabs profilinde kaldırılır.
- **Sorulmadı, değiştirme:** adla liste değiştirmenin ses güven eşiği (K4); MSFS'in hangi sürümü otomatik açacağı
  (`EXE.xml`'e dokunma).

## Her görevde geçerli kurallar
1. Git yok. Her göreve başlamadan `src`, `tests`, `profiles`, `tools` yedeğini `docs\yedek\<görev>-oncesi\` altına al
   (`bin`, `obj` hariç). Eski yedekleri silme. Git kurma.
2. Bir seferde tek görev. Hata düzeltmesinde hedef test önce kırmızı, sonra yeşil. Görev sonunda bütün testler
   (başlangıç: 127/127) ve uygulama derlemesi 0 hata, 0 uyarı. Testi geçirmek için mevcut beklentiyi gevşetme.
3. Doğrulanmış normal checklist akışı korunur. **Tetik koşulu değiştirmek Eren'in onayını ister** (verilmiş onaylar
   yalnız Tandır sırası için K1 ve FSLabs profili için K10'dur). Canlı testte tetik sorunu çıkarsa kanıtı yaz, öneriyi beklet, devam et.
4. Her görevden sonra `docs\CODEX_ILERLEME.md`'ye yaz: durum (bitti / kısmi / takıldı), değişen dosyalar, test çıktısı,
   canlı kanıt yolu, **doğrulanmayanlar**, geri dönüş klasörü. Yarım kalırsan oradan devam edilebilsin.
5. Aynı engelde iki ciddi denemeden sonra engeli yaz ve ona bağlı olmayan sıradaki işe geç. Eren'i bekleyip durma.
6. “Astra: evet” görevlerinde Astra'ya ulaşabiliyorsan inceleme al. Ulaşamıyorsan “Astra incelemesi bekliyor” yaz ve
   devam et; alınmamış incelemeyi alınmış gösterme. Claude incelemesini bekleme.
7. Canlı, otomatik test ve kod okuması kanıtlarını ayrı yaz. Tetik, madde doğrulaması ve ses ayrı sütundur.
   Ses/mikrofon bugüne kadar hiç canlı sınanmadı.

## Yapılmayacaklar
- vmsACARS ile kayıt veya thyva.com'a gönderim yok. ACARS'ın `license.lic`, `user.prefs`, `settings.json`,
  `session.json`, appsettings dosyaları açılmaz.
- Satın alma, indirme, eklenti kurma, hesap/mağaza/sim ayarı değişikliği yok. Uçak veya eklenti kurulu değilse yaz, atla.
- GitHub'a veya başka bir yere yayımlama yok. Boeing FCOM ve Airbus SOP/FCTM/FCOM PDF'leri projeye, pakete
  kopyalanmaz, başka modele gönderilmez.
- MSFS `EXE.xml` kaydı değiştirilmez. Paketli sürümü denerken yalıtılmış `--data-dir` kullan.
  `--msfs-startup` parametresiyle gerçek kayıtta deneme yapma.

## Canlı test kuralları
- Biri bilgisayarı kullanıyorsa (beklemediğin odak veya fare hareketi) kumandayı bırak, bekle; kullanıcının açtığı
  programları kapatma.
- Her yüklemeden sonra uçağın durduğunu (yer hızı 0) ve park yerini doğrula. Konum veya hız yazarak uçağı taşıma.
- Kalkıştan önce reddetme korumaları açık olsun (N1, sapma, hız). “Bırak/dur” dosyaları gazı kesebilir; havada dikkat.
- Test için uygulama ayarını değiştirirsen önceki değeri not et ve geri yükle. **Şu an kayıtlı mod “Yalnız oku” kalmış
  durumda (Claude'un testinden); Eren'in normali Manuel. İlk fırsatta Manuel'e al.**
- İş bitince kendi başlattığın pilot, taksi, kayıt süreçlerini kapat.

## Sıra

Gün dağılımı tahmindir; sıra bağlayıcıdır.

### 1. gün: kritik düzeltmeler (sim gerekmez)
| # | Görev | Astra | Bitti sayılması için (kısa) |
|---|---|---|---|
| 1 | **G1** Geri Al tamamlanma kaydını temizlesin | Evet | Raporun B bölümündeki 5 ölçüt |
| 2 | **G2** Yalnız oku + ses hatası “okundu” yazmasın (K3) | Evet | Kopmada donar, dönünce aynı maddeden sürer; hatalı seslendirme ilerletmez ve görünür; bilinçli Stop ayrı; sim yokken elle kullanım aynı |
| 2b | **G2b** Duraklatmada elle onayı reddet (K2) | Evet (G2 ile) | Bağlı + duraklatılmış: onay reddedilir ve nedeni görünür; bağlantısız elle kullanım ve devam sonrası onay çalışır |
| 3 | **G3** Tandır sırası (K1) | Evet | Aşağıdaki ölçütler |
| 4 | **G4** Ham L:Var varlığı + güven anahtarında `map`/`momentary` | Evet | Raporun C bölümü; düz eşlemelerin eski onayı korunur |

**G3 ölçütleri (raporun C bölümündeki G3'ün K1 yerine geçen hali):** `fenix-a320` ve `a32x-generic` profillerinde,
T.O CONFIG 0 ve bekleme süresi dolmadan strobe açılınca (a) Taxi okunmaya başlamaz, “hazır” olarak görünür/bildirilir,
(b) Line up okunmaz ve Taxi'nin önüne geçmez; (c) sonradan Taxi'nin koşulu oluşursa Taxi normal gelir, bitince Line up
hâlâ geçerliyse gelir; (d) pilot Taxi'yi elle başlatır ve bitirirse Line up aynı şekilde gelir; (e) pilot dokunmaz ve
koşul oluşmazsa hiçbiri kendiliğinden okunmaz, evresi geçen liste kalkıştan sonra yerdeki sırayı tıkamaz ve After
takeoff normal gelir; (f) Yalnız oku, Manuel ve Otomatik modlarında aynı; köşe bildirimi “hazır” durumunu doğru
gösterir; (g) **normal düzenin** testleri değişmeden geçer (b737 Approach→Descent dâhil); (h) zamanlama düzeni uçuş
ortasında değiştirilince tanımlı ve testli davranış.

### 2. gün: kalan düzeltmeler, iFly, ilk paket
| # | Görev | Astra | Bitti sayılması için (kısa) |
|---|---|---|---|
| 5 | **G5** PMDG geçersiz blok eski değeri tazelemesin | Evet | Geçerli → sıfır model → çekirdek paket testi |
| 6 | **G6** Ses güveni cümleyle taşınsın; mikrofon toparlansın | Evet | Art arda iki sahte sonuç; sahte kayıt durması; gerçek mikrofon testi “bekliyor” yazılır |
| 7 | **G7** 180° boylam, `any` örnek zamanı, döngüsel `AfterChecklist` | Hayır | Her biri için hedef test |
| 8 | **G8** JSON null, `--msfs-startup`, bilinmeyen ayar alanlarını koruma | Hayır | Yalıtılmış klasörde test; gerçek EXE.xml değişmez |
| 8b | **G10** Ayarlarda etkin SimConnect DLL'i ile yeniden başlatınca kullanılacak olan ayrı görünsün | Hayır | Önce bulguyu koddan doğrula (`MainWindow.Views.cs` DLL seçimi, `MsfsSource.cs` yüklü DLL); doğruysa iki durum arayüzde ayırt edilir |
| 8c | **G11** X-Plane kimlik sorgu yükü | Hayır | Önce sahte sunucuda istek sayısını ölç (eksik isteğe bağlı DataRef dâhil); yük doğrulanırsa kimlik ve telemetri sıklığını ayır, yoksa ölçümü yazıp kapat. Gerçek X-Plane kanıtı sayma |
| 8d | **G12** Uçuş günlüğüne teşhis satırları | Hayır | Duyulan cümle ve güven, kabul edilen/reddedilen cevap, uyuşmazlık (“Negative”) anındaki ham değer, tetik sinyallerinin değişimi. Yalnız yerel günlük; ses kaydı yok; günlük sınırsız büyümez; davranış değişmez. Tandır/FSLabs şikâyetlerini kanıtlamak için |
| 8e | **G13** Daha uzun eş ses cevapları (K9) | Evet (G6 sonrası) | “switch on”, “seat belts on” türü uzun karşılıklar eklenir, kısalar kalır; “ah” ve “arm” eş cevap olarak **eklenmez**; her yeni karşılık yalnız anlamı aynı konuma bağlanır; komut/cevap çakışma testi; mikrofonla doğrulanmadı yazılır |
| 8f | **G14** Fenix windshear (K7) | Evet (G4 sonrası) | “On” için radar ve predictive windshear birlikte okunur; After landing “Off” için radar okunur, PWS yalnız uyarır. L: değişkeni bir kez açık (sıfırdan farklı ham değer) okunmadan 0 “bilinmiyor” sayılır. Diğer uçaklar değişmez; canlı doğrulama L4'te |
| 8g | **G15** Checklist kartına “Başlat” düğmesi (K8) | Hayır | Aynı sekmede; yalnız aktif uçağın listeleri; süren listeyi sormadan kesmez (varsayılan Hayır); bitmiş/açık/ertelenmiş liste durumları ve oturum kaydı testli; tetik davranışı değişmez |
| 9 | **L0** iFly canlı hazırlığı | Hayır | `SolKoltuk\ucaklar\iFly737` yaklaşmada yavaşlıyor, flap/takım seçiyor; kalkış burnu makul; `SimKayit` yeniden derli |
| 10 | **L1** iFly 737 MAX 8 parktan parka | Hayır | 12 listenin her biri için saat veya gelmeme nedeni; kemer OFF/AUTO/ON; bakılabilen madde sonuçları; kayıt yolları. Ortam: raporun A bölümü |
| 11 | **P1 = 0.4.5 paketi** | Evet (paket öncesi açık incelemeler listelensin) | `tools\yayinla.ps1`; RAR bütünlüğü; paketteki profil özetleri kaynakla aynı (iFly düzeltmesi dâhil); yalıtılmış açılış, iki zamanlama düzeni; sürüm notunda canlı doğrulanmayanlar |

L1 iki ciddi denemeden sonra bitmiyorsa kalan listeler pist başı turuyla denenebilir (parktan parka sayılmaz); P1
“iFly canlıda kısmi” notuyla yine çıkar ve sıraya devam edilir.

### 3. gün: Airbus'lar, Fenix, belgeler
| # | Görev | Astra | Bitti sayılması için (kısa) |
|---|---|---|---|
| 12 | **L2** iniBuilds A320neo V2 parktan parka | Eşleme değişirse evet | Önce yalnız okuma ile değişken keşfi (ad tahmin etme, kokpitte oynatıp değişimi gör); ayrı kumanda/pilot desteği; L1 ile aynı kanıt biçimi |
| 13 | **P2 = 0.4.6 paketi** | | P1 ölçütleri |
| 14 | **L3** FlyByWire A320neo parktan parka | Eşleme değişirse evet | Kurulu değilse indirme, atla. iniBuilds sonucu bu uçağa genellenmez |
| 15 | **P3 = 0.4.7 paketi** | | P1 ölçütleri |
| 16 | **L4** Fenix: güncel sürümle tek kesintisiz uçuş; Tandır düzeni (K1) ve köşe bildirimi canlıda; T.O CONFIG ve baro STD okunuşu | | Zaman kalmazsa en az yerde T.O CONFIG + K1 senaryosu |
| 16b | **L5** FSLabs A321neo ölçümü (kuruluysa) | Hayır | `docs\RAPOR_FSLabs_2026-11-28.md` ölçüm listesi (mikrofon maddesi hariç). Her kumanda için ham değer kaydı; flap her kademe |
| 16c | **F1** `a32x-fslabs` profili (K10, K11) | Evet | Aynı raporun “Madde madde” 1–7: After start yalnız “hand signal received”; Taxi “cabin report received” + 10 dk yedek (Line up'ın anı önce gelirse normal düzende Taxi yine önce); Line up iniş ışığı (strobe yalnız okunduğu görülürse); Approach MSL 10.000 ft altı, yedek AGL 4.000; Landing kol aşağı **ve** takım tam açık + ~10 sn (“cabin report received” her zaman); Parking iki motor durmuş, uçak duruyor, beacon kapalı (park freni şartı yok, maddeyi pilot onaylar); Securing aynı; flap karşılaştırması K11'e göre. Yalnız FSLabs tanınınca seçilir, diğer A320'ler değişmez; Tandır zamanlaması seçilirse K1 dâhil tanımlı ve testli. Gereken okuma ölçümde çıkmazsa o bölümü yapma, Eren'e yaz. Canlıda tetiklenmeyen “canlıda doğrulanmadı” |
| 16d | **P4 = 0.4.8 paketi** (F1 yapıldıysa veya P3'ten sonra kod/profil değiştiyse) | | P1 ölçütleri |
| 17 | **D1** README ve uyumluluk tablosu kanıtla eşleşsin | Hayır | Doğrulanmayan hiçbir şey “doğrulandı” yazmaz |
| 18 | **Son rapor** | | `CODEX_ILERLEME.md` özeti ve ortak rapora tarihli bölüm: bitenler, kalanlar, bekleyen Astra incelemeleri, Eren'den gerekenler (gerçek mikrofon, joystick, FPS/VRAM, MSFS 2020, X-Plane, bekleyen kararlar), son paket yolu ve SHA-256 |

L2–L4'te kodda hata bulunursa hedef testle düzelt, sıradaki pakete koy. Paketten sonra kod değiştiyse aynı sürüm
etiketiyle farklı ikili bırakma. Erken bitersen yeni özellik ekleme; bekleyen kanıt boşluklarını kapat.

## Listeye alınmayanlar
- Genel “checked” kabulü: Eren “aynen kalsın” dedi (K6).
- Daha büyük Vosk modeli (indirme gerektirir, sorulmadı).
- Açık yayın için checklist metni ve ses hakları (kod işi değil).

## Sonraki özellik: kullanıcıya özel checklist zamanlaması

İlk uygulama `0.4.6-preview.1` deneme paketinde. Düzenleyiciye **Ayarlar → Checklist profilleri** üzerinden ulaşılır. Canlı mikrofon ve simülatör testleri bekliyor.

- Her pilot, uçağı için hazır bir profili temel alıp kendi profilini oluşturabilsin, adlandırabilsin ve düzenleyebilsin.
- Her checklist için hangi uçuş safhasında, hangi kokpit olayı veya eşik gerçekleştiğinde ve kaç saniye sonra geleceği ayrı ayarlanabilsin. Örnekler: Taxi, pushback bitip iki motor çalıştığında. Landing, iniş takımı tamamen açıldıktan 10 saniye sonra.
- Her liste için otomatik başlatma, hazır bildirimi veya yalnızca elle başlatma seçilebilsin. Kullanılabilir koşullar, seçilen uçak profilinin simülatörden okuyabildiği sinyallere bağlı olsun.
- Özel profilin ayarları kaydedilsin. Pilot istediğinde hazır profile dönebilsin. Bu özellik mevcut iFly canlı testinden ayrı bir geliştirme olarak takip edilir.
- Profil düzenleyicide seçilen uçak ve simülatörün okuyabildiği uçuş verileri ve kokpit kumandaları gösterilsin. Sinyal testi genişletilsin. Pilot bir kumandayı oynattığında değişen sinyaller ve önceki/yeni değerler görünsün. Pilot doğru sinyali seçerek kuralına ekleyebilsin. Kokpit kumandasını her tıklamada algıladığı varsayılmasın. Okunamayan veya eşlemesi henüz doğrulanmamış sinyaller işaretlensin.
- Pilot bir listeye birden fazla koşul ekleyebilsin, bunları “hepsi” veya “en az biri” ile birleştirebilsin ve konum değişimi ile mevcut konum arasında seçim yapabilsin. Örnek: Landing için yaklaşma evresinde takımın kapalıdan tamamen açığa geçmesi ve AGL 1.500 ft altı. Pilot kaydetmeden önce canlı veri ya da kayıt üstünde kuralın hangi anda ve hangi nedenle tetikleneceğini görebilsin.

### Profil düzenleyicisinin akışı

1. **Uçak ve profil:** Algılanan uçağın hazır profilini öner. Pilot bir kopya oluşturup ad versin. Her satırda checklist adı, bir cümlelik tetik özeti ve başlatma tercihi görünsün. Tek bir checklistin ayarı hazır profildeki değerine döndürülebilsin.
2. **Temel ayarlar:** Uçuş safhası, tetik ve isteğe bağlı bekleme süresi seçilsin. Sık kullanılan tetikler arasında pushback bitişi, park freninin bırakılması, motorların çalışması, irtifa eşiği, takımın açılması ve piste temas yer alsın. Seçenekler profilin okuyabildiği sinyallere göre gösterilsin. Pilot anlamlı adları ve birimleri görsün.
3. **Gelişmiş ayarlar:** Birden çok koşul, önce tamamlanması gereken checklist ve teklifin geçerliliğini yitireceği aşama düzenlenebilsin. Örneğin Taxi bitmeden Line up başlamasın. Taxi çok geç tamamlanır ve uçak kalkışa geçerse bekleyen Line up teklifi düşsün. Aynı anda hazır olan listeler seçilen sırayla beklesin. Döngü oluşturan bağımlılık kaydedilemesin.
4. **Kokpitten sinyal bulma:** Pilot “Kumandayı oynat ve izle”ye basıp bir hareket yapsın. Değişen değerler önceki ve yeni konumlarıyla görünsün. Birden çok sinyal değişirse ikinci hareketle teyit edebilsin. Hız veya irtifa gibi sürekli değişen değerler ayrı bir grupta gösterilsin. Pilot hangi sinyalin kullanılacağını seçsin.
5. **Önizleme:** Kural bir cümleyle özetlensin. Test görünümü “Taxi tamamlandı ✓, iniş ışıkları açık ✓, 3 sn beklemenin 2 sn’si doldu” gibi durumları göstersin. “Neden başlamadı?” sorusu koşul, bekleme, sıra veya eksik veri üzerinden yanıtlanabilsin. Ayrı bir kaydetme adımıyla denenen kural etkinleştirilsin.

### Tetiklerin uçuş içindeki davranışı

- Tek ölçümlük sıçramaya karşı seçilen koşul belirli süre devam ettiğinde tetiklensin. Pilot “takım zaten açık” ve “takım yeni açıldı” seçeneklerini ayrı anlamlarıyla kullanabilsin. Eşiklerde yükselirken ve alçalırken geçiş yönü seçilebilsin.
- Eksik, eski veya doğrulanmamış verinin hangi koşulu beklettiği gösterilsin. Varsayılan olarak bu veriler otomatik başlatma kararı oluşturmasın. Pilot önceden tanımlanmış bir yedek süreyi, hazır bildirimini veya elle başlatmayı seçebilsin. Duraklatmada ve bağlantı kopunca bekleme süresi ilerlemesin.
- Varsayılan tekrar kuralı uçuş bacağı başına bir kez olsun. Gelişmiş ayarlarda Approach ve Landing gibi listeler için pas geçmeden sonra yeniden hazırlanma seçeneği bulunsun. Havada yeniden bağlantı, daha önce tamamlanan listeleri sırf aynı koşul tekrar görüldü diye başlatmasın.
- İlk sürümde hazır profilden kopyalama, temel tetik düzenleme, başlatma tercihi ve kayıt üstünde önizleme sağlansın. Birleşik kurallar, kokpitten sinyal bulma ve gelişmiş sıra seçenekleri aynı ekranda adım adım açılabilsin.

### Sesle başlatma

- Her checklistin başlatma seçeneklerine “Sesli komutla” eklensin. Pilot standart komutu kullanabilsin veya kendi profiline bir komut cümlesi tanımlayabilsin. Örnekler: “Taxi checklist”, “Before takeoff checklist”. Sesli komutla başlatma seçildiğinde liste, telemetri koşulları oluşsa bile komutu beklesin.
- İsteğe bağlı olarak “Bu safhada sesli komutla” seçilebilsin. Örneğin pilot “Landing checklist” dediğinde yalnız yaklaşma sırasında başlasın. Uygun safha dışındaki komutta uygulama beklenen safhayı göstersin. İsteyen pilot telemetri veya sesli komuttan hangisi önce gelirse başlatan seçeneği de kullanabilsin.
- Profil düzenleyici komut cümlesini kaydetmeden önce denetlesin. Aynı cümle iki listeye atanırsa veya “Checked”, “Repeat” gibi mevcut cevap ve komutlarla çakışırsa ilgili çakışmayı göstersin. Pilot mikrofon önizlemesinde programın ne duyduğunu ve hangi checklisti açacağını görebilsin.
- Başka bir checklist okunurken özel sesli komut varsayılan olarak yeni listeyi sıraya alsın. Bas-konuş tercihi ve mevcut komut güven düzeyi uygulansın.
