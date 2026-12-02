# AI asistanları ve katkıcılar için kurallar

Bu dosya Codex, Claude, Gemini/Antigravity ve diğer tüm yapay zeka asistanları için bağlayıcıdır.
(`CLAUDE.md` ve `GEMINI.md` bu dosyaya yönlendirir.)

## 1. README her zaman güncel kalır (zorunlu)

Depoya **her yükleme (commit/push) öncesi** `README.md` kontrol edilir ve gerekiyorsa güncellenir:

- **Sürüm rozeti ve metinler:** sürüm değiştiyse rozet, "Hızlı başlangıç" ve arşiv adları güncellenir.
- **Özellikler tablosu:** eklenen, değişen veya kaldırılan özellik yansıtılır.
- **Desteklenen uçaklar tablosu:** yeni profil veya checklist eklendiyse yazılır.
- **Test sayısı, mimari ve klasör yapısı:** değiştiyse düzeltilir.
- **Yol haritası:** biten maddeler `[x]` yapılır, yeni planlar eklenir.
- **Görseller:** arayüz belirgin değiştiyse `docs/images/` altındaki ekran görüntüleri yenilenir.
  Görsel ekleme kuralları: PNG, en çok ~1100 px genişlik, anlamlı dosya adı, README'de `alt` metni ve alt yazı.
  Ekran görüntüsünde **kişisel bilgi** (kullanıcı adı, yerel yol, SimBrief ID, e-posta) olmamalıdır.
- README'nin **en üstü iki dillidir**: önce sade İngilizce (# 🇬🇧 English: nedir, ne gerekir, kurulum), sonra Türkçe (# 🇹🇷 Türkçe). Hiçbir şey bilmeyen biri ilk ekranda ne olduğunu ve nasıl kurulacağını anlamalıdır. İki bölüm birbirine denk tutulur, biri değişince diğeri de güncellenir. Ayrıntılı bölümler Türkçe kalır.
- README **modern, detaylı** kalır: ortalanmış başlık, rozetler, tablolar, mermaid şeması,
  `> [!NOTE]` / `> [!IMPORTANT]` uyarı blokları ve emoji başlıklarıyla. Bu düzeni bozma, genişlet.
- Uzun sürüm notları README'ye yazılmaz: `docs/CODEX_ILERLEME.md` ve `docs/UYUMLULUK.md` içine yazılır,
  README yalnız bunlara bağlantı verir.

## 2. Belgeler

- Her sürümde `docs/CODEX_ILERLEME.md` ve `docs/UYUMLULUK.md` güncellenir (ne yapıldı, hangi testler geçti, neler **sınanmadı**).
- Kanıtlanmamış bir şeyi "doğrulandı" diye yazma. Sınanmayanı açıkça belirt.

## 3. Git kuralları

- Küçük, anlamlı commit'ler at. Mesaj Türkçe veya İngilizce olabilir, ama ne ve neden değiştiğini söylesin.
- Şunları **commit etme** (`.gitignore` kapsar): `bin/`, `obj/`, `.build/`, `dist/`, `release/`, `models/`,
  `docs/yedek/`, `docs/kanit/`, `docs/gonderim/`, `*.rar`, `*.zip`, `docs/kaynak/`.
- Programa ait PDF'ler (`docs/CheckerenList_Kilavuz.pdf` vb.) depoda tutulur. **Üçüncü taraf kaynak PDF'leri** depoya girmez, `docs/kaynak/` altında yerel kalır.
- Parola, token, API anahtarı, kişisel yol ve kimlik bilgisi commit edilmez.
- Büyük ikili dosya (yeni model, video) eklemeden önce kullanıcıya sor.

## 4. Kod kuralları

- Uygulama simülatöre **hiçbir şey yazmaz** (SimConnect olayı, DataRef yazımı yok). Bu kural değişmez.
- Doğrulanmamış (`untested`) sinyal eşlemesi maddeyi kendiliğinden kapatmaz.
- Yeni uçak = yeni `profiles/*.json`. Çekirdek koda uçağa özel `if` ekleme.
- Değişiklikten sonra testleri çalıştır: `dotnet run --project tests\CheckerenList.Tests`.
  Derleme veya test çalıştıramadıysan bunu raporda açıkça yaz.
- .NET SDK `global.json` ile sabitlidir (10.0.x).

## 5. Dil

- Kullanıcıya yanıtlar, belgeler ve README'nin ayrıntılı kısmı **Türkçe**, giriş kısmı İngilizce + Türkçe yazılır. Kod tanımlayıcıları ve standart teknik terimler olduğu gibi kalır.
