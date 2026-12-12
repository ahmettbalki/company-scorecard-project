# Test ve doğrulama

## The contract

- Her kabul ölçütü en az bir teste bağlanır. Ölçüt ile test eşlemesi plan dosyasında tutulur.
- Testler gözlemlenebilir davranışı kanıtlar. HTTP durumunun yanında ilgili veri ve işlem sonucu da sınanır.
- Projenin doğrulama komutu `./scripts/check`'tir. Kabul kanıtı, ilgili commit'in tam profilinden gelir.

## Frameworks & layout

- C# birim testleri xUnit kullanır. API ve PostgreSQL entegrasyon testleri aynı çözümde xUnit, ASP.NET Core test sunucusu ve Testcontainers kullanır. Entegrasyon testleri `.Integration.` ad alanı ile seçilir. Hızlı ve tam profile ilişkin seçiciler birbirinin tersidir.
- React birim ve bileşen testleri Vitest ve React Testing Library kullanır. Bileşen testleri ekrandaki durumu ve kullanıcı davranışını sınar.
- Tarayıcı testlerinde Playwright tek Chromium çalışanıyla, görünür pencere açmadan çalışır. Test düzeneği izole PostgreSQL örneği ve derlenmiş uygulama süreçlerini bu koşu için başlatır, hazır olmalarını bekler ve başarı, hata veya zaman aşımında kapatır.
- İlk uçtan uca iş için planlanan komutlar [check.conf](../scripts/check.conf) dosyasındadır. Aynı iş çözüm ve paket dizinlerini, çalıştırıcı sürümlerini ve önkoşul komutlarını kesinleştirir.

## What must be tested

- Alan kuralları için taksit toplamı, kısmi tahsilat, gecikmiş bakiye, dönem sınırı ve hedef gerçekleşmesi birim testleri.
- Kurum izolasyonu, rol izinleri, mükerrer teklif sonuçlandırma, işlem bütünlüğü, olay geçmişi ve modüller arası sınırlar için uygun entegrasyon veya mimari testleri. Veri ve erişim testlerinde gerçek PostgreSQL ve sınırlı uygulama rolü kullanılır.
- Kullanıcı arayüzünde spec'in boş, yükleniyor, hata, başarı ve yetkisiz durumları için bileşen testleri.
- V1 tarayıcı bütçesi **tek akış ve bağımlılıklar hazırken en fazla iki dakika**. Akış teklifin kazanılması, gelir planının oluşması, tahsilat girilmesi ve karne güncellemesini birlikte doğrular. Alt katmanda kanıtlanabilen davranış o katmanda sınanır.

## Test layers

1. Ölçütü kanıtlayan en düşük maliyetli katmanı kullan. İş kuralını birimde, arayüz durumunu bileşende, sınırlar arası davranışı entegrasyonda sına.
2. E2E yalnızca alt katmanların birlikte kanıtlayamadığı kritik akış içindir. Mevcut bütçeye sığmayan bir test için önce alt katman değerlendirilir.
3. Yavaş entegrasyon ve e2e dahil her test `scripts/check`'in uygun profiline bağlıdır.
4. Arayüz kabul ölçütü için ilgili test ve spec'teki User experience tanımına göre ekran görüntüsü gerekir. Görsel onay SHIP aşamasında alınır.

## Protected-tests rule

Yeşil sonuç elde etmek için test atlamak, silmek veya doğrulamalarını zayıflatmak yasaktır. Kırmızı testte R-02 uygulanır. Büyüyebilen listelerde test, kendi ölçütünün gerektirdiği elemanları ve gerektiğinde sıralarını denetler. Bir özellik tam liste beklentisine ekleme gerektiriyorsa plan dosya listesi ve commit mesajı bu eklemeyi belirtir. İzin listesinde veya hassas alanda artık kabul edilecek bir değer, CHANGE mini-spec'i ve `Supersedes: <NNNN>/AC-x` kaydı gerektirir. Shipped spec değişmez.

## Characterization tests

Testi olmayan mevcut kod refaktör edilecekse veya davranış değiştirilecekse önce gözlenen davranış testle kayda alınır. CHANGE çalışması korunacak davranışı da kanıtlar.

## Evidence for UI criteria

1. VERIFY oturumu, spec'in User experience bölümündeki her ekran ve durum için Playwright ile ekran görüntüsü alır. CHANGE işlerinde önce ve sonra görüntüsü, korunacak davranışı da kapsar.
2. Uygulama deterministik test modunda çalışır. Görsel veri kontrollü test verisidir. Geçici komut dosyaları ve görseller depo ve check kapsamı dışında tutulur, SHIP sonrası temizlenir.
3. SHIP onayında kullanıcı durum → görsel eşlemesini inceler. Kanıt tablosuna `S-1…S-n agent-captured, judged by <name> at SHIP, <date>` kaydı yazılır. PR varsa görseller birleştirmeden önce PR'a eklenebilir.
4. Gerçek cihaz veya dış sistem gibi ajan oturumunun erişemediği durumlarda insan tarafından alınan görüntü kanıt tablosunda belirtilir.

## Evidence policy

