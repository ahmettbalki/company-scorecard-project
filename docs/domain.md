# Alan ve ürün kuralları

Şirket Karnesi, KOBİ yöneticisinin teklif hattını, sözleşmeleri, planlanan geliri, tahsilatı, giderleri ve gelir hedefini tek yerde izlemesini sağlar. Kaynak, Aralık 2026 tarihli *Şirket Karnesi — Alan Tanım Dokümanı* v1.0 ve bootstrap sırasında onaylanan kararlardır.

V1 kapsamı Karne, Teklif Hattı, İş ve Gelir Planı, Giderler ve Hedefler ekranları, Excel aktarımı, dört kullanıcı rolü ve haftalık karne özetidir. Dört haftalık pilotta tekliflerin en az %80'i sisteme girilmeli, aylık kapanış en fazla 30 dakika sürmeli ve şirket sahibi veya genel müdür karneyi haftada en az iki kez açıp hedef durumunu Excel'e başvurmadan görebilmelidir.

## Ubiquitous language

| Terim | İngilizce karşılık | Anlam |
|---|---|---|
| Kurum | Organization | Tek para birimi, saat dilimi, mali takvim ve gider kategorileri olan kiracı |
| Müşteri | Customer | Unvanı, iletişim bilgileri ve etiketleriyle teklif ve işlerin bağlandığı kart |
| Teklif / Revizyon | Quote / Quote Revision | Bir müşteriye sunulan, sürümleri saklanan ticari teklif |
| Teklif hattı | Pipeline | Açık tekliflerin durum, yaş ve tutar görünümü |
| İş | Job | Kazanılan tekliften veya doğrudan sözleşmeden açılan kayıt |
| Dağıtım şablonu | Allocation Template | Sözleşme tutarının gelir planı dönemlerine dağıtım kuralı |
| Gelir planı satırı | Revenue Line | İşin bir dönem için planlanan tutarı |
| Tahsilat | Collection | Gelir planı satırına bağlı, fiilen ödenen tutar ve ödeme tarihi |
| Gecikmiş bakiye | Overdue Balance | Vadesi geçmiş gelir planı satırının ödenmemiş kısmı |
| Gider | Expense | Bir kuruma, gider kategorisine ve takvim tarihine bağlı tutar |
| Hedef / Gerçekleşme | Target / Actual | Belirlenen gelir hedefi ve ilgili dönemde tahsil edilen gelir |
| Karne | Scorecard | Kaynak kayıtlardan hesaplanan yönetim görünümü |
| Olay günlüğü | Event Log | Alan olaylarının aktörü, zamanı ve ilgili değişiklikleriyle birlikte tutulduğu tarihçe |

| Rol | Temel işlev |
|---|---|
| Sahip / genel müdür | Karneyi izler ve hedef belirler. |
| Satış | Teklif açar, revize eder, sonuçlandırır ve teklif hattını izler. |
| Finans / operasyon | Gelir planını ve tahsilatı izler, gider kaydeder ve dönem sonuçlarını kontrol eder. |
| Görüntüleyici | Rolünün izin verdiği kurum verilerini salt okunur görür. |

## Business rules

