<p align="center"><img src="res/ikon.svg" width="96" alt=""></p>
<h1 align="center">Kökten</h1>
<p align="center">A program uninstaller and file eraser for Windows. One exe, nothing to install.<br><a href="README.md">Türkçe</a></p>

![Installed programs](docs/programlar.webp)

Uninstalling a program often leaves folders, shortcuts and registry keys behind. Kökten (Turkish for "from the root") runs the program's own uninstaller first, then finds what is left and shows it to you. You choose what gets deleted. The interface is in Turkish.

![Leftovers found](docs/artiklar.webp)

- **Leftover scan:** folders, shortcuts, registry keys, startup entries, services and scheduled tasks, each with the reason it is listed.
- **Uncertain matches start unticked:** a folder that holds another installed program is never listed.
- **Forced cleanup:** for programs whose uninstaller is broken.
- **Files and folders:** move to the Recycle Bin, delete permanently, or overwrite and delete.
- **Locked files:** shows which program is using them and can delete them at the next restart.
- **History:** deleted registry keys are backed up and can be restored with one button.

## Download

[Releases](https://github.com/Lrnoxium/kokten-uygulama-temizleyici/releases)

Windows 10 and 11 (64-bit). Download and open `Kokten.exe`; it asks for administrator permission. The program is not signed, so Windows may show a warning the first time.

This is a beta. Try it on an unimportant program and file first.

## What it will not delete

Main folders such as Windows, Program Files, ProgramData, your user folder, Desktop, Documents, Downloads and AppData cannot themselves be deleted with any option. The rule is in [`src/Guard.cs`](src/Guard.cs) and every deletion goes through it. Folder links (junctions, symlinks) are never followed; only the link is removed. Documents is not part of the leftover scan.

## Good to know

- On SSDs and USB sticks, overwriting does not guarantee that the old data is gone. For that, the drive needs BitLocker encryption.
- History and backups are kept in `%LOCALAPPDATA%\Kokten`. Kökten does not connect to the internet.

## Build

On Windows, run `derle.bat`; it uses the compiler that ships with Windows. On Linux, run `build.sh` (needs `mono-mcs`, `gcc` and `binutils-mingw-w64`).

`test/Tests.cs` writes to the real file system and registry. Run it only in a virtual machine.

## License

[MIT](LICENSE)