- Kabul ölçütü kanıtı test adı ve tekrar çalıştırma komutuyla plan veya spec tablosuna kaydedilir.
- Çıktılar, raporlar ve log dosyaları Git'e eklenmez. CI çalıştırması veya doğrulama çıktısı referans olarak kullanılır.
- Bir defalık insan ölçümü ve dış sistem doğrulaması PR'a eklenir veya PR yoksa SHIP onayında gösterilir. Kanıt tablosu bu kaydı işaret eder.
- Temiz kopya doğrulaması depo dışında geçici dizinde yapılır. Komut ve sonuç kaydedilir, kopya temizlenir. Depo içinde `evidence/` veya `.evidence/` oluşturmak yasaktır.

## Resource hygiene

1. Bir check koşusu derleme sunucusu, test çalışanı, izleyici, tarayıcı, uygulama, kapsayıcı veya emülatör süreci bırakmaz. .NET adımları derleme sunucularını devre dışı bırakır. Vitest tek çalıştırma modunu kullanır. Playwright ve Testcontainers kaynakları aynı adım içinde kapatılır.
2. Derleme çıktıları (`bin`, `obj`, `dist)) ve kurulu bağımlılıklar araçların ürettiği dosyalardır. Testin yazdığı kayıt, geçici dosya, kuyruk ve nesneler her koşuda yeni durumdan başlar. Entegrasyon ve tarayıcı akışları için temiz veritabanı veya şema kullanılır. Yarım kesilen bir koşunun verisi sonraki koşuya devredilmez.
3. `scripts/check.conf` adımları değişince BUILD aşamasında `./scripts/residue` ve `./scripts/residue --fast` çalıştırılır. Karşılaştırma iki ardışık check koşusunda kalan süreçleri sahiplik zinciriyle inceler. İşletim sistemi veya başka oturum kaynakları kanıt dökümünde ayrı görünür. Bellek değeri raporlanır.
4. Temiz sonuç `Residue: clean (fast + full)` olarak kaydedilir. `RESIDUE FOUND` çıktısında süreci bırakan adım belirlenip düzeltilir. Yapılandırma henüz yalnızca yorum içeriyorsa sonuç `RESIDUE NOT MEASURED` olur.
5. Test çalıştırıcısı bayrakları değiştiğinde iki profilde seçilen test sayıları doğrulanır. Özellikle bir çalıştırma sıfır testle yeşile dönmemelidir.

## Two speeds, one contract

1. Hızlı profil, derleme, lint ve kısa birim/bileşen testlerini çalıştırır. Tam profil bunlara PostgreSQL entegrasyon ve e2e testlerini ekler. Yaklaşık bir dakikayı aşan adımlar tam profile alınır. Hızlı profil yavaşladığında önce lint, sonra biçim denetimi, ardından birim testi adımları değerlendirilir. Derleme en son çıkarılır.
2. `--fast` geliştirme döngüsü içindir. Segment çıkışları, PROVE, kurtarma adımları, doğrulama tablosu ve CI için `CHECK GREEN (full, …)` gerekir.
3. Adı `[fast]` içeren adımlar iki profilde çalışır. Test takımı bölünürse dosya listeleri yerine birbirini tamamlayan seçiciler kullanılır.
4. Süre raporu check çıktısının en az üç koşusundaki ortanca süreyi kullanır. Yorumdan ibaret greenfield yapılandırmasında çalışır adımlar için süre kanıtı henüz oluşmaz.
5. Test yazarken ilgili testi test aracının filtresiyle tek başına çalıştır. Push öncesi hızlı profil ile değişen modül ve yolculuğun ilgili tam profil testlerini çalıştır. Bunlar geliştirme kontrolleridir.
6. Tam yeşil sonuç bir commit için bir kez üretilir. Aynı HEAD'in inceleme ve onaylarında satır, SHA ve varsa CI bağlantısı kullanılır. Yeni commit yeni tam koşu gerektirir. Yalnızca `specs/` değişen ship commit'i, commit öncesi `doctor --strict` ve boş `git diff --name-only <green-sha> HEAD -- . ':!specs/'` ile önceki sonucu devralabilir. CI kullanılamadığında onaylanan yerel tam koşunun satırı ve SHA'sı kaydedilir.
7. Her gerekli araç, sürüm veya servis `requires <step>: <command>` ile belirtilir. Komut hızlı ve yan etkisizdir. Doktorun profil sonucu ilk uçtan uca işin PLAN onayında gösterilir. Karşılanmayan önkoşul için R-13 geçerlidir.

## Determinism

- Test modu sabit saat, saat dilimi, yerel ayar ve rastgelelik tohumu kullanır. .NET saat bağımlılığı kontrol edilebilir bir saatten beslenir. Playwright tarayıcı saatini ve bağlam ayarlarını sabitler.
- Playwright reduced motion ayarı ve uygulamanın test anahtarı birlikte animasyonları kapatır. Kimlik ve e-posta gibi üçüncü taraf servisler test karşılıklarıyla çalışır. Bu anahtarlar test ortamına özgüdür.
- Aralıklı başarısızlık R-03 ile düzeltilir. Düzeltme beş ardışık yeşil koşuyla kanıtlanır. Dış altyapı hatasında neden kaydedilir ve etkilenen işe yeniden koşu uygulanır.
