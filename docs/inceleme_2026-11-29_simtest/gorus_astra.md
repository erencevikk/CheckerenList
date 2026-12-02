**İlk deneme için PMDG 737-800’ü, ikinci deneme için Fenix A320’yi öneriyorum.** PMDG’de en değerli ilk sınama, uçak park halindeyken yapılabilir. Boeing *Preflight* tetiği dört pencere ısıtma anahtarının da açık olmasını bekliyor. PMDG profili ise dört anahtarı aynı `WINDSHIELD DEICE SWITCH` değerinden okuyor. Tek anahtar açıldığında liste başlarsa yanlış tetiklemeyi uçuş yapmadan gösterebilirsiniz. Dördü açıldığında liste başlasa bile uygulamanın anahtarları ayrı ayrı ayırt ettiği kanıtlanmaz. [PMDG profili](F:/Claude/CheckerenList/profiles/pmdg-737.json) · [Boeing tetikleri](F:/Claude/CheckerenList/profiles/checklists/b737.json)

Bu rapor salt okunur incelemeye dayanıyor. Simülatörü veya uygulamayı başlatmadım, dosya değiştirmedim, simülatöre veri yazmadım. PMDG SDK başlığına bu oturumda erişilemedi. Kurulum ve `EnableDataBroadcast=1` bilgisi SORU.md’deki makine tespitine dayanıyor. Aşağıdaki canlı denemelerin tümü öneridir.

### a. Sentetik fare ve klavye

**Bu kurulumda kabul edilip edilmediği henüz bilinmiyor.** Windows `SendInput` ile fare ve klavye girdisi üretebilir. UIPI, daha yüksek yetkiyle çalışan hedefe girdiyi engelleyebilir. Ajan ile simülatörü normal kullanıcı yetkisinde tutun. İlk denemede MSFS 2024’ü birincil ekranda öne alın, geri alınabilir bir menüyü açıp kapatın. Ardından sabit kokpit kamerasında tek bir anahtarı deneyin. Menü ve 3B kokpit için sonuçları ayrı kaydedin. [Microsoft’un SendInput belgesi](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)

Üç ekran ve 4K çözünürlükte tıklama kayıyorsa önce ekran görüntüsü ile imlecin aynı koordinat sistemini kullandığını kontrol edin. Kokpitte odak, kamera hareketi, etkileşim modu ve düğmenin tıklama, tekerlek veya basılı tutma beklemesi sonucu değiştirebilir. Her işlemden sonra yeni görüntüyü bekleyin. Gecikmiş bir tıklamayı tekrarlamak anahtarı eski konumuna döndürebilir.

### b. Uçağa göre okuma ve kumanda

| Uçak | Okuma | Kumanda ve güven ölçütü |
|---|---|---|
| **PMDG 737-800** | Ayrı bir gözlemciyle, kurulu NG3 SDK sürümündeki SimConnect Client Data alanlarını okuyun. Yayının çalıştığını, bir anahtar hareketinde ilgili alanın değişmesiyle gösterin. CheckerenList bugün standart SimVar okuyor. | Önce kokpit tıklamasını referans alın. Otomasyon gerektiğinde aynı SDK’da o anahtar için tanımlı kontrol olayını ve parametresini kullanın. Kokpit göstergesi, SDK alanı ve uygulama sinyalini karşılaştırın. |
| **iFly 737 MAX 8** | Profildeki standart SimVar ve iFly L:var değerlerini anahtarları tek tek oynatarak ölçün. Boeing listesindeki bazı konumlar `0/10/20/30` gibi kodlanıyor. | İlk tercih kokpit tıklaması. Programlı kumanda için kurulu MAX sürümüyle eşleşen üretici arayüzünü veya uçağın gerçekten sunduğu Input Event’i doğrulayın. Bu incelemede sürüme özgü iFly kumanda sözleşmesini teyit edemedim. |
| **Fenix A320** | İlk aday `L:S_OH_EXT_LT_BEACON`. Anahtarı kokpitte kapalı–açık–kapalı yapıp profil değerinin iki yönde değiştiğini gözleyin. | Önce kokpit tıklaması kullanın. Otomasyon için yüklenen uçakta sunulan Input Event veya o Fenix sürümünde sınanmış MobiFlight eşlemesi seçin. Bir L:var’ın okunabilmesi, ona yazmanın düğmeye basmakla eşdeğer olduğunu göstermez. |

SimConnect, yüklenen uçağın Input Event’lerini ve parametrelerini sorgulamayı destekliyor. Belirli bir eklentinin istenen düğmeyi yayımladığı ayrıca görülmeli. [MSFS 2024 Input Events](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/inputevents/input-events/) · [iFly profili](F:/Claude/CheckerenList/profiles/ifly-737max.json) · [Fenix profili](F:/Claude/CheckerenList/profiles/fenix-a320.json)

### c. Cold & dark’tan Securing’e

