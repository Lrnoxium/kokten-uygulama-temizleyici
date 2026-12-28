using System; using System.Collections.Generic; using System.IO; using System.Text; using Microsoft.Win32; using System.Runtime.InteropServices;
namespace Kokten {
static class Tests {
  static int ok, bad;
  static void T(string n, bool c, string extra="") { if (c) ok++; else { bad++; Console.WriteLine("HATA  " + n + "  " + extra); } }
  static void No(string p) { string w = Guard.Check(p); T("reddedilmeli: " + p, w != null); }
  static void Yes(string p) { string w = Guard.Check(p); T("izin verilmeli: " + p, w == null, w); }
  static string W(string p, string s) { Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, s); return p; }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern bool CreateHardLinkW(string a, string b, IntPtr s);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateDirectoryW(string a, IntPtr s);
  static Outcome Del(Mode m, params string[] p) { return new Eraser(m, new Job(), IntPtr.Zero).Run(p); }
  static void Reg_(string hive, string key, params string[] kv) { using (var k = Reg.Root(hive).CreateSubKey(key)) for (int i=0;i<kv.Length;i+=2) k.SetValue(kv[i], kv[i+1]); }

  [STAThread] static int Main() { Console.OutputEncoding = new UTF8Encoding(false);
    string prof = Environment.GetEnvironmentVariable("USERPROFILE"), lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), rad = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), pf = Environment.GetEnvironmentVariable("ProgramFiles"), pd = Environment.GetEnvironmentVariable("ProgramData");
    foreach (var p in new[] { "", " ", "x.txt", @"..\a", "C:", @"C:\", "C:/", @"c:\windows", @"C:\WINDOWS\", @"C:\Windows\System32\notepad.exe", @"C:\Program Files", @"C:\Program Files (x86)\", @"C:\Program Files\Common Files",
      @"C:\Program Files\X\..\..\Windows\System32", @"\\?\C:\Windows", @"\\.\C:", @"\\?\GLOBALROOT\Device\x", @"C:\Users", prof, prof + @"\..\..\Windows", prof + @"\Desktop", prof + @"\Documents", prof+@"\Downloads", prof + @"\AppData", lad, rad, @"C:\Users\baskasi", @"C:\Users\baskasi\AppData\Local", @"C:\Users\baskasi\ntuser.dat",
      pd, pd + @"\Microsoft\Crypto", pd+@"\Microsoft\Windows\Start Menu\Programs", pd + @"\Package Cache\{x}", lad + @"\Microsoft\Windows\Explorer", @"C:\t\a.txt:gizli", @"C:\t\a*", @"C:\t\adi.", @"C:\t\adi. \x", @"C:\pagefile.sys", @"D:\$RECYCLE.BIN\x", @"D:\System Volume Information", @"\\sunucu\paylasim", Store.Root, lad + @"\Kokten\Gecmis\1", System.Reflection.Assembly.GetEntryAssembly().Location, Path.GetDirectoryName(System.Reflection.Assembly.GetEntryAssembly().Location) }) No(p);
    foreach (var p in new[] { @"C:\t\a.txt", @"C:\Windows.old2\x", @"C:\WindowsYedek", pf + @"\Deneme", pf + @"\Common Files\Deneme", lad + @"\Deneme", rad + @"\Deneme", pd + @"\Deneme", prof + @"\Desktop\a.txt", prof + @"\Downloads\İçerik ğüş", rad + @"\Microsoft\Windows\Start Menu\Programs\Deneme", pd + @"\Microsoft\Windows\Start Menu\Programs\Deneme.lnk", @"\\sunucu\paylasim\klasor", @"D:\Oyunlar" }) Yes(p);
    foreach (var s in new[] { "Software", @"Software\Microsoft", @"Software\Microsoft\Windows\CurrentVersion\Run", @"Software\Microsoft\Windows\CurrentVersion\Uninstall", @"Software\Microsoft\Windows\CurrentVersion\Uninstall\", @"Software\Classes\x", @"Software\WOW6432Node", @"Software\WOW6432Node\Microsoft", "SYSTEM", @"SYSTEM\CurrentControlSet", @"Software\\X", "", "Software\\a\"b" }) T("kayıt reddi: " + s, Guard.CheckReg("HKLM", s) != null);
    foreach (var s in new[] { @"Software\Deneme", @"Software\WOW6432Node\Deneme\Alt", @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Deneme" }) T("kayıt izni: " + s, Guard.CheckReg("HKLM", s) == null);

    // --- silme ---
    string t = @"C:\t"; if (Directory.Exists(t)) Del(Mode.Delete, t);
    W(t + @"\a\1.txt", "bir"); W(t + @"\a\alt\2.txt", "iki"); File.SetAttributes(W(t + @"\a\salt okunur.txt", "x"), FileAttributes.ReadOnly | FileAttributes.Hidden); W(t + @"\a\ğüşİıÖç.txt", "tr"); W(t + @"\kal.txt", "dur");
    var o = Del(Mode.Delete, t + @"\a"); T("ağaç silindi", !Directory.Exists(t + @"\a") && o.Files == 4 && o.Failures.Count == 0, o.Files + "/" + o.Failures.Count); T("komşu durur", File.Exists(t + @"\kal.txt"));
    string lp = @"\\?\C:\t\uzun"; CreateDirectoryW(lp, IntPtr.Zero); for (int i = 0; i < 12; i++) { lp += "\\" + new string((char)('a' + i), 40); CreateDirectoryW(lp, IntPtr.Zero); }
    T("uzun yol kuruldu", Fs.Get(Native.Short(lp)) != null, lp.Length + ""); o = Del(Mode.Delete, t + @"\uzun"); T("uzun yol silindi (" + lp.Length + ")", Fs.Get(t + @"\uzun") == null && o.Failures.Count == 0);
    CreateDirectoryW(@"\\?\C:\t\nokta", IntPtr.Zero); CreateDirectoryW(@"\\?\C:\t\nokta\ad.", IntPtr.Zero); W(t + @"\nokta\ad", "a"); 
    o = Del(Mode.Delete, t + @"\yok"); T("olmayan öğe hata değil", o.Failures.Count == 0);
    o = Del(Mode.Delete, @"C:\Windows\System32", t + @"\kal.txt"); T("korunan atlandı, diğeri silindi", o.Failures.Count == 1 && !File.Exists(t + @"\kal.txt") && Directory.Exists(@"C:\Windows\System32"));

    // kilitli dosya
    W(t + @"\k\serbest.txt", "1"); W(t + @"\k\kilitli.txt", "2");
    using (new FileStream(t + @"\k\kilitli.txt", FileMode.Open, FileAccess.Read, FileShare.None)) { o = Del(Mode.Delete, t + @"\k"); T("kilitli bildirildi", o.Failures.Count == 1 && o.Failures[0].CanSchedule && File.Exists(t + @"\k\kilitli.txt") && !File.Exists(t + @"\k\serbest.txt") && o.Removed.Count == 0, o.Failures.Count + ""); if (o.Failures.Count > 0) Console.WriteLine("bilgi  kilit mesajı: " + o.Failures[0].Why);
      o = Del(Mode.Wipe, t + @"\k"); T("wipe kilitliyi bildirdi, silmedi", o.Failures.Count == 1 && File.Exists(t + @"\k\kilitli.txt")); }
    T("yeniden başlatma sırası", Eraser.ScheduleAtRestart(t + @"\k")); T("yeniden başlatma koruması", !Eraser.ScheduleAtRestart(@"C:\Windows\System32"));

    // üzerine yazma
    var big = new byte[3 << 20]; for (int i = 0; i < big.Length; i++) big[i] = 0x41; Directory.CreateDirectory(t + @"\w"); File.WriteAllBytes(t + @"\w\b.bin", big);
    var j = new Job(); j.OnReport = (s, f) => { if (f > 0) j.Cancel(); else System.Threading.Thread.Sleep(90); };
    o = new Eraser(Mode.Wipe, j, IntPtr.Zero).Run(new[] { t + @"\w" }); var after = File.ReadAllBytes(t + @"\w\b.bin"); int a = 0, tail = 0; for (int i = 0; i < 1 << 20; i++) if (after[i] == 0x41) a++; for (int i = 2 << 20; i < after.Length; i++) if (after[i] == 0x41) tail++;
    T("içerik rastgele veriyle ezildi", o.Cancelled && a < 6000 && a > 2000, "kalan A: " + a); T("durdurma çalışıyor", tail == 1 << 20, tail + "");
    o = Del(Mode.Wipe, t + @"\w"); T("wipe sildi", !Directory.Exists(t + @"\w") && o.Failures.Count == 0 && o.Bytes == big.Length); W(t + @"\bos\0.txt", ""); o = Del(Mode.Wipe, t + @"\bos"); T("boş dosya wipe", o.Failures.Count == 0 && !Directory.Exists(t + @"\bos"));
    W(t + @"\h\asil.txt", "ÖNEMLİ"); Directory.CreateDirectory(t + @"\h2"); T("hard link kuruldu", CreateHardLinkW(t + @"\h2\kopya.txt", t + @"\h\asil.txt", IntPtr.Zero));
    o = Del(Mode.Wipe, t + @"\h2"); T("hard link'in diğer adı bozulmadı", File.ReadAllText(t + @"\h\asil.txt") == "ÖNEMLİ" && !Directory.Exists(t + @"\h2") && o.Notes.Count == 1);
    W(t + @"\cop\1.txt", "x"); o = Del(Mode.Recycle, t + @"\cop"); T("çöp kutusu", !Directory.Exists(t + @"\cop") && o.Failures.Count == 0, o.Failures.Count > 0 ? o.Failures[0].Why : "");

    // bağlantılar (junction): yalnızca gerçek Windows'ta kurulabilir
    W(t + @"\hedef\onemli.txt", "dur"); Directory.CreateDirectory(t + @"\j"); Run.Hidden(Run.Sys("cmd.exe"), @"/c mklink /J C:\t\j\bag C:\t\hedef", 10000); var je = Fs.Get(t + @"\j\bag");
    if (je == null) Console.WriteLine("atlandı  junction kurulamadı (Wine)");
    else {
      T("junction tanındı", je.IsLink); o = Del(Mode.Wipe, t + @"\j"); T("junction'ın hedefi durur", File.ReadAllText(t + @"\hedef\onemli.txt") == "dur" && !Directory.Exists(t + @"\j") && o.Failures.Count == 0);
      Run.Hidden(Run.Sys("cmd.exe"), @"/c mklink /J C:\t\win C:\Windows", 10000); T("bağlantı üzerinden Windows korunur", Guard.Check(t + @"\win\System32") != null && Guard.Check(t + @"\win\notepad.exe") != null); o = Del(Mode.Delete, t + @"\win"); T("Windows'u gösteren bağlantı tek başına kalkar", Fs.Get(t + @"\win") == null && File.Exists(@"C:\Windows\notepad.exe"));
    }

    // --- program ayrıştırma ---
    string x, e; W(pf + @"\Bir Uygulama\unins 000.exe", ""); e = Programs.SplitExe(pf + @"\Bir Uygulama\unins 000.exe /S /D=1", out x); T("tırnaksız komut", e.EndsWith("unins 000.exe") && x == "/S /D=1", e + "|" + x);
    e = Programs.SplitExe("\"C:\\a b\\u.exe\" --x \"y z\"", out x); T("tırnaklı komut", e == @"C:\a b\u.exe" && x == "--x \"y z\""); e = Programs.SplitExe("MsiExec.exe /I{A}", out x); T("msi", e == "MsiExec.exe" && x == "/I{A}");
    foreach (var c in new[] { "Notepad++ (64-bit x64)|notepad++", "7-Zip 23.01 (x64)|7zip", "Mozilla Firefox (x64 tr)|mozillafirefox", "Python 3.12.1 (64-bit)|python", "Örnek Oynatıcı 3.2|örnekoynatıcı" }) { var q = c.Split('|'); T("ad: " + q[0], LeftoverScanner.Norm(q[0]) == q[1], LeftoverScanner.Norm(q[0])); }
    Del(Mode.Delete, pf + @"\Bir Uygulama");

    // --- artık tarama ---
    const string U = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
    string app = pf + @"\Parlak Soft\Resim Ustası", exe = app + @"\ustasi.exe";
    W(exe, "exe"); W(app + @"\veri.dat", new string('x', 5000)); W(app + @"\unins000.exe", "");
    W(rad + @"\Resim Ustası\ayar.ini", "a"); W(lad + @"\Parlak Soft\Resim Ustası\onbellek", "b"); W(lad + @"\ustasi\log.txt", "c"); W(lad + @"\Parlak Soft\Başka Ürün\x", "d"); W(pd + @"\Resim Ustası Pro\lisans", "e"); W(rad + @"\Alakasız\x", "f"); W(prof + @"\Documents\Resim Ustası\projem.txt", "belge");
    Reg_("HKLM", U + "ResimUstasi", "DisplayName", "Resim Ustası 4.1 (x64)", "Publisher", "Parlak Soft Ltd.", "DisplayVersion", "4.1", "UninstallString", "\"" + app + "\\unins000.exe\"", "InstallLocation", app + "\\", "DisplayIcon", exe + ",0");
    Reg_("HKLM", U + "Baska", "DisplayName", "Başka Program", "Publisher", "Biri", "UninstallString", "C:\\x.exe", "InstallLocation", pf + @"\Baska"); W(pf + @"\Baska\b.exe", "");
    Reg_("HKCU", @"Software\Parlak Soft\Resim Ustası", "k", "v"); Reg_("HKCU", @"Software\Parlak Soft\Başka Ürün", "k", "v"); Reg_("HKCU", @"Software\Resim Ustası", "a", "1", "Türkçe ğ", "değer"); Reg_("HKCU", @"Software\Alakasız", "a", "1");
    Reg_("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run", "RU", "\"" + exe + "\" /min", "Diger", "C:\\diger.exe"); Reg_("HKLM", @"Software\Microsoft\Windows\CurrentVersion\App Paths\ustasi.exe", "", exe);
    Run.Hidden(Run.Sys("sc.exe"), "create RUSvc binPath= \"" + exe + "\" start= demand", 30000);
    using (var k = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\RUDrv")) { k.SetValue("Type", 1); k.SetValue("ImagePath", exe); }
    W(Environment.SystemDirectory + @"\Tasks\RU Guncelle", "<Task><Actions><Exec><Command>\"" + exe + "\"</Command></Exec></Actions></Task>");
    string sm = rad + @"\Microsoft\Windows\Start Menu\Programs"; Directory.CreateDirectory(sm + @"\Resim Ustası"); Lnk.Create(sm + @"\Resim Ustası\Aç.lnk", exe); string dl = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); Directory.CreateDirectory(dl); Lnk.Create(dl + @"\Ustası.lnk", exe); Lnk.Create(dl + @"\Not Defteri.lnk", @"C:\windows\notepad.exe");
    T("lnk hedefi", string.Equals(Lnk.Target(dl + @"\Ustası.lnk"), exe, StringComparison.OrdinalIgnoreCase), Lnk.Target(dl + @"\Ustası.lnk"));

    var pr = Programs.Installed().Find(z => z.Name.StartsWith("Resim")); T("program listede", pr != null); T("kurulum klasörü", pr != null && pr.Folder() == app, pr == null ? "" : pr.Folder());
    var L = new LeftoverScanner(pr, pr.Folder(), Programs.Installed()).Scan(new Job());
    foreach (var l in L) Console.WriteLine("  " + (l.Sure ? "[x] " : "[ ] ") + l.Kind + "  " + l.Text + "  — " + l.Why);
    Func<string, Leftover> F = s => L.Find(l => l.Text.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
    T("kurulum klasörü kesin", F(app) != null && F(app).Sure); T("roaming kesin", F(rad + @"\Resim Ustası") != null && F(rad + @"\Resim Ustası").Sure); T("yayıncı altı kesin", F(lad + @"\Parlak Soft\Resim") != null); T("exe adı olası", F(lad + @"\ustasi") != null && !F(lad + @"\ustasi").Sure);
    foreach (var s in new[] { "Başka Ürün", "Alakasız", "Baska", "Documents", "Pro\\", "Ustası Pro", "Diger", "Not Defteri", "RUDrv" }) T("listede olmamalı: " + s, F(s) == null);
    foreach (var s in new[] { "Uninstall\\ResimUstasi", "[RU]", "App Paths\\ustasi", "RUSvc", "RU Guncelle", "Ustası.lnk", @"Programs\Resim Ustası", @"HKCU\Software\Resim Ustası", @"HKCU\Software\Parlak Soft\Resim" }) T("listede olmalı: " + s, F(s) != null && F(s).Sure);

    var se = Session.Begin("deneme"); var ro = new Outcome(); foreach (var l in L) if (l.Kind >= Kind.RegKey && l.Kind != Kind.Task) RegCleaner.Remove(l, se, ro); se.Save();
    T("kayıtlar silindi", ro.Failures.Count == 0, ro.Failures.Count > 0 ? ro.Failures[0].Path + ": " + ro.Failures[0].Why : ""); T("komşu anahtar durur", Registry.CurrentUser.OpenSubKey(@"Software\Parlak Soft\Başka Ürün") != null && Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run").GetValue("Diger") != null); T("hizmet gitti", Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\RUSvc") == null); T("anahtar gitti", Registry.CurrentUser.OpenSubKey(@"Software\Resim Ustası") == null);
    foreach (var f in se.RegFiles()) Run.Hidden(Run.Sys("reg.exe"), "import \"" + f + "\"", 30000);
    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Resim Ustası")) T("yedek geri yüklendi (Türkçe)", k != null && (string)k.GetValue("Türkçe ğ") == "değer");
    T("Run değeri geri geldi", Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run").GetValue("RU") != null);

    // Aynı klasörde başka program kuruluysa klasör önerilmez
    Reg_("HKLM", U + "Icteki", "DisplayName", "İçteki Oyun", "UninstallString", "C:\\y.exe", "InstallLocation", app + @"\oyunlar\icteki"); W(app + @"\oyunlar\icteki\g.exe", "");
    L = new LeftoverScanner(pr, pr.Folder(), Programs.Installed()).Scan(new Job()); T("başka programı barındıran klasör önerilmez", L.Find(l => l.Path == app) == null); Registry.LocalMachine.DeleteSubKeyTree(U + "Icteki");
    // Genel klasöre kurulmuş program (D:\Programlar gibi) kendiliğinden işaretlenmez
    W(@"C:\Programlar\araç.exe", ""); W(@"C:\Programlar\baska.exe", ""); Lnk.Create(dl + @"\Baska.lnk", @"C:\Programlar\baska.exe"); var g = new Program { Name = "Minik Araç", Publisher = "Z", InstallLocation = @"C:\Programlar", Hive = "HKLM", RegPath = "yok" };
    L = new LeftoverScanner(g, g.Folder(), Programs.Installed()).Scan(new Job()); T("genel klasör işaretsiz", L.Count == 1 && !L[0].Sure, L.Count + "");
    // Yaygın adlı program hiçbir ortak klasörü yakalamaz
    foreach (var n in new[] { "Microsoft Update", "Windows", "Google", "Common Files", "Temp", "Microsoft" }) { var q = new Program { Name = n, Publisher = "Microsoft Corporation", Hive = "HKLM", RegPath = "yok" }; L = new LeftoverScanner(q, null, Programs.Installed()).Scan(new Job()); T("genel ad: " + n, L.FindAll(l => l.Sure).Count == 0, L.Count > 0 ? L[0].Text : ""); }
    File.Delete(dl + @"\Baska.lnk"); Directory.Delete(@"C:\Programlar", true);
    Console.WriteLine(ok + " geçti, " + bad + " hata"); return bad;
  }
}}
