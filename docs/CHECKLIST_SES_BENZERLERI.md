# CheckerenList — Sesçe yakın İngilizce cevap adayları

Pilot soldaki doğru yanıtı söyler. Ortadaki kelimeler, İngilizce telaffuz benzerliğinden dolayı tanıyıcının yazabileceği adaylardır. Örnekler aynı sesin farklı yazımını, bir harfin düşmesini veya kelime sınırının kaymasını kapsar. Aynı yanıtı kullanan maddeler ortak satırdadır. 0.6.20 bu yazımları açık madde ve tam ifade bağlamında işler. Birden fazla kademeyi içeren örnekler ve başka bir geçerli değer taşıyan örnekler karşılaştırma kayıtlarıdır. Yalın `ah`, `uh`, `one`, `done`, `yup` ve `ought to` için ilgili ekipman ya da cevap kalıbı da duyulmalıdır.

İlk denemeye değer olanlar, cevabın anlamını kendi kalıbında koruyan eşleşmelerdir. Örneğin `auto break off`, `brake` kelimesini `break` diye yazsa bile kademe bilgisini korur. `Gear dawn` gibi yakın sesli çıktılar için tam madde ve tam ifade ile deneme gerekir. `No`, `not set`, `disarmed`, gerçek karşı konum ve başka bir sayı ayrıca olumsuz test olarak denenir.

