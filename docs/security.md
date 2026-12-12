# Güvenlik

## Secrets

- Yerelde gizli değerler geliştirici ortamının gizli bilgi deposunda, dağıtımda ortamın gizli bilgi yöneticisinde saklanır. `.env` Git tarafından yok sayılır. Gereken değişken adları için `.env.example` yayımlanır.
- Gizli değerlerin depoya, spec'e, sohbete veya günlük çıktısına yazılması yasaktır. Üretim ve test kimlikleri ayrı tutulur.

## Input & output

- Sunucu tüm dış girdilerde tip, biçim, boyut ve alan kurallarını doğrular. SQL girdileri parametrelerle aktarılır. Kullanıcı girdisi çıktının bağlamına uygun kodlanır.
- Excel içe aktarımı izin verilen dosya biçimini, gerçek dosya içeriğini, dosya ve açılmış içerik boyutunu, satır sayısını ve kabul edilen alan biçimlerini denetler. Kullanıcı yazmadan önce önizlemeyi ve satır hatalarını görür.
- Beklenmeyen API hatasında kullanıcıya genel hata mesajı ve izleme kimliği döner. Tanılama günlükleri izin verilen alanlardan oluşur. Müşteri iletişim bilgileri, finansal ham girdiler, kimlik bilgileri ve oturum değerleri bu günlüklerin dışında tutulur. Yetkili düzeltmelerin olay günlüğü ayrı amaç ve erişim kurallarıyla korunur.
- Haftalık özet yalnızca güncel kurum yetkisi ve doğrulanmış e-posta adresi bulunan alıcılara gönderilir. Karne bağlantısı açıldığında oturum ve yetki yeniden doğrulanır.

## AuthN / AuthZ

- E-posta ve parola girişi ASP.NET Core Identity kullanır. Google ve Microsoft ile giriş, çerçevenin dış giriş sağlayıcılarıyla yürütülür.
- Tarayıcı oturumu HTTPS üzerinden `Secure` ve `HttpOnly` çerezle korunur. Veri değiştiren isteklerde CSRF koruması uygulanır.
- Sistem varsayılan olarak erişimi reddeder. API her istekte doğrulanmış kimliğin kurum üyeliği ve işlem yetkisini kontrol eder. Görüntüleyiciye yazma işlemi verilmez. Excel aktarımı, e-posta özeti ve diğer arka plan işlemleri de açık kurum bağlamında yürütülür.
- PostgreSQL satır düzeyi güvenlik politikaları kurum sınırını ayrıca uygular. Uygulama ve entegrasyon testleri tablo sahibi olmayan, RLS'yi atlama yetkisi bulunmayan sınırlı çalışma rolünü kullanır. Kurum bağlamı yoksa veri erişimi reddedilir. Şema geçişleri ayrı kimlikle yürütülür.

## Dependencies

Yeni paket plan değişikliğinde gerekçesiyle belirtilir. Bağımsız plan incelemesi bakım durumunu, lisansı, bilinen açıkları ve mevcut proje araçlarıyla uyumu değerlendirir. Paket ekleme, ilgili plan onayı ve hassas alan kurallarına tabidir. Üretim bağımlılıkları onaylı sürüm serileri ve kilit dosyalarıyla takip edilir.

## Review lens

Her bağımsız inceleme güvenlik etkisini değerlendirir. Kurumlar arası veri erişimi, izin verilmeyen rol işlemleri ve veri aktarım sınırları test kanıtına bağlanır. Hassas alanlar [alan belgesinde](domain.md#sensitive-areas) tanımlanır.
