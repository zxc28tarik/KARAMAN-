# Tüfekli Yeniçeri — HD 07 aşamalı çalışma

- 4 karelik **bekleme** (idle) animasyonu özgün görselden ayrıştırıldı.
- Mavi kaftan, beyaz börk, sakalsız bıyıklı yüz, elde fitilli tüfek.
- Üretim kaynağı: `musketeer-idle-source.png`. Oyun uyumlu RGBA atlas: `musketeer-idle-atlas.png`, şema: `.json`. GIF: `musketeer-idle-preview.gif`.
- Orijinal kaynak paketinde Tüfekli için hazır animasyon dizileri bulunmadı. Bu görsel yeni üretildi.
- **Oyuna henüz bağlanmadı**: `Assets/Resources/Characters/hd/musketeer.*` dosyaları eklenmedi; yalnız idle atlasını devreye almak diğer bütün pozlarda eski Okçu görseline atlama yaratır.
- Devam edecek hareketler: 8 kare yürüme, 6 kare nişan/ateş, 6 kare doldurma, 5 kare dipçik, 3 kare darbe, 5 kare ölüm (toplam 37 kare / 7 grup).
- Mevcut `EnemyRole.Musketeer` istatistikleri/saldırıları, diğer karakter kaynakları ve GitHub main bu aşamada değiştirilmedi.
- Unity Editor testi ve oynanabilir derleme yapılmadı.
