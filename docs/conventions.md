# Kod ve veri kuralları

## Language

- Görüşme dili Türkçedir (`chat=tr`). Proje belgeleri, spec ve plan metinleri, ADR'ler ve inceleme raporları Türkçedir (`docs=tr`).
- ANEW çekirdeği, şablon başlıkları ve protokol alanları İngilizce kalır. Buna `Status:` değerleri, `Approved by / on:`, `Source:` ve devir satırındaki `Next:` dahildir.
- Kod tanımlayıcıları İngilizce alan sözlüğünü izler. Dal adları ve Conventional Commits mesajları İngilizcedir.
- Ajanın devir açıklamaları Türkçe yazılır. Komut adları, dosya yolları ve protokol alanları olduğu gibi kullanılır.

## Mockup and spec references

- Her özellik spec'i [Şirket Karnesi Alan Tanım Dokümanı v1.0](https://github.com/ahmettbalki/company-scorecard-project/blob/2968e3758e6dd486b982c0816a62f5b157824d15/sirket-karnesi-domain-brief.pdf) içindeki ilgili ekranı ve sayfayı referans gösterir. Briefte ayrı bir örneği olmayan özellikler, en yakın ekranın görsel dilini ve bilgi sırasını izler.
- Spec onayına ilgili ekranı, akışı ve kullanıcıya görünen durumları gösteren, spec numarasıyla ilişkilendirilmiş bir mockup eşlik eder. Doğrudan ekranı olmayan özelliklerde mockup, değişikliğin etkilediği mevcut kullanıcı akışını gösterir.
- Mockup kaynağı `specs/mockups/<NNNN>-<name>.html` yolunda tutulur. Spec, brief referansı ve mockup bağlantısını User experience bölümünde, mini-spec ise Design alanında taşır. Bağlı mockup Codex'te etkileşimli önizleme olarak gösterilir.
- Onaylanan mockup ilgili spec'in tasarım referansıdır. Görsel doğrulama bu sürüm ve spec'te listelenen durumlarla yapılır. Daha sonra onaylanacak tasarım değişiklikleri ilgili yeni spec'e ve mockup'a bağlanır.

## Language & framework versions

| Bileşen | Sürüm serisi |
|---|---|
| Sunucu | .NET 10 LTS SDK, ASP.NET Core 10, C# 14 |
| Önyüz | React 19.3, TypeScript 6.0, Vite 8.4 |
| Önyüz araçları | Node.js 24 LTS, npm 11 |
| Veritabanı | PostgreSQL 18 |

İlk uçtan uca iş, SDK ve paket sürümlerini proje yapılandırması ve kilit dosyalarında belirler. Geliştirme ve CI aynı onaylı serileri kullanır.

## Naming

- Kod ve API terimleri [İngilizce alan sözlüğünü](domain.md#ubiquitous-language) izler.
- C# türleri, metotları ve açık özellikleri `PascalCase`, yerel değişken ve parametreleri `camelCase` kullanır.
- TypeScript değişken ve işlevleri `camelCase` kullanır. React bileşenleri ve tür adları `PascalCase` kullanır.
- PostgreSQL tablo ve sütun adları `snake_case` kullanır.

## Error handling

Beklenen API hataları uygun HTTP durumuyla, `ProblemDetails` gövdesi ve sabit bir hata koduyla döner. Arayüz hata kodunu Türkçe kullanıcı mesajına çevirir. Girdi doğrulaması alan hatasını, Excel doğrulaması satır hatasını gösterir. Beklenmeyen hatalarda kullanıcının göreceği mesaj ile izin verilen tanılama alanları [güvenlik kurallarını](security.md#input--output) izler.

## Data rules

- Para C#'ta `decimal`, PostgreSQL'de `numeric(19,4)`, API'de ondalık metindir. Tutarlar kurumun para biriminin alt birimine göre doğrulanır.
- Eşit taksitte tutar önce en küçük para birimlerine bölünür. Bölüm her takside verilir, kalan birimler ilk taksitlere sırayla birer birer eklenir. Böylece dağıtımın toplamı sözleşme tutarına eşit kalır.
- Tahsilat ve gider tarihleri takvim tarihidir. API bu tarihleri `YYYY-MM-DD`, dönemleri `YYYY-MM` biçiminde taşır. Olay zamanları UTC tutulur; vade ve dönem sınırı kurumun saat dilimine göre hesaplanır.
- Yönetim ekranları kurum para birimini ve Türkçe sayı biçimini kullanır. Varsayılan giriş görünümü bin ayracı kullanır ve kuruşu isteğe bağlı gösterir. Gösterim hassasiyeti saklanan tutarı değiştirmez.

## Known traps

- JavaScript `Number` parasal hassasiyeti kaybedebilir. Tutar API'de metin olarak taşınır ve hesap sunucuda yapılır. Kaynak: bootstrap.
- UTC zamanı doğrudan aya yuvarlamak yerel gün sınırında yanlış dönem üretir. İş dönemi kurum saat dilimine bağlıdır. Kaynak: bootstrap.
- Eşzamanlı kazanma işlemleri yinelenen iş ve kimlik üretebilir. Kurum kapsamındaki teklif numarası ve teklif–iş benzersizliği veritabanında korunur. Kaynak: bootstrap.
- Ana kaydı kuruma göre filtrelemek ilişkili satırları korumaya yetmez. Sorgular ve veri ilişkileri birlikte kurum sınırını uygular. Kaynak: bootstrap.
- Excel yerel biçimleri aynı metni farklı tutar veya tarih olarak yorumlayabilir. Kabul edilen biçimler yazılır ve belirsiz satırlar raporlanır. Kaynak: bootstrap.

## Enforced by tooling

İlk uçtan uca iş derleyici, tür denetimi, lint ve test adımlarını [kontrol planında](../scripts/check.conf) etkinleştirir. Üretim kodu ve bu denetimler henüz oluşturulmayı bekliyor.
