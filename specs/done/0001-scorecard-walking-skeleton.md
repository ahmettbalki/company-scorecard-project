# Spec 0001 — İlk karne dilimi

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0001-plan.md`
- Self-critique: done

## Intent

Pilot ekip, örnek bir kurumun karnesini açtığında aylık gelir hedefini, gerçekleşen tahsilatı ve hedefe ulaşma oranını tek bakışta görmek istiyor. Başarı, örnek tahsilatın ödeme tarihine göre doğru aya, ayrıca veri girişi gerekmeden yansımasıdır. İlk teslim, geliştirme ve CI ortamlarında sentetik verilerle çalışan salt okunur bir karne kartıdır. Canlı kullanım ve veri giriş işlemleri sonraki işlere aittir.

## Requirements

1. Karne, tek örnek kurumun raporlanan ayını, aylık gelir hedefini, tahsil edilen geliri ve hedefe ulaşma oranını gösterir.
2. Gerçekleşen gelir, raporlanan aya ait ödeme tarihleriyle belirlenir. Gelir planındaki bekleyen tutar gerçekleşmeye katılmaz.
3. Bir ayın pozitif hedefi varsa gerçekleşme oranı tahsil edilen gelir / hedef × 100 olarak hesaplanır.
4. Karne, veri beklenirken, sonuç geldiğinde ve veri alınamadığında ayırt edilebilir durumlar gösterir. Kullanıcı başarısız bir yüklemeyi yeniden deneyebilir.

## User experience

- **Akış.** Kullanıcı karneyi açar. Kart, örnek kurumun sabit Aralık 2026 dönemini, 100.000 TL hedefini, 25.000 TL gerçekleşmesini ve %25 ilerlemesini gösterir. Örnek dönem çalıştırma tarihinden bağımsızdır.
- **Durumlar.** Yükleniyor, tutarlar hazır, tahsilat yok, hedef eksik veya sıfır ve veri alınamadı durumları sınanır. Başarısız yüklemede kullanıcıya anlaşılır bir mesaj ve `Tekrar dene` işlemi gösterilir.
  Hedef eksik veya sıfırsa tahsilat görünür kalır. Yüzde ve ilerleme çubuğu görünmez. Hedef eksikse `Hedef tanımlanmamış`, kayıtlı hedef sıfırsa hedef alanında 0 TL gösterilir.
- **Brief reference.** [Şirket Karnesi Alan Tanım Dokümanı v1.0](https://github.com/ahmettbalki/company-scorecard-project/blob/2968e3758e6dd486b982c0816a62f5b157824d15/sirket-karnesi-domain-brief.pdf), s. 3, Ekran 1. İlk hedef–gerçekleşme kartının bilgi sırası ve ilerleme göstergesi referanstır. Bu dilim, kartı aylık dönem için kullanır.
- **Mockup.** [İlk karne dilimi](../mockups/0001-scorecard.html). Karne kartının veri hazır, yükleniyor, tahsilat yok, hedef eksik, hedef sıfır, ondalıklı oran, hedef aşıldı ve hata durumlarını masaüstü ve telefon genişliğinde gösterir. Önizleme seçimleri mockup'a aittir.
- **Erişilebilirlik.** Tutarlar ve yüzde metin olarak okunabilir. Durum bilgisi renkle birlikte metinle verilir. `Tekrar dene` klavyeyle erişilebilir ve etkinleştirilebilir. Kart 360 piksel genişlikte yatay kaydırma gerektirmeden okunabilir.

## Constraints & out of scope

- Sensitive area: Finansal kayıtlar ve hesaplamalar
- Kaynak veriler PostgreSQL'de tutulur ve karne doğrulanabilir biçimde ASP.NET Core API'den React arayüzüne ulaşır. Proje yığını [mimari](../../docs/architecture.md) ve [sürüm kurallarını](../../docs/conventions.md) izler.
- Bu ilk dilim, yorum satırlarındaki kontrol adımlarından kapsamına girenleri etkinleştirir. PLAN onayında doktorun profil sonuçları, BUILD aşamasında hızlı ve tam profil için süreç kalıntısı kanıtı gösterilir.
- Kullanım alanı yerel geliştirme ve izole CI ortamıdır. Gerçek kurum ve kişisel veri girişleri, dışarıdan erişim ve üretim kullanımı kapsam dışıdır.
- Teklif ve iş akışları, hedef/tahsilat girişi ve düzenleme, oturum açma ve rol yönetimi, diğer karne kartları, grafikler, dışa aktarma ve performansın pilot hacminde ölçümü sonraki kapsama aittir.
- Para ve tarih kuralları [kod ve veri kurallarına](../../docs/conventions.md#data-rules), gelir hesabı [BR-7, BR-10 ve BR-11'e](../../docs/domain.md#business-rules) dayanır.
  Görünen yüzde en fazla bir ondalık basamak kullanır ve tam yarım değer yukarı yuvarlanır. %7,55 ekranda %7,6 olur. Hedef aşılırsa metin gerçek oranı gösterir ve ilerleme çubuğu dolu görünür. Tutar hesaplarının hassasiyeti bu gösterimden bağımsız korunur.

## Acceptance criteria

- [x] AC-1 — Örnek hedef 100.000 TL ve aynı döneme ait kayıtlı tahsilat 25.000 TL iken karne Aralık 2026, 100.000 TL hedef, 25.000 TL gerçekleşme ve %25 ilerleme gösterir. Gerçekleşme kaynak kayıttan ekrana aktarılmıştır.
- [x] AC-2 — Bir gelir planı Kasım 2026'ya aitken ödeme 1 Aralık 2026 tarihinde alınmışsa Aralık gerçekleşmesine eklenir. 30 Kasım tarihli başka bir tahsilat Aralık gerçekleşmesine eklenmez.
- [x] AC-3 — Aralık hedefi pozitif ve yalnızca tahsil edilmemiş plan satırı varken kart gerçekleşmeyi 0 TL, oranı %0 gösterir.
- [x] AC-4 — Hedef kaydı eksik veya hedef sıfırsa karne gerçekleşen tahsilatı göstermeye devam eder. Eksik hedefte `Hedef tanımlanmamış`, sıfır hedefte 0 TL gösterir. Her iki durumda da ilerleme yüzdesi ve çubuğu görünmez.
- [x] AC-5 — Pozitif hedefle hesaplanan %7,55 ekranda %7,6 görünür. %100'ü aşan bir sonuçta yüzde metni gerçek oranı, ilerleme çubuğu dolu durumu gösterir.
- [x] AC-6 — Karne verisi beklenirken kart yükleme durumunu metinle gösterir. Bu aşamada geçici 0 TL veya %0 görünmez.
- [x] AC-7 — Karne verisi alınamazsa kart anlaşılır hata mesajı verir. Klavyeyle kullanılabilen `Tekrar dene` işlemi, kaynak yeniden erişilir olduğunda kartı güncel sonuçla doldurur.
- [x] AC-8 — Karne kartı 360 piksel genişlikte yatay kaydırma gerektirmeden okunur ve hedef, gerçekleşme, ilerleme ve durum bilgisi erişilebilir metinle anlaşılır.
- [x] AC-9 — Yerel geliştirme ve izole CI ortamları dışında örnek karne ve sentetik verileri erişime açılmaz.

## Definition of Done

- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)

| Metric | Value |
|---|---|
| Spec revisions | 0 (onaydan sonra) |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 7 / 0 / 0 |
| Regressions introduced | 1 (Dash süreç grubu sinyali) |
| Bugs escaped to production | 0 |
