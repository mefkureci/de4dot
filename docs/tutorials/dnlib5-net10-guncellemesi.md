# Üst depo ve dnlib 5 güncellemesi

## Ne yapıldı

1. `kant2002/de4dot` deposundaki 29 commit alındı (.NET 10, kod akışı ve inlining düzeltmeleri, birim testleri).
2. dnlib 4.5.0 → 5.0.0.
3. Derleme ve testler düzeltildi.

## Neden

| Değişiklik | Neden |
|---|---|
| `build.yml`: MyGet adımı yalnızca `kant2002/de4dot` deposunda çalışır | Paket hesabı ve şifresi üst depoya ait |
| `build.yml`: her dalda çalışır | Değişiklikler `master`'a girmeden denenebilsin |
| `publish-mcp.yml`: net8.0 → net10.0 | `de4dot.mcp` projesi yalnızca net10.0 hedefliyor |
| `build.ps1`: ikinci net48 testi yerine net10.0 testi | Aynı test iki kez çalışıyor, net10.0 hiç denenmiyordu |
| `test.ps1`: çıktı beklenen dosyayla karşılaştırılıyor | Önceden yalnızca üretiliyordu, bozuk sonuçta bile geçiyordu |
| Üç `.cleaned.il` dosyası | 2024'ten kalmaydı. `br_target` hatalı bir atlama içeriyordu, `.maxstack` girişteki 8 olarak korunuyor |
| `ResourceConverter.cs` | dnlib 5, `WriteData()` metoduna artık `IFormatter` vermiyor. Aynı ayarlarla burada oluşturuluyor |

Beklenen dosyaları bilerek yenilemek için: `.\test.ps1 -Update`

## Bilinen sınır

`BinaryFormatter` .NET 9'dan itibaren çalışmaz. net10.0 sürümünde Babel.NET sabit dizileri ve bazı CodeVeil
kaynakları çözülemez. Bu dosyalar için net48 sürümü kullanılmalı.

## Test edilmeyenler

Gerçek koruyucularla (.NET Reactor, SmartAssembly, Babel.NET vb.) korunmuş örnek dosyalar.
