# Mimari

## System overview

Şirket Karnesi, KOBİ'lerin teklif, iş, planlanan gelir, tahsilat, gider ve gelir hedeflerini birlikte izlediği çok kiracılı bir SaaS uygulamasıdır. V1 modüler monolit olarak dağıtılır. React önyüzü ASP.NET Core API ile iletişim kurar ve sunucu tek PostgreSQL veritabanı kullanır. Bu düzen, tekliften işe dönüşümü tek veritabanı işleminde yürütmeyi ve pilotun işletimini sade tutmayı sağlar. Sürüm serileri [kod ve veri kurallarında](conventions.md) kayıtlıdır.

Karne, kurum başına en çok 10 kullanıcı ve yılda 2.000 teklif olan v1 yükü altında 2 saniyenin altında açılmalıdır. Karne telefon ekranına uyarlanır, veri giriş ekranları masaüstü kullanımını hedefler.

## Modules / components and ownership

| Modül | Sorumluluk | Sahip olduğu veri |
|---|---|---|
| Kurum ve Erişim | Kimlik ve kurum bağlamı | Kurum ayarları, üyelikler, roller |
| Müşteri ve Teklif | Müşteri kartı ve teklif yaşam döngüsü | Müşteriler, teklifler, teklif revizyonları |
| İş ve Gelir | Sözleşme, planlama ve tahsilat | İşler, gelir planı satırları, tahsilatlar |
| Gider | Gider ve tekrar yönetimi | Giderler, kategoriler, tekrar kuralları |
| Hedef | Dönemsel gelir hedefleri | Aylık hedefler, çeyrek hedefleri, hedef değişikliği geçmişi |
| Karne | Karne ve haftalık özet hesapları | Kaynak modüllerin okuma arayüzlerinden üretilen hesaplanmış görünüm |

## Communication rules

- Önyüz uygulama işlevlerine HTTP API üzerinden ulaşır. API her istekte kurum bağlamı ve gereken işlem yetkisini doğrular.
- Modüller yalnızca yayımlanmış komut ve okuma arayüzleriyle iletişim kurar. Bir modül kendi verisine yazma yetkisine sahiptir.
- Teklif kazanıldığında uygulama katmanı teklifin kapanmasını ve işin açılmasını modül arayüzleri üzerinden tek veritabanı işleminde yürütür. Oluşturulan gelir planı ve kaynak teklif ilişkisi tutarlı kalır.
- Karne, ilgili modüllerin okuma arayüzlerinden hedef, tahsilat, teklif ve gider verilerini alır. Aylık toplamları ve projeksiyonu bu kaynaklardan hesaplar.
- Excel içe aktarımı doğrulama ve önizlemeden sonra ilgili modülün yazma arayüzünü çağırır. Haftalık e-posta özeti karne okuma arayüzünü kullanır.

## Forbidden dependencies

- Modüller arası iç tür, veri erişim sınıfı ve tablo bağımlılığı yasaktır. Mimari test veya bağımlılık incelemesi bu sınırı denetler.
- Önyüzün veritabanına doğrudan erişimi yasaktır. Yetkilendirme ve finansal hesaplar sunucuya aittir.
- Karne modülü kaynak modüllerin kayıtlarını değiştiremez. Hesaplanan karne toplamları ayrı bir kalıcı iş verisi olarak tutulamaz.
- Üçüncü taraf paket seçimi [güvenlik kurallarındaki](security.md#dependencies) bağımlılık politikasına tabidir.

## Sürüm kapsamı

V1, beş ekran ve Excel içe aktarımıyla yönetim karnesini teslim eder. CRM işlevleri, teklif aktiviteleri, fatura ve resmi defter ayrı ürün alanlarıdır. Yol haritasında v2 muhasebe entegrasyonu, teklif PDF şablonları, bildirimler, kurumsal SSO ve dış API'yi, v3 senaryo çalışmaları, çoklu para birimi ve sektör şablonlarını ele alır.
