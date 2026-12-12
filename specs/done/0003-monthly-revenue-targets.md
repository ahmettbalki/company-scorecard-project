# Spec 0003 — Aylık gelir hedefleri

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0003-plan.md`
- Self-critique: done

## Intent

Kurum sahibi, her ay için tahsilat hedefini geçen yılın aynı ayındaki gerçekleşmeyi görerek belirler. Geçmiş bir hedef düzeltilirse önceki değer, yeni değer, değişikliği yapan kişi ve zaman görünür kalır. Kaydedilen hedef, kurumun aylık karnesindeki ilerleme hesabına girer.

## Requirements

1. Kurum sahibi geçmiş, geçerli ve gelecek takvim ayları için kurumunun tek aylık tahsilat hedefini oluşturabilir veya düzenleyebilir. Açılışta kurum saatine göre geçerli ay seçilir.
2. Seçili ayın kaydedilmiş hedefi ve önceki yılın aynı ayındaki tahsilat toplamı birlikte gösterilir. Toplam, aynı kurumun tahsilatlarının ödeme tarihlerine göre hesaplanır. Karşılaştırma verisi yoksa `Tahsilat kaydı yok` yazılır. Kayıtsız hedef `Hedef tanımlanmamış`, kaydedilmiş sıfır hedef `0 TL` olarak gösterilir.
3. Hedef, kurum para biriminde KDV hariç bir tutardır. Sıfır ve kurumun para birimi hassasiyetine uyan pozitif tutarlar geçerlidir. Tam kısım en çok 15 hane içerir. Hatalı tutar yuvarlanmadan reddedilir.
4. İlk kayıt ve tutarı değiştiren her başarılı düzenleme, seçili ayın salt eklemeli tarihçesine önceki değer, yeni değer, aktör ve zamanla eklenir. İlk kaydın önceki değeri `Tanımlanmamış` görünür. Hedef ve tarihçe birlikte kaydedilir. Aynı tutarı yeniden göndermek ikinci bir değişiklik kaydı oluşturmaz.
5. Form açıldıktan sonra başka bir oturum hedefi değiştirirse eski formdan gelen kayıt reddedilir ve güncel hedef korunur. Kullanıcı güncel hedefi yeniden yükleyip düzenlemeye devam eder.
6. Karne, kendi raporlama ayı için son kaydedilen hedefi ve aynı ayın tahsil edilen gelirini kullanır. İlerleme ve eksik veya sıfır hedef gösterimi [ilk karne spec’indeki](../done/0001-scorecard-walking-skeleton.md) kurallara uyar.

## User experience

- **Akış.** Sahip, karne üst çubuğundan `Hedefler` ekranını açar. Ayı seçer, geçen yılın aynı ayındaki tahsilatı inceler, tutarı girip `Kaydet` seçeneğini kullanır. Seçili ayın değişiklik geçmişi formun altında en yeni kayıt üstte olacak şekilde görünür. `Karne` ile aylık karta döner.
- **Durumlar.** İlk yükleme ve ay değişiminde yükleniyor durumu gösterilir. Yükleme hatasında `Tekrar dene` kullanılabilir. Hedef, karşılaştırma veya geçmiş kaydı yoksa her alan kendi boş durumunu gösterir. Boş veya geçersiz tutar alanın yanında bildirilir. Kaydetme sürerken ikinci gönderim engellenir. Başarıda `Hedef kaydedildi`, kayıt hatasında tekrar denemeye olanak veren hata mesajı, çakışmada `Güncel hedefi yükle` gösterilir. Kayıt hatasında yazılan tutar formda kalır. Oturum kaybı giriş ekranına döndürür. Yetkisi olmayan kullanıcı doğrudan geldiğinde erişim mesajı görür.
- **Erişilebilirlik.** Dönem seçimi, tutar, kaydetme ve yeniden deneme klavyeyle kullanılabilir. Alanlar görünür etiketlere, geri bildirimler erişilebilir metne sahiptir. Karne telefon ekranında okunur. Hedef düzenleme masaüstü kullanımını hedefler.
- **Brief reference.** [Şirket Karnesi Alan Tanım Dokümanı v1.0](https://github.com/ahmettbalki/company-scorecard-project/blob/2968e3758e6dd486b982c0816a62f5b157824d15/sirket-karnesi-domain-brief.pdf), s. 3, Akış C ve Ekran 1. Hedefler ekranı için tarif edilen tablo ve form düzeni, mevcut karne başlığıyla birlikte kullanılır.
- **Mockup.** [Aylık hedef girişi, geçmiş ve karne](../mockups/0003-monthly-revenue-targets.html).

## Constraints & out of scope

- Sensitive area: Geçmiş kayıtlar ve olay günlüğü, kurum izolasyonu ve yetkilendirme, finansal kayıtlar ve karne hesapları
- [BR-10, BR-13 ve BR-14](../../docs/domain.md#business-rules) ve [pilot erişim kuralları](../done/0002-pilot-organization-access.md) uygulanır. Hedef ekranı, yazma ve hedef geçmişi kurum sahibinin kendi kurumuyla sınırlıdır. Finans ve görüntüleyici mevcut karne yetkisiyle hedefi kartta görür.
- Aylık hedef girişi ve düzeltmesi bu dilimdedir. Mali takvim üzerinden çeyrek ve yıl toplamları, elle girilen çeyrek hedefi, toplu giriş, hedef silme ve tahsilat girişi ayrı dilimlere aittir.

## Acceptance criteria

- [x] AC-1 — Sahip `Hedefler` ekranına karneden ulaşır. Kurumun yerel ayı UTC ayından farklıyken yerel ay seçilir. Ay değiştiğinde seçili aya ait hedef ve geçmiş yüklenir. Geciken önceki dönemin yanıtı ekrandaki ayı değiştirmez. Yükleme hatasından sonra `Tekrar dene` seçili dönemi yükler.
- [x] AC-2 — Bir kurumun Aralık 2025 tahsilatları 82.500 TL iken Aralık 2026 hedef formunda bu tutar gösterilir. Komşu ayların tahsilatları ve henüz tahsil edilmemiş plan satırları toplama girmez. Karşılaştırma, hedef veya geçmiş kaydı olmayan ayda ilgili boş durumlar gösterilir.
- [x] AC-3 — Sahip hedefi boş olan aya 100.000 TL kaydeder. Beklerken ikinci gönderim oluşmaz. Başarı mesajı görünür ve ekran yeniden açıldığında aynı ayın hedefi 100.000 TL, geçmişi tanımlanmamıştan 100.000 TL’ye tek kayıt gösterir.
- [x] AC-4 — Sahip geçmiş bir ayın hedefini 100.000 TL’den 90.000 TL’ye düzeltir ve başka bir ayı etkilemez. Geçmiş yeni kayıttan eskiye sıralanır. Önceki hedef, yeni hedef, aktör ve zaman görünür. Aynı tutarın tekrar kaydı yeni satır üretmez.
- [x] AC-5 — Boş, negatif, geçersiz biçimdeki, tutar sınırını veya para birimi hassasiyetini aşan değerler ve geçersiz takvim ayı kaydedilmez. TRY için 1.250,50 TL kaydedilir, 1.250,501 TL reddedilir ve 0 TL kayıtlı hedef olarak gösterilir.
- [x] AC-6 — Geçici kayıt hatasında hedef ile tarihçe son başarılı durumda kalır, girilen tutar korunur ve tekrar deneme tek başarılı değişiklik üretir. İki oturum aynı başlangıç değerini düzenlediğinde, ikinci kayıt çakışmayı gösterir ve ilk kaydı korur. Güncel değer yüklendikten sonra yeni düzenleme yapılabilir.
- [x] AC-7 — Finans, satış ve görüntüleyici hedef formunu açamaz, hedef geçmişini okuyamaz ve kayıt yapamaz. Yetkisi iptal edilen kullanıcının açık formdan gönderimi reddedilir ve önceki kurum değerleri ekrandan kaldırılır. Başka kurumun hedefi veya geçmişi istekle okunamaz ya da değiştirilemez.
- [x] AC-8 — Geçerli ayın tahsilatı 25.000 TL iken 100.000 TL hedef kaydı sonrası karne %25 gösterir. Hedef 50.000 TL olunca %50 gösterir. Hedef 0 TL olduğunda tahsilat görünür kalır ve ilerleme gösterilmez. Başka bir aya kaydedilen hedef, geçerli ay kartını değiştirmez.
- [x] AC-9 — Klavyeyle karneden hedef ekranına gidilebilir, dönem seçilir, tutar doğrulanır ve kaydedilir. Başarı ve hata metinleri ekran okuyucu tarafından algılanır. Masaüstünde form ve geçmiş okunur, karne 360 pikselde yatay taşmadan yeni hedefi gösterir.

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
| Review findings: real / noise / deferred | 6 / 0 / 0 |
| Regressions introduced | 1 (çakışan oturum denetimleri) |
| Bugs escaped to production | Ölçülmedi (pilot yayını öncesi) |
