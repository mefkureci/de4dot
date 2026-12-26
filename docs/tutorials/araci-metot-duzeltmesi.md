# Aracı metot (proxy) birleştirme düzeltmesi

## Sorun

de4dot, korumasız programları bile hata vermeden bozabiliyordu. Neden: `ObfuscatedFile.cs` içindeki aracı metot
birleştirme (Eylül 2024'te eklenmiş).

| Belirti | Neden | Çözüm |
|---|---|---|
| Program açılmıyor, statik kurucu çalışmıyor | `Main` ve `.cctor` aracı sanılıp siliniyordu | Hiçbir zaman aracı sayılmazlar |
| `new` yapan aracıda çökme, sanal çağrıda yanlış metot | Yalnızca hedef değişiyor, komut hep `call` kalıyordu | Komut da taşınıyor |
| Generic aracıda yüklenmeyen dosya | Tip parametreleri aktarılmıyordu | Generic metotlar atlanıyor, generic sınıflarda tipler yerine konuyor |
| `throw` kayboluyor | Son komutun `ret` olduğuna bakılmıyordu | Bakılıyor |
| Public metot kayboluyor | Birleştirilmese de siliniyordu | Yalnızca birleştirilen, kullanılmayan ve dışarıya kapalı olan silinir |
| Aynı adlı metotlarda ve uzun `ldarg`da de4dot çöküyor | Ada göre sözlük, yanlış tip dönüşümü | Metodun kendisine göre sözlük, `GetParameterIndex()` |
| Şifreli modüllerde eski modüle bakıyor | Liste modül çözülmeden önce hazırlanıyordu | Çözüldükten sonra hazırlanıyor |

Yeni kod: `de4dot.code/ProxyMethodInliner.cs`

Ayrıca `--strtok "Tip::Metot(System.Int32)"` parametre tiplerini hiç karşılaştırmıyordu, artık karşılaştırıyor.

## Davranış değişiklikleri

- `--keep-types` aracıları da korur.
- Kod akışı temizleme kapalıysa aracılar birleştirilmez.
- Dışarıya açık (public) aracılar birleştirilir ama silinmez.

## Test

`test.ps1`, `tests/behavior` içindeki programları temizlemeden önce ve sonra çalıştırıp çıktılarını karşılaştırır.
`inline_static_method_new.cleaned.il` dosyasındaki hatalı `call .ctor` da `newobj` olarak düzeltildi.

Test edilmeyen: gerçek koruyucularla şifrelenmiş modüller.