1. **BR-1 — Müşteri.** Müşteri kartı unvan, iletişim ve etiketleri içerir. Her teklif ve iş bir müşteriye bağlanır.
2. **BR-2 — Teklif yaşam döngüsü.** Teklif `TKF-YYYY-NNN` kimliğiyle taslak açılır. Gönderme ve revizyonla yeniden gönderme geçişlerinden sonra kazanıldı, kaybedildi veya vazgeçildi olarak sonuçlanır.
3. **BR-3 — Revizyon.** Revizyonlar aynı teklifin `R0`, `R1`, … zincirine eklenir. Son sürüm geçerlidir ve önceki sürümler korunur.
4. **BR-4 — Kayıp ve kazanma oranı.** Kaybedilen teklifte fiyat, rakip, zamanlama veya diğer nedenlerinden biri zorunludur. Kazanma oranı, kazanılan teklif sayısının kazanılan ve kaybedilen sayısının toplamına bölümüdür.
5. **BR-5 — İşe dönüşüm.** Kazanılan teklif tek bir işe bağlanır ve geçerli revizyonun tutarı sözleşme tutarı olur. Teklifsiz iş açılabilir. İş aktif başlar ve tamamlandı veya iptal durumuna geçebilir.
6. **BR-6 — Gelir planı.** Plan tek seferlik, eşit taksitli, aylık tekrarlı veya elle düzenlenmiş olabilir. Satır vadesi planlanan ayın son takvim günüdür.
7. **BR-7 — Tahsilat.** Her ödeme, gelir planı satırına bağlı ayrı bir tahsilat kaydıdır. Planlanan tutar ile tahsilat geçmişi ayrı izlenir. Ödemeler kendi tarihinin ait olduğu ayda gelir gerçekleşmesine katılır.
8. **BR-8 — Gecikme.** Vade geçtikten sonra geciken tutar, satırın kalan bakiyesidir. Gecikme, dönem ve ödemelerden hesaplanır.
9. **BR-9 — Gider.** Gider tarih, kurum kategorisi ve tutarla kaydedilir. Aylık tekrarlı giderler projeksiyona girer, dönem geldiğinde önerilir ve finans onayladığında gerçekleşen gider olur.
10. **BR-10 — Hedef.** V1 metriği tahsil edilen gelirdir. Hedef aylık belirlenir. Çeyrek ve yıl toplamları kurumun mali takvimine göre ay hedeflerinden hesaplanır. Elle girilen çeyrek hedefi ile aylık toplam arasındaki fark gösterilir. Önceki yılın gerçekleşmesi hedef girişinde görünür.
11. **BR-11 — Karne.** Kaynak verilerden hedef ilerlemesi, açık teklif hattı, aylık gerçekleşen gelir eksi gider, gecikmiş tahsilat ve gider dağılımı hesaplanır. Son altı ayın hedef ve gerçekleşmesi, gelecek üç ayın projeksiyonu gösterilir.
12. **BR-12 — Projeksiyon ufku.** Belirli süreli gelir planı sözleşme sonuna kadar uzanır. Süresiz gelir tekrarları hareketli 12 aylık ufukta planlanır.
13. **BR-13 — Para.** V1'de kurumun tek para birimi ve KDV hariç yönetim tutarları kullanılır.
14. **BR-14 — Geçmiş dönem.** Yetkili kullanıcılar geçmiş ayları düzeltebilir. Her düzeltmede eski ve yeni değer, aktör ve işlem zamanı olay günlüğüne yazılır. Hedef değerlerinin değişiklik geçmişi saklanır.
15. **BR-15 — Excel.** Müşteri, açık teklif ve gider kayıtları Excel'den içe aktarılabilir.
16. **BR-16 — Haftalık özet.** Kurumun haftalık karne özeti, doğrulanmış adresi ve güncel erişim yetkisi olan alıcılara gönderilir.

## Key domain invariants

- Gerçekleşme tahsilat kayıtlarından türetilir. Karne, kaynak kayıtların hesaplanan görünümüdür.
- Revizyon ve olay geçmişleri salt eklemelidir. Düzeltme ve hedef değişiklikleri iz bırakır.
- Teklif kimliği kurum kapsamında benzersizdir. Kazanılan teklif ile kaynaklı iş arasında bire bir ilişki korunur.
- Her kayıt, bağlı veriler ve yetki kararı kendi kurum sınırında kalır.

## Sensitive areas

- **Kurum izolasyonu, kimlik ve yetkilendirme.** Oturum açma, üyelik, rol değişikliği ve kurum verisine erişim.
- **Finansal kayıtlar ve hesaplamalar.** Sözleşme tutarı, gelir planı, tahsilat, gider ve karne hesapları.
- **Veri aktarımı ve paylaşımı.** Excel içe aktarımı ve haftalık e-posta özeti.
- **Geçmiş kayıtlar ve olay günlüğü.** Geriye dönük düzeltme, hedef tarihçesi ve denetim kaydı bütünlüğü.

İlgili spec, Constraints bölümünde `Sensitive area: <name>` alanını doldurur. Hassas işlerde [ANEW'in insan onayı ve bağımsız inceleme kuralları](../workflows/README.md#modes) uygulanır.

## Pilot sonrası kararlar

Yeni iş sayısı, marj ve tahsilat oranı için hedef metriği ihtiyacı pilot sonrası değerlendirilir. Fiyatlama için başlangıç önerisi kurum başına sabit aboneliktir. Abonelik tutarı pilot ve satış geri bildirimiyle belirlenir. Açık kararlar [backlog](../specs/backlog.md) dosyasında izlenir.
