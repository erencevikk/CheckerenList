# CheckerenList 0.6.12 ürün stratejisi

**2 Aralık 2026 · Simülasyon kullanıcısı, pilot iş akışı, yazılım ve reklam**

CheckerenList’in en güçlü kullanım anı, tek başına uçan bir simülasyon pilotunun kokpitte kalıp checklisti sesle veya tek tuşla sürdürebilmesi. Pilot o anda listede nerede olduğunu görür, uyuşmazlıkta uyarı alır ve sonradan neyin kokpit verisiyle, neyin kendi onayıyla kapandığını anlayabilir. Bir sonraki döngünün en değerli hedefi bu deneyimi **Fenix A320 ve PMDG 737-800 üzerinde tekrarlanabilir** kılmak. Geçmiş iFly MAX kanıtı, bu iki uçakla birlikte kapsamlı test yapılabilirse üçüncü aday olmasını destekliyor.

## Kanıt zemini

0.6.12 yerel tester paketi. 207 Release testi ve RAR bütünlük kontrolü geçti. Paketli ses dosyasının özeti kaynakla eşleşiyor. Ses seçimi ve irtifa eşiği otomatik testte sınandı. **0.6.12’de canlı 9.500/10.500 ft geçişi ve fiziksel mikrofon yeniden denenmedi.** Tester’ın 737 fotoğrafında iniş raporu, Shutdown 13/13 ve PMDG veri yayını uyarısı görülüyor. Olumlu yorum, uygulamanın bir gerçek sim uçuşunda kullanılabildiğine işaret ediyor. Paket sürümü, uçak alt varyantı, tüm geçişler ve tekrar kullanım bu fotoğraftan belirlenemiyor. [Uyumluluk matrisi](../UYUMLULUK.md) · [Önceki bağımsız denetim](CheckerenList_0.6.9_Bagimsiz_Denetim_2026-12-02.md)

## 1. Flight sim kullanıcısı

Bir simci olarak pushback, taksi ve yaklaşmada aynı anda uçağı, ATC’yi ve checklisti yönetiyorum. Uygulama en çok fareye uzanmayı ve liste aramayı azalttığında değerli. Mikrofon bir cevabı kaçırınca “checked” veya Onayla ile kontrollü devam edebilmem, tanımanın her kelimede kusursuz olmasından daha önemli. Ses sistemi uğraştırırsa kâğıt checklist veya yerleşik EFB’ye dönmem kolay.

İlk açılışta iki soruma cevap istiyorum. **“Uçağım tanındı mı ve kokpit verisi geliyor mu?”** **“Mikrofonum bu kelimeyi anlayacak mı?”** Tek bir **İlk uçuşu hazırla** ekranı uçak adını, bağlantıyı, ses provasını ve Onayla/Bekle/Bas-konuş atamasını göstermeli. PMDG veri yayını kapalıysa “pilot onayıyla devam” yolu aynı yerde görünmeli. Yanlış cihaz seçimini anlamak için bir canlı uçuşa ihtiyaç duymamalıyım.

Mini panelin hazır liste ile beklenen listeyi ayırması doğru. Mevcut madde ve sonraki liste bağımsız iki satırda kalsa uzun cevap ikincisini kesmez. Bağlantı kaybında son madde görünür kalabilir, fakat yaşı ve bağlantı durumu da yazmalı. Telsiz önceliği ve Bekle düğmesi menüde aranmadan erişilebilir olmalı.

