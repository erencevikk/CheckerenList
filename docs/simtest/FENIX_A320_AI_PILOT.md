# Fenix A320 AI Pilot

> 29.11.2026: Bu araç ayrı projeye kopyalandı: `F:\Claude\SolKoltuk` (yeni adı SolKoltuk). Bundan sonraki geliştirme orada yapılacak.

Simülatörde Fenix A320'yi uçuran **test aracı** (`tools\FenixA320AIPilot`). Amacı CheckerenList'in uçuş listelerini
canlı sınamak. Sime yazar; **uygulamaya ve sürüm paketine girmez.** Yalnız uçuş simülasyonu içindir; gerçek uçuş
yöntemi veya eksiksiz bir prosedür değildir. "AI" adı Eren'in seçtiği addır: uçarken yapay zekâ modeli çalışmaz,
araç sabit kurallarla çalışan bir otomatik pilot kodudur.

Teknik ve sınırlar için Eren'in bilgisayarındaki A320 SOP (Edition 5) ve FCTM'nin kalkış, iniş, taksi ve stabil
yaklaşma bölümlerinin bazı sayfaları okundu (29.11.2026). Belgelerden metin kopyalanmadı, belgeler projeye konmadı
ve başka bir modele gönderilmedi. FCOM dosyaları bu çalışmada okunmadı.

## Kurallar
| Aşama | Programın yaptığı | Belgeye göre fark |
|---|---|---|
| Gaz | İki adım: iki motor yaklaşık %42–50 N1, sonra eksen sonuna kadar (TOGA) | Belgede FLX veya TOGA; FLEX hesabı yok |
| Kalkış koşusu | 80 kt'ye kadar yarım ileri yan kol, 100 kt'de nötr; pedalla orta çizgi | — |
| Kalkış iptali | N1 %80 altı, 80 kt geç, ivme yetersiz, yön bozuk | Programın kendi güvenlik sınırları |
| Dönüş (rotation) | Yaklaşık 3°/sn, burun en çok 12° | Belge hedefi daha yüksek (15°); 12° puan hedefi için seçildi |
| İlk tırmanış | Pozitif tırmanışta takım yukarı; yaklaşık 1200 ft'te A/THR kapatılır, gaz azaltılır | Gerçekte kol CLB kademesine alınır ve A/THR açık kalır |
| Flap toplama | 190 kt üstünde | Gerçekte ekrandaki S hızı |
| Hız ve yatış | 10.000 ft altında en çok 230 kt; yatış en çok 23° | Puan kuralları: `PUAN_KURALLARI.md` |
| Yaklaşma | Yaklaşık 3° süzülüş; Vapp ağırlıktan kabaca hesaplanır | MCDU'dan okunmuyor |
| Stabil yaklaşma | 1000 ft'ten 100 ft'e: takım ve flap FULL, hız −6/+12 kt, alçalma ≤1100 ft/dk, yatış ≤7°, burun −2,5…+10°, orta hattan ≤0,1 NM; 4 sn'den uzun bozulursa pas geçme | Belgede hız −5/+10, alçalma 1000 |
| Flare | Yaklaşık 35 ft'te; yumuşak geri kol, ileri itmek yok, 20 ft'te gaz rölanti, burun en çok 7,5° | Belgede yaklaşık 30 ft |
| Yerde | Burun yumuşakça indirilir, sonra fren | Ters itki, yer spoileri ve auto brake **kullanılmıyor** |

## Programın yapmadıkları
- MCDU, FMGS, otopilot, ILS ve FLEX hesabı yok. Seyrüsefer enlem/boylam noktalarıyla yapılır.
- Işık, flap ayarı, transponder, after landing, parking ve securing işlemleri ayrı komutlarla yapılır.
- Spoiler kolu değişkeni (`L:A_FC_SPEEDBRAKE`) doğrulanmadı.

## Kullanım
```
FenixA320AIPilot check
FenixA320AIPilot fly <eşikEnlem> <eşikBoylam> <pistYönü> <rakımFt> <seyirFt> <taraf ±1> [kalkışPisti: enlem boylam yön]
```
Bırakması için `docs\simtest\kayitlar\birak` dosyasını oluştur. Kayıtlar `fenix_ai_*.csv`.

## Durum
| Konu | Sonuç |
|---|---|
| Yerde yan kol ve dümen tepkisi | Canlı sınandı (eski sürümle) |
| İlk kalkış (eski sürüm, `SimAirbus` adıyla) | **Başarısız:** yetersiz gaz, uçak pist sonundan çıktı. Ayrıntı: `3_FENIX_A320.md` |
| Bu sürüm | Derlendi; **canlı simde hiç denenmedi** (gaz, iptal koşulları, tırmanış, yaklaşma, iniş) |

Gazın %60 civarında kalmasının olası nedeni, kolun kalkış kademesinin altında kalmasıdır (FCTM, bazı uçaklarda
yaklaşık %60–74 N1 aralığında motorun dengede tutulmadığını anlatır). Fenix'te bu **doğrulanmadı.**
