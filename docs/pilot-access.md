# Pilot hesaplarını hazırlama

Pilot, yayımlanmış React dosyalarını aynı HTTPS kaynağından sunar. Örnek değişken adları [ortam şablonunda](../.env.example) bulunur. Bağlantı bilgilerini gizli bilgi deposundan ver. Pilot işlemi için HTTPS ve izin verilen host adını yapılandır. Anahtar dizinini pilot web ve operatör süreçleri arasında, bu süreçlere özel erişime sahip kalıcı ve disk üzerinde şifreli bir konumda paylaş.

## Veritabanı

1. Boş bir pilot PostgreSQL veritabanı oluştur. Şema sahibinden ayrı, tablo sahibi olmayan ve RLS atlama yetkisi olmayan `scorecard_reader`, `pilot_identity_web` ve `pilot_operator` giriş rollerini hazırla. Bunlara başka çalışma rollerine üyelik verme. Hizmet bağlantıları ayrı parolalar ve TLS kullansın.
2. Şema sahibi bağlantısıyla `src/CompanyScorecard.Api/Database/001-scorecard.sql` dosyasını bir defa uygula. Bu dosya karne tablolarını ve kurum kapsamlı okuma politikalarını oluşturur.
3. Aynı şema sahibi bağlantısını kullanarak `PilotIdentityContext` EF Core geçişini uygula. Geçiş aracı için derleme ve geçiş üretimi ayrı işlemlerdir. Uygulama geçişleri kendi çalışma rolüyle çalıştırmaz.

```sh
dotnet ef database update --project src/CompanyScorecard.Api --context PilotIdentityContext --connection "$PILOT_MIGRATION_CONNECTION"
```

`PILOT_MIGRATION_CONNECTION` değerini güvenilen geçiş ortamında gizli bilgi deposundan al. Komut satırı argümanlarının aynı makinedeki yetkili kullanıcılarca görülebildiği bir ortamda EF Core'un ürettiği SQL betiğini şema sahibi bağlantısıyla çalıştır.

Demo verisi ayrı yerel ve CI veritabanında tutulur. Pilot bağlantılarına demo verisi yüklenmez.

### Aylık hedefleri etkinleştirme

1. Yeni veya mevcut pilot veritabanında, tablo sahibi olmayan ve RLS atlama yetkisi bulunmayan `pilot_target_writer` giriş rolünü hazırla. Rolün parolası ve TLS bağlantısı diğer çalışma rollerinden ayrı olsun.
2. `001-scorecard.sql` uygulanmış veritabanında şema sahibi bağlantısıyla `src/CompanyScorecard.Api/Database/002-monthly-targets.sql` dosyasını bir defa uygula. Geçiş, mevcut hedefleri ilk revizyonla erişilebilir kılar. Tarihçe ilk gerçek düzenlemeyle başlar.
3. Pilot web sürecine rolün bağlantısını `ConnectionStrings__PilotTargets` olarak gizli bilgi deposundan ver. Bu bağlantıyla kurum sahibi hedefleri düzenler ve geçmişi görür. Bağlantı tanımlanana kadar 0002 pilot karnesi kullanılabilir.

Hedef yazıcısı, bağlı kurumunda hedef ve tarihçe işlemleri için sınırlı izne sahiptir. Olay kaydı, aktörün kullanıcı kimliği ve işlem anındaki e-posta adresiyle UTC zaman damgasını içerir. Aktör bilgisi hedef geçmişinden yetkili kurum sahibine gösterilir.

## Hesap hazırlama

Pilot sorumlusu önce alıcının kimliğini ve e-posta adresini mevcut kurumsal kanaldan doğrular. Operatör komutlarını ayrı `PilotOperator` bağlantısıyla çalıştır. Hesap hazırlamada kurum için dönen kimliği, sonra kullanıcıya ait e-postayı ve `Owner`, `Sales`, `Finance`, `Viewer` rollerinden birini kullan.

```sh
dotnet CompanyScorecard.Api.dll pilot-admin create-organization 'Atlas Atölye' TRY Europe/Istanbul
dotnet CompanyScorecard.Api.dll pilot-admin create-account "$PILOT_ORGANIZATION" "$PILOT_EMAIL" Owner
dotnet CompanyScorecard.Api.dll pilot-admin reset-password "$PILOT_EMAIL"
dotnet CompanyScorecard.Api.dll pilot-admin revoke "$PILOT_EMAIL"
```

İlk giriş ve sıfırlama bağlantısı operatör çıktısında bir defa görünür. Bağlantıyı doğrulanmış kanaldan yalnızca ilgili kullanıcıya ilet. Süresi 30 dakikadır. Kullanıcı yeni parolayı kendi tarayıcısında belirler. Tekrar bağlantı üretilmesi önceki bağlantıyı ve oturumları geçersiz kılar. Üyelik iptal edildiğinde sonraki karne isteği reddedilir. Operatör komutlarının hassas çıktısı merkezi günlüğe veya kabuk dökümüne alınmaz.
