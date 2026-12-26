# Koruyucu modülleri düzeltmesi

## Sorun

Koruyucuya özel modüllerden bazıları, şifre çözerken programın kendi kodunu da bozuyordu.

| Modül | Belirti | Neden | Çözüm |
|---|---|---|---|
| SmartAssembly | `try/catch` siliniyor, hata yakalanmıyor | `Exception` alan her metot raporlayıcı sayılıyordu | Aşağıdaki iki soru |
| SmartAssembly | Dosya bozuk yazılıyor ("TypeSig is invalid") | `ldind.i` / `stind.i` için değişken türü boştu | `IntPtr` |
| Agile.NET | `try/catch` ve kullanıcının sınıfı siliniyor | Hatayı yutan blok ve sınıfın hâlâ kullanıldığı denetlenmiyordu | Yutan blok ve kullanılan sınıf kalıyor |
| DeepSea | `o is string`, `InvalidCastException` veriyor | Tür denetimi (`isinst`) tür çevirme sanılıyordu | Değişkene hep o türün konduğu biliniyorsa kaldırılıyor |
| Dotfuscator | Metodun yaptığı iş kayboluyor | Sabit döndüren her metot birleştiriliyordu | Yan etkisi olan metot birleştirilmiyor |
| Dotfuscator | `ref` değişken yanlış okunuyor | Yazılan ve okunan değişken karşılaştırılmıyordu | Aynı değişken olmalı |
| Dotfuscator | Dosya üretilmiyor | Listenin sonu denetlenmiyordu | Denetleniyor |
| Reactor v4 | Metot bozuk yazılıyor | Atlama hedefi olan komut yeni nesneyle değiştiriliyordu | Komut yerinde güncelleniyor |
| Obfuscar | `--strtyp none` ile metinler bozuk | Modüldeki şifreli verinin kendisi değiştiriliyordu | Kopyası çözülüyor |
| Babel, CodeVeil | .NET 10'da çalışmıyor | `BinaryFormatter` .NET 9'da kaldırıldı | `BinaryFormatterData.cs` |

## SmartAssembly: hangi blok silinir?

İki sorunun cevabı da "evet" olmalı:

1. **Silmek güvenli mi?** Hata bloktan yine dışarı çıkmalı. Hatayı yutan blok silinirse program çökebilir.
2. **Çağrılan metot raporlayıcı mı?** Değişkenleri `object[]` içinde alan ana metot veya yalnızca onu çağıran
   yardımcı olmalı. Blokta metin (`ldstr`) varsa onu geliştirici yazmıştır.

İlk kural `ExceptionLoggerRemover.cs` içindedir, bu yüzden Agile.NET için de geçerlidir.

Diğer bloklar kalır ve `-v` ile günlükte görünür. SmartAssembly'nin `Main` içindeki, hatayı yutan bloğu da kalır.

2012'ye kadar raporlayıcının bulunduğu tür aranıyordu. SmartAssembly metotları başka türlere taşıyınca bu bırakılmış.
Yeni yöntem türe değil, metotların birbirini çağırmasına bakar.

## BinaryFormatter

`BinaryFormatter` incelenen dosyadan gelen veriyle nesne kurar, yani kötü niyetli bir dosya kod çalıştırabilir.
`BinaryFormatterData.cs` yalnızca gereken kayıtları okur ve yazar: temel tür dizileri, `Bitmap`, `Icon`.

## Test

- `tests/behavior/protectors`: programlar temizlenmeden önce ve sonra aynı çıktıyı vermeli.
- `BinaryFormatterDataTests.cs`: net48'de gerçek `BinaryFormatter` ile karşılaştırır.

Test edilmeyen: gerçek koruyucularla korunmuş dosyalar. Örnekler koruyucuların kodu taklit edilerek yazıldı.
