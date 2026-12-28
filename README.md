<p align="center"><img src="res/ikon.svg" width="96" alt=""></p>
<h1 align="center">Kökten</h1>
<p align="center">Windows için program kaldırıcı ve dosya silici. Tek exe, kurulum yok.<br><a href="README.en.md">English</a></p>

![Kurulu programlar](docs/programlar.webp)

Bir programı kaldırınca geriye klasörler, kısayollar ve kayıt defteri anahtarları kalır. Kökten önce programın kendi kaldırıcısını açar, sonra kalanları bulup sana gösterir. Neyin silineceğini sen seçersin.

![Bulunan artıklar](docs/artiklar.webp)

- **Artık taraması:** klasör, kısayol, kayıt defteri, açılışta başlayanlar, hizmet ve zamanlanmış görev. Her satırda neden listelendiği yazar.
- **Emin olunamayanlar işaretsiz gelir:** başka bir kurulu programı barındıran klasör listeye hiç girmez.
- **Zorla temizle:** kaldırıcısı bozulmuş programlar için.
- **Dosya ve klasör silme:** Çöp Kutusu'na taşı, kalıcı sil ya da üzerine yazarak sil.
- **Kilitli dosyalar:** hangi programın kullandığını söyler, istersen yeniden başlatınca sildirir.
- **Geçmiş:** silinen kayıt defteri anahtarlarının yedeği tek düğmeyle geri yüklenir.

## İndir

[Sürümler](https://github.com/Lrnoxium/kokten-uygulama-temizleyici/releases)

Windows 10 ve 11 (64 bit). `Kokten.exe` dosyasını indirip aç, yönetici izni ister. Program imzasız olduğu için Windows ilk açılışta uyarı gösterebilir.

Bu bir beta sürümü. İlk seferde önemsiz bir program ve dosyayla dene.

## Neleri silmez

Windows, Program Files, ProgramData, kullanıcı klasörü, Masaüstü, Belgeler, İndirilenler ve AppData gibi ana klasörlerin kendisi hiçbir seçenekle silinemez. Kural [`src/Guard.cs`](src/Guard.cs) içindedir ve her silme oradan geçer. Klasör bağlantılarının (junction, symlink) içine girilmez, yalnızca bağlantı kaldırılır. Belgeler klasörü artık taramasına girmez.

## Bilmen gerekenler

- SSD ve USB belleklerde üzerine yazmak eski verinin yok olduğunu garanti etmez. Bunun için diskin BitLocker ile şifreli olması gerekir.
- Geçmiş ve yedekler `%LOCALAPPDATA%\Kokten` klasöründe durur. Kökten internete bağlanmaz.

## Derleme

Windows'ta `derle.bat` yeter, Windows ile gelen derleyiciyi kullanır. Linux'ta `build.sh` (`mono-mcs`, `gcc` ve `binutils-mingw-w64` gerekir).

`test/Tests.cs` gerçek dosya sistemine ve kayıt defterine yazar. Yalnızca sanal makinede çalıştır.

| Dosya | Ne |
|---|---|
| `src/Guard.cs` | Silinemeyecek yerler |
| `src/Eraser.cs` | Silme ve üzerine yazma |
| `src/Leftovers.cs` | Artık taraması, kayıt defteri temizliği |
| `src/Programs.cs` | Kurulu programlar ve kaldırma |
| `src/Native.cs` | Windows çağrıları |
| `src/Store.cs` | Geçmiş ve yedekler |
| `src/Main.cs`, `src/Ui.cs` | Arayüz |

## Lisans

[MIT](LICENSE)