| Oturum | Gerçekçi kapsam |
|---|---|
| **Rampada cold & dark** | Eklentinin gerçekten soğuk ve karanlık yüklendiğini kokpitte kontrol edin. *Preflight → Before Start → Before Taxi* aynı oturumda sınanabilir. Boeing’de *Before Start* için tamamlanmış *Preflight*, durmuş iki motor ve APU koşulu gerekir. *Before Taxi* için iki motor çalışırken ve yer hızı 1’in altındayken flap konumunun değişmesi gerekir. |
| **Taksi ve kalkış** | Saniyeler geciken komutlarla yön, fren ve rotasyonu güvenilir biçimde kapatmak güç. Kesintisiz tam tur için bu bölümü insan pilotun uçurması en güvenilir seçenek. Pist başlangıcı taksiyi atlar. Varsayılan AI pilota veya genel MSFS otopilotuna eklentinin kalkışını teslim etmek için kanıt yok. |
| **Tırmanıştan yaklaşmaya** | Stabil uçuşta eklentinin kendi otopilotunu kullanın. Yardımcı pilot listelerini normal flap, irtifa ve iniş takımı geçişleriyle sınayın. Havada veya yaklaşmada başlangıç kullanılırsa eklentinin doğru başlatıldığını kontrol edin. Örneğin takım zaten aşağıdaysa *Landing* listesinin beklediği konum değişimi oluşmayabilir. |
| **İnişten Securing’e** | Uygun ILS yaklaşmasında eklentinin autoland modları gerçekten devreye girerse temas denenebilir. Taksi ve park için insan desteği planlayın. Boeing’de *After Landing* temastan sonra 60 saniye, *Shutdown* uçuş geçmişiyle birlikte parkta iki motorun 8 saniye durmuş olmasını bekliyor. *Securing* için *Shutdown* tamamlanmalı. Yeni bir rampa oturumu bu zinciri kanıtlamaz. |

İlk geçişte sim hızını 1× tutun. Slew ile konum sıçraması, zamanlanmış tetiklerin doğal uçuş sırasını sınamak için uygun değil. Telemetriyle kapalı döngü sanal joystick teknik olarak mümkün bir ayrı projedir. Eksen kalibrasyonu ve uçak başına kontrol ayarı gerektirdiğinden ilk testin önkoşulu yapmayın. Fenix turunda kendi liste koşullarını kullanın. [Boeing listeleri](F:/Claude/CheckerenList/profiles/checklists/b737.json) · [Airbus listeleri](F:/Claude/CheckerenList/profiles/checklists/a32x.json)

### d–e. Kanıt değeri ve riskler

Her denemede **başlangıç durumu → tek pilot girdisi → kokpit tepkisi → okunan sinyal → günlükte liste açılışı** zincirini zamanlarıyla eşleştirin. Doğrudan değer yazımı veya `ReplaySource`, belirli girdiye karşı tetik mantığını sınayabilir. Pilotun düğmesiyle eklenti sisteminin aynı yolu izlediğini ancak ayrı bir kokpit denemesiyle değerlendirebilirsiniz. `probe msfs` uygulamanın kendi adaptörünü kullanır ve anlık örnek verir. Bağımsız SDK ölçümü veya sürekli kayıt yerine geçmez. Günlükte liste açılışı görünmesi de sesin duyulduğunu ya da mikrofon yanıtının tanındığını kanıtlamaz. [Probe uygulaması](F:/Claude/CheckerenList/tests/CheckerenList.Tests/Program.cs)

Serbest uçuş ve geçici panel durumu kullanın. Kişisel panel önayarının üzerine kaydetmeyin. İlk turda tek kumanda kaynağı kullanın. Fiziksel kontrolcü, FSUIPC, MobiFlight, AI yardımı veya GSX aynı kontrolü oynatıyorsa çakışmayı kaydedin. Kalıcı atama, hesap, bulut veya eklenti ayarlarını değiştirmeden ilerleyin. Beklenmeyen sistem tepkisinde programlı komutları kesin.

### f. İlk 30 dakika için başarı ölçütleri

| Dakika | Deneme | Başarı ölçütü |
|---|---|---|
| 0–8 | MSFS **2024**, PMDG **737-800**, rampa. Menü girdisini ve ardından kokpit odağını sınayın. | Doğru uçak birincil ekranda. Tek komut tek görünür tepki veriyor. Yükleme uzarsa kalan süreyi uçuşa sıkıştırmayın. |
| 8–13 | CheckerenList bağlantısını, seçilen profili ve `probe msfs` çıktısını kontrol edin. Günlüğün başlangıç zamanını işaretleyin. | Uçak kimliği doğru, uygulama `pmdg-737` profilinde, oturum parkta ve duraklatılmamış. |
| 13–23 | Gerekli elektriği sağlayın. Dört pencere ısıtması kapalıyken başlayın. Anahtarları sırayla açıp her adımda 3 saniyeden uzun bekleyin. | İlk üç konumda *Preflight* açılmamalı, dördüncüden sonra bir kez açılmalı. Erken açılış veya hiç açılmama ayrı bulgudur. |
| 23–30 | Kokpit görüntülerini ve `%LOCALAPPDATA%\CheckerenList\ucus-gunlugu.txt` içindeki zamanları karşılaştırın. | Hangi fiziksel konumda hangi listenin açıldığı söylenebiliyor. Gözlenemeyen sinyal, ses ve uçuş evreleri açıkça “denenmedi” olarak kalıyor. |