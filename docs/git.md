# Git kuralları

## Branching

- Özellik ve CHANGE işleri bir spec veya mini-spec kaydına dayanır. Özellik için `feature/<spec-no>-<short-name>`, refaktör için `refactor/<spec-no>-<short-name>` kullanılır. Refaktörün mini-spec alanı `Changed behavior: none` olur.
- Hata düzeltmesi `fix/<report-id>-<short-name>` dalına ve hata raporuna, olay müdahalesi `incident/<date>-<short-name>` dalına kaydedilir.
- Önemsiz değişiklik dalı `trivial/<short-name>`, bootstrap dalı `chore/bootstrap` olur. Varsayılan dal `main`, paylaşılan uzak depo `origin`'dir.

## Commits

- Conventional Commits ve plan referansı kullanılır. Örnek mesaj `feat(revenue): record collection [plan 0001/3]`. İnceleme düzeltmesi adım yerine düzeltme turunu yazar. Örnek mesaj `fix(revenue): preserve partial balance [plan 0001/fix-2]`. Üçüncü düzeltme turundan sonra R-06 geçerlidir.
- Ajanın mesajı dal ve PR geçmişinde görünür. Onaylı plan kendi `[plan NNNN/n]` ve `[plan NNNN/fix-k]` commit'lerini, yayına alma onayı ship commit'ini kapsar.
- Commit veya push kararı `./scripts/check` komutunun kendi çıkış kodunu kullanır. Çıktı saklanacaksa ayrı dosyaya yönlendirilir ve işlemden sonra gösterilir.
- Yalnızca isimleri verilen dosyalar commit'e alınır. `git add -A`, `git add .` ve `git commit -a` başka oturumların değişikliklerini de alabileceği için yasaktır.

## Spec and ADR numbers

- `./scripts/number spec` veya `./scripts/number adr`, numarayı uzak depoda `spec/NNNN` veya `adr/NNNN` etiketiyle ayırır.
- Ayrılan etiketler yerinde kalır ve `--tags` ile toplu gönderilmez. CI, numara ayırma etiketlerini `spec/**` ve `adr/**` olarak hariç tutar.
- Çevrimdışı `--offline` yerel numara verir. Çakışma denetimi hedef dalın güncel ucuna göre yapılır. GitHub'da `origin/$GITHUB_BASE_REF`, başka sunucuda `ANEW_TARGET_REF` kullanılır. Birleştirmeden önce dalın hedefe göre güncel olması sağlanır.

## Forbidden

- Varsayılan dala doğrudan commit, paylaşılan dala force push ve paylaşılan geçmişi yeniden yazmak yasaktır. Geri alma işlemi `git revert` kullanır (R-11).

## Trivial changes

- **Politika (1).** `TRIVIAL` olarak sınıflanan değişiklikler için bir PR ve bir inceleyen gerekir. Spec gerekmez.
- Bu yol, [değişiklik sınıflamasına](../workflows/change-request.md) göre kabul ölçütünü ve ortak kodu etkilemeyen işler için geçerlidir.
- Bir dar kapsamlı commit ve yeşil `scripts/check` sonucu gerekir. İkinci dosya veya yeni test gerekiyorsa değişiklik tekrar sınıflanır.

## Pull requests

- PR şablonu doldurulur. Varsayılan dala birleştirme için ilgili commit'in tam kontrolü ve `doctor --strict` CI'da yeşil olur. İnsan onayından sonra squash merge kullanılır.
- Paylaşılan CI kullanılamadığında yerel tam doğrulama kanıtı ancak bootstrap raporunda veya ilgili insan onayında bu yol karara bağlanırsa kullanılır. Kanıt, [tam profil kuralına](testing.md#two-speeds-one-contract) göre commit'e bağlanır.
