# Spec 0002 — Pilot kurum girişi ve karne erişimi

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0002-plan.md`
- Self-critique: done

## Intent

Pilot kullanıcıları e-posta ve parolalarıyla giriş yapıp görevlerine uygun kurum ekranına ulaşabilmelidir. Sahip, finans ve görüntüleyici rollerinin ilk kullanım amacı kurumun aylık gelir karnesini okumaktır. Pilot sorumlusu kurumları ve hesapları önceden hazırlar. Başarı, yetkili kullanıcının kendi kurumunun güncel karnesini görmesi ve kurum ya da rol yetkisi bulunmadığında finansal bilgiye erişememesidir.

## Requirements

1. Pilot sorumlusu önceden tanımlanmış bir kuruma sahip, satış, finans veya görüntüleyici rolünde pilot hesabı hazırlayabilir ve üyeliğini iptal edebilir. Her pilot hesabı bu dilimde bir kuruma ve bir role bağlıdır.
2. Pilot kullanıcı e-posta ve parolayla giriş yapabilir ve oturumunu kapatabilir. Üyeliği kaldırılan kullanıcının mevcut oturumu kurum erişimi sağlamaz.
3. Sahip, finans ve görüntüleyici kendi kurumunun karne kartını okuyabilir. Satış rolü oturum açabilir ve karne için erişim yok durumunu görür. Görüntüleyici salt okunur erişime sahiptir.
4. Karne açıldığında kurumun saat dilimine göre içinde bulunulan takvim ayı gösterilir. Sabit demo ayı yalnızca 0001 akışında kullanılır.
5. İlk erişim ve gerektiğinde parola sıfırlama doğrulanmış bir kanal üzerinden pilot sorumlusu tarafından yürütülür. Kullanıcı kendi parolasını belirler.

## User experience

- **Akış.** Kullanıcı karneye gider ve oturumu yoksa giriş ekranını görür. E-posta ve parola alanlarını doldurup `Giriş yap` düğmesini seçer. Başarılı girişten sonra yetkili kullanıcı kurum adıyla birlikte aylık karneyi, satış rolündeki kullanıcı erişim yok ekranını görür. Her iki sonuçta da `Çıkış yap` kullanılabilir.
- **Durumlar.** Form başlangıçta boştur. Boş alanlar ve hatalı e-posta biçimi ilgili alanda gösterilir. Gönderim sırasında `Giriş yapılıyor…` görünür ve yeniden gönderim engellenir. Geçersiz kimlik bilgilerinde ortak hata mesajı, hizmet aksamasında tekrar denemeye olanak veren bir mesaj gösterilir. Oturumu sona eren veya üyeliği iptal edilen kullanıcıya tekrar giriş ekranı gösterilir. Yetkili karnenin yükleniyor, hazır, hedef veya tahsilat eksikliği ve yeniden deneme durumları 0001 davranışını izler.
- **Brief reference.** [Şirket Karnesi Alan Tanım Dokümanı v1.0](https://github.com/ahmettbalki/company-scorecard-project/blob/2968e3758e6dd486b982c0816a62f5b157824d15/sirket-karnesi-domain-brief.pdf), s. 3, Ekran 1 ve s. 5, §7. Giriş ekranı için karne ekranının ürün başlığı ve görsel dili kullanılır.
- **Mockup.** [Pilot girişi ve karne erişimi](../mockups/0002-pilot-organization-access.html).
- **Erişilebilirlik.** Giriş, form hatalarını düzeltme ve çıkış klavyeyle tamamlanabilir. Alanlar görünür etiketlidir. Hata ve bekleme bilgisi metin olarak bildirilir. Ekranlar 360 piksel genişlikte yatay kaydırma gerektirmez.

## Constraints & out of scope

- Sensitive area: Kurum izolasyonu, kimlik ve yetkilendirme
- [Güvenlik kuralları](../../docs/security.md#authn--authz) uygulanır. Her kurum isteğinde güncel üyelik ve işlem yetkisi denetlenir. Kurum verisi, uygulama ve veritabanı sınırlarında ayrılır.
- 0001'in aylık hesap kuralları ve yerel demo erişim sınırı [ilk karne spec'ine](0001-scorecard-walking-skeleton.md) tabidir. Pilot karne kendi kurumunun kayıtlarını kullanır.
- Google ve Microsoft ile giriş sonraki bir V1 dilimine aittir. Kullanıcının kendi hesabını veya kurumunu açması, kurum değiştirme, üye yönetim ekranı, teklif ve finans kayıtlarının giriş ekranları bu dilimin kapsamı dışındadır.

## Acceptance criteria

- [x] AC-1 — Pilot sorumlusu iki farklı kurum için hesap hazırlayabilir. Her hesabın bir kurumu ve izin verilen dört rolden biri vardır. Kimliği doğrulanmamış kişi pilot karne verisini alamaz ve giriş ekranına ulaşır.
- [x] AC-2 — Boş alan veya hatalı e-posta biçimi ilgili alanda bildirilir. Geçerli biçimde gönderilen form, yanıt beklerken `Giriş yapılıyor…` durumunu gösterir ve ikinci bir gönderimi önler.
- [x] AC-3 — Yanlış parola ve bilinmeyen e-posta aynı giriş hatasını gösterir ve oturum açmaz. Giriş hizmeti geçici olarak kullanılamadığında hata gösterilir ve kullanıcı yeniden deneyebilir.
- [x] AC-4 — Sahip, finans ve görüntüleyici geçerli hesapla giriş yaptığında kendi kurumunun karne kartını görür. Görüntüleyicinin yazma işlemi yapma yetkisi yoktur. Satış rolü giriş yaptıktan sonra karne yerine erişim yok ekranını görür.
- [x] AC-5 — İki kurumun aynı dönemde farklı karne kayıtları varken, her yetkili hesap yalnızca bağlı olduğu kurumun kayıtlarını okur. Başka bir kurum seçmeye çalışan bir istek o kurumun verisini döndürmez. Kurum bağlamı olmayan veritabanı işlemi kurum verisini okuyamaz.
- [x] AC-6 — Çıkıştan veya oturum süresinin dolmasından sonra karneye dönmek giriş gerektirir. Üyelik iptal edilirse önceden açılmış oturumla yapılan sonraki kurum isteği reddedilir ve önceki karne değerleri ekrandan kaldırılır.
- [x] AC-7 — Kurumun geçerli dönemi önceki veya sonraki UTC ayına denk gelen bir sınır gününde kart, kurum saatine göre seçilen ayı ve o ayın kaynak verisini gösterir. Karne geçici olarak alınamazsa kullanıcı yeniden deneyebilir. Boş hedef ve tahsilat durumları 0001 kurallarına göre gösterilir.
- [x] AC-8 — Pilot girişi ve çıkışı klavyeyle tamamlanabilir. Alanların ve hata mesajlarının erişilebilir adları vardır. Giriş, erişim yok ve karne ekranları 360 pikselde yatay kaydırma gerektirmez.
- [x] AC-9 — Pilot erişimi, 0001'in yerel ve izole CI demo akışını kullanıma açmaz. Pilot hesabı kendi kurumunda kayıt bulunmadığında demo tutarlarını görmez.
- [x] AC-10 — Pilot sorumlusunun yürüttüğü ilk erişim ve parola sıfırlama adımlarında kullanıcı kendi parolasını belirleyip giriş yapabilir. Sıfırlamadan sonra eski parola ile oturum açılamaz.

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
| Fix rounds | 3 |
| Review findings: real / noise / defer / investigate | 8 / 0 / 0 / 0 (VERIFY: 1 ek gerçek bulgu) |
| Bugs escaped to production | Ölçülmedi (ilk pilot sürümü) |