Eş sesli örnekler telaffuz kaynaklarıyla kontrol edildi. Örneğin `idle` ve `idol` Cambridge’de aynı telaffuzla gösteriliyor. `NAV` ve `now` yakın yazım adaylarıdır ve karışma WAV testinde görüldü. Tablodaki diğer adayların çoğu ses benzerliğinden türetildi. Vosk’un bunları üreteceğini doğrulamak için gerçek kayıt gerekir. [Cambridge: idle](https://dictionary.cambridge.org/pronunciation/english/idle) · [Cambridge: idol](https://dictionary.cambridge.org/pronunciation/english/idol) · [İngilizce eş sesliler](https://web.stevens.edu/wit/grammar/homonyms.shtml) · [CMU İngilizce telaffuz sözlüğü](https://github.com/cmusphinx/cmudict) · [CheckerenList WAV sonuçları](SESLI_CHECKLIST_YANIT_ONERILERI.md)

## Önce denenebilecek tam çıktılar

| Doğru yanıt | Tanıyıcının yazabileceği aday |
| --- | --- |
| NAV | `now`, `nab`, `nave`, `knave` |
| ARMED | `arms`, `arm`, `harmed` |
| IDLE DETENT | `idle descent`, `idol detent`, `idol descent` |
| AUTOBRAKE OFF | `auto break off`, `auto brake of` |
| AUTOBRAKE TWO / FOUR | `auto break too` → TWO, `auto break for` → FOUR |
| BRAKE TO VACATE | `break to vacate`, `bee tea vee` |
| TAKEOFF NO BLUE / LANDING NO BLUE | `take off no blew` → TAKEOFF NO BLUE, `landing know blue` → LANDING NO BLUE |
| GEAR DOWN / GEAR UP | `gear dawn` → DOWN, `gear cup` veya `gear yup` → UP |
| PACKS AUTO / LIGHTS OFF | `packs otto` → AUTO, `lights of` → OFF |
| RTO / TA / TA RA | `are tea oh` → RTO, `tee ay` → TA, `tee ay are ay` → TA RA |
| STANDBY | `stand bye`, `stand buy` |
| CLOSED AND LOCKED | `clothes and locked`, `closed and lock` |
| FLAPS ONE PLUS F / THREE | `flaps won plus eff` → ONE PLUS F, `flaps tree` → THREE |

## Standart checklist yanıtlarının tamamı

Profil kısaltmaları. **A32X/A330** ortak Airbus seti, **A350** iniBuilds, **737** PMDG ve iFly, **777** PMDG, **Genel** manuel profil. `Checked` sayılı maddelerde genel pilot onayı olarak da kullanılır. Sayısal okuma örnekleri aşağıdaki ayrı tabloda yer alır.

| Doğru standart yanıt | Kullanan set | Sesçe yakın çıktılar | Maddeye göre değerlendirme |
| --- | --- | --- | --- |
| `Armed` | 737, 777, A350 | `arm`, `arms`, `harmed`, `farmed` | arms kayıtta görüldü. speed brake harms veya slides arm gibi tam kalıplar denenebilir. disarmed ve not armed ayrımı korunur. |
| `Auto` | 737, 777 | `otto`, `ought to` | otto yakın aday. ought to bir konuşma parçası olduğu için yalnız packs otto veya probe heat otto gibi tam yanıt denemesinde kullanılır. |
| `Auto brake four` | 777 | `auto break four`, `auto break for`, `auto brake fore` | for/fore ancak autobrake kademesi yerinde dört olur. |
| `Auto brake off` | 737, 777, A32X/A330, A350 | `auto break off`, `auto brake of` | auto break off ilk aday. auto brake of yalnız tam OFF kalıbında test edilir. |
| `Auto brake one` | 737, 777 | `auto break one`, `auto break won` | won yalnız kademe konumunda 1 olur. |
| `Auto brake three` | 737, 777 | `auto break three`, `auto brake tree` | tree/three aksan yakınlığı. 2 ve 3 ayrı kalır. |
| `Auto brake two` | 737, 777 | `auto break two`, `auto brake to`, `auto brake too` | to/too yalnız tam kademe kalıbında 2 olur. |
| `B T V` | A350 | `bee tea vee`, `be tee vee`, `break to vacate`, `brake to vacation` | İlk üçü güçlü. vacation daha uzak ve deneme adayı. contaminated ayrıca korunur. |
| `Checked` | 737, 777, A32X/A330, A350, Genel | `check`, `cheeked`, `chucked` | check son ünsüzü düşmüş biçim olabilir, çekim farkı yüzünden yalnız kısa pilot yanıtı olarak ölçülür. cheeked/chucked ikinci tur. |
| `Checked pumps on` | 737 | `check pumps on`, `checked pumps own`, `check pump’s on` | pumps on bağlamı korunur. pumps off ile çapraz test edilir. |
| `Clear` | 737, 777 | `cleared`, `queer` | cleared son ses farkıyla yakın. queer daha uzak, yalnız karşılaştırma kaydı. Ground equipment sorusuna ayrı bakılır. |
| `Closed` | A32X/A330 | `close`, `clothes` | close fiil okunuşu ve clothes yakın. close aynı zamanda eylem isteğidir. |
| `Closed and locked` | 737, 777 | `clothes and locked`, `closed and lock`, `close and locked` | closed/clothes ve lock/locked karışmaları tam iki parçalı yanıtta denenir. unlocked reddedilir. |
| `Completed` | 737, 777 | `complete`, `complete it` | complete bazı maddelerde zaten kabul edilen yanıttır. complete it bir talimat da olabilir. |
| `Config one` | A350 | `config won`, `con fig one`, `configuration won` | won ve ayrık yazım aynı kademede denenir. 1+F ayrıca duyulmuşsa 1 sayılmaz. |
| `Config one plus F` | A32X/A330, A350 | `config won plus eff`, `con fig one plus F`, `config one plus ef`, `conf three one plus f` | İlk üçünde kademe korunur. Son çıktı kayıtta görüldü, iki kademe taşıdığı için tekrar. |
| `Config three` | A32X/A330, A350 | `config tree`, `con fig three`, `configuration tree` | tree aksan benzeridir. two/three ayrımı korunur. |
| `Config two` | A32X/A330, A350 | `config to`, `config too`, `con fig two`, `configuration to` | to/too yalnız kademe yerinde değerlendirilir. Üç, 2 sayılmaz. |
| `Continuous` | 737 | `continues`, `continue us` | continues en yakın aday. continue bir checklist devam komutu olabildiği için tek başına eşlenmez. |
| `Cut off` | 737, 777 | `cut of`, `cutoff` | cut of tam kalıpta denenir. cutoff bitişik yazımı zaten kabul edilir. cut tek başına yeterli sayılmaz. |
| `Disarm` | 777 | `disarmed`, `this arm`, `dis harm` | disarmed bazı profillerde mevcut. this arm bölünmesi ölçülebilir. arm ve arms ters konumdur. |
| `Down` | 737, 777, A350, Genel | `dawn`, `done`, `town`, `dune` | gear dawn ve gear done ilk deneme. Tek başına done genel tamamlamadır. Up ayrı kalır. |
| `Flaps fifteen` | 737, 777 | `flap’s fifteen`, `flaps fife teen` | 15/50 benzerliği ayrıca ters örnek olarak denenir. |
| `Flaps five` | 737, 777 | `flap’s five`, `flaps fife` | fife son sesteki farkı yakalar. five/fifteen ayrı tutulur. |
| `Flaps forty` | 737 | `flap’s forty`, `flaps four tea` | four tea yalnız tam flap kademesi olarak kırk adayı. fourteen/four ve forty ayrımı korunur. |
| `Flaps one` | 737 | `flap’s one`, `flaps won` | won yalnız flap sayısı konumunda 1. |
| `Flaps ten` | 737 | `flap’s ten`, `flaps tin` | tin ilk sesli harf değişimine örnek. twelve ve ten farklı değerlerdir. |
| `Flaps thirty` | 737, 777 | `flap’s thirty`, `flaps dirty` | dirty aksan adayı. thirteen, forty ve thirty ayrı değerler. |
| `Flaps twenty` | 777 | `flap’s twenty`, `flaps twenny` | twenny konuşma yazımı. 20 ve 25 ayrı. |
| `Flaps twenty five` | 737, 777 | `flap’s twenty five`, `flaps twenny five`, `flaps twenty fife` | twenny/fife ile 25 korunur. Yalın twenty 25 sayılmaz. |
| `Free and zero` | 737 | `three and zero`, `free and hero`, `free ’n zero` | free/three ve zero/hero ayrı adaylar. three gerçek bir sayıysa otomatik değişiklik yapılmaz. |
| `Full` | A350 | `fool`, `fall`, `fill` | flaps fool ve flaps fall kısa sesli harf farkı adayları. CONF 3 ayrı seçenek. |
| `Idle detent` | 737 | `idol detent`, `idle descent`, `idol descent`, `idle the tent`, `idle intent` | idle/idol eş sesli. idle descent kayıtta görüldü. Bütün ifade aynı maddeye bağlanır. |
| `Ignition start` | A32X/A330 | `ignition star`, `ignition started`, `I G N start` | star son t’nin düşmesiyle aday. started başka bir dilbilgisi biçimi, sadece selector sorusunda ölçülür. |
| `Landing no blue` | A32X/A330 | `landing no blew`, `landing no clue`, `landing know blue` | blew/blue ve know/no eş sesli. clue daha uzak ve yalnız tam yanıtla. Takeoff ayrı. |
| `Low` | A32X/A330 | `lo`, `law`, `load` | lo eş sesli. law sesli harf değişimi, load son ses eklenmesi. Full autobrake kalıbında öncelikli. |
| `Max` | 737, 777, A32X/A330 | `Macs`, `macks`, `marks` | Macs ve macks eş sesli yazım adayları. marks daha zayıf. Autobrake bağlamıyla. |
| `Medium` | A32X/A330, A350 | `media`, `median` | media son ünsüzü düşmüş çıktı adayı. median son ünsüz ayrımını ölçer. low/max ayrı. |
| `Nav` | 737, A32X/A330, A350 | `now`, `nab`, `nap`, `nave`, `knave`, `have` | now kayıtta. nab/nap son ünsüz değişimi. nave/knave sesli harf değişimi. have ilk ünsüz değişimi. no ret olarak kalır. |
| `Neutral` | A32X/A330, A350 | `neuter`, `new trial` | neutral/neuter son hece yakını. new trial bölünme adayı, güveni düşük. |
| `Normal` | A32X/A330, A350 | `norm`, `norm all` | norm bazı Airbus maddelerinde mevcut. norm all iki kelimeye bölünme adayı. abnormal ayrı yanıttır. |
| `Normal and auto` | 737 | `normal and otto`, `norm and auto`, `normal ’n auto` | Normal/Otto ve kısalmış and. İki pozisyonun ikisi duyulmalı. |
| `Off` | 737, 777, A32X/A330, A350 | `of`, `oft` | of sesli/ünsüz zayıflaması, oft son t ilavesi. lights of ve packs of gibi tam cevaplarda ölçülür. ON ayrı kalır. |
| `On` | 737, 777, A32X/A330, A350 | `own`, `an`, `awn`, `ah`, `one` | own/an/awn yakın adaylar. ah kayıtta var ve dolgu sesi. one aynı zamanda 1, tam ekipman bağlamı olmadan otomatik eşleme yok. |
| `R T O` | 737, 777, A350 | `are tea oh`, `ar tee owe` | İlk iki dizi harf adlarıyla aynı sesleri taşır. Yalın zero veya off RTO sayılmaz. |
| `Radar on and predictive windshear auto` | A32X/A330 | `radar own and predictive wind sheer otto`, `radar on and predictive wind sheer auto`, `radar on and predictive wind shear otto` | wind sheer/shear ve auto/otto ayrı gözlenir. Radar ile PWS durumlarının ikisi korunur. |
| `Ready` | A32X/A330, A350, Genel | `readied`, `red D`, `already` | readied çekim farkı, red D bölünme adayı. already bağımsız yanıtta daha uzak, cabin already ile karşılaştırılabilir. |
| `Received` | 737, A350 | `receive`, `recede`, `receipt` | receive son d’nin düşmesiyle aday. recede/receipt daha uzak; olumsuzlama sözcüğü korunur. |
| `Released` | 777, A32X/A330, A350 | `release`, `re leased` | release komut da olabilir. parking brake re leased gibi tam yanıtlar öncelikli. set ayrı. |
| `Removed` | A32X/A330, A350 | `remove`, `re moved`, `renewed` | re moved bölünme, remove son d’nin düşmesi. renewed uzak aday. installed ayrımı korunur. |
| `Set` | 737, 777, A32X/A330, A350, Genel | `sett`, `said`, `sat`, `sit` | sett sözcüğü eş sesli, seyrek. said/sat/sit sesli/son ünsüz yakınları. not set ayrımı korunur. |
| `Set mode selector auto` | 737 | `said mode selector otto`, `set mode select her auto`, `set mode selector ought to` | İlk iki örnek ses ve sözcük sınırı denemesi. ought to tam kalıp olmadan zayıf. |
| `Standby` | 737 | `stand by`, `stand bye`, `stand buy`, `Stan by` | stand bye/buy eş sesli yazım adayı. Transponder maddesi ve genel bekleme komutu aynı bağlama düşürülmez. |
| `T A` | A32X/A330 | `tee ay`, `tea ay` | tea/tee yakın. ay/aye okunuşu kullanımına göre değişebilir. T A ile T A R A ayrı seçenek. |
| `T A R A` | A32X/A330 | `tee ay are ay`, `tea A R A`, `Tara` | Harf okunuşları ve tek kelimeye birleşme. Bazı mevcut maddelerde tara zaten sözlükte. Eksik R A eklenmez. |
| `Takeoff no blue` | A32X/A330 | `take off no blew`, `takeoff know blue`, `take off no clue` | blew/blue ve know/no eş sesli. clue daha uzak. Landing ayrı. |
| `Tested one hundred percent` | 737, 777 | `test it one hundred per cent`, `tested won hundred per cent`, `tested one hundred present` | won ve per cent güçlü. test it talimat olabilir. present daha uzak. Sayı ve test sonucu korunur. |
| `Up` | 737, 777 | `yup`, `cup`, `pup`, `uh` | gear yup ve gear cup gibi kalıplar denenebilir. Yalın yup bir onay, uh dolgu sesi. |
| `Up and off` | 737 | `up ’n of`, `up and of`, `yup and off` | Up ve off bileşenleri birlikte aranır. 737 NG’deki bu yanıt, MAX’ın yalın UP yanıtından ayrı. |
| `Up no lights` | 737 | `up know lights`, `up no lites`, `yup no lights` | know/no ile lights/lites yazımları. Kaybolan no tamamlanmaz. |

## Sayılı yanıtlar ve kısaltmalar

Burada yakınlık kelimenin göreviyle sınırlı. Örneğin `flaps won` yalnızca 1 kademesini anlatabilir. `Fifteen/fifty`, `thirteen/thirty`, `fourteen/forty`, `one/nine`, `left/right`, `plus/minus`, `up/down` ve `hPa/inches` birbirine eşlenirse pilotun okuduğu değer değişir.

| Sayılı yanıt türü | Duyulabilecek İngilizce yakınlık | Korunacak bilgi |
| --- | --- | --- |
| Airbus Fuel quantity | `kilograms` → `kilo grams`, `tonnes` → `tuns`, `pounds` → `bounds` | Sayı ve birim aynen kalır |
| 737 Fuel | `six thousand kilo grams, pumps own` | Yakıt sayısı, birim ve pompaların ON bilgisi |
| Baro ref / Altimeters | `Q N H` → `cue en aitch`, `hecto pascals` → `hectopascals`, `inches` → `inch is` | İki tarafın değerleri ve birim |
| Flight instruments | `heading` → `head ing`, `altimeter` → `alti meter` | Heading ve baro değeri |
| MCP | `M C P` → `em see pee`, `I A S` → `eye ay ess`, `feet` → `feat` | Hız, heading ve irtifa |
| Takeoff speeds | `V one` → `vee won`, `V R` → `vee are`, `V two` → `vee too` | V1, VR ve V2 etiketleri ile sonraki değerler |
| 777 etiketsiz takeoff speeds | `one three five` → `won tree five` | Tam üçlü ve değerlerin sırası |
| Airbus Takeoff speeds and thrust | `FLEX` → `flecks`, `TOGA` → `toe guh` ve yukarıdaki V etiketleri | FLEX/TOGA seçimi, sıcaklık ve üç hız |
| 737 Takeoff thrust | `T O two` → `tee oh too`, `assumed temperature` → `assumed temp` | Derate ve sıcaklık |
| Airbus Pitch trim | `trim` → `tram`, `nose` → `knows`, `point` → `pointe` | Yön, işaret ve birim |
| Boeing Trim | `units` → `unit’s`, `nose` → `knows`, `point` → `pointe` | Trim miktarı ve yönü |
| FCU selected altitude | `F C U` → `eff see you`, `feet` → `feat` | Feet ile flight level ayrımı |
| Landing altitude | `landing altitude` → `landing attitude`, `feet` → `feat` | `Attitude` kokpit bağlamında başka bir terimdir. İrtifa etiketini değiştirebileceği için karşılaştırma kaydı olarak kullanılır. |
| Runway and SID | `runway` → `run way`, `S I D` → `ess eye dee`, `Bravo Two` → `Bravo Too` | Pist, taraf, giriş ve SID |
| Takeoff runway | `runway` → `run way`, `right` → `write`, `center` → `centre` | Pist yönü ve giriş |
| Minimums | `D H` → `dee aitch`, `D A` → `dee ay`, `no D H` → `know dee aitch` | DA/DH, değer ve olumsuzluk |
| Landing data | `VREF` → `vee ref` veya `vee reef`, `minimums` → `minimum’s` | VREF, flap değeri ve minimum |
| A350 Runway condition | `R W Y C C` → `are double you why see see`, `code four` → `code for` | Kod ve değer sınırı |

Yaygın mevcut yanıtlara ek tarama. `Confirmed` için `confirm` son ünsüz düşmesi, `cross checked` için `cross check` ve `cross cheque` adayları var. Bunlar yalnız genel pilot onayı anlamında denenebilir. Bir anahtar konumu veya sayısal değer bu ifadelerden türetilmez.

### Adayı kabul listesine almadan önce

Her aday için pilotun doğru sözü ve bilinçli olarak söylediği karşı örnek ayrı kaydedilir. İlk tur için `NAV/now/no`, `ON/own/OFF`, `ARMED/arms/DISARMED`, `TA/TA RA` ve `CONF ONE/ONE PLUS F` çiftleri önceliklidir. Çok sözcüklü yanıtlar tam kalıp olarak ölçülür. Aynı sayı veya yönü taşıyan eş sesli yazımlar öncelikli adaydır. Yeni adaylar bu doküman hazırlanırken mikrofondan sınanmadı.

Profil ve okuma tanımları. [Ortak checklist JSON’ları](../profiles/checklists) · [FlyByWire farkları](../profiles/a32x-flybywire.json) · [iFly farkları](../profiles/ifly-737max.json) · [Sayılı yanıtlar](../src/CheckerenList.Core/NumericReadbacks.cs)