**Tester fotoğrafında en anlamlı bulgu, veri eksikken uçuşun durmamış olması.** Passenger signs ve IRS satırlarında cihaz verisi yokken program pilot onayı yazmış. “Packs geçti” yorumu da bu ayrımın ana ekranda daha görünür olması gerektiğini gösteriyor. İlgili 737 PACKS maddeleri pilot onayı kullanıyor. Görseldeki yeşil onay, konumun simülatörden doğrulandığı şeklinde kolayca okunabiliyor. [737 checklist tanımı](../../profiles/checklists/b737.json#L482)

**9/12 göstergesi farklı bir sorun.** Payda, o anda gereken listeleri değil profilin tüm listelerini sayıyor. Bazı listeler inişten sonra yapılır veya duruma bağlıdır. Ayrıca motor, kısmen atlanmış veya yalnız okunmuş bir listeyi tamamlanmış duruma getirebiliyor. İniş anında “9 liste yürütüldü” gibi bir ifade daha anlaşılır. Son rapor, telemetriyle doğrulanan, pilotun onayladığı, atlanan, yalnız okunan ve o uçuşta uygulanmayan maddeleri ayrı göstermeli. [Özet hesabı](../../src/CheckerenList.App/MainWindow.Logbook.cs#L154) · [Motor tamamlanma kuralı](../../src/CheckerenList.Core/Engine.cs#L575)

## 2. Pilot iş akışı ve insan faktörleri

Bu perspektifte en doğru tasarım kararı, **onay kaynağının ayrı tutulması**. Checklist, bir konfigürasyonu ve akışı kontrol etmeye yarar. Beacon veya irtifa bir hatırlatma işareti olabilir. Bunlardan ekibin tüm işlemleri yaptığı sonucuna varılamaz. Okunamayan maddeyi uygulama açıkça işaretlemeli. Güvenilir çelişki varsa “checked” uyarının üstünü örtmemeli. Bir kesintiden sonra aynı maddeye geri dönmek ve açık bir son durum göstermek, kokpit iş yükünü azaltır. [FAA checklist zamanlaması ve kesintiler](https://www.faa.gov/documentLibrary/media/Advisory_Circular/AC_120-71B.pdf#page=17) · [NASA checklist insan faktörleri](https://ntrs.nasa.gov/citations/19910017830)

**10.000 ft anonsu** kısa insan sesiyle doğal bir kokpit işaretine dönüştü. Tırmanışta 9.500 ft ve alçalışta 10.500 ft bu ürünün gösterge irtifasına bağlı hatırlatma eşikleri. Meydan yüksekliği, QNH/STD geçişi, seviye tutma ve işletme prosedürleri farklı olabilir. Bu nedenle anonsu “pilotun kendi akışını hatırlaması” olarak tanımlamak gerekir. Canlı kabul testi iki eşikte birer anons, telsiz ve etkin checklist önceliği ve uzun gecikme sonrası uygunsuz anons çıkmamasını kapsamalı. Kodun 35 saniyelik anons penceresi, gerçek ATC altında özellikle denenmeli. [Anons davranışı](../../src/CheckerenList.App/MainWindow.Extensions.cs#L153)

**ECL’de görünürlük, seçili sayfa ve tamamlanma ayrılmalı.** 777’de önceki listenin eksik olması aktif sayfanın yanlış olduğunu göstermez. A350’de menünün görülmesi tekil tikleri kanıtlamaz. Erişilen veri ekran görünürlüğüyse uyarı o sınırda kalmalı. Bunun pilotsal karşılığı, doğru zamanda susabilen ve neyi okuyabildiğini bilen bir yardımcı. QRH, arıza yönetimi ve kokpit kumandası bu ürün kapsamının dışında kalmalı. [ECL koşulları](../../src/CheckerenList.Core/Engine.cs#L202) · [A350 eşlemesi](../../profiles/inibuilds-a350.json#L217)

## 3. Yazılımcı ve ürün mimarı

Core, Sim ve App ayrımı korunmalı. Uçağa özel telemetri eşlemelerinin ortak checklistten ayrı tutulması büyümeyi sağlayan karar. 0.6.11 günlük değişikliği bu açıdan yüksek getirili. Bir flap olayı artık “hangi sürüm, hangi profil, ne duyuldu, hangi madde kapandı ve veri var mıydı” sorularıyla incelenebiliyor. Bir sonraki adım, kullanıcı isterse yalnız ilgili uçuşu ve kişisel alanları ayıklanmış tanı paketini tek tıkla çıkarmak. [Günlük kaydı](../../src/CheckerenList.App/MainWindow.xaml.cs#L434)

| Öncelik | İş | Ürün kabul ölçütü |
|---|---|---|
| 1 | Otomatik yeni bacakta eski OFP ve kopuk telemetriyi ele | Dört günlük OFP ve 14 saniye veri boşluğu yeni bacak başlatmaz. Kesintisiz ikmal ve doğru taze plan çalışır. Belirsizlikte pilot onaylı teklif gösterilir. [Detektör](../../src/CheckerenList.Core/AutoTurnaround.cs#L83) |
| 2 | Mobil ekranda güncellik ve eşleme kaybı | Kopma 2 saniye içinde görünür, komutlar durur ve sırasız cevap ekranı geri sarmaz. İki saniye önerilen ürün hedefidir. [Mobil istemci](../../src/CheckerenList.App/KneeboardServer.cs#L403) |
| 3 | Onay kaynaklarını ve uçuş sonu sayımını düzelt | Kullanıcı ana ekranda pilot onayı ile telemetriyi ayırır. İniş kartı, uçuşta geçerli olmayan listeleri eksikmiş gibi saymaz. |
| 4 | Çekirdek iki uçağı güncel sürüme bağla | Uçak, eklenti, sim ve uygulama sürümü kaydedilen 737 ve Fenix uçuşlarında yanlış onay, ses kesintisi veya yanlış liste başlangıcı yeniden aranır. |
| 5 | Yayın ve teşhis izini birleştir | Tek aday sürüm, RAR özeti, test çıktısı ve geri dönüş bağlantısı. Kullanıcıdan bir dosya istenir. |

WPF’yi yeniden yazmak bu arızaları ortadan kaldırmaz. Önce PMDG taraması, ses aygıtı yoklaması ve logbook okumasının ekrana etkisi ölçülmeli. Eski kısa Fenix örneğinde yaklaşık 502 MiB görülmüştü. Buradan simülatör FPS etkisi veya 0.6.12 uzun oturum performansı çıkarılamaz. Güncel pakette aynı rota ve ayarlarla sim-only / sim+CheckerenList karşılaştırması, kare süresi ve bellek eğrisi alınmalı. [Önceki ölçüm](CheckerenList_0.6.9_Bagimsiz_Denetim_2026-12-02.md#6-kullanım-ve-stres-senaryoları)

## 4. Reklamcı ve ürün konumlandırması

İlk hedef **MSFS 2024’te Fenix veya PMDG 737 ile düzenli uçan ve tek başına checklist yürüten kullanıcı**. ATC trafiği olan sanal havayolu pilotları ikinci iyi hedef. İlk reklamda mobil panel, iniş skoru, bütün uçaklar ve ses stüdyosunu birlikte anlatmak, ana faydayı gizler.

| Alternatif | Kullanıcıya verdiği değer | CheckerenList için fırsat |
|---|---|---|
| FS2Crew | Uçağa özel ekip deneyimi ve sesli etkileşim. | Yerel checklisti kısa demoyla göster. Onayın kaynağını kanıtla. [Fenix ürünü](https://fs2crew.com/product/fs2crew-generation-ai-fenix-a320-edition/) |
| SayIntentions.AI | Checklist düzenleyicisi ve geniş ATC ekosistemi. | Uçuşa hazır, yerel ses ve tutarlı normal checklist akışı. [Üretici bilgi merkezi](https://kb.sayintentions.ai/knowledgebase) |
| Checklist Reader | Doğrudan rakip. Sesli checklist, geniş içerik ve farklı ekran seçenekleri. | İkinci ekrandaki akış ve uçuş sonu onay kanıtı. [Flightsim.to ürün sayfası](https://flightsim.to/addon/96054/checklist-reader-voice-controlled-checklist-tool) |
| Kâğıt, PDF ve yerleşik checklist | Hemen erişilir ve kullanıcı içeriğe hâkimdir. | Kokpitte kalabilme, kesinti sonrası aynı maddede devam ve görünür onay kaynağı. |

“FS2Crew’dan iyi tanır”, “tüm uçakları destekler” ve “gerçek SOP” iddiaları bugünkü kanıtı aşıyor. Tester’ın olumlu yorumu onun uçuşu için değerlidir. Karşılaştırma iddiası için aynı mikrofon, uçak, kelimeler ve gürültü ile tekrar ve yanlış kabul oranı gerekir. Telsiz önceliği için de canlı VATSIM veya IVAO kaydı gerekir.

**Türkçe tanıtım:** “Gözün kokpitte, checklist kulağında. CheckerenList normal listeleri sesli okur. Maddeleri sesle veya tuşla onayla ve hangisinin kokpit verisiyle doğrulandığını gör.”

**İngilizce tanıtım:** “Keep your eyes on the cockpit. CheckerenList reads normal checklists aloud, takes voice or button responses, and shows what was confirmed by the pilot or by simulator data.”

**25 saniyelik video.** İlk dört saniyede gerçek kokpit görüntüsü ve ilk soru. Sonraki yedi saniyede pilotun cevabı. Ardından telemetri onayıyla pilot onayı yan yana. Kapanışta mini panel ve Windows beta çağrısı. Eren’in 10.000 ft kaydı ikinci videonun konusu olur. Canlı testten sonra kullanılmalı. Tester görüntüleri ve sözleri tanıtıma girecekse izin alınmalı.

**Yayın düzeni.** Önce sürümü sabit kapalı beta. Sonra İngilizce ilk kurulum videosu, doğrulanmış uçak tablosu, bilinen sorunlar ve destek kanalı. Flightsim.to keşif, GitHub sürüm ve sorun takibi, YouTube kurulum ve uçuş demosu işini üstlensin. Bağış çağrısını indirme ve ilk uçuşun gerisine koy. Doğrulanmış bağış adresi yok. Geçmiş kontrolde GitHub özel depoydu. Açık beta öncesi checklist, ses/görsel ve SDK bileşenlerinin dağıtım dayanağı açıklığa kavuşmalı. [Dağıtım denetimi](CheckerenList_0.6.9_Bagimsiz_Denetim_2026-12-02.md#2-teknik-bulgular) · [YouTube kanalı](https://www.youtube.com/@eren_cevik)

## Uygulanabilir sıra

1. **0.6.12’yi dondur ve üç uçuş günlüğü al.** 737’de PACKS ve flap, Fenix’te PTT ve yaklaşma. En az bir uçuşta iki irtifa eşiği ve telsiz anı. Her testte kullanıcı ikinci uçuşta uygulamayı yeniden açmak ister mi kaydet.
2. **İki bilgi hatasını kapat.** Yanlış yeni bacak ve bayat mobil ekran. Ardından 9/12 göstergesini düzelt ve onay türünü öne al.
3. **İlk uçuş provası ekle.** Uçak tanıma, PTT ve örnek ses, Onayla ve Bekle. 10 tester’dan 8’inin ilk listeyi yardımsız açması, 6’sının ikinci uçuşta gönüllü kullanması önerilen erken hedef. Küçük grup pazar verisi sayılmaz.
4. **İki uçakta güvenilir beta yayınla.** Her pazarlama vaadi bir kayıtla desteklensin. Uçak listesi, ses özellikleri ve pazarlama genişlemesi gerçek kullanıcı tekrarına bağlı olsun.

Bugün deneyimli simcilere kapalı beta olarak öneririm. Yakın vadede en fazla değer, yeni özellik sayısından değil **ne zaman konuşacağını, neyi doğruladığını ve veriyi kaybettiğini** kullanıcıya tutarlı biçimde göstermesinden gelecek.
